"""Phase 4 integrity check: does the hologram light exactly the classified cells?

Phase4Holo.Fidelity renders the hologram alone (styled, as users see it), top-down orthographic over the exact
980 x 920 grid at 3 px per 10 m cell, one image per class and year, into Screenshots/holo_fidelity/<tag>/.
This script samples each cell's centre pixel, calls it lit if anything was drawn there, and compares it with
the source mask (unity_inputs class PNGs in the Unity project). Pass: IoU >= 0.98 for every class and year.

Usage: python mask_fidelity.py <tag> [<tag> ...]
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
TEX = ROOT / "unity/UrbanLens/Assets/UrbanLens/Textures"
SHOTS = ROOT / "unity/UrbanLens/Screenshots/holo_fidelity"
S = 3
PASS = 0.98


def check(tag: str) -> bool:
    ok = True
    res = {}
    for year in ("2018", "2025"):
        for cls in ("builtup", "vegetation", "water"):
            src = np.asarray(Image.open(TEX / f"{cls}_{year}.png").convert("RGBA"))[..., 3] > 0
            img = np.asarray(Image.open(SHOTS / tag / f"{cls}_{year}.png").convert("RGBA")).astype(np.int32)
            assert img.shape[:2] == (920 * S, 980 * S), img.shape
            centre = img[S // 2::S, S // 2::S]
            lit = (centre[..., :3].sum(-1) > 3) | (centre[..., 3] > 3)
            inter = int((lit & src).sum())
            union = int((lit | src).sum())
            iou = inter / union if union else 1.0
            extra = int((lit & ~src).sum())
            missing = int((~lit & src).sum())
            res[f"{cls}_{year}"] = {"iou": round(iou, 5), "extra_cells": extra, "missing_cells": missing}
            flag = "PASS" if iou >= PASS else "FAIL"
            ok &= iou >= PASS
            print(f"{tag:14s} {cls:10s} {year}: IoU {iou:.5f}  extra {extra:6d}  missing {missing:6d}  {flag}")
    # Change view (Phase 4.2): lit cells must be exactly the changed cells, and in interior-only mode exactly the
    # interior changed cells, as defined in prepare_change.py (counts asserted there against the published figures).
    ch = np.asarray(Image.open(TEX / "Holo/holo_change.png").convert("RGBA")).astype(np.int32)
    frm, to = np.round(ch[..., 0] / 85), np.round(ch[..., 1] / 85)
    changed = (frm > 0) & (to > 0) & (frm != to)
    expect = {"change": changed, "interior": changed & (ch[..., 2] < 128)}
    for what, src in expect.items():
        f = SHOTS / tag / f"{what}.png"
        if not f.exists():
            continue
        img = np.asarray(Image.open(f).convert("RGBA")).astype(np.int32)
        centre = img[S // 2::S, S // 2::S]
        lit = (centre[..., :3].sum(-1) > 3) | (centre[..., 3] > 3)
        inter, union = int((lit & src).sum()), int((lit | src).sum())
        iou = inter / union if union else 1.0
        extra, missing = int((lit & ~src).sum()), int((~lit & src).sum())
        res[what] = {"iou": round(iou, 5), "extra_cells": extra, "missing_cells": missing, "lit_cells": int(lit.sum())}
        ok &= iou >= PASS
        print(f"{tag:14s} {what:21s}: IoU {iou:.5f}  extra {extra:6d}  missing {missing:6d}  lit {int(lit.sum())}  "
              f"{'PASS' if iou >= PASS else 'FAIL'}")
    (SHOTS / tag / "fidelity.json").write_text(json.dumps(res, indent=2))
    return ok


if __name__ == "__main__":
    results = [check(t) for t in sys.argv[1:]]
    sys.exit(0 if all(results) else 1)
