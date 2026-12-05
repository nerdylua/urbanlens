"""Prepare building footprints, roads and the ward outline for Unity.

Sources
  Buildings: Overture Maps Foundation "buildings" theme (combines OpenStreetMap, Google Open
             Buildings and Microsoft ML Building Footprints). ODbL / CDLA-Permissive / CC BY 4.0
             per source; attribution "(c) Overture Maps Foundation, OpenStreetMap contributors".
  Roads:     Overture "transportation/segment" (OpenStreetMap-derived, ODbL).
  Heights:   GHSL GHS-BUILT-H R2023A, ANBH (average net building height), epoch 2018, 100 m
             (European Commission JRC, CC BY 4.0).

Height rule (recorded per building in a source code):
  0 = Overture height (or num_floors x 3.2 m) - real attribute
  1 = GHSL 100 m neighbourhood average, varied +/-25% per building by a deterministic hash
      and rounded to whole 3.2 m floors - ILLUSTRATIVE per building, real at 100 m
  2 = no GHSL height at the location: one storey (3.2 m) - ILLUSTRATIVE
2018 presence (flag bit 1): footprint centroid or a 3x3 neighbour is classed Built-up in the
  project's own 2018 classification mask. This is DERIVED from the classifier (2018 accuracy
  unverified), not an observed building date.

Local coordinates: metres from the ward bounding box south-west corner (x east, z north).

Binary layouts (little endian), written to unity/UrbanLens/Assets/UrbanLens/Data/Phase2/:
  buildings.bytes: int32 count; per building: float32 height, uint8 flags
      (bit0 in ward, bit1 present 2018, bits2-3 height source), uint16 n, n x (float32 x, float32 z)
      outer ring only, counter-clockwise, not closed.
  roads.bytes: int32 count; per segment: uint8 class, float32 width_m, uint16 n, n x (x, z)
"""
import hashlib
import json
import struct

import numpy as np
import pyarrow.parquet as pq
import rasterio
from PIL import Image
from pyproj import Transformer
from shapely import wkb
from shapely.geometry import Polygon, box, shape
from shapely.geometry.polygon import orient
from shapely.ops import transform as shp_transform

from common import BOTTOM, CRS, H, LEFT, RAW, RIGHT, ROOT, TOP, W

UNITY_DATA = ROOT / "unity" / "UrbanLens" / "Assets" / "UrbanLens" / "Data" / "Phase2"
UNITY_DATA.mkdir(parents=True, exist_ok=True)
FLOOR = 3.2
MIN_AREA = 8.0

ROAD_CLASSES = ["motorway", "trunk", "primary", "secondary", "tertiary", "residential",
                "living_street", "unclassified", "service", "track", "footway", "path",
                "steps", "rail", "other"]
ROAD_WIDTH = dict(motorway=22, trunk=16, primary=12, secondary=10, tertiary=8, residential=6,
                  living_street=5, unclassified=6, service=4, track=3, footway=2, path=1.5,
                  steps=1.5, rail=5, other=4)

to_utm = Transformer.from_crs("EPSG:4326", CRS, always_xy=True).transform
CLIP = box(LEFT, BOTTOM, RIGHT, TOP)


def local(geom):
    return shp_transform(lambda x, y, z=None: (np.asarray(x) - LEFT, np.asarray(y) - BOTTOM), geom)


def hash01(s: str) -> float:
    return int(hashlib.md5(s.encode()).hexdigest()[:8], 16) / 0xFFFFFFFF


def load_ward():
    gj = json.loads((ROOT / "data" / "study_area" / "study_area.geojson").read_text())
    g = shape(gj["features"][0]["geometry"])
    return shp_transform(to_utm, g)


def buildings(ward):
    t = pq.read_table(RAW / "overture_building.parquet",
                      columns=["id", "geometry", "height", "num_floors"]).to_pylist()
    ghsl_path = next(RAW.glob("GHS_BUILT_H_ANBH_E2018*.tif"))
    ghsl = rasterio.open(ghsl_path)
    to_moll = Transformer.from_crs(CRS, ghsl.crs, always_xy=True).transform
    ghsl_arr = ghsl.read(1)

    bu18 = np.array(Image.open(ROOT / "unity_inputs" / "builtup_2018.png"))[..., 3] > 0
    bu18_dil = bu18.copy()
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            bu18_dil |= np.roll(np.roll(bu18, dy, 0), dx, 1)

    out, stats = [], dict(src=[0, 0, 0], in_ward=0, present2018=0, dropped=0)
    for rec in t:
        g = wkb.loads(rec["geometry"])
        g = shp_transform(to_utm, g)
        if g.geom_type == "MultiPolygon":
            g = max(g.geoms, key=lambda p: p.area)
        if g.geom_type != "Polygon" or not g.is_valid or g.area < MIN_AREA:
            stats["dropped"] += 1
            continue
        c = g.centroid
        if not CLIP.contains(c):
            stats["dropped"] += 1
            continue
        g = orient(Polygon(g.exterior).simplify(0.4, preserve_topology=True), 1.0)

        if rec["height"]:
            h, src = float(rec["height"]), 0
        elif rec["num_floors"]:
            h, src = float(rec["num_floors"]) * FLOOR, 0
        else:
            mx, my = to_moll(c.x, c.y)
            r, col = ghsl.index(mx, my)
            v = float(ghsl_arr[r, col]) if 0 <= r < ghsl_arr.shape[0] and 0 <= col < ghsl_arr.shape[1] else 0.0
            if v > 0:
                v *= 0.75 + 0.5 * hash01(rec["id"])
                h, src = max(FLOOR, round(v / FLOOR) * FLOOR), 1
            else:
                h, src = FLOOR, 2

        in_ward = ward.contains(c)
        pr = int((TOP - c.y) // 10)
        pc = int((c.x - LEFT) // 10)
        p18 = bool(0 <= pr < H and 0 <= pc < W and bu18_dil[pr, pc])
        flags = int(in_ward) | (int(p18) << 1) | (src << 2)
        stats["src"][src] += 1
        stats["in_ward"] += in_ward
        stats["present2018"] += p18
        ring = np.asarray(local(g).exterior.coords)[:-1]
        out.append((h, flags, ring))

    with open(UNITY_DATA / "buildings.bytes", "wb") as f:
        f.write(struct.pack("<i", len(out)))
        for h, flags, ring in out:
            f.write(struct.pack("<fBH", h, flags, len(ring)))
            f.write(ring.astype("<f4").tobytes())
    stats["written"] = len(out)
    hs = np.array([o[0] for o in out])
    stats["height_m"] = dict(min=float(hs.min()), median=float(np.median(hs)), p95=float(np.percentile(hs, 95)), max=float(hs.max()))
    return stats


def roads():
    t = pq.read_table(RAW / "overture_segment.parquet", columns=["geometry", "subtype", "class"]).to_pylist()
    out = []
    for rec in t:
        cls = "rail" if rec["subtype"] == "rail" else (rec["class"] or "other")
        if cls not in ROAD_CLASSES:
            cls = "other"
        g = shp_transform(to_utm, wkb.loads(rec["geometry"])).intersection(CLIP)
        parts = getattr(g, "geoms", [g])
        for p in parts:
            if p.is_empty or p.geom_type != "LineString":
                continue
            pts = np.asarray(local(p.simplify(0.5)).coords)
            if len(pts) >= 2:
                out.append((ROAD_CLASSES.index(cls), ROAD_WIDTH[cls], pts))
    with open(UNITY_DATA / "roads.bytes", "wb") as f:
        f.write(struct.pack("<i", len(out)))
        for c, w, pts in out:
            f.write(struct.pack("<BfH", c, w, len(pts)))
            f.write(pts.astype("<f4").tobytes())
    return dict(written=len(out), classes=ROAD_CLASSES)


def ward_outline(ward):
    ring = np.asarray(local(ward).exterior.coords).round(2).tolist()
    (UNITY_DATA / "ward_outline.json").write_text(json.dumps(dict(crs_local="metres from ward bbox SW corner", ring=ring)))
    return len(ring)


def main():
    ward = load_ward()
    meta = dict(buildings=buildings(ward), roads=roads(), ward_outline_vertices=ward_outline(ward),
                sources=dict(buildings="Overture Maps buildings (OSM, Google Open Buildings, Microsoft ML Buildings)",
                             roads="Overture Maps transportation segments (OSM)",
                             heights="GHSL GHS-BUILT-H ANBH E2018 R2023A 100 m (JRC, CC BY 4.0)"),
                height_source_codes={0: "Overture attribute (real)", 1: "GHSL 100 m average +/-25% per building (illustrative per building)", 2: "default one storey (illustrative)"},
                present2018="derived from project 2018 built-up classification (unverified), not an observed date")
    (UNITY_DATA / "phase2_vectors_meta.json").write_text(json.dumps(meta, indent=2))
    print(json.dumps(meta, indent=2))


if __name__ == "__main__":
    main()
