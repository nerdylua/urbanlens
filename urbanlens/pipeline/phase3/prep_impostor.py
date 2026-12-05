"""Phase 3.6: tree impostor atlas (albedo + normals) from unlit Blender renders of the Poly Haven Jacaranda LOD0.

Inputs: <scratch>/{front,side,top}_{color,normal}.png, rendered orthographically (24.905 m square) with emission
materials: colour = base-colour texture (Standard view transform), normal = world normal * 0.5 + 0.5 (Raw).
Bake cameras (Blender, Z up): front at -Y looking +Y; side at +X looking -X; top looking -Z, centred on the tree.

Outputs, Assets/ThirdParty/PolyHaven/JacarandaTree/:
  jacaranda_impostor_albedo.png  2048x2048 RGBA, quadrants: TL front, TR side, BL top (BR empty)
  jacaranda_impostor_normal.png  same layout; RGB = normal in the CARD's frame (image right, image up, toward
                                 viewer) * 0.5 + 0.5, so the shader needs only the card's own T/B/N.
"""
import sys
from pathlib import Path

import cv2
import numpy as np
from PIL import Image

SRC = Path(sys.argv[1])
# Optional: output folder and file prefix (default: the Jacaranda).
OUT = Path(sys.argv[2]) if len(sys.argv) > 2 else Path(__file__).resolve().parents[2] / "unity/UrbanLens/Assets/ThirdParty/PolyHaven/JacarandaTree"
PREFIX = sys.argv[3] if len(sys.argv) > 3 else "jacaranda"


def load(name):
    return np.asarray(Image.open(SRC / name).convert("RGBA"), dtype=np.float32) / 255.0


def to_card(n_world, view):
    nx, ny, nz = n_world[..., 0], n_world[..., 1], n_world[..., 2]
    if view == "front":
        r, u, t = nx, nz, -ny
    elif view == "side":
        r, u, t = ny, nz, nx
    else:  # top
        r, u, t = nx, ny, nz
    card = np.stack([r, u, t], -1)
    card[card[..., 2] < 0] *= np.array([1, 1, -1], np.float32)   # foliage is two-sided: face the viewer
    card /= np.maximum(np.linalg.norm(card, axis=-1, keepdims=True), 1e-4)
    return card


def dilate(rgb, alpha, iters=24):
    """Bleed colour into transparent texels so mipmaps don't pull in black fringes."""
    rgb = rgb.copy(); filled = alpha > 0.5
    k = np.ones((3, 3), np.uint8)
    for _ in range(iters):
        grown = cv2.dilate(filled.astype(np.uint8), k).astype(bool)
        ring = grown & ~filled
        if not ring.any():
            break
        w = cv2.blur(filled.astype(np.float32), (3, 3))
        for c in range(3):
            s = cv2.blur(rgb[..., c] * filled, (3, 3))
            rgb[..., c] = np.where(ring, s / np.maximum(w, 1e-4), rgb[..., c])
        filled = grown
    rgb[~filled] = rgb[filled].mean(0)
    return rgb


def main():
    albedo = np.zeros((2048, 2048, 4), np.float32)
    normal = np.zeros((2048, 2048, 4), np.float32); normal[..., :3] = 0.5; normal[..., 2] = 1.0; normal[..., 3] = 1
    slots = {"front": (0, 0), "side": (0, 1024), "top": (1024, 0)}   # (row, col) of the top-left pixel
    for view, (r0, c0) in slots.items():
        col = load(f"{view}_color.png"); nrm = load(f"{view}_normal.png")
        a = col[..., 3]
        rgb = dilate(col[..., :3], a)
        card = to_card(nrm[..., :3] * 2 - 1, view)
        card = dilate(card * 0.5 + 0.5, a)
        albedo[r0:r0 + 1024, c0:c0 + 1024, :3] = rgb; albedo[r0:r0 + 1024, c0:c0 + 1024, 3] = a
        normal[r0:r0 + 1024, c0:c0 + 1024, :3] = card
        m = a > 0.5
        print(view, "coverage", round(float(m.mean()), 3), "albedo mean", (col[m][:, :3].mean(0) * 255).round(),
              "mean card normal", card[m].mean(0).round(2))
    Image.fromarray((albedo * 255 + 0.5).astype(np.uint8), "RGBA").save(OUT / f"{PREFIX}_impostor_albedo.png")
    Image.fromarray((normal[..., :3] * 255 + 0.5).astype(np.uint8), "RGB").save(OUT / f"{PREFIX}_impostor_normal.png")


if __name__ == "__main__":
    main()
