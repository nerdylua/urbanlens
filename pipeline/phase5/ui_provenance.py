"""Phase 5.7 UI provenance check.

Input: unity/UrbanLens/Screenshots/ui_dump/hud.json, written by AgentScripts/Phase5Ui.cs (every visible HUD text at
rest, each tab, two states), and dashboard_texts.json (every text of the Phase 1 dashboard, dumped before it was
removed in 5.7).

1. Every number on the HUD must match a source value, in one of the formats the UI uses:
   - a numeric value from stats.json, change_counts.json, ward_bounds.json or tour_stops.json (or a number inside
     one of their strings, e.g. "Ward 35"), shown with 0-4 decimals, with thousands separators, or as a percentage;
   - a value derived in the UI by a rule listed in DERIVED (each is the dashboard's own arithmetic);
   - a runtime value listed in RUNTIME (read from the scene or the DEM, with where it comes from);
   - a label, not data, matched by a pattern in LABELS (years, units, key names, product names).
   Anything else fails.
2. Nothing from the old dashboard may be dropped: every sentence of every dashboard text must appear in the HUD,
   except the ones in REWORDED, each mapped to where its content now lives.
"""
import json
from decimal import Decimal, ROUND_HALF_UP
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
UNITY = ROOT / "unity/UrbanLens"
DATA = UNITY / "Assets/UrbanLens/Data"
DUMP = UNITY / "Screenshots/ui_dump"
DASH = Path(__file__).with_name("dashboard_texts.json")
if len(sys.argv) > 1: DUMP = Path(sys.argv[1])   # e.g. a doctored copy, to check the check fails

# Labels, not data: removed before numbers are extracted. Each has a reason.
LABELS = [
    (r"\b(?:2018|2021|2025)\b", "observation and reference years"),
    (r"Sentinel-2|L2A|GLO-30|EPSG:\d+|WorldCover", "product and CRS names"),
    (r"\bF\d+(?:–F\d+)?\b", "function keys"),
    (r"(?<![\d.])(?:10|30|100|500) m\b", "fixed resolutions: 10 m grid, 30 m DEM, 100 m GHSL, 500 m tour window"),
    (r"1 unit = 1 m", "scene scale"),
    (r"0\.01 ha", "area of one 10 m cell (10 m x 10 m)"),
    (r"axis 0 to 1", "axis range of the metric chart"),
    (r"\b3D\b", "3D buildings"),
]
LABEL_PATHS = ["KeyHint/"]   # key names only (1 2 T Y ...), no data

# Values computed by the UI from source values (same arithmetic as DashboardController).
def derived(stats, cc, bounds):
    out = {}
    for c in ("vegetation", "builtup", "water"):
        a18, a25 = stats["areas_ha"]["2018"][c], stats["areas_ha"]["2025"][c]
        out[f"area change {c}"] = [f"{a25 - a18:.2f}", f"{(a25 - a18) / a18 * 100:.1f}%"]
    for y in ("2018", "2025"):
        out[f"classified pixels {y}"] = [f"{sum(stats['pixel_counts'][y].values()):,}"]
    w18, w25 = stats["ndwi_water_ha"]["2018"], stats["ndwi_water_ha"]["2025"]
    out["NDWI net change"] = [f"{w25 - w18:.2f}", f"{(w25 - w18) / w18 * 100:.1f}%"]
    out["boundary share"] = [f"{cc['boundary'] / cc['changed'] * 100:.1f}%"]
    out["bbox km"] = [f"{bounds['width_m'] / 1000:.2f}", f"{bounds['height_m'] / 1000:.2f}"]
    return out

# Read at run time from the scene or the DEM, as the dashboard did.
RUNTIME = {
    "1.5": "terrain vertical exaggeration (UrbanLensWorld, scene value; the relief slider)",
    "735": "DEM minimum elevation (GeoTerrain, Copernicus GLO-30)",
    "942": "DEM maximum elevation (GeoTerrain, Copernicus GLO-30)",
    "47.7": "road km hidden in 2018 (RoadNetwork.LastNewM, measured on the road mesh at load; road_new_cells.bytes)",
    "1,589.9": "road km in total (RoadNetwork.LastTotalM, measured on the road mesh at load)",
}

# Items the 5.0 inventory (reports/phase5_ui_inventory.md) added in Phase 5, so they are not in the dashboard texts.
REQUIRED = {
    "Roads are current Overture Maps data": "9th limitation (roads hidden in 2018), inventory 'Add in Phase 5'",
}

# Dashboard sentences whose content moved or was reworded on purpose.
REWORDED = {
    "UrbanLens: land-cover change": "rail title 'UrbanLens' and card title 'Land-cover change 2018 → 2025'",
    "Only two years were observed, so the sweep is a visual blend": "timeline caption: transition and wipe are visual blends, not intermediate data",
    "H = hologram style.": "key hint 'H style' and the rail Glass button",
    "N = labels and ward outline.": "key hint 'N labels' and the rail Labels button",
    "Keyboard:": "key hint panel (5.6) lists every key",
    "The transition sweeps a line across the model": "timeline caption: transition and wipe are visual blends, not intermediate data",
    "Y = wipe on/off": "key hint (Y wipe) and the timeline Wipe button; YearFront caption explains west 2018 / east 2025",
    "Drag with the left mouse button, or hold [ and ], to move the line.": "YearFront behaviour, unchanged; dragging is the obvious action on the line",
    "West of the line shows 2018, east shows 2025": "YearFront on-screen caption while the wipe is on",
    "Combined overlay (all classes in one image)": "rail chip 'All classes C'",
    "Change view off: layers show the selected year.": "Change tab status (same sentence, shown when the change view is off)",
    "Change view on: shows 2018 to 2025 differences, independent of the year selected above.": "Change tab status (\"above\" dropped: the year is on the rail)",
    "Right-drag: orbit   Middle-drag: pan   Scroll: zoom": "About tab camera line and key hint",
    "Reset view": "rail Reset button, R",
    "Off": "rail change buttons", "All change": "rail change buttons", "Interior only": "rail change buttons",
    "Vegetation": "rail chip and legend", "Built-up": "rail chip and legend", "Water": "rail chip and legend",
}

NUM = re.compile(r"(?<![\w.])[-+−]?\d+(?:,\d{3})*(?:\.\d+)?%?")


def leaves(o, out_nums, out_strs):
    if isinstance(o, dict):
        for v in o.values(): leaves(v, out_nums, out_strs)
    elif isinstance(o, list):
        for v in o: leaves(v, out_nums, out_strs)
    elif isinstance(o, bool):
        pass
    elif isinstance(o, (int, float)):
        out_nums.append(o)
    elif isinstance(o, str):
        out_strs.append(o)


def forms(v):
    f = set()
    # .NET rounds the shortest decimal form half away from zero (0.7565 -> "0.757"); Python rounds the binary value.
    for d in range(0, 5):
        f.add(str(Decimal(repr(float(v))).quantize(Decimal(1).scaleb(-d), rounding=ROUND_HALF_UP)))
    for d in range(0, 5):
        f.add(f"{v:.{d}f}"); f.add(f"{v:,.{d}f}")
    if abs(v) <= 1:
        for d in (1, 2):
            f.add(f"{v * 100:.{d}f}%")
    if float(v).is_integer():
        f.add(str(int(v))); f.add(f"{int(v):,}")
    return f


def main() -> int:
    stats = json.loads((DATA / "stats.json").read_text(encoding="utf-8"))
    cc = json.loads((DATA / "change_counts.json").read_text(encoding="utf-8"))
    bounds = json.loads((DATA / "ward_bounds.json").read_text(encoding="utf-8"))
    tour = json.loads((DATA / "tour_stops.json").read_text(encoding="utf-8"))
    nums, strs = [], []
    for src in (stats, cc, bounds, tour):
        leaves(src, nums, strs)
    ok = {}
    for v in nums:
        for s in forms(v): ok.setdefault(s, "source value")
    for s in strs:
        for m in NUM.findall(s): ok.setdefault(m.lstrip("+-"), "number inside a source string")
    for name, vals in derived(stats, cc, bounds).items():
        for s in vals: ok.setdefault(s.lstrip("+-"), "derived: " + name)
    for s, why in RUNTIME.items(): ok.setdefault(s, "runtime: " + why)

    hud = json.loads((DUMP / "hud.json").read_text(encoding="utf-8"))
    # Every text of the Phase 1 dashboard, dumped by Phase5Ui before it was removed (5.7), kept as the inventory.
    dash = json.loads((DASH if len(sys.argv) < 2 else DUMP / "dashboard.json").read_text(encoding="utf-8"))
    bad, checked, kinds = [], 0, {}
    for e in hud:
        if any(e["path"].startswith(p) or ("/" + p) in e["path"] for p in LABEL_PATHS):
            continue
        t = e["text"].replace("−", "-").replace("×", "x ")
        t = re.sub(r"\bx(?=\d)", "x ", t)
        for pat, _ in LABELS:
            t = re.sub(pat, " ", t)
        for m in NUM.findall(t):
            n = m.lstrip("+-")
            checked += 1
            if n in ok: kinds[ok[n].split(":")[0]] = kinds.get(ok[n].split(":")[0], 0) + 1
            else: bad.append((n, e["state"], e["tab"], e["path"], e["text"][:140]))

    hud_text = " ".join(" ".join(e["text"].split()) for e in hud)
    missing = []
    for d in dash:
        for sent in re.split(r"(?<=[.!?])\s+|\n", d):
            sent = " ".join(sent.split()).strip("- ")
            if len(sent) < 3 or sent in hud_text: continue
            if any(sent.startswith(k) or k in sent for k in REWORDED): continue
            if sent.upper() == sent: continue   # dashboard section titles (the HUD has its own)
            missing.append(sent)

    for k, why in REQUIRED.items():
        if k not in hud_text: missing.append(f"{k}  [{why}]")

    seen = set()
    for n, st, tab, path, text in bad:
        if (n, text) in seen: continue
        seen.add((n, text))
        print(f"UNMATCHED {n!r:12} [{st} tab {tab}] {path}: {text}")
    for s in missing:
        print(f"MISSING from HUD: {s}")
    print(f"numbers checked: {checked} ({', '.join(f'{k} {v}' for k, v in sorted(kinds.items()))}); "
          f"unmatched: {len(seen)}; dashboard sentences missing: {len(missing)}")
    print("PASS" if not seen and not missing else "FAIL")
    return 0 if not seen and not missing else 1


if __name__ == "__main__":
    sys.exit(main())
