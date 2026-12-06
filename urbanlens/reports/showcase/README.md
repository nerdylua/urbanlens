# UrbanLens showcase stills

Five 1920×1080 stills of the running app (College render tier, Unity Play Mode), taken 2026-12-06 with
`AgentScripts/Phase5Showcase.cs`, which sets only the camera, year, overlays and HUD tab.
The PNG originals are in `unity/UrbanLens/Screenshots/showcase/`, which is not in git.

| File | What it shows |
|---|---|
| `01_hero.jpg` | The ward as a tabletop diorama in a studio: Copernicus DEM terrain (×1.5 relief) with Sentinel-2 true colour, on a plinth with a brass nameplate. |
| `02_change.jpg` | The 2018 → 2025 change field over the whole ward, as the glass hologram. Magenta is vegetation → built-up, teal is built-up → vegetation. |
| `03_wipe.jpg` | The comparison wipe at tour stop B: 2018 west of the line, 2025 east. Buildings on cells that were not built-up in 2018 are absent on the 2018 side. |
| `04_street.jpg` | A street-scale close-up of the 3D buildings and roads (Overture Maps footprints) with tilt-shift. |
| `05_app.jpg` | The whole app: the glass HUD (rail, Change tab with the flow chart and exact counts, timeline) with the data lens pinned at tour stop A, showing the change cells only inside the lens. |

What is data and what is presentation (from the Limitations in the app):
- **Data:** the terrain, the satellite colour, the class and change cells, building footprints and road lines, and
  every number on the HUD (checked by `pipeline/phase5/ui_provenance.py`).
- **Derived from the classification, not dated observations:** which buildings and roads are hidden in 2018.
- **Illustrative:** building heights (GHSL 100 m neighbourhood averages), facades, rooftops, ground and road
  texture, trees, the studio and the tilt-shift blur.
- Change between two separately classified years is mostly at class boundaries (88.9 % of changed cells) and is not
  interpreted as verified expansion.
