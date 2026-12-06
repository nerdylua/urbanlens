"""Integrity check: does the rendered ground still show the Sentinel-2 colours? (Phase 3 rule, phase3_plan.md)

Input: a top-down S6 shot taken with Lookdev.MapCheck (terrain only, no tilt-shift) and its stats.json corners.
The render is warped onto the 980 x 920 analysis grid and compared with unity_inputs/phase2/s2_rgb_<year>.png in
CIELAB, on 20 x 20 px blocks (200 m). Lighting legitimately changes lightness (hill shading, exposure), so the
pass criteria are about colour: median hue shift and chroma ratio. Lightness is reported for information.

  uv run --project ../phase2 python map_check.py <tag> [--year 2025]
Writes reports/phase3_lookdev/mapcheck_<tag>.json and .jpg (render | satellite | |dE| map).
"""
import argparse
import json
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SHOTS = ROOT / "unity" / "UrbanLens" / "Screenshots" / "lookdev"
OUT = ROOT / "reports" / "phase3_lookdev"
W, H, B = 980, 920, 20
HUE_MAX_DEG, CHROMA_RANGE = 6.0, (0.85, 1.20)


def lab(img_rgb_u8):
    return cv2.cvtColor(img_rgb_u8.astype(np.float32) / 255.0, cv2.COLOR_RGB2Lab)


def blocks(a):
    h, w = a.shape[0] // B, a.shape[1] // B
    return a[: h * B, : w * B].reshape(h, B, w, B, -1).mean(axis=(1, 3))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("tag")
    ap.add_argument("--year", default="2025")
    a = ap.parse_args()
    d = SHOTS / a.tag
    st = json.loads((d / "stats.json").read_text())
    shot = next(s for s in st["shots"] if s["id"] == "S6")
    src = np.float32(shot["corners"])                       # NW, NE, SE, SW in screen px
    dst = np.float32([[0, 0], [W, 0], [W, H], [0, H]])
    render = cv2.cvtColor(cv2.imread(str(d / "S6.png")), cv2.COLOR_BGR2RGB)
    warped = cv2.warpPerspective(render, cv2.getPerspectiveTransform(src, dst), (W, H), flags=cv2.INTER_AREA)
    sat = cv2.cvtColor(cv2.imread(str(ROOT / "unity_inputs" / "phase2" / f"s2_rgb_{a.year}.png")), cv2.COLOR_BGR2RGB)
    sat = cv2.resize(sat, (W, H), interpolation=cv2.INTER_AREA)

    # Trim a 2-block margin (edge pixels mix with the diorama sides / table).
    lr, ls = blocks(lab(warped))[2:-2, 2:-2], blocks(lab(sat))[2:-2, 2:-2]
    dL = lr[..., 0] - ls[..., 0]
    cr, cs = np.hypot(lr[..., 1], lr[..., 2]), np.hypot(ls[..., 1], ls[..., 2])
    hr, hs = np.degrees(np.arctan2(lr[..., 2], lr[..., 1])), np.degrees(np.arctan2(ls[..., 2], ls[..., 1]))
    dh = (hr - hs + 180) % 360 - 180
    w = cs > 8                                               # hue is only meaningful for coloured blocks
    de = np.sqrt(((lr - ls) ** 2).sum(-1))
    res = dict(
        tag=a.tag, year=a.year, blocks=int(de.size),
        median_dE76=round(float(np.median(de)), 2),
        median_dL=round(float(np.median(dL)), 2),
        chroma_ratio=round(float(np.median(cr[w] / cs[w])), 3),
        median_hue_shift_deg=round(float(np.median(dh[w])), 2),
        mean_abs_hue_shift_deg=round(float(np.mean(np.abs(dh[w]))), 2),
        pass_hue=bool(abs(np.median(dh[w])) <= HUE_MAX_DEG),
        pass_chroma=bool(CHROMA_RANGE[0] <= np.median(cr[w] / cs[w]) <= CHROMA_RANGE[1]),
        criteria=f"|median hue shift| <= {HUE_MAX_DEG} deg and chroma ratio in {CHROMA_RANGE}; lightness informative only",
    )
    OUT.mkdir(parents=True, exist_ok=True)
    (OUT / f"mapcheck_{a.tag}.json").write_text(json.dumps(res, indent=2))
    heat = cv2.applyColorMap(np.clip(cv2.resize(de.astype(np.float32), (W, H), interpolation=cv2.INTER_NEAREST) * 8, 0, 255).astype(np.uint8), cv2.COLORMAP_INFERNO)
    sheet = np.hstack([cv2.cvtColor(warped, cv2.COLOR_RGB2BGR), cv2.cvtColor(sat, cv2.COLOR_RGB2BGR), heat])
    cv2.imwrite(str(OUT / f"mapcheck_{a.tag}.jpg"), cv2.resize(sheet, (sheet.shape[1] // 2, sheet.shape[0] // 2)), [cv2.IMWRITE_JPEG_QUALITY, 85])
    print(json.dumps(res, indent=2))


if __name__ == "__main__":
    main()
