"""Phase 3.4: ground detail textures and class masks for the UrbanLens/Ground shader.

Detail maps are LUMINANCE ONLY: each CC0 Poly Haven texture becomes a greyscale map with mean 0.5, high-passed
so no large-scale blotches repeat. The shader multiplies the Sentinel-2 colour by (2 * detail), so the satellite
hue and mean brightness are kept and only small-scale texture is added near the camera.

Outputs (into the Unity project):
  Assets/ThirdParty/PolyHaven/GroundTextures/ground_detail_1k.png   R = grass/rock, G = bare soil, B = urban gravel/concrete (also rail ballast), A = asphalt (roads)
  Assets/ThirdParty/PolyHaven/GroundTextures/<id>_nor_gl_1k.jpg     normal maps, copied as-is
  Assets/UrbanLens/Textures/ground_mask_<year>.png                 R = built-up, G = vegetation, B = water (real classes)
"""
from pathlib import Path
import shutil

import cv2
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
RAW = ROOT / "data/raw/assets/ground"
UNITY = ROOT / "unity/UrbanLens/Assets"
OUT_TX = UNITY / "ThirdParty/PolyHaven/GroundTextures"
OUT_MASK = UNITY / "UrbanLens/Textures"
IDS = ["aerial_grass_rock", "dirt_aerial_02", "gravel_concrete"]


def detail(path: Path) -> np.ndarray:
    rgb = np.asarray(Image.open(path).convert("RGB"), dtype=np.float32) / 255.0
    lum = rgb @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    # High-pass: divide out a wide blur (wrap-around so the tile stays seamless), then normalise contrast.
    pad = 128
    big = np.pad(lum, pad, mode="wrap")
    low = cv2.GaussianBlur(big, (0, 0), 48)[pad:-pad, pad:-pad]
    hp = lum / np.maximum(low, 1e-3)
    hp = (hp - hp.mean()) / (hp.std() + 1e-6)
    return np.clip(0.5 + 0.16 * hp, 0.0, 1.0)


def main() -> None:
    OUT_TX.mkdir(parents=True, exist_ok=True)
    chans = [detail(RAW / f"{i}_diff_1k.jpg") for i in IDS]
    chans.append(detail(RAW / "aerial_asphalt_01_diff_1k.jpg"))
    packed = np.stack(chans, -1)
    Image.fromarray((packed * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT_TX / "ground_detail_1k.png")
    for i in IDS:
        shutil.copy(RAW / f"{i}_nor_gl_1k.jpg", OUT_TX / f"{i}_nor_gl_1k.jpg")
    print("detail means", [round(float(c.mean()), 3) for c in chans], "std", [round(float(c.std()), 3) for c in chans])

    for year in (2018, 2025):
        m = []
        for name in ("builtup", "vegetation", "water"):
            a = np.asarray(Image.open(OUT_MASK / f"{name}_{year}.png"))[..., 3].astype(np.float32) / 255.0
            m.append(cv2.GaussianBlur(a, (0, 0), 0.8))   # soft 10 m edges
        mask = np.clip(np.stack(m, -1), 0, 1)
        Image.fromarray((mask * 255 + 0.5).astype(np.uint8), "RGB").save(OUT_MASK / f"ground_mask_{year}.png")
        print(year, "coverage built/veg/water", [round(float((c > 0.5).mean()), 3) for c in m])


if __name__ == "__main__":
    main()
