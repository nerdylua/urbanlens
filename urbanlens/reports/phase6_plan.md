# Phase 6 – Final run on the college GPU and the presentation

Phase 6 is the final stretch. Phases 1–5 are built, checked and pushed. What is left is running the finished project on
the college GPU: the 4K quality pass, the last measurements (including the Phase 5 HUD cost at 4K), and the
presentation itself. This file replaces `college_session_checklist.md`, which it absorbs.

## What is finished (going in)
| Phase | Result |
|---|---|
| 1 Data | Sentinel-2 L2A 2018 and 2025, 3-class Random Forest (2025: OA 81.25 %, macro F1 0.757 against WorldCover 2021), NDWI water, change statistics |
| 2 World | Copernicus GLO-30 terrain, Sentinel-2 true colour, Overture buildings and roads, 1 unit = 1 m |
| 3 Look | Tabletop model in a studio, plinth with nameplate, north arrow and scale bar, trees, water, tilt-shift, Laptop and College tiers |
| 4 Overlays | Hologram layers, change view (all, interior), year transition, comparison wipe, annotations; mask fidelity IoU 1.0 |
| 5 HUD | Glass HUD, data lens, change tour, animated charts, hover readout, key hint; every number on screen traced to its source |
| 6 Final | Showreel (`P`), standalone build, this runbook; the college session below |

Verified on 2026-12-06 (laptop): the pipeline regenerates the committed data byte for byte; the georeferencing is
right (12.84–12.92 °N, 77.46–77.55 °E); mask fidelity 8/8, wipe check and map check pass; UI provenance check passes.

## New in Phase 6
- **Showreel, key `P`:** a 75 s automatic camera run through the project, made only of the app's own controls:
  1. hero arc over the model in the studio;
  2. the year transition over the ward centre (2018, then the sweep to 2025);
  3. the 2018 → 2025 change field over the whole ward;
  4. the comparison wipe sweeping across stop B;
  5. a street-scale close-up;
  6. the finale on the full HUD at stop A, with the lens pinned and the Change tab open.
  `P` or `Esc` stops it. It ends with everything interactive, so the live demo continues from there.
  Code: `Scripts/World/Showreel.cs`. Frame check: `AgentScripts/Phase5Showcase.cs` `ShowreelFrames.Run`.
- **Standalone Windows build** (fallback): `AgentScripts/Phase6Build.cs` builds to `unity/UrbanLens/Build/UrbanLens/`
  (git-ignored). The build starts on the College tier by itself on a discrete GPU with ≥ 6 GB video memory
  (`QualityTier.PickForBuild`); F9 still toggles.

## Before you leave home (laptop)
- [ ] `git pull` on the laptop; nothing should be uncommitted.
- [ ] The standalone build is in the repo: `release/UrbanLens-Windows-x64.zip` (149 MB, Git LFS; see
      `release/README.md`). A `git pull` with Git LFS installed fetches it; it is also downloadable from the GitHub
      file page. As a second copy, put the zip on a USB drive. Unzip and run `UrbanLens/UrbanLens.exe`; no Unity needed.
- [ ] Copy `reports/showcase/` and `reports/phase5_lookdev/p5_00_hud_review.jpg` to the USB drive (slides fallback).
- [ ] Laptop charger. The laptop itself runs the Laptop tier (about 30 fps at 1600×900) as a last-resort fallback.

## Setup on the college machine (about 30 min; do it well before the slot)
1. Gaming laptop or desktop with the RTX: power profile **Turbo/Performance**, charger in. (It powered off twice on
   the Silent profile during 4K shoots.)
2. `git pull` `main` from `nerdylua/urbanlens`. Open `unity/UrbanLens` with **Unity 6000.3.29f1** exactly. Do not
   let Unity upgrade the project to another version.
3. Wait for the first import (shaders, 8k plinth textures, tree FBXs): 10–20 min on a fresh clone.
4. Unity may open an Untitled scene on a fresh clone: open `Assets/Scenes/SampleScene.unity`.
5. Game view: set the resolution to the display or projector (1920×1080 or 3840×2160) and turn on
   **Play Maximized** (Game view toolbar), so the app fills the screen.
6. Close other heavy apps (browsers with video, OneDrive sync).

## Health check (10 min)
1. Enter Play Mode. The console must show **no errors** (Console window, Errors filter).
2. Press **F9** once: the College tier (MSAA 4×, 8192 shadows, full-res SSAO, 64-sample tilt-shift). In a standalone
   build this happens by itself.
3. Click into the Game view (keys only reach it when it has focus), then press **`P`** and watch the whole showreel
   once. This also warms up every shader, so the run in front of the audience has no first-time hitches.
4. Spot checks: text in the HUD is sharp; the glass blur has no seams at the panel edges; the ward fence has no white
   glow spots (fixed 2026-12-06); `T`, `Y`, `X`, `L`, `F1`–`F3`, `Tab` all respond.

## The presentation run
**Opening (75 s):** press `P`. Talk over the showreel: real terrain, real satellite colour and buildings, then the
two classified years and what changed, the side-by-side wipe, and the street scale.

**Live demo (about 5 min), from the showreel's last frame (stop A, Change tab):**
| Step | Keys / clicks | What to say |
|---|---|---|
| 1 | Overview tab | Class areas 2018 vs 2025: vegetation 2,309 → 1,932 ha, built-up 928 → 1,304 ha (classifier). |
| 2 | `1`, `2`, then `T` | The two observed years; the sweep is a visual blend, there is no data in between. |
| 3 | `X` (All → Interior) | 64,676 changed cells; 88.9 % sit at a class boundary (probable classifier noise). Interior only: 7,174 cells. |
| 4 | `L`, move the mouse, click to pin; hover a cell | The lens limits the data to a circle; the tooltip reads the cell's class in both years from the same data. |
| 5 | `F1`, `F2`, `F3`, `Esc` | Change tour: each stop shows its own counts for a 500 m window. |
| 6 | `Y`, drag the line | Comparison wipe: 2018 west of the line, 2025 east. |
| 7 | Water tab | NDWI water 13.40 → 7.73 ha (−42.3 %), the canonical water measure; classifier water is reported separately. |
| 8 | Accuracy tab, (i) | 2025: 81.25 % against WorldCover 2021 labels (cross-year validation); 2018 has no ground truth. |
| 9 | About tab | Methodology and limitations: what is data and what is illustrative. |
| 10 | `H`, `Tab`, orbit | Hologram styles; hide the HUD for the beauty view; right-drag orbit, scroll zoom. `R` resets. |

**Questions cheat sheet:**
- Where does each number come from? Every number on the HUD traces to `stats.json`, `change_counts.json`,
  `ward_bounds.json` or `tour_stops.json`; `pipeline/phase5/ui_provenance.py` checks this (188 numbers, 0 unmatched).
- What is illustrative? Building heights (GHSL 100 m averages), facades, rooftops, ground and road texture, trees,
  the studio and the blur. Colour comes only from Sentinel-2; tree, shrub and water placement follow the NDVI and the
  classification; the scale bar and north arrow are true.
- Is the expansion verified? No. Change between two separately classified years is mostly at class boundaries and is
  not interpreted as verified expansion. Causes are not attributed.
- Why is water precision 0.489? Many predicted water pixels disagree with WorldCover; water change is therefore
  reported from NDWI, not the classifier.

## Optional: final 4K captures and measurements (if there is time before or after the slot)
Run in Play Mode on the College tier. Commands use the Unity CLI from the project folder
(`unity command script run --file AgentScripts/<file>.cs --entry <Class.Method> --args '<json>'`).
1. **4K lookdev set:** `Lookdev.ShootAt ["p6_college_4k", 3840, 2160]` → `Screenshots/lookdev/p6_college_4k/`.
   Record S1–S6 fps from its `stats.json`. Target ≥ 30 fps on S1–S3 (last RTX run: 78.5 fps or more).
2. **Map check, College tier:** `Lookdev.MapCheck ["p6_college_mapcheck"]`, then
   `python pipeline/phase3/map_check.py p6_college_mapcheck`. Expect ΔE76 ≈ 3.6, chroma ≈ 1.03.
3. **Overlays at 4K:** `Phase4Holo.ShootAt ["p6_college_4k_all","all",3840,2160]`, and again with `"change"`.
4. **Overlay integrity:** `Phase4Holo.Fidelity ["p6_college",0]`, then
   `python pipeline/phase4/mask_fidelity.py p6_college` (expect IoU 1.00000 on all 8 lines);
   `Phase4Holo.WipeCheck ["p6_college_all","all"]`, then `python pipeline/phase4/wipe_check.py p6_college_all`.
5. **HUD cost at 4K (left over from Phase 5):** `Phase5Showcase.GameView [3840,2160]` (Edit Mode), enter Play Mode, then
   `Phase5HudPerf.Run` → `Screenshots/lookdev/p5_hud_perf.json` after about 3 min. Budget 2 ms per frame.
6. **Showcase stills at 4K:** `Phase5Showcase.Shoot` with `"01_hero"`, `"02_change"`, `"03_wipe"`, `"04_street"`,
   `"05_app"` (Game view at 3840×2160) → `Screenshots/showcase/`.
7. **Showreel video:** start a screen recording (Windows: `Win`+`Alt`+`R`, Xbox Game Bar), press `P`, stop after the
   finale. Game Bar saves to `Videos/Captures`.
8. Copy `Screenshots/` back to the laptop (it is not in git) and log the numbers in `decisions.md`.
Python steps need `uv`: `uv run --project pipeline/phase2 python <script>`. If uv reports "Missing expected target
directory for Python minor version link", pass `--python <path to the uv-managed python.exe>`.

## Fallbacks, in order
1. **Low frame rate on the College tier:** press `F9` for the Laptop tier (still the full look at lower shadow and
   tree detail), or lower MSAA to 2× in `UrbanLens_College_RP`.
2. **The editor misbehaves (import, version, licence):** run the standalone build (`release/UrbanLens-Windows-x64.zip`, or
   the USB copy; unzip and start `UrbanLens.exe`). Same app, same keys, starts on the College tier on the RTX.
3. **No GPU machine at all:** run on the laptop (Laptop tier), or present the stills in `reports/showcase/` and the
   review sheet.

## Tier settings (reference)
| | Laptop | College |
|---|---|---|
| Quality level / URP asset | `Laptop` / `UrbanLens_Laptop_RP` | `College` / `UrbanLens_College_RP` |
| MSAA | off | 4× |
| Main-light shadows | 2048, 2 cascades, range 1.4 × camera distance | 8192, 4 cascades, range 3.2 × camera distance |
| SSAO | half-res, 1 sample set | full-res, 2 sample sets, longer falloff |
| Tilt-shift DOF samples | 22 | 64 |
| Tree LOD near / mid | 110 m / 320 m | 260 m / 700 m |
| Mid-LOD tree shadows | off | on |

## Results from earlier RTX sessions (RTX 4080 Laptop GPU, 2026-12-06; details in `decisions.md`)
- 4K College tier with 4× MSAA: S1–S3 at 78.5 fps or more, S4 about 48–51 fps. Target met. All three integrity checks
  passed.
- Demo walkthrough and change tour looked right (`reports/phase4_lookdev/p4_rtx_change_tour.jpg`).
- Laptop tier on the laptop: S1/S2 ≥ 30 fps, S3 ≥ 24 fps (measured 35/36/44/32/39/34 for S1–S6).
- Not needed on the college GPU: the data pipeline and Blender steps; all outputs are committed.

## Done when
- [ ] Health check passed on the college machine (no console errors, showreel ran once).
- [ ] Presentation delivered.
- [ ] Optional captures and the 4K HUD cost logged in `decisions.md`.
