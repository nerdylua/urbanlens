"""Phase 3.6: game LODs and impostor renders for a Poly Haven tree, run INSIDE Blender (via the MCP execute tool:
exec(open(path).read()) then call the functions). Works in a temporary scene and removes everything it appended,
so the user's open file is left as it was (never saved).

  make_lods(tid, blend, out_dir, ref_height, leaf_keep=(0.12, 0.03), leaf_scale=(1.8, 3.4), branch_faces=(6000, 1500))
      -> FBX  <out_dir>/<Name>_LOD_A.fbx, _LOD_B.fbx, uniformly scaled so the tree is ref_height metres tall.
      Trunk: decimated alone. Branches: the largest limb islands up to 4x the budget, then decimated.
      Leaves: a seeded random subset of leaf islands, each replaced by ONE textured quad in its own plane
      (UVs by affine fit, alpha texture keeps the shape) and scaled up to keep canopy coverage.
  bake_views(tid, blend, out_dir, ref_height, samples=24, view=None)
      -> <out_dir>/<view>_{color,normal}.png for front/side/top: unlit base colour and world normals, orthographic,
      square of side max(width, height) * 1.02 (written to <out_dir>/impostor_meta.json).
  cleanup()
"""
import json
import math
import os

import bpy
import mathutils
import numpy as np

SCENE = "UL_TreeWork"


def _scene():
    sc = bpy.data.scenes.get(SCENE) or bpy.data.scenes.new(SCENE)
    return sc


def _append(tid, blend):
    sc = _scene()
    name = f"{tid}_LOD0"
    if name in bpy.data.objects:
        return bpy.data.objects[name]
    with bpy.data.libraries.load(blend, link=False) as (src, dst):
        dst.objects = [name]
    o = dst.objects[0]
    sc.collection.objects.link(o)
    # Relink textures that sit next to the blend (Poly Haven download layout).
    tex = os.path.join(os.path.dirname(blend), "textures")
    for m in o.data.materials:
        if not m or not m.node_tree:
            continue
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image:
                f = os.path.join(tex, os.path.basename(n.image.filepath))
                if os.path.exists(f):
                    n.image.filepath = f
                    n.image.reload()
    return o


def _islands(me, face_mask):
    """Connected components of the masked faces (label per face), numpy union-find by label propagation."""
    nv = len(me.vertices)
    loops = np.empty(len(me.loops), np.int64); me.loops.foreach_get("vertex_index", loops)
    starts = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("loop_start", starts)
    totals = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("loop_total", totals)
    fidx = np.nonzero(face_mask)[0]
    a, b = [], []
    for f in fidx:                       # edges of masked faces (consecutive loop pairs)
        s, t = starts[f], totals[f]
        vs = loops[s:s + t]
        a.append(vs); b.append(np.roll(vs, -1))
    a = np.concatenate(a); b = np.concatenate(b)
    lab = np.arange(nv)
    for _ in range(200):
        m = np.minimum(lab[a], lab[b])
        new = lab.copy()
        np.minimum.at(new, a, m); np.minimum.at(new, b, m)
        new = new[new]                   # pointer jumping
        if np.array_equal(new, lab):
            break
        lab = new
    face_lab = np.full(len(me.polygons), -1)
    face_lab[fidx] = lab[loops[starts[fidx]]]
    return face_lab


def _part_object(src, name, face_sel):
    """New object holding only the selected faces of src (materials kept)."""
    import bmesh
    me = src.data.copy(); me.name = name
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not face_sel[f.index]], context="FACES")
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); _scene().collection.objects.link(o)
    return o


def _decimate(o, target):
    n = len(o.data.polygons)
    if n <= target:
        return
    d = o.modifiers.new("dec", "DECIMATE"); d.ratio = target / n
    # The object lives in the work scene: evaluate through that scene (a fresh scene has no depsgraph yet).
    win = bpy.context.window; prev = win.scene; win.scene = _scene()
    try:
        dg = bpy.context.evaluated_depsgraph_get(); dg.update()
        m2 = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
    finally:
        win.scene = prev
    o.modifiers.clear(); old = o.data; o.data = m2; bpy.data.meshes.remove(old)


def _leaf_quads(src, leaf_mask, lab, chosen, scale):
    """One quad per kept leaf: the leaf's own plane (PCA), its extent, UVs from a least-squares affine fit."""
    me = src.data
    co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", co); co = co.reshape(-1, 3)
    uvl = me.uv_layers.active.data
    uv = np.empty(len(me.loops) * 2, np.float32); uvl.foreach_get("uv", uv); uv = uv.reshape(-1, 2)
    lv = np.empty(len(me.loops), np.int64); me.loops.foreach_get("vertex_index", lv)
    st = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("loop_start", st)
    tt = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("loop_total", tt)
    mi = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("material_index", mi)
    loops_of = {}
    for f in np.nonzero(leaf_mask)[0]:
        if lab[f] in chosen:
            loops_of.setdefault(lab[f], []).extend(range(st[f], st[f] + tt[f]))
    verts, faces, uvs = [], [], []
    for li in loops_of.values():
        li = np.array(li); P = co[lv[li]]; U = uv[li]
        c = P.mean(0); X = P - c
        _, _, vt = np.linalg.svd(X, full_matrices=False)
        e1, e2 = vt[0], vt[1]
        a = X @ e1; b = X @ e2
        A = np.stack([a, b, np.ones_like(a)], 1)
        M, *_ = np.linalg.lstsq(A, U, rcond=None)        # uv = [a b 1] @ M
        corners = [(a.min(), b.min()), (a.max(), b.min()), (a.max(), b.max()), (a.min(), b.max())]
        base = len(verts)
        for ca, cb in corners:
            verts.append(c + (e1 * ca + e2 * cb) * scale)
            uvs.append(np.array([ca, cb, 1.0]) @ M)
        faces.append((base, base + 1, base + 2, base + 3))
    m = bpy.data.meshes.new("leafquads")
    m.from_pydata([tuple(v) for v in verts], [], faces)
    m.uv_layers.new(name="UVMap")
    flat = np.array([uvs[i] for f in faces for i in f], np.float32).ravel()
    m.uv_layers[0].data.foreach_set("uv", flat)
    return m


def _build_lod(src, tid, keep, scale, branch_faces, ref_height, name):
    rng = np.random.default_rng(35)
    me = src.data
    mats = [m.name for m in me.materials]
    leaf_i = [i for i, n in enumerate(mats) if n and "leaves" in n]
    branch_i = [i for i, n in enumerate(mats) if n and "branch" in n]
    mi = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("material_index", mi)
    leaf_mask = np.isin(mi, leaf_i); branch_mask = np.isin(mi, branch_i); trunk_mask = ~leaf_mask & ~branch_mask

    # Leaves: seeded subset, one quad each.
    lab = _islands(me, leaf_mask)
    ids = np.unique(lab[leaf_mask])
    chosen = set(ids[rng.random(len(ids)) < keep].tolist())
    lm = _leaf_quads(src, leaf_mask, lab, chosen, scale)
    leaves = bpy.data.objects.new(name + "_leaves", lm); _scene().collection.objects.link(leaves)
    leaves.data.materials.append(me.materials[leaf_i[0]])

    # Branches: largest limb islands first, then a gentle decimation.
    parts = []
    if branch_mask.any():
        blab = _islands(me, branch_mask)
        bids, counts = np.unique(blab[branch_mask], return_counts=True)
        pos = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get("co", pos); pos = pos.reshape(-1, 3)
        st = np.empty(len(me.polygons), np.int64); me.polygons.foreach_get("loop_start", st)
        lv = np.empty(len(me.loops), np.int64); me.loops.foreach_get("vertex_index", lv)
        fz = pos[lv[st]]
        ext = {}
        for f in np.nonzero(branch_mask)[0]:
            k = blab[f]; p = fz[f]
            lo, hi = ext.get(k, (p, p)); ext[k] = (np.minimum(lo, p), np.maximum(hi, p))
        size = np.array([np.linalg.norm(ext[k][1] - ext[k][0]) for k in bids])
        order = np.argsort(-size); budget = branch_faces * 4; keepb = set(); tot = 0
        for o_ in order:
            if tot > budget:
                break
            keepb.add(bids[o_]); tot += counts[o_]
        bsel = branch_mask & np.isin(blab, list(keepb))
        b = _part_object(src, name + "_branches", bsel); _decimate(b, branch_faces); parts.append(b)
    if trunk_mask.any():
        t = _part_object(src, name + "_trunk", trunk_mask); _decimate(t, max(800, branch_faces // 3)); parts.append(t)

    # Join: submesh order = trunk/branches materials then leaves (Unity maps materials by index).
    objs = parts + [leaves]
    with bpy.context.temp_override(scene=_scene(), view_layer=_scene().view_layers[0], active_object=objs[0],
                                   selected_editable_objects=objs, selected_objects=objs):
        bpy.ops.object.join()
    o = objs[0]; o.name = name
    m2 = o.data
    zmin = min(v.co.z for v in m2.vertices); zmax = max(v.co.z for v in m2.vertices)
    k = ref_height / max(zmax - zmin, 1e-3)
    m2.transform(mathutils.Matrix.Translation((0, 0, -zmin)))
    m2.transform(mathutils.Matrix.Scale(k, 4))
    import collections
    print(name, "faces", len(m2.polygons), "by material", {m2.materials[i].name: c for i, c in collections.Counter(p.material_index for p in m2.polygons).items()},
          "leaves kept", len(chosen), "of", len(ids), "scale x", round(k, 3))
    return o


def make_lods(tid, blend, out_dir, ref_height, leaf_keep=(0.12, 0.03), leaf_scale=(1.8, 3.4), branch_faces=(6000, 1500)):
    os.makedirs(out_dir, exist_ok=True)
    src = _append(tid, blend)
    nice = "".join(w.capitalize() for w in tid.split("_"))
    for suffix, keep, sc_, bf in (("A", leaf_keep[0], leaf_scale[0], branch_faces[0]), ("B", leaf_keep[1], leaf_scale[1], branch_faces[1])):
        o = _build_lod(src, tid, keep, sc_, bf, ref_height, f"{nice}_LOD_{suffix}")
        win = bpy.context.window
        prev = win.scene; win.scene = _scene()
        vl = _scene().view_layers[0]
        for ob in vl.objects:
            ob.select_set(False, view_layer=vl)
        o.select_set(True, view_layer=vl); vl.objects.active = o
        bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, f"{nice}_LOD_{suffix}.fbx"), use_selection=True,
                                 apply_scale_options="FBX_SCALE_ALL", object_types={"MESH"}, mesh_smooth_type="FACE",
                                 use_tspace=True, path_mode="STRIP", bake_space_transform=False)
        win.scene = prev
    return "ok"


def _emission_setup(o):
    """Swap every material's output to unlit emission (base colour or world normal), alpha via transparency mix."""
    for m in o.data.materials:
        nt = m.node_tree
        if "UL_Em" in nt.nodes:
            continue
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        grp = next((n for n in nt.nodes if n.type == "GROUP"), None)
        out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL" and n.is_active_output)

        def link_src(name):
            for node in (bsdf, grp):
                if node is None:
                    continue
                for key in ([name] if name != "Base Color" else ["Base Color", "Diffuse", "Color"]):
                    if key in node.inputs and node.inputs[key].is_linked:
                        return node.inputs[key].links[0].from_socket
            return None
        col, alpha, nrm = link_src("Base Color"), link_src("Alpha"), link_src("Normal")
        em = nt.nodes.new("ShaderNodeEmission"); em.name = "UL_Em"
        tr = nt.nodes.new("ShaderNodeBsdfTransparent")
        mix = nt.nodes.new("ShaderNodeMixShader"); mix.name = "UL_Mix"
        if alpha is not None:
            nt.links.new(alpha, mix.inputs[0])
        else:
            mix.inputs[0].default_value = 1.0
        nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
        if nrm is not None and grp is not None and nrm.node.type == "TEX_IMAGE":
            nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(nrm, nm.inputs["Color"]); nrm = nm.outputs[0]
        vm = nt.nodes.new("ShaderNodeVectorMath"); vm.name = "UL_NMul"; vm.operation = "MULTIPLY_ADD"
        vm.inputs[1].default_value = (0.5,) * 3; vm.inputs[2].default_value = (0.5,) * 3
        if nrm is None:
            nrm = nt.nodes.new("ShaderNodeNewGeometry").outputs["Normal"]
        nt.links.new(nrm, vm.inputs[0])
        cn = nt.nodes.new("ShaderNodeRGB"); cn.name = "UL_ColSrc"
        if col is not None:
            r = nt.nodes.new("NodeReroute"); r.name = "UL_ColReroute"; nt.links.new(col, r.inputs[0])
        nt.links.new(mix.outputs[0], out.inputs["Surface"])


def _mode(o, kind, sc):
    for m in o.data.materials:
        nt = m.node_tree; em = nt.nodes["UL_Em"]
        for l in list(em.inputs["Color"].links):
            nt.links.remove(l)
        if kind == "normal":
            nt.links.new(nt.nodes["UL_NMul"].outputs[0], em.inputs["Color"])
        elif "UL_ColReroute" in nt.nodes:
            nt.links.new(nt.nodes["UL_ColReroute"].outputs[0], em.inputs["Color"])
        else:
            nt.links.new(nt.nodes["UL_ColSrc"].outputs[0], em.inputs["Color"])
    sc.view_settings.view_transform = "Raw" if kind == "normal" else "Standard"
    sc.view_settings.look = "None"; sc.view_settings.exposure = 0; sc.view_settings.gamma = 1


def bake_views(tid, blend, out_dir, ref_height, samples=24, view=None):
    """Render one or all impostor views. Call per view to stay under the MCP timeout."""
    os.makedirs(out_dir, exist_ok=True)
    sc = _scene()
    o = _append(tid, blend)
    # Render a scaled instance so the atlas matches the LOD scale.
    zmin = min(v[2] for v in o.bound_box); zmax = max(v[2] for v in o.bound_box)
    k = ref_height / (zmax - zmin)
    o.scale = (k, k, k); o.location = (0, 0, -zmin * k)
    sc.view_layers[0].update()
    bb = [mathutils.Vector((v[0] * k, v[1] * k, (v[2] - zmin) * k)) for v in o.bound_box]   # explicit, not matrix_world
    lo = mathutils.Vector([min(v[i] for v in bb) for i in range(3)]); hi = mathutils.Vector([max(v[i] for v in bb) for i in range(3)])
    size = max(hi.x - lo.x, hi.y - lo.y, hi.z - lo.z) * 1.02
    cx, cy, cz = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2, (lo.z + hi.z) / 2
    # The vertical cards are centred on the trunk axis (x = y = 0) like the Jacaranda.
    meta = dict(ortho_size_m=size, center_height_m=cz, top_center_blender_xy=[cx, cy], tree_height_m=hi.z - lo.z,
                note="front: camera at -Y looking +Y; side: at +X looking -X; top: looking -Z at top_center")
    json.dump(meta, open(os.path.join(out_dir, "impostor_meta.json"), "w"), indent=1)

    _emission_setup(o)
    cam = bpy.data.objects.get("UL_BakeCam")
    if cam is None:
        cd = bpy.data.cameras.new("UL_BakeCam"); cd.type = "ORTHO"
        cam = bpy.data.objects.new("UL_BakeCam", cd); sc.collection.objects.link(cam)
    cam.data.ortho_scale = size; cam.data.clip_end = 500
    sc.camera = cam
    try:
        sc.render.engine = "CYCLES"
    except TypeError as e:
        print(e)
    sc.cycles.samples = samples; sc.cycles.use_denoising = False; sc.cycles.transparent_max_bounces = 64
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = 1024; sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"; sc.render.image_settings.color_depth = "8"
    if sc.world is None:
        sc.world = bpy.data.worlds.new("UL_BakeWorld")
    views = {"front": ((0, -100, cz), (math.radians(90), 0, 0)),
             "side": ((100, 0, cz), (math.radians(90), 0, math.radians(90))),
             "top": ((cx, cy, hi.z + 50), (0, 0, 0))}
    jobs = [view] if view else list(views)
    for kind in ("color", "normal"):
        _mode(o, kind, sc)
        for v in jobs:
            cam.location, cam.rotation_euler = views[v]
            sc.render.filepath = os.path.join(out_dir, f"{v}_{kind}.png")
            bpy.ops.render.render(write_still=True, scene=sc.name)
    return meta


def cleanup():
    sc = bpy.data.scenes.get(SCENE)
    if sc is None:
        return "nothing"
    objs = list(sc.collection.all_objects)
    meshes = {o.data for o in objs if o.type == "MESH"}
    mats = {m for me in meshes for m in me.materials if m}
    imgs = {n.image for m in mats if m.node_tree for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image}
    groups = {n.node_tree for m in mats if m.node_tree for n in m.node_tree.nodes if n.type == "GROUP"}
    cams = {o.data for o in objs if o.type == "CAMERA"}
    worlds = {sc.world} if sc.world else set()
    bpy.data.scenes.remove(sc)
    ids = [i for i in list(objs) + list(meshes) + list(mats) + list(imgs) + list(groups) + list(cams) + list(worlds) if i]
    bpy.data.batch_remove(ids)
    return f"removed {len(ids)} datablocks"
