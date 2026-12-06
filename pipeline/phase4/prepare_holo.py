"""Phase 4.1: pack the classification masks into one texture per year for the UrbanLens/Hologram shader.

Input:  unity/UrbanLens/Assets/UrbanLens/Textures/{vegetation,builtup,water}_{2018,2025}.png
        (the pipeline's per-class masks, one pixel = one 10 m Sentinel-2 cell; lit where alpha > 0)
Output: unity/UrbanLens/Assets/UrbanLens/Textures/Holo/holo_classes_{year}.png
        R = built-up, G = vegetation, B = water (0 or 255), A = edge flags (which 4-neighbours have another
        class; styling aid for the edge lines, so the shader reads one texel). Same 980 x 920 grid, north up.

Nothing is resampled, smoothed or filled: each output channel is the source mask's alpha thresholded at 0.
The script stops if any per-class pixel count differs from stats.json, or if a cell has two classes.
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
TEX = ROOT / "unity/UrbanLens/Assets/UrbanLens/Textures"
STATS = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/stats.json"
OUT = TEX / "Holo"
CHANNELS = {"builtup": 0, "vegetation": 1, "water": 2}


def load_mask(name: str) -> np.ndarray:
    a = np.asarray(Image.open(TEX / f"{name}.png").convert("RGBA"))[..., 3]
    return a > 0


def main() -> None:
    stats = json.loads(STATS.read_text())
    OUT.mkdir(parents=True, exist_ok=True)
    for year in ("2018", "2025"):
        masks = {c: load_mask(f"{c}_{year}") for c in CHANNELS}
        shape = next(iter(masks.values())).shape
        assert shape == (920, 980), shape
        overlap = sum(m.astype(np.int32) for m in masks.values())
        assert overlap.max() <= 1, f"{year}: {int((overlap > 1).sum())} cells have more than one class"
        out = np.zeros(shape + (4,), np.uint8)
        # Edge flags (styling aid, derived from the same masks): bit set where the 4-neighbour's class differs
        # (W=1, E=2, S=4, N=8; outside the grid counts as different). Stored as bits * 17 so 8-bit maps 0..1 exactly.
        cls = np.zeros(shape, np.int8)
        for k, c in enumerate(CHANNELS, start=1):
            cls[masks[c]] = k
        pad = np.pad(cls, 1, constant_values=-1)
        mid = pad[1:-1, 1:-1]
        bits = ((pad[1:-1, :-2] != mid) * 1 + (pad[1:-1, 2:] != mid) * 2
                + (pad[2:, 1:-1] != mid) * 4 + (pad[:-2, 1:-1] != mid) * 8)   # rows grow southwards in the PNG
        out[..., 3] = (bits * 17).astype(np.uint8)
        for c, ch in CHANNELS.items():
            n = int(masks[c].sum())
            want = stats["pixel_counts"][year][c]
            assert n == want, f"{c} {year}: {n} px, stats.json says {want}"
            out[..., ch] = masks[c] * 255
            print(f"{c:10s} {year}: {n:7d} px = stats.json")
        Image.fromarray(out, "RGBA").save(OUT / f"holo_classes_{year}.png")
    print("wrote", OUT)


if __name__ == "__main__":
    main()
