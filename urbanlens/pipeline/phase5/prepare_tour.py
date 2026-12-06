"""Phase 5.0b: numbers for the change-tour stops (captions in Unity read tour_stops.json).

Each stop is a 500 m x 500 m window (50 x 50 cells of 10 m) centred on a place with much vegetation -> built-up
change away from class boundaries (found from holo_change.png in the Phase 4 RTX session). Every number in the
caption is counted here from the same class masks and the same boundary rule as the change view
(phase4/prepare_change.py), and the whole-ward totals are asserted against the published counts first.

Output: unity/UrbanLens/Assets/UrbanLens/Data/tour_stops.json
"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "phase4"))
from prepare_change import PUBLISHED, boundary, classes  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/tour_stops.json"
HALF = 25                      # cells either side: 50 x 50 cells = 500 m
HA = 0.01                      # one 10 m cell = 0.01 ha
FOUND = {"A": 580, "B": 519, "C": 404}   # interior veg->built cells when the stops were picked
# id, label, centre x (east, m), centre z (north, m), camera yaw, pitch, distance
STOPS = [
    ("A", "north-west", -2710, 2230, 35, 28, 650),
    ("B", "south-east", 3830, -2140, 35, 28, 650),
    ("C", "south", 1740, -1440, 35, 28, 650),
]


def counts(a, b, bnd, sel):
    ward = sel & (a > 0) & (b > 0)
    ch = ward & (a != b)
    v2b, b2v = ch & (a == 1) & (b == 2), ch & (a == 2) & (b == 1)
    return {
        "ward_cells": int(ward.sum()),
        "changed": int(ch.sum()),
        "boundary": int((ch & bnd).sum()),
        "interior": int((ch & ~bnd).sum()),
        "veg_to_built": int(v2b.sum()),
        "veg_to_built_interior": int((v2b & ~bnd).sum()),
        "built_to_veg": int(b2v.sum()),
        "built_to_veg_interior": int((b2v & ~bnd).sum()),
        "area_ha_2018": {k: round(int((ward & (a == v)).sum()) * HA, 2) for k, v in (("vegetation", 1), ("builtup", 2), ("water", 3))},
        "area_ha_2025": {k: round(int((ward & (b == v)).sum()) * HA, 2) for k, v in (("vegetation", 1), ("builtup", 2), ("water", 3))},
    }


def main() -> None:
    a, b = classes("2018"), classes("2025")
    bnd = boundary(a) | boundary(b)
    whole = counts(a, b, bnd, np.ones(a.shape, bool))
    for k in ("changed", "boundary", "interior", "veg_to_built", "built_to_veg"):
        assert whole[k] == PUBLISHED[k], (k, whole[k], PUBLISHED[k])
    stops = []
    for sid, label, x, z, yaw, pitch, dist in STOPS:
        c, r = int((x + 4900) // 10), int((4600 - z) // 10)
        sel = np.zeros(a.shape, bool)
        sel[max(r - HALF, 0):r + HALF, max(c - HALF, 0):c + HALF] = True
        n = counts(a, b, bnd, sel)
        assert n["veg_to_built_interior"] == FOUND[sid], (sid, n["veg_to_built_interior"])
        assert n["veg_to_built"] <= whole["veg_to_built"] and n["interior"] <= whole["interior"]
        stops.append({"id": sid, "label": label, "x": x, "z": z, "yaw": yaw, "pitch": pitch, "distance": dist,
                      "window_m": 2 * HALF * 10, **n})
        print(sid, {k: n[k] for k in ("changed", "interior", "veg_to_built", "veg_to_built_interior", "built_to_veg")})
    OUT.write_text(json.dumps({"note": "Counts of 10 m cells in a 500 m window around each stop; same masks and "
                               "boundary rule as change_counts.json. Classification-derived, not verified change.",
                               "stops": stops}, indent=2))
    print("wrote", OUT.name)


if __name__ == "__main__":
    main()
