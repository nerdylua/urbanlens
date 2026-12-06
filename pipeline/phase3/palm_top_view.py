"""Phase 3.6: synthetic top view for the coconut palm impostor (its frond cards are vertical, so an orthographic
render from above is empty). Builds a radial crown from the FRONT view: colour/opacity as a function of radius
from the crown's horizontal profile, alpha cut into N fronds with leaflet noise. Illustrative, far-LOD only.
Writes <dir>/top_color.png and top_normal.png (world normal ~ up, encoded like the Blender bakes)."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

D = Path(sys.argv[1])
front = np.asarray(Image.open(D / "front_color.png").convert("RGBA"), np.float32) / 255
H, W, _ = front.shape
a = front[..., 3]
rows = np.nonzero(a.sum(1) > W * 0.05)[0]                      # crown rows (wide opaque rows)
crown = front[rows.min():rows.max() + 1]
c = W / 2
xs = np.arange(W)
rad = np.abs(xs - c)
# Radial profile: mean colour and coverage per radius bin over crown rows.
nb = int(W / 2)
col = np.zeros((nb, 3)); cov = np.zeros(nb)
for r in range(nb):
    sel = (rad >= r) & (rad < r + 1)
    px = crown[:, sel]
    w = px[..., 3]
    cov[r] = w.mean()
    col[r] = (px[..., :3] * w[..., None]).sum((0, 1)) / max(w.sum(), 1e-4)
cov = np.convolve(cov, np.ones(9) / 9, "same"); 
for k in range(3):
    col[:, k] = np.convolve(col[:, k], np.ones(9) / 9, "same")
yy, xx = np.mgrid[0:H, 0:W]
dx, dy = xx - c, yy - H / 2
r = np.sqrt(dx ** 2 + dy ** 2); th = np.arctan2(dy, dx)
ri = np.clip(r.astype(int), 0, nb - 1)
rng = np.random.default_rng(35)
N = 14
phase = rng.uniform(0, 2 * np.pi)
# Frond: narrow at the tip, leaflets give a feathery edge.
ang = np.mod(th * N / (2 * np.pi) + phase, 1.0) - 0.5
width = 0.42 * (1 - (r / (ri.max() + 1)) ** 2)
leaflet = 0.5 + 0.5 * np.sin(r * 0.9 + th * 3)
alpha = ((np.abs(ang) < width * (0.75 + 0.25 * leaflet)) & (cov[ri] > 0.12)).astype(np.float32)
alpha[r < 6] = 1.0
rgb = col[ri] * (0.85 + 0.3 * (1 - np.abs(ang) * 2))[..., None]
out = np.dstack([np.clip(rgb, 0, 1), alpha])
Image.fromarray((out * 255).astype(np.uint8), "RGBA").save(D / "top_color.png")
nrm = np.zeros((H, W, 4), np.float32)
tilt = np.clip(r / nb, 0, 1) * 0.5                                  # fronds droop outward
nrm[..., 0] = 0.5 + 0.5 * (dx / np.maximum(r, 1)) * tilt
nrm[..., 1] = 0.5 - 0.5 * (dy / np.maximum(r, 1)) * tilt              # image down = -Y (Blender top camera)
nrm[..., 2] = 0.5 + 0.5 * np.sqrt(1 - tilt ** 2); nrm[..., 3] = alpha
Image.fromarray((nrm * 255).astype(np.uint8), "RGBA").save(D / "top_normal.png")
print("top coverage", round(float(alpha.mean()), 3), "crown radius px", int(np.nonzero(cov > 0.12)[0].max()))
