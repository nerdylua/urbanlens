# Phase 5 plan – Glass HUD: redesigned interface with animated stats and charts

Status: **planned, not started** (written 2026-12-05). Follows Phase 4 (hologram data overlays, see `decisions.md`
2026-12-05 Phase 4.5–4.7).

## Goal

Replace the long text dashboard (one scrolling uGUI column, about 20 sections) with a **glass HUD**: frosted
translucent panels that blur the diorama behind them. The HUD has compact controls, a year timeline, and animated
charts that show the results at a glance. The full text (methodology, accuracy, limitations) stays one click away,
not in the way.

Phases after this one:
- Phase 6: cinematic on the college GPU.
- Phase 7: AR on Android.

## Ground rules

- **Every number on screen has a source:** `stats.json`, `change_counts.json`, `results_summary.md` or the cited
  `decisions.md` records.
  - Animation only eases toward the exact value. The resting value equals the source string, with the same
    rounding as today.
  - A new automated **UI provenance check** enforces this (5.7).
- **Caveats travel with the chart.** A chart of change carries the boundary caveat (88.9 % boundary pixels), the
  "2018 accuracy unverified" note, and the "causes not attributed" note on the chart itself, not only in a
  limitations page.
  - Vegetation → built-up is never called "urban expansion".
  - Water change is reported from NDWI, never from the classifier.
- **Charts are honest:**
  - Bars start at zero, and both years share one axis.
  - No 3D charts and no area-distorting shapes.
  - Colours match the hologram legend (vegetation green, built-up red, water blue, change magenta and teal).
- **Everything still works:** every Phase 1–4 control keeps its key, and nothing is lost from the dashboard. Text
  moves into tabs or expanders.
- **Performance:**
  - Laptop tier: the HUD (blur included) costs ≤ 2 ms and stays ≥ 30 fps at S1/S2.
  - College tier: may use a higher-quality blur.
  - `Tab` hides the HUD for clean screenshots and the Phase 6 cinematic.
- **Scales:** readable at 1600 × 900, 1920 × 1080 and 3840 × 2160. Layout uses safe-area anchors, so Phase 7 (AR,
  phone portrait and landscape) can reuse the components.
- **Reuse before build:**
  - uGUI and TextMeshPro, which ship with Unity 6.
  - OFL fonts: IBM Plex Sans Medium and Cinzel are already in the repo. The other Plex weights and IBM Plex Mono
    (also OFL, from the official IBM Plex release) are added and credited in `CREDITS.md`.
  - A known blur technique (dual Kawase) rather than a store asset, unless a free one with a clear licence saves
    real time.

## Milestones

### 5.0 Audit and harness
- Inventory every string and number the dashboard shows today, with its source. Write it as a table in
  `reports/phase5_ui_inventory.md`. This is also the checklist that nothing gets dropped.
- Lookdev: UI shots U1–U4 at 1600 × 900 (cameras from S1, S2, S5, S6 with the HUD on), plus the same set at 4K.
  Baseline = today's dashboard.

### 5.0b Year differences you can actually see (added 2026-12-06)
- **Year-aware roads.** Roads are current Overture data and show in 2018 too: today's road grid runs through
  2018 forest (hotspot A). Use the same rule as buildings: a road segment on cells that were vegetation in 2018 and
  built-up in 2025 is hidden in 2018 and drawn in during the transition. This is derived from the classification and
  labelled as such, like the buildings.
- **Change tour.** Camera bookmarks at the places with the most change away from class boundaries (500 m windows,
  from `holo_change.png`):
  - A: x −2710, z 2230 (580 cells, 5.8 ha);
  - B: x 3830, z −2140 (519 cells);
  - C: x 1740, z −1440 (404 cells).

  Keys `F1`–`F3` or HUD buttons fly the camera there. Each stop gets a caption with that window's own numbers (from
  the change texture, asserted against the totals), and the wipe sits across the change.
- **Close-up comparison mode:** while at a tour stop, `1`/`2` and the wipe stay usable, and the depth of field
  focuses on the stop.

### 5.0c Overlay redesign (CHECK-IN 1b: overlay look)
The current hologram sheet (flat tinted cells over everything) reads as a coloured film over the model and hides
the photoreal work. Directions to mock up over real screenshots:
- **Edges and accents only:** class boundaries as thin glowing lines with a faint fill only on changed cells.
- **Change-only by default:** show the classes only on demand, and change as a soft magenta and teal glow on the
  ground with a gentle pulse.
- **Lens:** the data shows only inside a movable circular lens or under the wipe line, with the photoreal model
  everywhere else.

The mask fidelity check (IoU 1.000) still applies to whatever is chosen: the styling may change, but never which
cells are lit.

### 5.1 Layout and style mock-ups in Pencil (CHECK-IN 1: layout and look)
Two or three directions, mocked over a real S1 screenshot:
- **A. Rail + card:** a slim left control rail (year, layers, change, compare), a right glass card with tabs
  (Overview, Change, Water, Accuracy, About), and a bottom timeline 2018 ⟷ 2025.
- **B. Corners:** small floating glass widgets in the corners, with no rail. The most cinematic look, but more
  clicks.
- **C. Bottom dock:** one wide dock along the bottom, like a map app. Good for 16:9 and AR landscape.

You pick a direction. Fine details (corner radius, blur strength, accent colour) are tuned in 5.2.

### 5.2 Glass rendering
- **Backdrop blur:** a URP renderer feature blurs the final colour (dual Kawase).
  - Laptop: quarter resolution, 4 passes. College: half resolution, 6 passes.
  - The result goes to a global texture, `_UL_HudBlur`.
- **`UrbanLens/GlassPanel` UI shader:**
  - samples `_UL_HudBlur` in screen space;
  - tint, slight frost noise, a thin rim light on the top edge, a soft inner shadow;
  - rounded corners via an SDF, so no sprites are needed.
- The blur runs only when the HUD is visible, and is skipped entirely when `Tab` hides it.
- TextMeshPro font assets from IBM Plex Sans (regular, medium, semibold) and IBM Plex Mono for numbers, so digits
  do not jitter while counting.

### 5.3 Components and layout
- Reusable components: glass panel, segmented year toggle, layer chip (toggle + opacity), icon buttons, tab bar,
  expander, tooltip, legend swatch.
- Wire them to the existing `StudyAreaManager`, `YearFront`, `HologramField` and `Annotations` APIs. No new state.
- **Timeline bar:**
  - shows 2018 and 2025 as the only two observations, with no ticks in between;
  - plays the transition and toggles the wipe;
  - shows the "no intermediate data" caption while either is active.
- Keep `DashboardController` as a hidden fallback until 5.7 passes, then remove it.

### 5.4 Animated charts (CHECK-IN 2: chart set)
Proposed set (all from existing files):
- **Class areas 2018 vs 2025:** paired horizontal bars per class, on a shared axis, in hectares. The values count up
  when the year changes. The bar for the selected year is solid and the other is outlined.
- **Change flows:** a 3 × 3 flow diagram (2018 class → 2025 class), with boundary-adjacent cells shown hatched.
  - This needs the full transition matrix. `prepare_change.py` already computes it; it will also write it out, with
    asserts against the published totals.
  - "Interior only" filters the flows.
- **Surface water (NDWI):** two bars, 2018 and 2025, for the documented water figures, labelled "NDWI > 0.3 mask".
- **Accuracy:**
  - metric bars (overall accuracy, per-class precision and recall) from `results_summary.md`;
  - water precision 0.489 is highlighted;
  - a visible badge reads "2025 validated against 2021 labels; 2018 unverified".
- Charts are built with uGUI meshes, with no chart library, so they render identically on both tiers.

### 5.5 Hover readout on the model
- Hover anywhere on the diorama to get a small glass tooltip with:
  - the 10 m cell's class in 2018 and in 2025;
  - whether it changed, and whether it is boundary-adjacent;
  - the cell's grid coordinates.
- The tooltip reads CPU copies of the Phase 4 hologram textures, so it is exactly the data.
- It is off when the hologram is off, so it never labels the photoreal surface as data.

### 5.6 Text, caveats and onboarding
- Methodology, Limitations and Accuracy text moves into the "About" tab, unabridged.
- Each chart has an info (i) expander with its source file and caveat.
- A first-run hint strip shows the keys (`1` `2` `T` `Y` `X` `H` `N` `Tab`). It fades after the first input and
  can be shown again with `?`.

### 5.7 Integrity, performance and review
- **UI provenance check:**
  - `AgentScripts/Phase5Ui.cs` dumps every visible TMP string at rest.
  - `pipeline/phase5/ui_provenance.py` extracts every number and matches it to a source value.
  - Any unmatched number fails the check.
  - It also checks that every dashboard item from the 5.0 inventory is still present.
- The Phase 4 mask fidelity, wipe and map checks are re-run. They should be unchanged, because the HUD hides during
  those renders.
- Performance: HUD on vs off, run interleaved, at S1–S6 on the laptop, plus 4K on the college GPU.
- Review sheet: `reports/phase5_lookdev/p5_00_dashboard_vs_hud.jpg`, plus decisions.md, README and memory updates.

## Check-ins

1. **5.1 layout and look:** choose A, B or C from the Pencil mock-ups.
2. **5.4 chart set:** approve or trim the chart list after seeing them animated (short GIF or contact sheet).

## Risks

- **Blur cost on Iris Xe:** quarter resolution keeps it near 0.5 ms. The fallback is a static frosted tint (no
  blur) on the laptop tier only.
- **TextMeshPro font import on two machines:** font assets are generated once and committed.
- **Scope creep in charts:** the chart set is fixed at check-in 2, and anything extra goes on a later list.
