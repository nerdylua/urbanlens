"""Phase 3.8: apron inlay textures for the diorama plinth (brass nameplate, north arrow, scale bar on ebonised wood).

The apron is the plinth's top strip in front of (south of) the model. Must match DioramaPlinth.cs:
  apron rect, world metres: x in [-APRON_HX, APRON_HX], z in [Z_FRONT, Z_MODEL]  (u -> +x, v -> +z)
Cartographic furniture is DATA-TRUE:
  * scale bar: 2000 m true length (1 Unity unit = 1 m; horizontal scale is never exaggerated);
  * north arrow: TRUE north, i.e. rotated MERIDIAN_CONVERGENCE degrees counter-clockwise (west) from the UTM 43N
    grid north (+z) at the ward centre (pyproj Proj.get_factors, 77.507 E / 12.882 N);
  * nameplate text: the study area as defined in reports/decisions.md.
Wood: Poly Haven wood_table_001 (CC0), tiled every WOOD_TILE m in world space, darkened by EBONY (linear) exactly
like the base material (DioramaPlinth: _BaseColor = EBONY^(1/2.2) grey), so the apron has no seam with the base.
Fonts (SIL OFL 1.1): Cinzel (Natanael Gama), IBM Plex Sans Medium (IBM).

Outputs: Assets/UrbanLens/Textures/Plinth/apron_albedo.png (sRGB), apron_mask.png (R metallic, A smoothness),
         apron_normal.png (OpenGL tangent space).
"""
import math
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
FONTS = ROOT / "data" / "raw" / "assets" / "fonts"
WOOD = ROOT / "unity" / "UrbanLens" / "Assets" / "ThirdParty" / "PolyHaven" / "WoodTable"
OUT = ROOT / "unity" / "UrbanLens" / "Assets" / "UrbanLens" / "Textures" / "Plinth"

# Geometry (keep in sync with DioramaPlinth.cs)
MODEL_HX, MODEL_HZ = 4900.0, 4600.0
OVERHANG, APRON = 160.0, 900.0
APRON_HX = MODEL_HX + OVERHANG
Z_FRONT, Z_MODEL = -MODEL_HZ - APRON, -MODEL_HZ
WOOD_TILE = 1500.0
EBONY = 0.12
MERIDIAN_CONVERGENCE = 0.559   # degrees; grid north is east of true north here

W_PX = 6144
MPP = (2 * APRON_HX) / W_PX                     # metres per pixel
H_PX = int(round(APRON / MPP))

BRASS = np.array([0.80, 0.62, 0.33])            # sRGB
ENGRAVE = np.array([0.06, 0.05, 0.04])


def px(x, z):
    """World (x, z) on the apron -> image (col, row); row 0 = back edge (z = Z_MODEL)."""
    return (x + APRON_HX) / MPP, (Z_MODEL - z) / MPP


def srgb_to_lin(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def lin_to_srgb(c):
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * np.power(np.clip(c, 0, None), 1 / 2.4) - 0.055)


def tiled(img, cols, rows):
    """Sample a texture tiled in world space (WOOD_TILE m) at every apron pixel."""
    h, w = img.shape[:2]
    xs = (np.arange(cols) + 0.5) * MPP - APRON_HX
    zs = Z_MODEL - (np.arange(rows) + 0.5) * MPP
    u = (xs / WOOD_TILE) % 1.0 * w
    v = (1.0 - (zs / WOOD_TILE) % 1.0) * h       # texture v up = +z
    mx, my = np.meshgrid(u.astype(np.float32), v.astype(np.float32))
    return cv2.remap(img, mx, my, cv2.INTER_LINEAR, borderMode=cv2.BORDER_WRAP)


def font(name, size_m):
    return ImageFont.truetype(str(FONTS / name), max(8, int(round(size_m / MPP))))


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    wood = np.asarray(Image.open(WOOD / "wood_table_001_diff_2k.jpg").convert("RGB"), np.float32) / 255
    wnor = np.asarray(Image.open(WOOD / "wood_table_001_nor_gl_2k.jpg").convert("RGB"), np.float32) / 255
    bg = lin_to_srgb(srgb_to_lin(tiled(wood, W_PX, H_PX)) * EBONY)
    wn = tiled(wnor, W_PX, H_PX) * 2 - 1

    # Masks drawn at 1x: brass (inlay), engraved (cut into brass or into wood).
    brass = Image.new("L", (W_PX, H_PX), 0); eng = Image.new("L", (W_PX, H_PX), 0)
    db, de = ImageDraw.Draw(brass), ImageDraw.Draw(eng)

    # Nameplate
    x0, x1, z0, z1 = -2300.0, 2300.0, Z_FRONT + 120, Z_MODEL - 120
    c0, r0 = px(x0, z1); c1, r1 = px(x1, z0)
    db.rounded_rectangle([c0, r0, c1, r1], radius=int(30 / MPP), fill=255)
    inset = 45 / MPP
    de.rounded_rectangle([c0 + inset, r0 + inset, c1 - inset, r1 - inset], radius=int(18 / MPP), outline=255, width=max(2, int(9 / MPP)))
    cx = (c0 + c1) / 2
    de.text((cx, r0 + (r1 - r0) * 0.30), "BBMP WARD 35  ·  HEMMIGEPURA", font=font("Cinzel.ttf", 175), anchor="mm", fill=255)
    de.text((cx, r0 + (r1 - r0) * 0.56), "BENGALURU  ·  KARNATAKA", font=font("Cinzel.ttf", 105), anchor="mm", fill=255)
    de.text((cx, r0 + (r1 - r0) * 0.78), "Land cover 2018–2025  ·  Sentinel-2 L2A  ·  Copernicus DEM GLO-30  ·  UTM 43N",
            font=font("IBMPlexSans-Medium.ttf", 62), anchor="mm", fill=255)

    # North arrow (true north), centred at (-3700, apron middle)
    ax, az, L = -3750.0, (Z_FRONT + Z_MODEL) / 2 - 70, 480.0
    a = math.radians(MERIDIAN_CONVERGENCE)
    d = np.array([-math.sin(a), math.cos(a)])           # world (x, z): true north is west of grid north
    n = np.array([d[1], -d[0]])
    def P(t, s):  # along / across the arrow, world metres
        p = np.array([ax, az]) + d * t + n * s
        return px(p[0], p[1])
    db.ellipse([*px(ax - 270, az + 270), *px(ax + 270, az - 270)], outline=255, width=max(2, int(14 / MPP)))
    db.polygon([P(L / 2, 0), P(-L / 2, 110), P(-L / 2 + 120, 0)], fill=255)      # bright half
    de.polygon([P(L / 2, 0), P(-L / 2, -110), P(-L / 2 + 120, 0)], fill=255)     # dark half (engraved)
    db.polygon([P(L / 2, 0), P(-L / 2, -110), P(-L / 2 + 120, 0)], fill=255)
    db.text(P(L / 2 + 75, 0), "N", font=font("Cinzel.ttf", 130), anchor="mm", fill=255)

    # Scale bar: 2000 m true length, 4 x 500 m, alternating brass / engraved
    sx0, sz = 2600.0, (Z_FRONT + Z_MODEL) / 2 + 90
    bh = 70.0
    for k in range(4):
        cA, rA = px(sx0 + k * 500, sz + bh / 2); cB, rB = px(sx0 + (k + 1) * 500, sz - bh / 2)
        db.rectangle([cA, rA, cB, rB], fill=255)
        if k % 2 == 1:
            de.rectangle([cA + 2, rA + 2, cB - 2, rB - 2], fill=255)
    cA, rA = px(sx0, sz + bh / 2); cB, rB = px(sx0 + 2000, sz - bh / 2)
    de.rectangle([cA, rA, cB, rB], outline=255, width=max(2, int(8 / MPP)))
    db.rectangle([cA - 30 / MPP, rA - 30 / MPP, cB + 30 / MPP, rB + 30 / MPP], outline=255, width=max(2, int(12 / MPP)))
    lab = font("IBMPlexSans-Medium.ttf", 85)
    for k, t in enumerate(["0", "500", "1000", "1500", "2000 m"]):
        c, r = px(sx0 + k * 500, sz - bh / 2 - 110)
        db.text((c, r), t, font=lab, anchor="mm", fill=255)
        tick0, tick1 = px(sx0 + k * 500, sz - bh / 2), px(sx0 + k * 500, sz - bh / 2 - 45)
        db.line([tick0, tick1], fill=255, width=max(2, int(8 / MPP)))
    c, r = px(sx0 + 1000, sz + bh / 2 + 110)
    db.text((c, r), "Scale (horizontal, true)", font=font("IBMPlexSans-Medium.ttf", 62), anchor="mm", fill=255)

    b = np.asarray(brass, np.float32) / 255
    e = np.asarray(eng, np.float32) / 255
    e = e * b                                             # engraving only cuts brass
    # Slight anti-alias softening for mip stability
    b = cv2.GaussianBlur(b, (0, 0), 0.6); e = cv2.GaussianBlur(e, (0, 0), 0.6)

    alb = bg * (1 - b[..., None]) + BRASS * b[..., None]
    alb = alb * (1 - e[..., None]) + ENGRAVE * e[..., None]
    metal = b * (1 - e)
    smooth = 0.45 * (1 - b) + 0.72 * b * (1 - e) + 0.25 * e

    # Height: brass inlay raised 1 unit, engraving cut 1.5 units; normals from the gradient + wood grain under wood.
    hgt = cv2.GaussianBlur(b - 1.5 * e, (0, 0), 1.2)
    gx = cv2.Sobel(hgt, cv2.CV_32F, 1, 0, ksize=3) / 8; gy = cv2.Sobel(hgt, cv2.CV_32F, 0, 1, ksize=3) / 8
    k = 2.5
    nx = -gx * k + wn[..., 0] * (1 - b) * 0.6
    ny = gy * k + wn[..., 1] * (1 - b) * 0.6              # image rows go down = -v; OpenGL green = +v
    nz = np.ones_like(nx)
    nn = np.stack([nx, ny, nz], -1); nn /= np.linalg.norm(nn, axis=-1, keepdims=True)

    Image.fromarray((np.clip(alb, 0, 1) * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / "apron_albedo.png")
    mask = np.zeros((H_PX, W_PX, 4), np.float32); mask[..., 0] = metal; mask[..., 3] = smooth
    Image.fromarray((mask * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / "apron_mask.png")
    Image.fromarray(((nn * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / "apron_normal.png")
    print("apron", W_PX, "x", H_PX, "px,", round(MPP, 2), "m/px; true north rotated", MERIDIAN_CONVERGENCE, "deg west of grid north")


if __name__ == "__main__":
    sys.exit(main())
