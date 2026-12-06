# Phase 5.0 – Dashboard inventory (what the HUD must keep)

Snapshot of `Scripts/UI/DashboardController.cs` on 2026-12-06 (commit 1a18ee5). Every item below must survive the glass
HUD redesign, either on a main panel or in a tab or expander. The UI provenance check (5.7) uses this list.

Sources:
- `stats.json` = `Assets/UrbanLens/Data/stats.json`
- `change_counts.json` = `Assets/UrbanLens/Data/change_counts.json`
- `annotations.json` = `Assets/UrbanLens/Data/annotations.json`

## Header
| Item | Shown today | Source |
|---|---|---|
| Title | "UrbanLens: land-cover change" | fixed text |
| Study area | "BBMP Ward 35 (Hemmigepura), Bengaluru, Karnataka, India" | `stats.json` study_area |
| Grid line | "Grid 980 x 920 px at 10 m, EPSG:32643. Bounding box 9.80 km x 9.20 km. Scene units: 1 unit = 1 m." | `stats.json` bounds, crs |

## Year and comparison controls
| Item | Today | Source / binding |
|---|---|---|
| Year buttons 2018 / 2025, keys 1 and 2 | buttons | `StudyAreaManager.SetYear` |
| Year status | e.g. "Showing 2025 classification. Classes at 2018 and 2025 are separate models; see Accuracy." | runtime |
| Transition key hint and caveat | "T = switch year with the transition"; "only two years were observed, so the sweep is a visual blend, not intermediate data" | fixed text (must stay visible while a transition runs) |
| Wipe | "Y = wipe on/off. Drag with the left mouse button, or hold [ and ]"; west = 2018, east = 2025 | `YearFront` |

## Layers
| Item | Today | Source / binding |
|---|---|---|
| Vegetation, Built-up, Water toggles and opacity sliders | toggles + sliders, keys V, B, W | `StudyAreaManager.SetLayerVisible`, opacity |
| Combined overlay | toggle, key C | `SetCombinedVisible` |
| Hologram style | key H (glass, scan, pixel) | `HologramField.SetStyle` |
| Legend | Vegetation (0.18, 0.80, 0.44), Built-up (0.91, 0.30, 0.24), Water (0.20, 0.60, 0.86), each "(classifier mask)" | fixed colours |
| Legend note | "Transparent areas: outside the study mask. Masks are classification-derived, not continuous NDVI/NDBI/NDWI." | fixed text |

## Change view
| Item | Today | Source |
|---|---|---|
| Off / All change / Interior only, key X | buttons | `SetChangeView` |
| Vegetation → built-up | 49,754 cells (6,656 interior), magenta | `change_counts.json` |
| Built-up → vegetation | 12,283 cells (151 interior), teal | `change_counts.json` |
| Other change involving water | 2,639 cells, "not quantified; water change is reported from NDWI" | `change_counts.json` |
| Caveat | 57,502 of 64,676 changed cells (88.9 %) are boundary-adjacent (probable classifier noise, drawn dimmed and hatched); "Interior only" shows the 7,174 cells away from any boundary; 2018 accuracy unverified; causes not attributed | `change_counts.json` |
| Annotations key N | ward fence and callouts | `Annotations.Visible` |

## Area statistics (classifier, hectares)
| Class | 2018 | 2025 | Change | Source |
|---|---|---|---|---|
| Vegetation | 2,309.15 | 1,932.42 | −376.73 ha (−16.3 %) | `stats.json` areas_ha |
| Built-up | 927.68 | 1,303.92 | +376.24 ha (+40.6 %) | `stats.json` areas_ha |
| Water (classifier) | 53.91 | 54.40 | +0.49 ha (+0.9 %) | `stats.json` areas_ha |

- Classified pixels: 2018 329,074, 2025 329,074. Source: `stats.json` pixel_counts.
- Note: "Change between classifications is not interpreted as verified expansion."

The change and percentage columns are computed in the UI from the two areas, with the current rounding (F2 and F1).

## Surface water (NDWI, canonical change measure)
- NDWI > 0.3 mask: 2018 13.40 ha, 2025 7.73 ha. Net change −5.67 ha (−42.3 %).
- Source: `stats.json` ndwi_water_ha.
- Note: classifier water and NDWI water are different measurements; change is reported from NDWI.

## Accuracy and validation
| Item | Value | Source |
|---|---|---|
| 2025 framing | "vs ESA WorldCover 2021: cross-year validation, not independent accuracy" | fixed text |
| Overall accuracy 2025 | 81.25 % | `stats.json` accuracy_2025 |
| Macro F1 2025 | 0.7565 (shown with 3 decimals) | `stats.json` |
| F1 by class | Vegetation 0.839, Built-up 0.783, Water 0.648 | `stats.json` per_class |
| Water precision / recall | 0.489 / 0.960 | `stats.json` per_class.Water |
| 2018 | UNVERIFIED. Agreement with the Dynamic World 2018 proxy is 58.10 % (macro F1 0.528). "Proxy agreement is not accuracy." | `stats.json` accuracy_2018 |

The precision, recall and test counts per class (`n_test`) are in `stats.json` but not shown today. They are candidates for the accuracy chart.

## Methodology (fixed text, keep unabridged)
- Source: Sentinel-2 L2A, dry-season composites, cloud-masked.
- Indices: NDVI, NDBI, NDWI.
- Supervised classifier with per-class masks.
- Reference labels: WorldCover 2021.
- Details are in the pipeline.

## Limitations (fixed text, keep unabridged; 8 bullets)
1. 2025 accuracy is cross-year validation.
2. 2018 is unverified (58.1 % is proxy agreement).
3. 88.9 % of changed pixels are at boundaries; no claim of verified expansion.
4. Causes are not attributed.
5. Water precision is 0.489.
6. Terrain is the GLO-30 DSM, exaggerated.
7. Buildings are Overture footprints with illustrative heights. 2018 hiding is derived from the classification.
8. Presentation detail is illustrative; colour comes only from Sentinel-2; the scale bar and north arrow are true.

**Add in Phase 5 (9th bullet, 5.0b shipped):** roads are current Overture data; stretches on cells that were not
built-up in 2018 and are built-up in 2025 are hidden in 2018 (47.7 of 1,589.9 km), by the same classification rule as
buildings. Source: the runtime log of `RoadNetwork` (`LastNewM`, `LastTotalM`).

## Terrain and camera
| Item | Today | Source |
|---|---|---|
| Exaggeration slider ×1–×5 | slider | `UrbanLensWorld.SetExaggeration` |
| Terrain note | "Copernicus GLO-30 DEM, 735 to 942 m a.s.l. Vertical exaggeration x1.5." | runtime (`GeoTerrain`) |
| Camera help | right-drag orbit, middle-drag pan, scroll zoom; Reset view button and R | `OrbitCamera` |

## Not in the dashboard, but on screen (keep)
- Year-front caption while the transition or wipe is active (OnGUI in `YearFront`).
- In-world callouts: class areas (from `stats.json` at runtime) and the Vaderahalli lake (`annotations.json`).
- Tier toggle F9 (in the HUD key strip since 5.3).
- Change tour (5.0b): F1–F3 stops, Esc leaves; caption with each stop's counts from `tour_stops.json`.
- Data lens (5.0c): L, - and =, click to pin.

## Where each item lives in the HUD (5.3 first build)
- Rail: year, data lens, change view, class chips (V B W C), style (H), labels (N), reset (R), relief slider.
- Card: Overview (header, grid line, area statistics, legend, year status), Change (change legend, boundary caveat, change status, tour), Water (NDWI), Accuracy, About (methodology, limitations, terrain note, camera help).
- Timeline: 2018 and 2025, transition (T), wipe (Y), no-intermediate-data caption. Key strip: every key, including F9 (quality tier). (F10, the old dashboard, was removed in 5.7.)

## 5.7 result
- `pipeline/phase5/ui_provenance.py` passes: every number on the HUD traces to a source value, a listed derivation or a
  listed runtime value, and every sentence of the dashboard (frozen in `pipeline/phase5/dashboard_texts.json`) is on
  the HUD or in the reworded list.
- Two inventory items had been dropped in the 5.3 build and are back: the per-class opacity sliders (rail, under each
  class chip) and the 9th limitation on roads (About tab).
- `DashboardController` was then removed; its text builders live on in `Scripts/UI/HudText.cs`.
