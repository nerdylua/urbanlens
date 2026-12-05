"""Display tree positions from per-year Sentinel-2 dry-season NDVI (fetch_s2_ndvi.py).

Rule (ILLUSTRATIVE placement, data-driven density):
  canopy density per 10 m pixel  d = clamp((NDVI - NDVI_MIN) / NDVI_RANGE, 0, 1)
  tree probability per pixel     p = P_MAX * d
  One uniform random number u per pixel is shared by both years, so a tree exists in a year when
  u < p(year). Both years use the mean NDVI unless |dNDVI| > DELTA (0.15), so only marked canopy
  change shows as trees appearing/disappearing. Pixels whose NDVI fell below the threshold lose their tree in 2025 and vice versa.
  Position within the pixel, scale and rotation are random (seeded).
This says "the satellite saw dense green canopy here in that dry season", not that a specific tree
stood at that exact spot. Species is not known: every tree uses the same CC0 model.

Output: unity/UrbanLens/Assets/UrbanLens/Data/Phase2/trees.bytes
  int32 count; per tree: float32 x, float32 z (local metres from SW corner), float32 scale,
  float32 rotY (degrees), uint8 flags (bit0 present 2018, bit1 present 2025)
"""
import json
import struct

import numpy as np

from common import H, OUT, RES, ROOT, W

NDVI_MIN, NDVI_RANGE, P_MAX = 0.50, 0.22, 0.45
SEED = 35
DELTA = 0.15
UNITY_DATA = ROOT / "unity" / "UrbanLens" / "Assets" / "UrbanLens" / "Data" / "Phase2"


def main():
    n18 = np.nan_to_num(np.load(OUT / "ndvi_2018.npy"))
    n25 = np.nan_to_num(np.load(OUT / "ndvi_2025.npy"))
    rng = np.random.default_rng(SEED)
    u = rng.random((H, W))
    # Stability: small year-to-year NDVI differences (rainfall, phenology, scene mix) are not shown as
    # tree change. Both years use the mean NDVI unless |dNDVI| > DELTA, then each year uses its own.
    mean = (n18 + n25) / 2
    changed = np.abs(n25 - n18) > DELTA
    v18 = np.where(changed, n18, mean)
    v25 = np.where(changed, n25, mean)
    p18 = P_MAX * np.clip((v18 - NDVI_MIN) / NDVI_RANGE, 0, 1)
    p25 = P_MAX * np.clip((v25 - NDVI_MIN) / NDVI_RANGE, 0, 1)
    t18, t25 = u < p18, u < p25
    rows, cols = np.nonzero(t18 | t25)
    n = len(rows)
    x = (cols + rng.random(n)) * RES
    z = (H - rows - rng.random(n)) * RES          # row 0 = north edge
    scale = rng.uniform(0.5, 0.95, n)
    rot = rng.uniform(0, 360, n)
    flags = t18[rows, cols].astype(np.uint8) | (t25[rows, cols].astype(np.uint8) << 1)

    rec = np.zeros(n, dtype=[("x", "<f4"), ("z", "<f4"), ("s", "<f4"), ("r", "<f4"), ("f", "u1")])
    rec["x"], rec["z"], rec["s"], rec["r"], rec["f"] = x, z, scale, rot, flags
    with open(UNITY_DATA / "trees.bytes", "wb") as f:
        f.write(struct.pack("<i", n))
        f.write(rec.tobytes())

    meta = dict(rule=f"p = {P_MAX} * clamp((NDVI - {NDVI_MIN}) / {NDVI_RANGE}, 0, 1) per 10 m pixel; shared u per pixel across years",
                stability=f"years share mean NDVI unless |NDVI2025 - NDVI2018| > {DELTA}",
                seed=SEED, total=int(n), both=int(((flags & 3) == 3).sum()),
                only_2018=int((flags == 1).sum()), only_2025=int((flags == 2).sum()),
                ndvi_source="Sentinel-2 L2A B04/B08 median of the s2_meta.json scenes (Earth Search)",
                caveat="Illustrative placement; density follows NDVI. Not a tree inventory; species unknown.")
    (UNITY_DATA / "trees_meta.json").write_text(json.dumps(meta, indent=2))
    print(json.dumps(meta, indent=2))


if __name__ == "__main__":
    main()
