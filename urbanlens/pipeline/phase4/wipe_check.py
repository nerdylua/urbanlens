"""Phase 4.4 integrity check for the comparison wipe (and the year front used by the transition).

Phase4Holo.WipeCheck renders the model top-down in three states: 2018, 2025, and the wipe at world x = 0.
West of the line the wipe render must equal the 2018 render, east of it the 2025 render. A strip of +-STRIP px
around the line is excluded (the line's own glow, and shadows of buildings standing on the line).
Pass: mean absolute difference < 1.0 (8-bit) and < 0.5 % of pixels differing by more than 8, on each side.

Usage: python wipe_check.py <tag> [<tag> ...]
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

SHOTS = Path(__file__).resolve().parents[2] / "unity/UrbanLens/Screenshots/wipe_check"
STRIP = 70   # 350 m at 5 m/px: the line's glow halo (styling) is this wide


def check(tag: str) -> bool:
    d = SHOTS / tag
    a, b, w = (np.asarray(Image.open(d / f"{n}.png").convert("RGB")).astype(np.int32) for n in ("y2018", "y2025", "wipe"))
    mid = w.shape[1] // 2
    ok = True
    for side, ref, sl in (("west=2018", a, slice(0, mid - STRIP)), ("east=2025", b, slice(mid + STRIP, None))):
        diff = np.abs(w[:, sl] - ref[:, sl]).max(-1)
        other = b if ref is a else a
        base = np.abs(other[:, sl] - ref[:, sl]).max(-1)
        mad, big = diff.mean(), (diff > 8).mean() * 100
        passed = mad < 1.0 and big < 0.5
        ok &= passed
        print(f"{tag:10s} {side}: mean |diff| {mad:.3f}, >8: {big:.3f}% of px "
              f"(the two years differ in {(base > 8).mean() * 100:.1f}% of these px)  {'PASS' if passed else 'FAIL'}")
    return ok


if __name__ == "__main__":
    results = [check(t) for t in sys.argv[1:]]
    sys.exit(0 if all(results) else 1)
