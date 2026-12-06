# Phase 3 plan – Photoreal miniature diorama look

Status: **planned, not started** (written 2026-12-05). Follows Phase 2 (real-data world, see `decisions.md` 2026-12-04).

## Goal

Make the Ward 35 model read as a **photoreal tabletop miniature**: a crafted physical diorama sitting in a softly lit
studio, shot through a tilt-shift lens. It should look photographic, both in the live app and in the college-GPU cinematic.

Phase 3 is about the *look* of the base world only. Hologram data overlays, growth animation and the wipe slider are
Phase 4. During Phase 3 look-development the classification overlays stay **off**.

## Ground rules

- **Data integrity.** Real data keeps its meaning:
  - Terrain shape, footprints, road geometry, the satellite colour field and tree density are not altered.
  - Anything added for looks (detail textures, facade styles, roof props, species mix, plinth strata) is
    **illustrative**. Each one is logged in `decisions.md`, credited in `CREDITS.md`, and listed in the dashboard's limitations.
  - Rule for the ground: detail textures add **high-frequency luminance/normal detail only**. The macro colour stays
    the Sentinel-2 colour, so averaged over 10 m the ground still matches the satellite image.
- **Reuse before build.** Assets come from:
  - Poly Haven (HDRIs, textures, models) and ambientCG (CC0 PBR textures).
  - Sketchfab (CC-BY / CC0 only, credited) and Poly Pizza.
  - Free Unity Asset Store packs (the user adds them to their account when asked).
  - Custom shaders only where nothing suitable exists.
- **Two quality tiers.** Every feature has to fit both tiers:
  - **Laptop** (Iris Xe): ≥ 30 FPS in the editor at the default view; used for daily iteration.
  - **College** (strong GPU): maximum quality for the demo and the cinematic.
  - Heavy bakes and renders are batched for college sessions.
- **Incremental and verifiable.** Each milestone ends with:
  - the same fixed camera shots, so before/after can be compared;
  - a clean console;
  - an FPS reading;
  - a commit-ready state.

## Lookdev shots (fixed camera bookmarks)

| ID | Shot | Checks |
|----|------|--------|
| S1 | Hero overview, whole diorama on the table, 3/4 view | Composition, plinth, environment, overall grade |
| S2 | Oblique mid view over the ward centre (~1.5 km) | Tilt-shift band, building/road materials, shadows |
| S3 | Street-level close-up (~150 m) of a dense block | Facades, roofs, props, ground detail, near trees |
| S4 | Tree close-up at a park/vegetated edge | Foliage shading, wind, ground cover |
| S5 | Water body (quarry/lake) | Water shader, shoreline |
| S6 | Top-down map view | Satellite colour fidelity vs the Sentinel-2 image (integrity check) |

The harness renders S1–S6 at a fixed resolution (`Cam.Shot`) and stitches them into a contact sheet. Sheets go to
`reports/phase3_lookdev/` (committed, small JPGs); raw shots stay in `Screenshots/` (gitignored).

## Milestones

### 3.0 Lookdev harness and quality-tier skeleton
- Camera bookmarks S1–S6 stored as data, plus a `Lookdev.Shoot(tag)` agent script that writes the six shots and a contact sheet.
- Two URP asset/renderer pairs, `UrbanLens_Laptop` and `UrbanLens_College`, with a runtime switch.
- On-screen FPS readout in development builds.
- Baseline contact sheet `p3_00_baseline`.
- **Done when:** one command reproduces all six shots and tiers switch without errors.

### 3.1 Environment and lighting
- Studio setting:
  - large tabletop (CC0 wood or concrete PBR) under the diorama;
  - backdrop that falls off softly;
  - Poly Haven studio/interior HDRI for ambient and reflections, with the skybox replacing the black sky.
- Key light: warm directional "sun" plus an HDRI fill; tuned so building shadows read at S2/S3.
- Shadows over a 9.8 km diorama: shadow distance and cascade splits driven by the orbit distance, so close shots get sharp shadows.
- One baked reflection probe for the table and water. Screen-space ambient occlusion (SSAO) renderer feature.
- **Check-in 1 (big decision):** show 2–3 environment options side by side and ask the user to pick one:
  - (a) warm wooden studio table;
  - (b) neutral gallery plinth on a gradient backdrop;
  - (c) outdoor-sky "floating diorama".

### 3.2 Post-processing and miniature optics
- Global volume:
  - Neutral or ACES tonemapping and white balance;
  - colour adjustments with slight saturation and contrast for the miniature cue;
  - subtle bloom, vignette and very light grain;
  - lens dirt/flare only in the College tier.
- Tilt-shift:
  - a custom full-screen pass with a focus band through the orbit focus point, plus band angle and width;
  - cheap enough for the Laptop tier;
  - the College tier adds URP Bokeh DOF, with focus distance tied to the orbit distance.
- Anti-aliasing:
  - TAA, or STP upscaling on the laptop at render scale 0.67–0.8 if FPS needs it;
  - check thin geometry (roads, rail) for shimmer.
- **Done when:** S1/S2 read as a "miniature" at first glance and S6 (top-down) stays colour-faithful with tilt-shift off.

### 3.3 Buildings
- Shader Graph building material:
  - storey-aligned facade UVs (3.2 m), window grid, per-building palette and wear driven by the existing vertex-colour hash;
  - separate roof treatment;
  - must keep the UV1 channel (baseY, height) that Phase 4 growth needs.
- Textures: CC0 plaster, painted concrete, exposed brick and glazing (Poly Haven / ambientCG). The palette follows
  typical Bengaluru stock (pastel plaster, concrete slabs) and is **illustrative**.
- Roof props, GPU-instanced and placed deterministically per footprint by hash:
  - water tanks;
  - stair-head rooms;
  - parapets;
  - a few solar panels.
  Sourced from Sketchfab, Poly Pizza or Poly Haven; LODs made in Blender where needed.
- Base/plinth band and contact darkening where walls meet the ground.
- **Check-in 2:** show S2/S3 with the facade palette and ask the user to approve it before tuning further.

### 3.4 Ground detail
- Terrain shader:
  - Sentinel-2 macro colour (unchanged) × tiled detail;
  - detail picked by class and NDVI masks: red laterite soil and dry grass, grass, paved/compacted urban ground, bare rock at the quarry;
  - detail fades in near the camera; normals from the detail maps.
- Optional 2× AI/Lanczos upsample of the Sentinel-2 image for mid-range sharpness. Kept clearly as a display upsample, not new data.
- **Done when:** S3 has no visible 10 m blur, and S6 macro colour still matches the Sentinel-2 image (check by numeric mean difference per tile).

### 3.5 Roads and rail
- Asphalt PBR by road class; centre and edge markings on major roads; kerb/edge darkening.
- Rail:
  - ballast bed plus track mesh along the rail segments;
  - optional instanced rolling stock as an illustrative prop only, and only if it does not distract.
- Fix z-fighting and draping at junctions.

### 3.6 Vegetation pass
- Fix grey far impostors:
  - re-bake the atlas in Blender with normal and colour channels;
  - match the albedo to the near LODs.
- Fuller near canopy (more leaf cards in LOD_A) and a wind sway vertex shader (all LODs consistent).
- Species variety:
  - 2–3 extra CC0/CC-BY trees, e.g. Poly Haven trees and a Sketchfab coconut palm or rain tree;
  - mixed by hash; species is **illustrative** (unknown from the data).
- Instanced grass/shrub ground cover near the camera in high-NDVI pixels.

### 3.7 Water
- Surface meshes from the classification water mask (2018/2025), at the shoreline elevation from the DEM.
- Water shader:
  - depth/turbidity tint and scrolling normal maps;
  - reflection probe on the Laptop tier, plus SSR or planar reflection on the College tier;
  - soft shoreline.
- The year switch shows the matching mask, with the same honesty caveats as the classification (quarry water false positives).

### 3.8 Diorama object and table dressing
- Plinth:
  - finished base (wood or acrylic edge);
  - cut-section walls with soil/rock strata, **illustrative**, replacing the plain skirt material.
- Real cartographic furniture, kept data-true:
  - north arrow;
  - scale bar (from the real 1 unit = 1 m scale);
  - engraved nameplate "BBMP Ward 35 – Hemmigepura, Bengaluru".
- Optional tabletop props (pencil, ruler, rolled map), kept out of the hero framing; Poly Haven models.

### 3.9 Performance and tiers
- Profile S1–S6 on the laptop. Targets:
  - ≥ 30 FPS for S1/S2;
  - ≥ 24 FPS for S3.
- Tune LOD distances, shadow cascades and instancing.
- College tier preset:
  - 4K;
  - full-res SSAO and Bokeh DOF;
  - 4096+ shadows;
  - higher tree near-LOD distance.
- Prepare a "college session checklist" for anything that needs the strong GPU.

### 3.10 Phase review
- Final contact sheet `p3_final` next to `p3_00_baseline`.
- `decisions.md` entry covering every illustrative element added in Phase 3.
- Updates to `CREDITS.md`, the README and the dashboard limitation lines.
- Commit and push to `nerdylua/urbanlens` (when the user asks).

## Check-in points

1. Environment choice (after 3.1).
2. Facade palette / building look (in 3.3).
3. Any Unity Asset Store pack that needs the user's account (asked when found).
4. Phase review (3.10).

Everything else proceeds autonomously.

## Risks

| Risk | Mitigation |
|------|-----------|
| Iris Xe FPS drops with SSAO + DOF + 65k buildings | Laptop tier uses cheap tilt-shift, half-res SSAO and STP upscaling; heavy effects only in the College tier |
| Shadow resolution over a 9.8 km world | Cascades and shadow distance driven by the orbit distance |
| Detail textures shift the satellite colour (integrity) | Luminance-only detail, plus a numeric S6 colour check each milestone |
| Repo growth from textures | 2k max, JPG where possible; consider Git LFS if the repo passes ~500 MB |
| Sketchfab licences | Only CC0 / CC-BY downloadable models; each logged in `CREDITS.md` |
