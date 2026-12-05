"""Shared grid definition for Phase 2 (real-data scene base).

Everything is resampled onto the exact grid used by the classification masks:
EPSG:32643, 10 m pixels, 980 x 920, bounds from unity_inputs/ward_bounds.json.
"""
import json
from pathlib import Path

from rasterio.transform import from_origin

ROOT = Path(__file__).resolve().parents[2]          # .../urbanlens
RAW = ROOT / "data" / "raw" / "phase2"               # gitignored downloads
OUT = ROOT / "unity_inputs" / "phase2"               # small derived products for Unity
RAW.mkdir(parents=True, exist_ok=True)
OUT.mkdir(parents=True, exist_ok=True)

BOUNDS = json.loads((ROOT / "unity_inputs" / "ward_bounds.json").read_text())
CRS = BOUNDS["crs"]                                  # EPSG:32643
LEFT, BOTTOM, RIGHT, TOP = BOUNDS["left"], BOUNDS["bottom"], BOUNDS["right"], BOUNDS["top"]
RES = 10.0
H, W = BOUNDS["grid_shape"]                          # 920 rows, 980 cols
TRANSFORM = from_origin(LEFT, TOP, RES, RES)


def bbox_lonlat(margin_m: float = 0.0):
    """Ward bounding box in WGS84 (lon/lat), optionally padded."""
    from pyproj import Transformer
    t = Transformer.from_crs(CRS, "EPSG:4326", always_xy=True)
    xs = [LEFT - margin_m, RIGHT + margin_m]
    ys = [BOTTOM - margin_m, TOP + margin_m]
    pts = [t.transform(x, y) for x in xs for y in ys]
    lons, lats = zip(*pts)
    return min(lons), min(lats), max(lons), max(lats)
