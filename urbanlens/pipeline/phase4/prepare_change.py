"""Phase 4.2: per-cell 2018 -> 2025 change texture for the hologram change view.

Computed ONLY from the existing classification masks (unity textures {class}_{year}.png), with the same
definitions as the approved change methodology (reports/decisions.md 2026-11-10):
  - ward cells = cells classified in both years (329,074);
  - changed = class differs between years (64,676);
  - boundary-adjacent = the cell has an 8-neighbour of a different class (neighbours outside the ward do not
    count) in 2018 or in 2025; 57,502 changed cells are boundary-adjacent (88.9 %), 7,174 are interior.
The script stops unless all of these counts and the two key transitions match the published figures.

Water caveat: published water change uses the NDWI > 0.3 mask, not classifier water. Transitions involving the
classifier's water class are therefore drawn as one neutral "other change" group and are not quantified.

Output: unity/UrbanLens/Assets/UrbanLens/Textures/Holo/holo_change.png (980 x 920, north up)
  R = 2018 class * 85, G = 2025 class * 85 (0 none, 1 vegetation, 2 built-up, 3 water)
  B = 255 where the cell is boundary-adjacent (definition above), else 0
  A = outline flags * 17: which 4-neighbours (W 1, E 2, S 4, N 8) are in a different change group (styling aid)
and change_counts.json (reports/phase4_lookdev/ and Assets/UrbanLens/Data/ for the dashboard).
"""
import json
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[2]
TEX = ROOT / "unity/UrbanLens/Assets/UrbanLens/Textures"
OUT = TEX / "Holo/holo_change.png"
REPORT = ROOT / "reports/phase4_lookdev/change_counts.json"
UNITY_COUNTS = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/change_counts.json"   # read by the dashboard
CLASSES = {"vegetation": 1, "builtup": 2, "water": 3}
PUBLISHED = {"ward": 329074, "changed": 64676, "boundary": 57502, "interior": 7174,
             "veg_to_built": 49754, "built_to_veg": 12283}


def classes(year: str) -> np.ndarray:
    c = np.zeros((920, 980), np.int8)
    for name, k in CLASSES.items():
        c[np.asarray(Image.open(TEX / f"{name}_{year}.png").convert("RGBA"))[..., 3] > 0] = k
    return c


def boundary(c: np.ndarray) -> np.ndarray:
    p = np.pad(c, 1, constant_values=0)
    m = p[1:-1, 1:-1]
    out = np.zeros(m.shape, bool)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dy == 0 and dx == 0:
                continue
            n = p[1 + dy:921 + dy, 1 + dx:981 + dx]
            out |= (n != m) & (n > 0)
    return out


def main() -> None:
    a, b = classes("2018"), classes("2025")
    ward = (a > 0) & (b > 0)
    changed = ward & (a != b)
    bnd = boundary(a) | boundary(b)
    counts = {
        "ward": int(ward.sum()),
        "changed": int(changed.sum()),
        "boundary": int((changed & bnd).sum()),
        "interior": int((changed & ~bnd).sum()),
        "veg_to_built": int((changed & (a == 1) & (b == 2)).sum()),
        "built_to_veg": int((changed & (a == 2) & (b == 1)).sum()),
    }
    counts["other_involving_water"] = counts["changed"] - counts["veg_to_built"] - counts["built_to_veg"]
    for k, v in PUBLISHED.items():
        assert counts[k] == v, f"{k}: {counts[k]} != published {v}"
    for g, sel in (("veg_to_built", (a == 1) & (b == 2)), ("built_to_veg", (a == 2) & (b == 1))):
        counts[g + "_interior"] = int((changed & sel & ~bnd).sum())

    # Phase 5.4: the full 3 x 3 transition matrix (2018 class -> 2025 class) for the change-flow chart, all cells and
    # interior (not boundary-adjacent) only. Rows and columns must add up to the published per-year pixel counts.
    names = {1: "veg", 2: "built", 3: "water"}
    for i, ni in names.items():
        for j, nj in names.items():
            sel = ward & (a == i) & (b == j)
            counts[f"m_{ni}_{nj}"] = int(sel.sum())
            counts[f"m_{ni}_{nj}_interior"] = int((sel & ~bnd).sum())
    stats = json.loads((ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/stats.json").read_text())["pixel_counts"]
    full = {"veg": "vegetation", "built": "builtup", "water": "water"}
    for ni in names.values():
        assert sum(counts[f"m_{ni}_{nj}"] for nj in names.values()) == stats["2018"][full[ni]], ni
        assert sum(counts[f"m_{nj}_{ni}"] for nj in names.values()) == stats["2025"][full[ni]], ni
    off = [f"m_{ni}_{nj}" for ni in names.values() for nj in names.values() if ni != nj]
    assert sum(counts[k] for k in off) == counts["changed"]
    assert sum(counts[k + "_interior"] for k in off) == counts["interior"]
    assert counts["m_veg_built"] == counts["veg_to_built"] and counts["m_built_veg"] == counts["built_to_veg"]

    # Change group per cell for the outline flags: 0 unchanged, 1 veg->built, 2 built->veg, 3 other.
    grp = np.where(~changed, 0, np.where((a == 1) & (b == 2), 1, np.where((a == 2) & (b == 1), 2, 3))).astype(np.int8)
    p = np.pad(grp, 1, constant_values=0)
    mid = p[1:-1, 1:-1]
    bits = ((p[1:-1, :-2] != mid) * 1 + (p[1:-1, 2:] != mid) * 2
            + (p[2:, 1:-1] != mid) * 4 + (p[:-2, 1:-1] != mid) * 8)   # PNG rows grow southwards

    out = np.zeros((920, 980, 4), np.uint8)
    out[..., 0] = a * 85
    out[..., 1] = b * 85
    out[..., 2] = (changed & bnd) * 255
    out[..., 3] = (bits * 17).astype(np.uint8)
    out[~ward] = 0
    Image.fromarray(out, "RGBA").save(OUT)
    REPORT.parent.mkdir(parents=True, exist_ok=True)
    REPORT.write_text(json.dumps(counts, indent=2))
    UNITY_COUNTS.write_text(json.dumps(counts, indent=2))
    for k, v in counts.items():
        print(f"{k:28s} {v:7d}")
    print("all published counts reproduced; wrote", OUT)


if __name__ == "__main__":
    main()
