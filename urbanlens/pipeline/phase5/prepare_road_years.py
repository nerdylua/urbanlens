"""Phase 5.0b: which 10 m cells make a road "new since 2018" (hidden in the 2018 view).

Roads are current Overture data (one observation, ~2025). Like the buildings (Phase 2: "New" = inside the ward and
not on a 2018 built-up pixel), the 2018 view hides road stretches on land that this project's classification marks
as NOT built-up in 2018 and built-up in 2025, inside the ward. This is derived from the classification, not from
dated road records, and is labelled as such. Unity (RoadNetwork) only hides runs of >= 50 m of flagged vertices, so
single noisy cells never cut a road.

Rule per cell (both years classified, i.e. inside the ward): class2018 != built-up AND class2025 == built-up.
Output: unity/UrbanLens/Assets/UrbanLens/Data/Phase2/road_new_cells.bytes
  int32 cols, int32 rows, then rows*cols bits, row 0 = NORTH, bit i of byte i//8 is (LSB first) cell i.
"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "phase4"))
from prepare_change import classes  # noqa: E402  (same mask reader as the change view)

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/Phase2/road_new_cells.bytes"
COUNTS = ROOT / "unity/UrbanLens/Assets/UrbanLens/Data/change_counts.json"
BUILT = 2


def main() -> None:
    a, b = classes("2018"), classes("2025")
    ward = (a > 0) & (b > 0)
    new = ward & (a != BUILT) & (b == BUILT)
    # Cross-check against the published change counts: veg->built cells are a subset of "new".
    cc = json.loads(COUNTS.read_text())
    v2b = int((ward & (a == 1) & (b == 2)).sum())
    assert v2b == cc["veg_to_built"], (v2b, cc["veg_to_built"])
    rows, cols = new.shape
    bits = np.packbits(new.reshape(-1).astype(np.uint8), bitorder="little")
    OUT.write_bytes(np.array([cols, rows], "<i4").tobytes() + bits.tobytes())
    print(f"new-road cells: {int(new.sum()):,} (veg->built {v2b:,}, water->built {int((ward & (a == 3) & (b == 2)).sum()):,}); "
          f"wrote {OUT.name} ({OUT.stat().st_size:,} bytes)")


if __name__ == "__main__":
    main()
