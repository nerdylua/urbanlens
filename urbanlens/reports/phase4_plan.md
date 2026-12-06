# Phase 4 plan – Holographic data layers, year transition and comparison wipe

Status: **planned, not started** (written 2026-12-05). Follows Phase 3 (photoreal miniature, see `decisions.md`
2026-12-05 Phase 3 review).

## Goal

Put the project's **results** back on the miniature: the vegetation, built-up and water classification layers for
2018 and 2025. They appear as **holographic projections floating just above the diorama**, so they read clearly as
data and never as part of the physical model. The year switch becomes an animated transition, and a draggable
**scan/wipe line** compares 2018 and 2025 side by side.

Phases after this one (from the 2026-12-04 brief):
- Phase 5: glass HUD redesign (animated stats and charts).
- Phase 6: final run on the college GPU (`reports/phase6_plan.md`).

## Ground rules

- **Data integrity, stricter than Phase 3, because these layers ARE the results:**
  - Overlay pixels are exactly the classification masks (`unity_inputs/{class}_{year}.png`): no smoothing that
    moves boundaries, no hallucinated detail. The hologram styling (glow, scanlines, flicker) is applied *on top
    of* the mask, never changes which pixels are lit, and is logged as styling.
  - Change views carry the existing caveats on screen: 88.9 % of changed pixels are boundary pixels; the 2018
    accuracy is unverified; water precision is 0.489. Vegetation → built-up is never labelled "urban expansion".
  - **Animation is a transition, not a time series.** There are two observations (2018, 2025). In-between frames
    are a visual blend, and the UI says so ("2018 → 2025 transition, no intermediate data").
  - Stats shown next to holograms come only from `stats.json` / `results_summary.md`.
- **Fits both tiers:** Laptop ≥ 30 FPS at S1/S2 with overlays on; the College tier may add bloom/refraction.
- **Reuse before build:** URP Shader Graph or HLSL; free hologram/scan VFX references only if their licence is clear.
- **Verifiable:** the same S1–S6 shots with overlays on (new set `H1–H6`), the map check with overlays off
  (unchanged), plus a **mask fidelity check**: render each overlay top-down and compare its lit pixels with the
  source PNG (IoU ≥ 0.98).

## Milestones

### 4.0 Overlay audit and harness
- Inventory the current overlay path (`LandCoverLayer`, `StudyAreaManager`, draped copies in `UrbanLensWorld.DrapeOverlays`).
- Lookdev: shots H1–H6 (S1–S6 with overlays on), plus `pipeline/phase4/mask_fidelity.py` (top-down render vs PNG, IoU per class/year).

### 4.1 Hologram overlay shader (CHECK-IN: look)
- One shader for all classes (`UrbanLens/Hologram`):
  - mask texture (point-sampled at 10 m, so boundaries stay exact);
  - class colour;
  - fresnel/rim glow along mask edges (edge-detect within the mask, inside only);
  - faint scanlines and a slow sweep;
  - optional pixel-grid lines at close range, which show the 10 m data resolution honestly.
- Floats a fixed height above the terrain (draped copy + lift), with a soft "projection beam" fade at its edge.
  It never occludes the model's shadows or reads as paint on the ground.
- Present 2–3 styles for the check-in (e.g. clean glass tint vs. scanline hologram vs. dotted pixel field).

### 4.2 Combined and change layers
- Combined overlay restyled (all classes, one hologram).
- **Change view (new):** per-pixel 2018 → 2025 transitions from the two masks: gained/lost per class, with
  boundary pixels marked (hatched or dimmed) to show the 88.9 % boundary caveat. It is computed in the pipeline
  (`pipeline/phase4/prepare_change.py`) from the existing masks only, with totals cross-checked against `stats.json`.

### 4.3 Year transition animation
- A 2–3 s transition when the year changes:
  - **Ground:** Sentinel-2 2018 ↔ 2025 cross-fade with a scan front.
  - **Buildings** in the "new since 2018" set rise from the ground (UV1 base/height, already in the mesh) or
    sink. Only that set animates; persistent buildings stay put.
  - **Trees/shrubs** present in only one year scale in or out (flags already in `trees.bytes` / `shrubs.bytes`).
  - **Water:** cross-fade between the 2018 and 2025 surfaces.
  - **Overlays:** swap behind the scan front.
- Caption during the transition: "2018 → 2025: transition, no intermediate observations".

### 4.4 Comparison wipe (scan line)
- A draggable world-space line across the diorama (mouse drag; keys `[` `]`): 2018 on one side, 2025 on the other,
  for the ground, buildings, trees, water and overlays together.
- Rendered as a thin glowing "scanner" with the year labels riding on it.
- Implemented with one global shader parameter (wipe plane) read by the Ground, Building, Foliage, Water and
  Hologram shaders, so there are no duplicate scenes and the performance cost is small.

### 4.5 In-world annotations
- Floating hologram callouts anchored to real features:
  - class area totals per year;
  - the largest water body's area in 2018 vs 2025;
  - the study-area outline (ward boundary) as a light hologram line.
- Text only from `stats.json` / pipeline outputs; no invented place names (lakes are labelled only if the name
  comes from a cited source such as OSM `name` tags).
- Readable at S1/S2; fade out in close-ups.

### 4.6 Controls and dashboard hooks
- Keep the existing keys (1/2, V/B/W/C, R). Add:
  - `T` to play the transition;
  - `[` `]` or drag for the wipe;
  - `H` to toggle hologram style.
- Dashboard: add the change view toggle, the wipe toggle and the transition caveat line. Full HUD redesign is Phase 5.

### 4.7 Performance, integrity and review
- Laptop ≥ 30 FPS for H1/H2 with overlays and the wipe active.
- Mask fidelity IoU ≥ 0.98 for every class/year. The map check (overlays off) stays unchanged.
- Log everything in `decisions.md` and credit any assets. Make the contact sheet `p4_final` vs `p3_final`.

## Check-in points
1. After 4.1: pick the hologram style.
2. After 4.4: wipe and transition UX (speed, default position, whether the transition auto-plays on year switch).

## Risks
- **Overlays hiding the miniature:** keep their opacity modest, lift them clearly above the model, and keep the overview readable.
- **Boundary aliasing of 10 m masks at close range:** point sampling plus a pixel-grid option instead of smoothing (smoothing would move boundaries).
- **Five shaders reading the wipe:** one shared HLSL include, so the wipe logic is written once.
- **Laptop frame rate:** overlays are 4 draped meshes of about 0.45M triangles each. Reuse one mesh with multiple
  materials, or render the hologram as one pass with a class-packed mask texture.
