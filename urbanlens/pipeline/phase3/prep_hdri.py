"""Prepare Poly Haven HDRIs for the diorama environment presets (Phase 3.1).

For each HDRI in data/raw/assets/hdri/:
  1. find the key light: the brightest region after a heavy blur (the sun or main softbox);
  2. rotate the panorama about the vertical axis (a circular column shift, exact for equirect images) so the key
     light sits at world azimuth TARGET_AZ (light from the north-west, matching the hero camera framing);
  3. write unity/.../Assets/ThirdParty/PolyHaven/HDRI/<id>.hdr and hdri_meta.json with the key light's
     elevation and colour, used to aim and tint the Unity directional light.

Unity's panoramic/cubemap convention: u = 0.5 - atan2(z, x) / 2pi, v(top) = 1, so world azimuth a = atan2(z, x)
sits at u = 0.5 - a / 360deg.

Run: uv run --project ../phase2 python prep_hdri.py
"""
import json
import math
from pathlib import Path

import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "data" / "raw" / "assets" / "hdri"
DST = ROOT / "unity" / "UrbanLens" / "Assets" / "ThirdParty" / "PolyHaven" / "HDRI"
TARGET_AZ = 135.0          # atan2(z, x) of the direction TO the light: x<0 (west), z>0 (north)


def main():
    DST.mkdir(parents=True, exist_ok=True)
    meta = {}
    for f in sorted(SRC.glob("*.hdr")):
        hid = f.stem.replace("_2k", "")
        img = cv2.imread(str(f), cv2.IMREAD_UNCHANGED).astype(np.float32)   # BGR, H x W x 3
        h, w = img.shape[:2]
        lum = 0.0722 * img[..., 0] + 0.7152 * img[..., 1] + 0.2126 * img[..., 2]
        # Upper hemisphere only (the key light is above the horizon); weight by solid angle.
        rows = np.arange(h)
        weight = np.cos((rows + 0.5) / h * math.pi - math.pi / 2)[:, None]
        lw = lum * weight
        lw[h // 2:] = 0
        blur = cv2.GaussianBlur(lw, (0, 0), sigmaX=w / 90)
        r, c = np.unravel_index(np.argmax(blur), blur.shape)
        u = (c + 0.5) / w
        elev = 90.0 - (r + 0.5) / h * 180.0
        az = (0.5 - u) * 360.0
        # Colour of the key light: mean of pixels above 50% of the local peak around (r, c).
        win = img[max(0, r - h // 30): r + h // 30, max(0, c - w // 60): c + w // 60]
        wl = lum[max(0, r - h // 30): r + h // 30, max(0, c - w // 60): c + w // 60]
        sel = win[wl > 0.5 * wl.max()]
        col = sel.mean(axis=0)[::-1]                                    # RGB
        col = (col / col.max()).round(3).tolist()
        # Shift so the key light lands on TARGET_AZ.
        u_target = (0.5 - TARGET_AZ / 360.0) % 1.0
        shift = int(round((u_target - u) * w)) % w
        out = np.roll(img, shift, axis=1)
        cv2.imwrite(str(DST / f"{hid}.hdr"), out)
        meta[hid] = dict(key_elevation_deg=round(float(elev), 1), key_azimuth_src_deg=round(float(az), 1),
                         rotated_to_azimuth_deg=TARGET_AZ, column_shift=shift, key_rgb=col,
                         peak_luminance=round(float(lum.max()), 1), mean_luminance=round(float(lum.mean()), 3),
                         source=f"https://polyhaven.com/a/{hid}", licence="CC0")
        print(hid, meta[hid])
    (DST / "hdri_meta.json").write_text(json.dumps(meta, indent=2))


if __name__ == "__main__":
    main()
