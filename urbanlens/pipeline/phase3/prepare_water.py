"""Phase 3.7: water surface cells from the project's own per-year water classification (unity_inputs/water_<year>.png,
NDWI > 0.3 rule, see reports/decisions.md) and the Copernicus DEM.

Per connected water body (8-connected, >= MIN_PX pixels; smaller specks keep only the ground colour):
  level = LEVEL_PCT percentile of the DEM over the body's pixels (Copernicus GLO-30 flattens lakes, so this is
  close to the shoreline elevation; p60 keeps the surface from hovering at low shores; a few DEM bumps may poke through, they are water-coloured ground).
Cells = the body's pixels dilated by one pixel; the shader fades the surface with the (blurred) class mask, so the
ring only gives the shoreline room to be soft. The extent is the classification itself, including its known
false positives (e.g. the flooded quarry, which is real water but not a lake).

Output: unity/UrbanLens/Assets/UrbanLens/Data/Phase2/water.bytes
  for 2018 then 2025: int32 count; per cell: float32 x, float32 z (local metres of the cell's SW corner), float32 elev_m
  water_meta.json: per-year bodies (area, level), dropped specks.
"""
import json
import struct

import cv2
import numpy as np
import rasterio
from PIL import Image

import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "phase2"))
from common import H, OUT, RES, ROOT, W  # noqa: E402

MIN_PX = 6
LEVEL_PCT = 60
UNITY_DATA = ROOT / "unity" / "UrbanLens" / "Assets" / "UrbanLens" / "Data" / "Phase2"


def main():
    dem = rasterio.open(OUT / "dem_10m.tif").read(1).astype(np.float64)
    assert dem.shape == (H, W)
    meta = dict(rule=f"8-connected bodies >= {MIN_PX} px of the water class; level = p{LEVEL_PCT} of the DEM over the body; cells dilated by 1 px",
                source="unity_inputs/water_<year>.png (project classification, NDWI > 0.3) + Copernicus DEM GLO-30 (10 m resample)")
    blob = b""
    for year in (2018, 2025):
        m = (np.asarray(Image.open(ROOT / "unity_inputs" / f"water_{year}.png"))[..., 3] > 127).astype(np.uint8)
        n, lab, st, _ = cv2.connectedComponentsWithStats(m, connectivity=8)
        level = np.full((H, W), np.nan)
        bodies, dropped = [], 0
        # Largest first, so where dilation rings touch, the bigger body keeps its level.
        for k in sorted(range(1, n), key=lambda k: -st[k, 4]):
            if st[k, 4] < MIN_PX:
                dropped += int(st[k, 4]); continue
            body = lab == k
            lv = float(np.percentile(dem[body], LEVEL_PCT))
            ring = cv2.dilate(body.astype(np.uint8), np.ones((3, 3), np.uint8)).astype(bool)
            level[ring & np.isnan(level)] = lv
            bodies.append(dict(area_m2=int(st[k, 4] * RES * RES), level_m=round(lv, 2),
                               dem_min_m=round(float(dem[body].min()), 2), dem_max_m=round(float(dem[body].max()), 2)))
        rows, cols = np.nonzero(~np.isnan(level))
        x = cols * RES
        z = (H - rows - 1) * RES                      # row 0 = north edge; SW corner of the cell
        rec = np.zeros(len(rows), dtype=[("x", "<f4"), ("z", "<f4"), ("e", "<f4")])
        rec["x"], rec["z"], rec["e"] = x, z, level[rows, cols]
        blob += struct.pack("<i", len(rec)) + rec.tobytes()
        meta[str(year)] = dict(bodies=len(bodies), cells=int(len(rec)), water_px=int(m.sum()), dropped_speck_px=dropped,
                               largest=bodies[:5])
    (UNITY_DATA / "water.bytes").write_bytes(blob)
    (UNITY_DATA / "water_meta.json").write_text(json.dumps(meta, indent=2))
    print(json.dumps(meta, indent=2))


if __name__ == "__main__":
    main()
