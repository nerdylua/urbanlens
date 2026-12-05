"""Phase 3.6: display shrub (ground cover) positions from the same per-year Sentinel-2 dry-season NDVI as the trees.

Rule (ILLUSTRATIVE placement, data-driven density), per 10 m pixel:
  cover          c = clamp((NDVI - NDVI_LO) / NDVI_RAMP, 0, 1)   (scrub / grass and up; bare soil and roofs stay empty)
  expected count e = N_MAX * c, as K slots: slot k exists in a year when u_k < e - k (u_k shared by both years)
  Year stability as in prepare_trees.py: both years use the mean NDVI unless |dNDVI| > DELTA.
Position, scale and rotation are random (seeded). One CC0 model (Poly Haven shrub_04, clumped) for all: species unknown.

Output: unity/UrbanLens/Assets/UrbanLens/Data/Phase2/shrubs.bytes (same layout as trees.bytes)
  int32 count; per shrub: float32 x, float32 z (local metres from SW corner), float32 scale, float32 rotY, uint8 flags
"""
import json
import struct
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "phase2"))
from common import H, OUT, RES, ROOT, W  # noqa: E402

NDVI_LO, NDVI_RAMP, N_MAX, K = 0.30, 0.15, 1.6, 2
DELTA = 0.15
SEED = 36
UNITY_DATA = ROOT / "unity" / "UrbanLens" / "Assets" / "UrbanLens" / "Data" / "Phase2"


def main():
    n18 = np.nan_to_num(np.load(OUT / "ndvi_2018.npy"))
    n25 = np.nan_to_num(np.load(OUT / "ndvi_2025.npy"))
    mean = (n18 + n25) / 2
    changed = np.abs(n25 - n18) > DELTA
    e18 = N_MAX * np.clip((np.where(changed, n18, mean) - NDVI_LO) / NDVI_RAMP, 0, 1)
    e25 = N_MAX * np.clip((np.where(changed, n25, mean) - NDVI_LO) / NDVI_RAMP, 0, 1)
    rng = np.random.default_rng(SEED)
    recs = []
    for k in range(K):
        u = rng.random((H, W))
        t18, t25 = u < e18 - k, u < e25 - k
        rows, cols = np.nonzero(t18 | t25)
        n = len(rows)
        rec = np.zeros(n, dtype=[("x", "<f4"), ("z", "<f4"), ("s", "<f4"), ("r", "<f4"), ("f", "u1")])
        rec["x"] = (cols + rng.random(n)) * RES
        rec["z"] = (H - rows - rng.random(n)) * RES          # row 0 = north edge
        rec["s"] = rng.uniform(0.6, 1.25, n)
        rec["r"] = rng.uniform(0, 360, n)
        rec["f"] = t18[rows, cols].astype(np.uint8) | (t25[rows, cols].astype(np.uint8) << 1)
        recs.append(rec)
    rec = np.concatenate(recs)
    with open(UNITY_DATA / "shrubs.bytes", "wb") as f:
        f.write(struct.pack("<i", len(rec)))
        f.write(rec.tobytes())
    fl = rec["f"]
    meta = dict(rule=f"expected shrubs per 10 m pixel = {N_MAX} * clamp((NDVI - {NDVI_LO}) / {NDVI_RAMP}, 0, 1), {K} slots, shared u per slot across years",
                stability=f"years share mean NDVI unless |NDVI2025 - NDVI2018| > {DELTA}",
                seed=SEED, total=int(len(rec)), both=int(((fl & 3) == 3).sum()),
                only_2018=int((fl == 1).sum()), only_2025=int((fl == 2).sum()),
                model="Poly Haven shrub_04 (CC0), 9 plants clumped, 1.4 m x scale 0.6-1.25, impostor cards",
                caveat="Illustrative ground cover; density follows NDVI. Not a vegetation survey; species unknown.")
    (UNITY_DATA / "shrubs_meta.json").write_text(json.dumps(meta, indent=2))
    print(json.dumps(meta, indent=2))


if __name__ == "__main__":
    main()
