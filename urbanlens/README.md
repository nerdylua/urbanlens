# UrbanLens: Interactive Visualisation of Urban Environmental Change

**Research prototype:** a Unity 6 desktop visualisation of classified land-cover change for
Pattanagere locality within BBMP Ward 35 (Hemmigepura), Bengaluru, Karnataka, India.
Final-year academic project, RV College of Engineering.

**Status:** the desktop visualisation runs and its controls have been tested in Unity Play Mode.
The AR mode is **not implemented** (see [AR status](#ar-status)).

![UrbanLens: the glass HUD with the data lens pinned at tour stop A](reports/showcase/05_app.jpg)

| | |
|---|---|
| ![Tabletop diorama](reports/showcase/01_hero.jpg) | ![2018 to 2025 change field](reports/showcase/02_change.jpg) |
| ![Comparison wipe, 2018 west, 2025 east](reports/showcase/03_wipe.jpg) | ![Street-scale close-up](reports/showcase/04_street.jpg) |

Captions, and which parts are data and which are presentation: [`reports/showcase/README.md`](reports/showcase/README.md).

---

## Research objective

Show how land-cover classes (vegetation, built-up and water) differ between a 2018 and a 2025
classification of the same study area, and make the limits of those classifications explicit.
The application is a visualisation and evaluation aid. It does not establish causes of change.

## Study area

- **Locality:** Pattanagere, within BBMP Ward 35 (Hemmigepura), Bengaluru.
- **Coordinate system:** EPSG:32643 (WGS 84 / UTM zone 43N).
- **Bounding box:** 9.8 km x 9.2 km (`ward_bounds.json`).
- **Raster grid:** 980 x 920 pixels at 10 m.
- **Scene scale:** 1 Unity unit = 1 m; the bounding box is 9800 x 9200 units, centred on the origin.

## Architecture

```
urbanlens/
  pipeline/          Python: Sentinel-2 export, indices, Random Forest classification, change statistics
  unity_inputs/      Generated per-class PNG masks (2018, 2025) and JSON metrics
  unity/UrbanLens/   Unity 6 project (desktop visualisation)
    Assets/UrbanLens/Scripts/
      Core/          StudyAreaManager, LandCoverLayer, OverlayLayerController, ElevationRelief (legacy)
      World/         UrbanLensWorld, GeoTerrain, BuildingField, RoadNetwork (real-data 3D scene)
      Data/          UrbanLensStats (typed read of stats.json and ward_bounds.json), MiniJson
      UI/            HudController (glass HUD: rail, tabbed card, timeline), HudCharts, HudText, HudHover, HudOnboarding
      Camera/        OrbitCamera (orbit, pan, zoom, reset)
      Editor/        RenderQueueEnforcer (editor-time material render queues)
    Assets/Scenes/SampleScene.unity   Main scene (the UrbanLens scene)
  backend/           FastAPI (not used by the desktop visualisation)
  reports/           Metrics, figures and the methodology decisions log
```

### Runtime flow

1. `StudyAreaManager` loads `stats.json` and `ward_bounds.json` (text assets) into `UrbanLensStats`.
2. Each land-cover class is a `LandCoverLayer` on its own quad. Each layer holds 2018 and 2025
   masks and writes textures through a `MaterialPropertyBlock`, so shared material assets are not changed at runtime.
3. `OverlayLayerController` drives the combined overlay, which shows all classes in one image.
4. `HudController` builds the glass HUD at runtime from the same manager and refreshes on every state change.
5. `OrbitCamera` handles camera input and ignores drags or scrolls that start over the HUD.

### Render order

Vegetation draws at queue 3001, built-up at 3002, water at 3003, and the combined overlay at 3000.
`LandCoverLayer.RenderQueueFor` is the single source of truth. `RenderQueueEnforcer` (editor menu item
`UrbanLens/Enforce Layer Render Queues`) writes the values to the material assets, and
`LandCoverLayer` re-checks them at runtime, so the order holds even if the saved asset value drifts.

## Data processing methodology

Summarised here. Exact parameters live in the pipeline configuration and `reports/decisions.md`.

- **Source imagery:** Copernicus Sentinel-2 L2A surface reflectance, dry-season composites for each year, with cloud masking.
- **Indices:** NDVI, NDBI and NDWI, with per-pixel composites.
- **Classification:** supervised Random Forest on spectral bands and indices, producing vegetation, built-up and water classes.
- **Reference labels for 2025 validation:** ESA WorldCover 2021.
- **Outputs:** per-class PNG masks and `stats.json` (areas, pixel counts, accuracy, NDWI water statistics).

The Unity overlays are classification masks. They are **not** continuous NDVI, NDBI or NDWI rasters.

## Results shown in the application

All figures come from `Assets/UrbanLens/Data/stats.json`.

| Measure | 2018 | 2025 |
|---|---|---|
| Vegetation (classifier), ha | 2309.15 | 1932.42 |
| Built-up (classifier), ha | 927.68 | 1303.92 |
| Water (classifier), ha | 53.91 | 54.40 |
| Water (NDWI > 0.3 mask), ha | 13.40 | 7.73 |

NDWI water change: -5.67 ha (-42.3%). Classifier water and NDWI water are different measurements
and are reported separately.

## Accuracy and validation

- **2025 vs ESA WorldCover 2021:** overall accuracy 81.25%, macro F1 0.757.
  Per-class F1: Vegetation 0.839, Built-up 0.783, Water 0.648 (water precision 0.489, recall 0.960).
  This is **cross-year comparison**, not independent ground-truth accuracy.
- **2018:** status *unverified*. There is no authoritative 2018 ground truth. Agreement with a
  Dynamic World 2018 proxy is 58.1% (macro F1 0.528). This is proxy agreement, not accuracy.

## Limitations

- 2025 accuracy is validated against 2021 labels, so it is cross-year and not independent.
- 2018 accuracy is unverified.
- 88.9% of changed pixels lie at or next to a class boundary. Vegetation-to-built-up change is
  boundary-dominated and must not be presented as verified urban expansion.
- Causes of change are not attributed.
- Water precision is 0.489. Many predicted water pixels disagree with the reference.
- Terrain is the Copernicus GLO-30 surface model (30 m DSM, includes buildings and canopy), shown with vertical exaggeration.
- 3D building heights are illustrative per building (GHSL 100 m neighbourhood averages). Buildings hidden in the 2018 view are derived from the 2018 classification, not dated observations. See `reports/decisions.md` (2026-12-04).
- Roads are current Overture data. Since Phase 5.0b, road stretches on cells that were not built-up in 2018 and are built-up in 2025 are hidden in the 2018 view (47.7 of 1,589.9 km), by the same classification rule as buildings. This is derived, not a dated road record.
- The Unity masks are classification-derived. Continuous indices are not visualised.
- Presentation detail added in Phase 3 is illustrative, not observed: facade and rooftop detail, ground and road
  surface texture, road markings, tree species and wind, shrubs, water ripples, the cut-section geology of the
  diorama walls and the studio setting. Colour comes only from the Sentinel-2 image (checked with
  `pipeline/phase3/map_check.py`, ΔE76 3.58 against the plain satellite map). Tree, shrub and water extents follow
  this project's NDVI and classification. The scale bar and north arrow (true north) are data-true.
  Every element is listed in `reports/decisions.md` (Phase 3 entries) and credited in `Assets/ThirdParty/CREDITS.md`.
- The Phase 4 hologram shows the classification exactly, one 10 m cell at a time (checked: IoU 1.000 against the masks).
  Its glow, colours and fades are styling. The year transition animates between two observations; there is no
  intermediate data. Change-view water transitions are shown neutral and are not quantified.

## Features and controls

**Year:** 2018 and 2025 buttons, or keys `1` and `2`. All layers and the combined overlay update together.

**Layers:** independent Vegetation, Built-up and Water toggles, each with an opacity slider.
Keys `V`, `B`, `W`.

**Combined overlay:** shows all classes in one image and hides the individual layers.
Turning it off restores the individual layer visibility that was active before. Key `C`.
While the combined overlay is on, individual toggles do not show layers; turning a layer on exits combined mode first.

**Camera:**
- Right-drag: orbit
- Middle-drag: pan
- Scroll: zoom
- Reset view button, or key `R`

Drags and scrolls that start over the HUD do not move the camera.

**Glass HUD (Phase 5):** a frosted-glass interface over the model (backdrop blur, IBM Plex fonts).
- Left rail: year, data lens (`L`, `-` `=`), change view (`X`), class chips with opacity sliders (`V` `B` `W` `C`),
  style (`H`), labels (`N`), reset (`R`) and the relief slider.
- Right card, five tabs: Overview (class areas chart and statistics, legend), Change (flows between classes, change
  tour `F1`–`F3`), Water (NDWI), Accuracy (2025 metrics and caveats), About (methodology, limitations, terrain,
  camera). Each chart has an (i) expander with its source file and caveat.
- Bottom: timeline with transition (`T`) and wipe (`Y`), and a key hint that fades after the first input (`?` brings
  it back). `Tab` hides the HUD. Hovering the hologram shows the cell's classes in 2018 and 2025.
- Every number on screen traces to a source file: `pipeline/phase5/ui_provenance.py` checks the HUD's text dump
  (`AgentScripts/Phase5Ui.cs`) against `stats.json`, `change_counts.json`, `ward_bounds.json` and `tour_stops.json`.
  The Phase 1 dashboard was removed in 5.7 after this check passed. Review sheet:
  `reports/phase5_lookdev/p5_00_hud_review.jpg`.

**Terrain:** the 3D world (`UrbanLensWorld`) is built at load time from real data in `Assets/UrbanLens/Data/Phase2`:
Copernicus DEM terrain, Sentinel-2 true colour, Overture buildings and roads (1 Unity unit = 1 m). The exaggeration
slider rebuilds the terrain (x1 to x5).

**Presentation (Phase 3):** the model is shown as a tabletop miniature on an ebonised plinth in a studio, with
tilt-shift depth of field. The brass apron carries the nameplate, a true-north arrow and a 2 km scale bar.
Two render tiers: **Laptop** (integrated graphics, 1600×900 at about 32–44 fps) and **College** (strong GPU, 4K;
MSAA 4×, 8192 shadows, full-resolution SSAO). Press `F9` in Play Mode to switch. What to run on the college GPU:
`reports/college_session_checklist.md`. Before/after: `reports/phase3_lookdev/p3_00_baseline_vs_p3_final.jpg`.

**Data overlays (Phase 4):** the classification layers are drawn as a hologram sheet over the model, one cell per
10 m pixel.
- `H` cycles the style (glass, scan, pixel).
- `X` cycles the change view: off, all change 2018→2025, or interior-only change (away from class boundaries).
- `T` plays the year transition: a line sweeps across, and buildings and trees present in only one year rise or sink.
- `Y` toggles the comparison wipe (2018 west, 2025 east). Move the line with `[` `]` or a left-drag.
- `N` toggles the annotations: the ward boundary fence, plus callouts with the class areas and the documented
  Vaderahalli lake NDWI figures. They hide in close-ups.

The hologram and annotations cost about 1–2 fps on the laptop tier. Before/after:
`reports/phase4_lookdev/p4_00_p3_final_vs_p4_final.jpg`.

## Setup

**Requirements:** Unity 6000.3.29f1 (Universal Render Pipeline 17.3.0, Input System 1.20.1).

1. Open Unity Hub and add `urbanlens/unity/UrbanLens`.
2. Open `Assets/Scenes/SampleScene.unity`.
3. Press Play.

To regenerate the data, run the pipeline in `urbanlens/pipeline/`. Its requirements are listed in
the pipeline configuration. Google Earth Engine authentication is required for the export step.

## Demonstration

1. Open `SampleScene` and press Play. The glass HUD appears (rail left, card right) and the study area is centred.
2. Confirm the title reads "BBMP Ward 35 (Hemmigepura)" and the grid and bounding box are shown.
3. Click **2018**, then **2025**. The layers change and the year status line on the Overview tab updates.
4. Turn off Built-up and Water. Click **All classes**. The three individual layers give way to the combined overlay.
5. Click **All classes** again. The previous layer visibility returns.
6. Drag with the right mouse button to orbit, the middle button to pan, and scroll to zoom. Press **Reset view**.
7. Go through the card tabs. Check the statistics, the (i) source notes and the accuracy caveats.

## AR status

**Not implemented.** The project does not yet include AR Foundation or the ARCore XR plugin
(`Packages/manifest.json` contains neither). Implementing AR requires:

- Adding AR Foundation and the ARCore XR plugin with versions compatible with Unity 6000.3.29f1.
- Configuring the Android build target and XR plug-in management.
- A separate AR scene with an XR origin, an AR session and plane detection.
- Testing on a physical ARCore-supported Android device. Plane detection, placement and performance
  cannot be verified without one.

## Git

Unity generated folders (`Library/`, `Temp/`, `Obj/`, `Build/`, `Logs/`, `UserSettings/` and
Visual Studio/Rider project files) are listed in the repository `.gitignore`. If any were committed
earlier, remove them from the index without deleting local files:

```bash
git rm -r --cached urbanlens/unity/UrbanLens/Library urbanlens/unity/UrbanLens/Temp
```

## Future work

- AR mode with plane detection and study-area placement on Android.
- Independent ground-truth validation for 2018 and 2025.
- Continuous index visualisation, if continuous NDVI, NDBI and NDWI rasters are produced.
