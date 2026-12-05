"""Phase 4.5: data for the in-world annotations (ward outline + callouts).

Every number and name comes from an existing, cited source. Nothing is computed here except coordinate conversion
and a light polyline simplification of the boundary (2 m tolerance, far below the 10 m data resolution).
  - Ward outline: data/study_area/study_area.geojson (BBMP Ward 35, DataMeet / KGIS 2022 delimitation).
  - Class areas: Assets/UrbanLens/Data/stats.json (read by Unity at runtime; only the anchor point is stored here).
  - Lake callout: reports/decisions.md, NDWI > 0.3 water mask analysis (approved Phase 2 record): the
    Vaderahalli quarry lake basin, a 60 x 60 px window centred on 12.8409 N, 77.5347 E; 2018 = 3.83 ha (383 px),
    2025 = 2.35 ha (235 px). The name is from the OSM / Nominatim lookup in pipeline/identify_water_body.py.
World coordinates: metres, origin at the grid centre, +x east, +z north (GeoGrid; grid from stats.json bounds).

Output: unity/UrbanLens/Assets/UrbanLens/Data/annotations.json
"""
import json
from pathlib import Path

from pyproj import Transformer
from shapely.geometry import shape

ROOT = Path(__file__).resolve().parents[2]
STATS = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/stats.json"
WARD = ROOT / "data/study_area/study_area.geojson"
OUT = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/annotations.json"

LAKE = {"lat": 12.8409, "lon": 77.5347, "ha_2018": 3.83, "px_2018": 383, "ha_2025": 2.35, "px_2025": 235}


def main() -> None:
    b = json.loads(STATS.read_text())["bounds"]
    cx, cz = (b["left"] + b["right"]) / 2, (b["bottom"] + b["top"]) / 2
    tf = Transformer.from_crs("EPSG:4326", b["crs"], always_xy=True)

    def world(lon: float, lat: float) -> list[float]:
        e, n = tf.transform(lon, lat)
        return [round(e - cx, 2), round(n - cz, 2)]

    feat = json.loads(WARD.read_text())["features"][0]
    poly = shape(feat["geometry"]).simplify(2e-5)        # ~2 m in degrees
    ring = [world(x, y) for x, y in poly.exterior.coords]
    centroid = poly.centroid
    lake_xz = world(LAKE["lon"], LAKE["lat"])
    hx, hz = b["width_m"] / 2, b["height_m"] / 2
    assert all(abs(x) <= hx and abs(z) <= hz for x, z in ring), "ward outline leaves the grid"
    assert abs(lake_xz[0]) <= hx and abs(lake_xz[1]) <= hz

    d = LAKE["ha_2025"] - LAKE["ha_2018"]
    out = {
        "ward_outline": {
            "points_xz": ring,
            "label": f"BBMP Ward {feat['properties']['ward_number']} · {feat['properties']['ward_name']}",
            "source": f"{feat['properties']['source']}, {feat['properties']['ward_set']}",
        },
        "class_areas": {"anchor_xz": world(centroid.x, centroid.y), "source": "stats.json (classifier areas)"},
        "lake": {
            "anchor_xz": lake_xz,
            "title": "Vaderahalli quarry lake (name: OpenStreetMap)",
            "lines": [
                f"Surface water in basin (NDWI > 0.3): 2018 {LAKE['ha_2018']:.2f} ha → 2025 {LAKE['ha_2025']:.2f} ha",
                f"Change {d:+.2f} ha ({d / LAKE['ha_2018'] * 100:+.1f}%), 60 × 60 px window at 12.8409°N, 77.5347°E",
                "Depth and turbidity causes are untested hypotheses",
            ],
            "source": "reports/decisions.md, NDWI water mask analysis (approved Phase 2 record)",
        },
    }
    OUT.write_text(json.dumps(out, indent=1, ensure_ascii=False), encoding="utf-8")
    print(f"ward outline {len(ring)} points; centroid {out['class_areas']['anchor_xz']}; lake {lake_xz}; wrote {OUT}")


if __name__ == "__main__":
    main()
