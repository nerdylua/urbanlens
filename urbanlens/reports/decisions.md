# UrbanLens – Design & Method Decision Log

Every decision that affects methodology, data sources, boundaries, or parameters is recorded here.
Format: `## YYYY-MM-DD – <topic>` with rationale, alternatives considered, and risk notes.

---

## 2026-12-05 – Phase 3 review (3.10): what is data and what is illustrative

Phase 3 changed presentation only. No analysis result, mask, statistic or accuracy figure was changed.
The before/after sheet is `reports/phase3_lookdev/p3_00_baseline_vs_p3_final.jpg`. The terrain map check is unchanged from 3.2: ΔE76 3.58, chroma 1.035, hue −4.1°.

| Element | Data (observed or derived) | Illustrative (presentation only) | Entry |
|---|---|---|---|
| Ground colour | Sentinel-2 L2A true colour, per year | luminance-only detail texture near the camera (mean 1, fades with distance) | 3.4 |
| Terrain | Copernicus GLO-30 DSM | vertical exaggeration (slider; dashboard shows the value) | Phase 2 |
| Buildings | Overture footprints; GHSL neighbourhood heights; 2018 hiding rule from the classification | facades, palette, windows, parapets, stair rooms, water tanks, roof sheets | 3.3 |
| Roads and rail | Overture/OSM centrelines and classes | nominal widths, asphalt shades, markings, kerbs, ballast and sleepers | 3.5 |
| Trees | density per 10 m pixel from NDVI, per year | position within the pixel, species mix (Jacaranda / island tree / coconut palm), scale, wind | Phase 2, 3.6 |
| Shrubs | density from NDVI (scrub band), per year | the model (clumped Poly Haven shrub_04), size, position within the pixel | 3.6 |
| Water | extent from the project's water class, per year; level from the DEM; colour from Sentinel-2 | ripples (exaggerated wavelength), reflections | 3.7 |
| Plinth and walls | — | ebonised base; cut-section geology (generic Bengaluru profile, exaggerated) | 3.8 |
| Map furniture | scale bar (true length); north arrow (true north, 0.56° from grid); nameplate text | brass and engraving styling | 3.8 |
| Setting | — | studio HDRI, table, lighting, grading, tilt-shift depth of field | 3.1–3.2 |

- **Assets and licences:** every third-party asset is CC0, CC-BY 4.0 (one coconut palm, credited) or SIL OFL (fonts baked into textures). They are listed in `Assets/ThirdParty/CREDITS.md`.
- **Render tiers:** Laptop meets the plan's frame-rate targets (3.9). College settings are ready; the 4K captures and the cinematic are pending the college GPU session (`reports/college_session_checklist.md`).
- **Open items, for later phases:**
  - Tabletop props were skipped (optional).
  - No SSR or planar water reflections.
  - Island-tree impostor mirroring at the LOD switch was not checked in close-up.
  - Overlays (holographic layers) were kept off during Phase 3 lookdev and need a pass against the new look.
- **Dashboard and README:** both now carry a limitation line stating that the presentation detail is illustrative, and which parts are data.

## 2026-12-05 – Phase 3.9: performance and render tiers (no change to data or colours)

- **Profiling (Laptop tier, Iris Xe, 1600×900):** each feature was switched on and off around S1–S3, interleaving runs because run-to-run variance is about ±4 fps.
  - Main-light shadows and buildings dominated.
  - At overview distances the shadow range covered the whole 10 km board, so the 0.7M-triangle far-LOD buildings were drawn into all 4 cascades.
  - Tilt-shift DOF, SSAO and water cost ≤ 1–3 fps each.
- **Laptop tier changes:**
  - 2 shadow cascades instead of 4.
  - Shadow range 1.4 × the camera distance instead of 3.2 × (`ShadowRangeController`, per tier).
  - At S1 that still covers about 15 km. The shadows of buildings several km away were sub-pixel anyway; the before/after sheet shows no visible difference.
- **Result:** S1–S6 run at 35/36/44/32/39/34 fps (were 26/24/37/24/31/24). The plan's targets are met (S1/S2 ≥ 30, S3 ≥ 24).
- **College tier (unchanged from 3.0, confirmed):**
  - MSAA 4×, 8192 shadows with 4 cascades at 3.2 × range, full-res SSAO, 64-sample tilt-shift DOF, tree LODs at 260/700 m with mid-LOD shadows.
  - A 4K shot entry point was added (`Lookdev.ShootAt`).
  - On the laptop it renders correctly but slowly (19 fps on S3, 5 fps on S4), so final 4K captures and the cinematic happen in the college session (`reports/college_session_checklist.md`).
- **Not done:** no reflection upgrade for water on the College tier (see 3.7); URP 17 has no built-in SSR, and planar reflection was judged not worth it for small lakes seen at oblique angles.
- **Integrity:** map check unchanged: ΔE76 3.58, chroma 1.035, hue −4.1°.

## 2026-12-05 – Phase 3.8: plinth, cut-section strata and cartographic furniture (display only)

- **Plinth (presentation only, `DioramaPlinth.cs`):** an ebonised-wood base 120 m high (Poly Haven `wood_table_001`, darkened to 12% linear), extending 160 m beyond the model on the W/E/N sides and 900 m as an apron on the south (front) side.
  - It has a 25 m chamfered top edge and a shadow-line foot.
  - The model's skirt now goes 340 m below the lowest terrain (was 150 m), so about 220 m or more of cut-section wall shows above the plinth.
  - The table moved down with it. Camera shots are unaffected (they follow the terrain).
- **Cut-section walls are ILLUSTRATIVE geology** (`UrbanLens/Strata`): a generic Bengaluru profile, not borehole or survey data.
  - Layers from the top: topsoil (to 8 m), red lateritic soil with pale mottles (to 55 m), saprolite / weathered gneiss with relict banding (to 125 m), then banded and jointed Peninsular Gneiss bedrock.
  - Thicknesses are exaggerated about 5–10× so the layers read at model scale; real red soil and saprolite on the Bengaluru plateau are a few metres to a few tens of metres thick.
  - Layer depths follow the terrain surface along each wall, with wavy boundaries.
- **Cartographic furniture is DATA-TRUE** (brass inlays on the apron, baked by `pipeline/phase3/prep_plinth.py`):
  - Scale bar: 2,000 m at true length in 500 m segments, labelled "horizontal, true". The horizontal scale is never exaggerated (1 unit = 1 m). Vertical relief is exaggerated, and the dashboard reports by how much.
  - North arrow: points to TRUE north, which is 0.56° west of the UTM 43N grid north (+z) at the ward centre (77.507 E, 12.882 N; meridian convergence computed with pyproj).
  - Nameplate: "BBMP Ward 35 · Hemmigepura / Bengaluru · Karnataka", plus the data line "Land cover 2018–2025 · Sentinel-2 L2A · Copernicus DEM GLO-30 · UTM 43N".
  - Fonts: Cinzel and IBM Plex Sans (SIL OFL 1.1).
- **Not done (optional in the plan):** tabletop props (pencil, ruler, rolled map), left out to keep the hero framing clean.
- **Integrity:** the plinth and walls are outside the terrain map check, which is unchanged: ΔE76 3.58, chroma 1.035, hue −4.1°.
- **Performance:** 26/24/37/24/31/24 fps for S1–S6, within run-to-run variance of 3.7 (the plinth is 2 meshes and about 100 triangles).

## 2026-12-05 – Phase 3.7: water surfaces (display only; extent and colour are data)

- **Extent is the project's own water class** (`unity_inputs/water_<year>.png`, NDWI > 0.3), switched with the 2018/2025 toggle. It keeps the classification's caveats, for example the flooded quarry is real water, not a lake.
  - Bodies under 6 pixels (600 m²) get no surface (299 / 311 pixels in 2018 / 2025). They keep the ground's Sentinel-2 colour.
  - Result: 45 bodies in 2018 and 60 in 2025 (`water_meta.json`).
- **Level** (`pipeline/phase3/prepare_water.py`): the 60th percentile of the Copernicus DEM over each body, exaggerated like the terrain, plus 0.2 m.
  - The DSM is not perfectly flat over lakes (2–10 m of relief). p90 would leave the surface hovering above low shores; at p60 a few DEM bumps poke through, and they are already water-coloured ground.
  - Surface cells are the body dilated by one 10 m pixel. The blurred class mask times a 0.6 m depth fade gives the soft shoreline.
- **Colour is not invented:** the body colour is the Sentinel-2 pixel under the surface, lit with a flat normal exactly like the ground, so the observed turbid green of the lakes is kept.
  - The shader adds only the optics: reflection of the studio environment and the sun (smoothness 0.93, Fresnel) from rippled normals.
  - The ripples don't shade the body colour; a first version did, and read as dark streaks.
  - Measured on the S5 lake, the colour is within about 5 levels of the plain ground (slightly brighter, from the sheen).
- **Ripples are ILLUSTRATIVE:** drifting gradient noise, 24 m wavelength, 0.05 slope. That is exaggerated for the miniature scale, like the ground detail tiles: real 2–4 m ripples vanish at S5's distance, which leaves a flat dull surface. Each octave fades out by pixel footprint (no aliasing).
- **Reflections:** environment (HDRI) reflections on all tiers. Planar reflection and SSR are skipped: URP 17 has no built-in SSR, and planar reflection costs too much on the laptop target. This is revisited in 3.9 for the College tier.
- **Performance:** in a same-session A/B, water costs roughly 0–4 fps (with water 24–36, without 24–40, S1–S6). The lookdev run is 27/26/38/26/32/25 fps, and run-to-run variance on the laptop is about ±4 fps.
- **Integrity:** the map check (terrain only) is unchanged: ΔE76 3.58, chroma 1.035, hue −4.1°.

## 2026-12-05 – Phase 3.6: trees, species mix, wind and ground cover (display only, illustrative)

- **Positions and density are still data:** tree positions come from Phase 2 `trees.bytes` (NDVI-driven, unchanged). The new ground cover (`shrubs.bytes`, `pipeline/phase3/prepare_shrubs.py`) uses the same 2018/2025 Sentinel-2 NDVI.
  - Ground-cover rule: expected clumps per 10 m pixel = 1.6 × clamp((NDVI − 0.30) / 0.15, 0, 1), with up to 2 clumps per pixel and the same year-stability rule as the trees (|ΔNDVI| > 0.15).
  - That gives 666,816 clumps. They are drawn only within 450 m of the camera, as impostor cards that cast shadows.
- **Species are ILLUSTRATIVE.** The data cannot tell species apart. Each tree gets a stable pick from a hash of its position: Jacaranda 50%, broadleaf island tree 35% (Poly Haven `island_tree_01`, CC0), coconut palm 15% (Sketchfab, 00amza, CC-BY 4.0). The shares are an aesthetic choice for a Bengaluru look, not a survey.
- **Game LODs from Blender** (`pipeline/phase3/blender_tree_lods.py`):
  - Each kept leaf island becomes one textured quad in its own plane (PCA), scaled up to keep canopy coverage.
  - Branches and trunk are decimated separately.
  - Island tree: LOD_A 21k faces, LOD_B 6k faces. The palm is used as-is (320 faces, scaled to 16 m).
- **Impostors (all species and the shrub clump) re-baked:**
  - Unlit base colour plus world normals, three orthographic views (`prep_impostor.py`). Normals are stored in each card's frame, and a horizontal top card makes trees readable from above.
  - Impostor materials get a 0.62 grey tint (0.58 for shrubs), because the unlit bake has no canopy self-shadowing; without it, far trees read as yellow-green blobs.
  - The palm's top view is synthetic (`palm_top_view.py`, 14 radial fronds from the front-view crown), because its fronds are vertical cards and a real top render is empty.
- **Ground-cover model:** nine Poly Haven `shrub_04` plants (CC0, about 25 cm each), clumped and scaled to 1.4 m × 0.6–1.25 to stand in for dry-season scrub (lantana-like). The size is illustrative.
- **Wind (illustrative motion, `UrbanLens/Foliage`):** whole-tree sway of 0.25 m at the crown plus 4 cm leaf flutter, phased per instance. Shrubs get 4 cm / 1 cm. It applies to the shadow and depth passes too, so shadows move with the trees.
- **Performance:** cheaper impostors raised the lookdev frame rate (tilt-shift on) from 22/22/34/19/23/20 to 32/32/44/35/34/31 fps for S1–S6.
- **Integrity:** trees and shrubs are excluded from the terrain map check. The check is unchanged: ΔE76 3.58, chroma 1.035, hue −4.1°.

## 2026-12-05 – Phase 3.5: roads and rail (display only, illustrative surface detail)

- **Geometry is data:** road and rail centrelines are Overture/OSM. Widths are still the nominal class widths from Phase 2 (`prepare_vectors.py ROAD_WIDTH`), not surveyed.
- **Draping:** ribbons now follow the rendered terrain mesh exactly (`GeoTerrain.SurfaceHeightAt`, 10 m step) and sit 0.15 m above it (rail 0.35 m), instead of 0.6–0.9 m above the bilinear DEM.
  - At junctions, major classes sit 8 cm higher and tracks/paths 6 cm lower, so overlaps resolve by class.
  - A depth offset in every road pass stops terrain z-fighting at distance (it was visible as beige wedges on the S5 motorway).
- **Surface (`UrbanLens/Road` shader), all illustrative:**
  - Asphalt shade per class: major roads darker and newer, minor roads lighter and older.
  - Tracks, footways and paths are drawn as compacted earth.
  - Every road has dusty shoulders.
  - Motorway to secondary roads (≥ 8 m wide) get worn white edge lines and 3 m / 4.5 m centre dashes. These are not observed lane markings.
  - Kerbs on motorway to secondary roads are black-and-yellow, Bengaluru style.
  - Asphalt grain uses the luminance of Poly Haven `aerial_asphalt_01` (CC0).
- **Rail:** a ballast bed with sloped shoulders, sleepers every 0.65 m and two rails at the Indian broad gauge of 1.676 m. One track per Overture rail segment. No rolling stock (the plan listed it as optional; skipped to avoid distraction).
- **Triangle budget:** kerb skirts only on major roads, 10 m sampling. Roads are about 0.42M triangles (a 6 m step with skirts everywhere was 1.7M and cost about 5 fps).
- **S4 bright patch (not a bug):** the bright blur on the soil in S4 is real. The Sentinel-2 image has white rooftops or paving there (117 pixels above 200 within 150 m), and it is kept as data.
- **Integrity:** roads are excluded from the terrain map check. The check is unchanged: ΔE76 3.58, chroma 1.035, hue −4.1°.

## 2026-12-05 – Phase 3.4: ground detail (display only, luminance-only texture)

- **Colour source unchanged:** the terrain colour is still only the Sentinel-2 true-colour composite (the existing 2× Lanczos display upsample from Phase 2). The new `UrbanLens/Ground` shader multiplies it by a greyscale detail value with mean 1. Hue and mean brightness come from the satellite; only small-scale grain and relief are added.
- **Detail chosen by real classes:** `ground_mask_<year>.png` packs the project's own classification masks (R built-up, G vegetation, B water; 0.8-pixel blur for soft edges). They switch with the 2018/2025 toggle.
  - vegetation (and slopes steeper than ~10°) → `aerial_grass_rock`
  - built-up → `gravel_concrete`
  - everything else → `dirt_aerial_02` (bare soil)
  - water → no detail
- **Illustrative scale:** the detail textures are tiled at 40 / 50 / 24 m, larger than their real 15 / 20 / 2 m. That is a deliberate miniature exaggeration so detail reads in the sub-10 m band Sentinel-2 cannot resolve. It is display texture, not observed ground cover.
- **Distance fade:** detail fades out by pixel footprint (full below tile/40 m per pixel, none above tile/10). Overview shots and the S6 map check show the unmodified satellite image.
- **Integrity:** the map check is unchanged: ΔE76 3.58, chroma ratio 1.035, hue −4.1°.
- **Built by:** `pipeline/phase3/prep_ground.py` and `AgentScripts/Phase3Ground.cs` (args 40, 50, 24, 0.9, 0.8).

## 2026-12-05 – Phase 3.3: building facades and rooftops (display only, illustrative detail)

Footprints, positions and heights are unchanged from Phase 2 (Overture/OSM/Google/Microsoft footprints, GHSL heights). Everything below is **illustrative surface detail**, not measured data:

- **Facade colour:** each building picks one of 16 colours from `Textures/Buildings/facade_palette.png`, keyed by a hash of its footprint. The colours are a generic Bengaluru painted-plaster range, desaturated 30%, scaled ×0.92 and capped at 0.82 linear so no wall clips under the studio light. They are not observed colours.
- **Windows, slab bands and storeys:** procedural, with a 3.2 m storey height and windows centred on each wall edge (3.1 m spacing, 2.4 m above 30 m). 30% of ground floors get rolling shutters. The count is implied by height, not observed.
- **Rooftops** (roofs ≥ 35 m² only): a 0.9 m parapet; stair rooms on 65% of buildings with ≥ 2 floors; black water tanks, placed by hash. Corrugated-sheet roofs on 35% of roofs under 5 m. All illustrative of local building typology.
- **Weathering:** rain streaks and ground-level dirt in the shader.
- **Textures:** Poly Haven `beige_wall_001` (plaster detail and normal) and `concrete_floor_worn_001` (roof), both CC0. See `CREDITS.md`.
- **Performance:** each 12×12 chunk has a LODGroup. Detailed geometry draws above 35% of screen height; a plain extrusion (no rooftop props, no parapet) draws below it. Facade detail fades with pixel footprint so windows don't alias at overview distances.
- **Approval:** the user approved the facade palette as shown in `p3_08_bld` (check-in 2).
- **Integrity:** the map check (terrain only, S6) is unchanged: ΔE76 3.58, chroma ratio 1.035, hue −4.1°. Buildings sit on top of the imagery and are excluded from the check by design.

## 2026-12-05 – Phase 3.0–3.2: presentation environment, lighting, grading and miniature optics (display only)

**Scope:** presentation of the 3D model only. No data layer, statistic or classification changes.
Plan: `reports/phase3_plan.md`. Lookdev sheets: `reports/phase3_lookdev/`.

**Environment (user choice at check-in 1: "A, warm studio"):** the model stands on a wooden table in a studio,
lit by a Poly Haven HDRI (`brown_photostudio_02`, CC0), with the wood texture `wood_table_001` (CC0). Gallery-pedestal
and outdoor presets remain available. The HDRIs are rotated so their key light comes from the north-west, matching
the directional light (`pipeline/phase3/prep_hdri.py`). The table, room and light direction are staging, not data.

**Optics:** a depth-based miniature depth of field (`TiltShiftDOF.shader`) blurs what is nearer or farther than
the orbit focus point. It is an optical effect only; it is switched off for the map check below and can be
switched off in the app.

**Grading and integrity check:** Neutral tonemapping, exposure −0.8, contrast +10, saturation −5, white balance 0,
and a near-white key light. Building albedo set to 0.70/0.68/0.64 (painted plaster), in place of pure white, which clipped.
These values were chosen with an objective test (`pipeline/phase3/map_check.py`):
- Setup: the top-down shot is rendered with only the satellite-textured terrain, then warped back onto the 10 m grid.
- Comparison: against the Sentinel-2 2025 true-colour image in CIELAB, on 200 m blocks.
- First warm grade: chroma ratio 1.49 (ground ~50% more saturated than the satellite image). Rejected.
- Adopted grade: median ΔE76 3.6, chroma ratio 1.035, median hue shift −4.1°, median lightness +2.6.
- Pass criteria: |hue shift| ≤ 6° and chroma ratio 0.85–1.20.
- The check is to be re-run after every later look change (ground detail in 3.4 especially).

**Performance tiers:** a Laptop and a College quality level (URP assets in `Assets/Settings/Tiers`).
- On Laptop, tree mesh LODs are drawn to 110 m / 320 m, and only near trees cast shadows. This took the tree close-up from 3.8 to ~25–30 fps.
- College draws them to 260 m / 700 m, with an 8k shadow map and 4×MSAA.

---

## 2026-12-04 – Phase 2 visualisation base: real terrain, imagery, buildings and roads (display layers only)

**Scope:** These layers are for the 3D visualisation only. None of them changes the classification, the
area statistics or the accuracy figures, which still come from the Phase 1-3 GEE pipeline.
Scripts: `pipeline/phase2/` (`fetch_dem.py`, `fetch_s2_rgb.py`, `fetch_s2_ndvi.py`, `prepare_vectors.py`, `prepare_trees.py`). All outputs are
resampled onto the classification grid (EPSG:32643, 10 m, 980 x 920, `ward_bounds.json`).

**Terrain:** Copernicus DEM GLO-30 (tile N12 E077, AWS Open Data), bilinear 30 m -> 10 m. Range 735.2-941.5 m
a.s.l., mean 821.9 m (consistent with the earlier `stage1_terrain.py` range of 736-940 m).
- Limitation: GLO-30 is a **surface** model (DSM). Heights include buildings and tree canopy at 30 m; it is not a bare-earth DTM.
- Displayed with a vertical exaggeration (default x1.5), stated in the dashboard.
- This supersedes the README note "no verified elevation data is included".

**Ground imagery:** Sentinel-2 L2A true colour ("visual"/TCI, 10 m) from Element 84 Earth Search, same Jan-Mar
window as the classification. Per-pixel median of the 6 clearest scenes per year (2018: 2018-01-29 ... 03-20,
cloud cover 0.0-0.96%; 2025: 6 scenes with 0.0% cloud). Display texture only; it is not the surface-reflectance
composite used for classification. Upsampled x2 (Lanczos) for close-up display.

**Buildings:** Overture Maps buildings theme (65,632 footprints kept in the bounding box, 2,138 dropped as
< 8 m² or invalid; 17,984 with centroid inside Ward 35). Sources: OpenStreetMap 37,136, Google Open Buildings
23,623, Microsoft ML Buildings 7,011.
- **Heights are illustrative per building.** Only 235 footprints carry a real height or floor count (Overture).
  The rest use GHSL GHS-BUILT-H ANBH (epoch 2018, 100 m average net building height, JRC), varied +/-25% per
  building by a deterministic hash and rounded to 3.2 m storeys (64,302 footprints); 1,095 with no GHSL value
  default to one storey. The source code of each height is stored per building.
- **2018 view:** a building inside the ward is shown in 2018 only if its centroid (or a 3x3 neighbour) is a
  Built-up pixel in this project's 2018 classification. 2,028 in-ward buildings are hidden in 2018. This is
  derived from the classifier (2018 accuracy unverified, change boundary-dominated). It is not a dated
  observation of construction and must not be presented as one. Buildings outside the ward are always shown as context.
- Alternative for later: Google Open Buildings 2.5D Temporal (per-year presence and height, 2016-2023) via Earth
  Engine would give observed heights and dates; it needs the project's GEE authentication.

**Roads:** Overture transportation segments (OpenStreetMap), 21,074 pieces after clipping. Ribbon widths are
nominal per road class, not surveyed.

**Trees (illustrative placement, NDVI-driven density):** `fetch_s2_ndvi.py` computes a per-pixel median NDVI
(B04/B08, same scenes as the ground imagery) for each year. `prepare_trees.py` gives each 10 m pixel a tree
probability p = 0.45 x clamp((NDVI - 0.50) / 0.22, 0, 1), with one shared random number per pixel across years.
Both years use the mean NDVI unless |NDVI2025 - NDVI2018| > 0.15, so small seasonal or scene-mix differences are
not shown as tree loss or gain. Result: 42,682 display trees (24,602 in both years, 11,102 only in 2018, 6,978
only in 2025). Position inside the pixel, size and rotation are random (seed 35). Every tree uses the same CC0
model (Poly Haven "Jacaranda Tree"); species is not known. This is not a tree inventory.
- An excess-green index on the true-colour image was tried first and rejected: it picked up green fields, not canopy.

**Camera:** the orbit focus now follows the terrain height and the camera is kept above the ground, so close-up
views do not clip into hills. Display only.

**Licences/attribution:** listed in `unity/UrbanLens/Assets/ThirdParty/CREDITS.md`.

---
## 2026-11-10 – Sentinel-2 dry-season composite & indices configuration (Phase 1 Step 2 — APPROVED WITH LIMITATIONS)

**Formal Approval & Phase 1 Limitations:**
1. **2018 Scene Count:** The exact scene count used in the 2018 dry-season collection is **7 scenes** (<20% cloud filter). Per-pixel SCL masking leaves 6–7 valid observations per pixel (e.g. 6 valid observations at the Vaderahalli water pixel due to SCL cloud-shadow filtering on 2018-01-09). The 2018-03-10 scene was audited and confirmed non-defective (standard L2A pass, S2A, 12.8% cloudy pixels).
2. **Water Threshold Sensitivity Note:** `NDWI > 0.3` is adopted as the canonical project default. Sensitivity analysis across the ward:
   - `NDWI > 0.2`: 2018 = 18.52 ha, 2025 = 17.19 ha ($\Delta = -1.33\text{ ha}$)
   - `NDWI > 0.3` (default): 2018 = 13.40 ha, 2025 = 7.73 ha ($\Delta = -5.67\text{ ha}$, $-42.3\%$)
   - `NDWI > 0.4`: 2018 = 9.59 ha, 2025 = 1.44 ha ($\Delta = -8.15\text{ ha}$)
3. **Zero-NIR Explanation Status:** Near-zero NIR surface reflectance over deep water is recorded as a **consistent-with-data explanation** supported by optical limnology principles and Sen2Cor bottom-clipping, not as a laboratory-proven causal proof in the absence of in-situ sampling.

**Study Area Name:**
- Defined explicitly as: **"BBMP Ward 35 (Hemmigepura), which contains Pattanagere"**
- Canonical file: `data/study_area/study_area.geojson`

**Delimitation Status & Methodological Limitation:**
- **Ward Set Status:** The 243-ward dataset represents the **draft delimitation** notified in July 2022 (UDD 66 BBS 2022 / KGIS). 
- **Limitation Note for Viva:** The 243-ward framework faced legal challenges and was subsequently revised towards a 225-ward structure in late 2023. It is utilized here because it is the most detailed, publicly accessible open GIS municipal dataset containing the verified Pattanagere centroid. Ward 35 (~32.91 km²) is significantly larger than the Pattanagere locality itself; results represent the enclosing administrative ward.

**Composite & Processing Parameters:**
- **Satellite Collection:** `COPERNICUS/S2_SR_HARMONIZED` (Sentinel-2 L2A Surface Reflectance, baseline harmonized).
- **Scene Cloud Threshold:** `CLOUDY_PIXEL_PERCENTAGE < 20`.
- **Pixel-level Cloud Masking:** Scene Classification Layer (`SCL`) band. Classes masked: 3 (cloud shadows), 8 (medium cloud probability), 9 (high cloud probability), 10 (thin cirrus), 11 (snow/ice).
- **Seasonal Window:** Dry season: **January 1 to March 31** for both 2018 and 2025.
- **Aggregation:** Pixel-wise median composite.
- **Indices Computed:**
  - `NDVI = (B8 - B4) / (B8 + B4)`
  - `NDBI = (B11 - B8) / (B11 + B8)`
  - `NDWI = (B3 - B8) / (B3 + B8)`
- **Export Specifications:**
  - Format: GeoTIFF
  - Destination: `data/processed/`
  - Projected CRS: **`EPSG:32643`** (WGS 84 / UTM Zone 43N)
  - Native Resolution: **10 metres**

**Execution & Export Results (Executed 2026-11-10):**
- **GEE Project:** `psychic-droplet-419414`
- **Scene Filter Results:**
  - 2018 Dry Season (Jan–Mar): **7 cloud-filtered scenes** (<20% cloudy pixel percentage)
  - 2025 Dry Season (Jan–Mar): **14 cloud-filtered scenes** (<20% cloudy pixel percentage)
- **Exported Rasters:**
  - `data/processed/ndvi_2018.tif` & `ndvi_2025.tif`
  - `data/processed/ndbi_2018.tif` & `ndbi_2025.tif`
  - `data/processed/ndwi_2018.tif` & `ndwi_2025.tif`
- **Computed Raster Metrics:**
  - **NDVI 2018:** Min: -1.000 | Max: 0.897 | Mean: **0.363** | Std: 0.179 (Valid pixels: 331,611)
  - **NDVI 2025:** Min: -0.364 | Max: 0.886 | Mean: **0.356** | Std: 0.175 (Valid pixels: 331,610)
  - **NDBI 2018:** Min: -0.535 | Max: 1.000 | Mean: **0.064** | Std: 0.106
  - **NDBI 2025:** Min: -0.710 | Max: 0.721 | Mean: **0.058** | Std: 0.100
  - **NDWI 2018:** Min: -0.818 | Max: 1.000 | Mean: **-0.448** | Std: 0.161
  - **NDWI 2025:** Min: -0.793 | Max: 0.564 | Mean: **-0.414** | Std: 0.158
- **Verification:** All rasters confirmed in `EPSG:32643`, 10m grid, bounding box strictly aligned with Ward 35. QGIS check preview saved to `reports/qgis_check_preview.png`.

**Detailed Statistical & Physical Verification (Audited 2026-11-10):**
1. **Extreme Pixel Analysis (-1.000 NDVI and +1.000 NDBI):**
   - NDVI 2018: 365 pixels (0.1101%) < -0.5; 0 pixels > 0.9; exactly 30 pixels (0.0090%) == -1.000.
   - NDVI 2025: 0 pixels < -0.5; 0 pixels > 0.9; 0 pixels == -1.000.
   - NDBI 2018: 30 pixels == +1.000 (identical coordinates to the -1.000 NDVI pixels).
   - NDBI 2025: 0 pixels == +1.000.
   - **Physical Property of Water & Impact:** Recorded that these values are an inherent **physical property of water**, caused by near-zero surface reflectance in the Near-Infrared band (`B8 = 0`) over deep clear water (where `B4 = 84` and `B11 = 94`). Under normalized difference formulas, zero NIR produces mathematical limits: $(0 - B4)/(0 + B4) = -1.000$ and $(B11 - 0)/(B11 + 0) = +1.000$. With a minute spatial share of **0.11%** (and exact -1.000 at 0.009%), these physical water pixels do not distort the overall distribution, terrestrial statistics, or subsequent classification.
   - **B8 (NIR) Zero-DN Audit Across Full Ward (Audited 2026-11-10):**
     - **2018 Composite:** Across the 329,074 pixels strictly inside Ward 35, exactly **19 pixels** (0.00577%) have $B_8 == 0\text{ DN}$.
       - Water pixels ($\text{NDWI} > 0.3$) with $B_8 == 0$: **19 pixels** (100% of all zeros).
       - Non-water pixels ($\text{NDWI} \le 0.3$) with $B_8 == 0$: **0 pixels** (0.0%).
       - (Across the enclosing raster bounding box, 30 water pixels in the quarry lake have $B_8 == 0$, 0 non-water pixels inside the ward have $B_8 == 0$, and 109 pixels in outer border padding represent GEE bounding box clip).
     - **2025 Composite:** Across the 329,074 pixels inside Ward 35, exactly **0 pixels** (0.0000%) have $B_8 == 0\text{ DN}$.
       - Water pixels with $B_8 == 0$: **0 pixels**.
       - Non-water pixels with $B_8 == 0$: **0 pixels**.
     - **Verification Against Raw L2A SCL and QA60:**
       - Inspected raw uncomposited scenes at the target water pixel:
         - 2018-01-29: `SCL = 6 (Water)`, `QA60 = 0 (Clear)`, `B8 = 0 DN`, `B4 = 84 DN`, `B3 = 146 DN`
         - 2018-02-03: `SCL = 6 (Water)`, `QA60 = 0 (Clear)`, `B8 = 0 DN`, `B4 = 97 DN`, `B3 = 136 DN`
         - 2018-02-23: `SCL = 6 (Water)`, `QA60 = 0 (Clear)`, `B8 = 0 DN`, `B4 = 74 DN`, `B3 = 179 DN`
         - 2018-03-10: `SCL = 7`, `QA60 = 0`, `B8 = 0 DN`, `B4 = 0 DN`, `B3 = 45 DN`
       - Conclusion: The 2018 exact zeros are confirmed as **physical deep-water absorption** where Sen2Cor atmospheric correction clips near-zero/negative NIR surface reflectance to 0 DN over clear standing water with `QA60 = 0` and `SCL = 6`. They are not nodata or clipping artefacts.
   - **Water Mask & Lake Area Analysis (NDWI > 0.3):**
     - Full Ward Water Area: 2018 = **13.40 ha** (1,340 px); 2025 = **7.73 ha** (773 px); Change = **-5.67 ha (-42.3%)**.
     - Vaderahalli Lake Basin Area: 2018 = **3.83 ha** (383 px); 2025 = **2.35 ha** (235 px); Change = **-1.48 ha (-38.6%)**.
     - 3×3 Window Classification Stability: 100% stable as Water in both years (all 9 pixels have $\text{NDWI} > 0.83$ in 2018 and $\text{NDWI} > 0.30$ in 2025).
     - **Hypothesis Caveat:** While surface water area contraction (-38.6%) is verified empirically from the NDWI > 0.3 water mask, accompanying vertical lake depth reduction and turbidity/bottom reflectance mechanisms remain **untested working hypotheses** in the absence of in-situ bathymetric or water sample measurements.
     - Water mask figure saved to `reports/water_mask_comparison.png`.
   - **Sentinel-2 Same-Date True-Colour Reflectance Comparison (Replacing External Basemap):**
     - Target coordinate (12.8409°N, 77.5347°E):
       - 2018 S2 Composite: $B_4 (\text{Red}) = 90.5$, $B_3 (\text{Green}) = 162.5$, $B_2 (\text{Blue}) = 108.0$, $B_8 (\text{NIR}) = 0.0\text{ DN}$. Deep, optically dark water.
       - 2025 S2 Composite: $B_4 (\text{Red}) = 183.0$, $B_3 (\text{Green}) = 372.0$, $B_2 (\text{Blue}) = 246.0$, $B_8 (\text{NIR}) = 168.5\text{ DN}$. Turbid greenish-brown water with increased visible backscatter.
2. **Sentinel-2 Processing Baseline Offset (PB 04.00+):**
   - Harmonization confirmed. GEE collection `COPERNICUS/S2_SR_HARMONIZED` automatically offsets post-PB 04.00 data by -1000 DN (verified empirically: 2025 raw B4 = 3776 vs. harmonized B4 = 2776).
   - Code lines: `pipeline/config.py` (line 28: `S2_COLLECTION = "COPERNICUS/S2_SR_HARMONIZED"`) and `pipeline/s2_pipeline.py` (line 114: `ee.ImageCollection(config.S2_COLLECTION)`).
3. **Exact NDVI Percentiles and Mode:**
   - 2018: Mode = `0.3335` (100 bins; discrete: 0.33) | P5 = `0.0928` | P50 (median) = `0.3570` | P95 = `0.6647`.
   - 2025: Mode = `0.4105` (100 bins; discrete: 0.39) | P5 = `0.0760` | P50 (median) = `0.3615` | P95 = `0.6376`.
   - **Attribution & Confounder Caveat:** The upward shift in NDVI mode (from 0.33 to 0.41) has **not yet been attributed to actual vegetation change**. Potential confounding factors that must be evaluated include: (a) scene count disparity (7 vs 14 scenes affecting median composite depth), (b) differing intra-seasonal temporal spread across Jan–Mar, (c) antecedent precipitation and soil moisture variations affecting canopy greenness, and (d) residual aerosol/atmospheric correction differences across processing baseline versions. These candidate confounders are currently **untested hypotheses**.
4. **Cloud Masking Completeness:**
   - Valid pixel count (`331,611` for 2018; `331,610` for 2025) verified post-SCL cloud masking. 100% spatial completeness over the ward interior.
5. **Scene Count Inventory & Satellite Mix:**
   - **2018 L1C vs L2A Inventory:** Over Tile `43PGQ` (Jan 1 – Mar 31, 2018), the Level-1C Top-of-Atmosphere collection (`COPERNICUS/S2_HARMONIZED`) contains **17 overpasses**, while the Level-2A Surface Reflectance collection (`COPERNICUS/S2_SR_HARMONIZED`) contains **7 overpasses**. The 10-scene gap is an archive processing or data availability difference in the Level-2A catalog for early 2018 over this tile. All 7 available L2A scenes had $<20\%$ cloud cover and were included in the composite.
   - **2025 Inventory:** 19 Level-2A overpasses exist in the catalog over the same period; 14 had $<20\%$ cloud and were used, while 5 were rejected due to cloud cover ($23.1\%$ to $56.0\%$).
   - **Satellite Mix per Year (Reconciled with 14 Accepted Scenes):**
     - **2018 Composite (7 scenes):** Sentinel-2A = **4 scenes** (57.1%), Sentinel-2B = **3 scenes** (42.9%).
     - **2025 Composite (14 scenes):** Sentinel-2B = **8 scenes** (57.1%), Sentinel-2C = **4 scenes** (28.6%), Sentinel-2A = **2 scenes** (14.3%).
       - Reconciled dates: S2B (2025-01-07, 01-27, 02-06, 02-16, 02-26, 03-08, 03-18, 03-28); S2C (2025-01-22, 02-11, 02-21, 03-13); S2A (2025-01-12, 03-15).
       - Total: $8 + 4 + 2 = 14$ scenes.
6. **Gradient Statistics & Seam Diagnostic (Descriptive Only):**
   - The Sobel spatial gradient test is descriptive only. Mean interior gradient is $0.48$ in 2018 and $0.51$ in 2025 (99th percentile: $1.64$ and $1.69$).
   - High-gradient pixels ($\ge 95\text{th}$ percentile) were mapped in `reports/ndvi_high_gradient_features.png`. Visual inspection confirms prominent ground features: (a) an East-West high-gradient linear feature traversing between Northing 1,424,000 and 1,426,000 m, (b) a northern high-gradient linear feature near Northing 1,429,000 m, and (c) water reservoir shorelines and layout parcel edges. In the absence of vector road centerline overlays, these are recorded strictly as high-gradient linear features. No artificial straight-line sensor swath edges or detector stripe boundaries traversing the scene were found.
7. **3-Panel Verification Figures:**
   - Saved to `reports/s2_three_panel_2018.png` and `reports/s2_three_panel_2025.png`.
- **Status:** Phase 1 Step 2 complete; awaiting user review and approval before starting Phase 2 (Classification).

---

## 2026-11-10 – Study area selection: BBMP Ward 35 (Hemmigepura) containing Pattanagere (Phase 1 Step 1 — CONFIRMED)

**Point Containment Verification:**
- Centroid evaluated: `(12.9201°N, 77.5067°E)` (OSM Node 1588150123 for Pattanagere quarter).
- Evaluated against both BBMP ward sets from DataMeet:
  1. **243-ward set (`BBMP.geojson`):** The point falls strictly inside **Ward No. 35 (Hemmigepura)** (`KGISWardCode: 2003035`, `LGD_WardCode: 1302707`).
  2. **198-ward set (`BBMP_oldWards.geojson`):** The point falls strictly inside **Ward No. 198 (Hemmigepura)** (`AREA_SQ_KM: 28.59`).
- **Choice:** Selected the **243-ward set (Ward 35 - Hemmigepura)** as requested because it represents the more recent official delimitation framework.

**Geometry & Storage:**
- Extracted polygon saved to: `data/study_area/study_area.geojson`.
- Area computed in UTM Zone 43N (EPSG:32643): **32.906 km²** (~3,291 hectares).
- Point containment confirmed programmatically (`shapely.geometry.Point.contains = True`).
- Preview map generated and saved to: `reports/study_area_preview.png`.

**Methodological Limitations (for Viva / Project Defence):**
- **Spatial Granularity:** Ward 35 (Hemmigepura) is an expansive peripheral municipal ward (~32.91 km²) extending from the Mysore Road / Pattanagere corridor in the north down past NICE Road into Hemmigepura / Thalagattapura boundaries in the south.
- **Locality vs. Ward Extent:** Pattanagere itself is an urban sub-locality located in the northern sector of this ward. Conducting satellite-derived environmental change analysis over the entire ward provides authoritative, official administrative boundaries, but captures environmental dynamics across both dense residential layouts and southern peri-urban/fringe areas of Hemmigepura.
- **Documentation Note:** Stamped in GeoJSON properties and reports: *"Pattanagere locality lies within this ward; ward boundary is larger than the locality."*

**Status:** Awaiting user "confirmed" before initiating any GEE composite or index processing.

---

## 2026-11-10 – Study area boundary search results & status (Phase 1 Step 1 — STOPPED FOR USER DECISION)

**1. OpenStreetMap / Overpass API Investigation:**
- Query for administrative boundary relations (`boundary=administrative`, `place=quarter|suburb`) containing "Pattanagere" was run against Overpass on 2026-11-10:
  - Result: **0 elements returned**. There is no administrative boundary polygon or closed way relation for Pattanagere in OpenStreetMap.
  - The only entity in OSM for Pattanagere is `node/1588150123` (`place=quarter`, lat: 12.9200602, lon: 77.5067010).

**2. Official BBMP Ward Data Search (DataMeet Municipal Spatial Data):**
- Downloaded and parsed official BBMP ward shapefile/GeoJSON datasets from DataMeet on 2026-11-10:
  - `BBMP.geojson` (243 wards): 0 wards named "Pattanagere". Nearby wards are Ward 33 (Kengeri), Ward 35 (Hemmigepura), Ward 49 (Rajarajeshwari Nagar), Ward 217 (Uttarahalli).
  - `BBMP_oldWards.geojson` (198 wards): 0 wards named "Pattanagere". Nearby wards are Ward 159 (Kengeri), Ward 160 (Rajarajeshwari Nagar), Ward 184 (Uttarahalli), Ward 198 (Hemmigepura).
- Delimitation schedule analysis: Pattanagere is a historical revenue village / urban locality in the RR Nagar zone. It has never been an independent municipal ward under that standalone name; rather, it sits along the border of Hemmigepura (Ward 198/35) and Rajarajeshwari Nagar (Ward 160/49).

**3. State of GeoJSON Boundary:**
- Renamed geometry type in `data/study_area/pattanagere_boundary.geojson` from bbox to `approximate_square`.
- Status set to `UNCONFIRMED_PLACEHOLDER` with explicit note: **"DO NOT USE FOR GEE QUERIES"**.
- No synthetic polygon has been invented.

**4. Next Step:**
- Pipeline stopped as instructed. Waiting for user to confirm how to establish the polygon boundary (e.g., hand-digitising in QGIS / geojson.io, or using a specific sub-ward boundary).

**Earlier version discarded:** An 8-vertex hand-drawn polygon derived from landmark names was drafted but rejected by the student because the landmark citations were unverifiable. That polygon has been deleted and replaced with an OSM-sourced boundary.

**What OSM says about Pattanagere:**
- Nominatim was queried three times with query strings `"Pattanagere, Bengaluru, Karnataka, India"`, `"Pattanagere ward, Bangalore Urban, Karnataka, India"`, and `"Pattanagere, Bangalore, India"` on 2026-11-10 (UTC).
- Overpass API was queried for administrative boundary relations (admin_level 9–11) containing "Pattanagere" within bounding box (12.88–12.95°N, 77.47–77.54°E). **No polygon or administrative relation was found.**
- The only OSM entity for Pattanagere is **node/1588150123**, OSM category=`place`, type=`quarter`. It is a named place centroid — not a ward boundary polygon.
- Nominatim lookup of this node returned centroid **12.9200602°N, 77.5067010°E** and an auto-derived bounding box S=12.9101°, N=12.9301°, W=77.4967°, E=77.5167° (Nominatim's standard ±0.01° expansion for point nodes).

**Decision:** Use the OSM Nominatim bounding box as the study area until the student provides or confirms a better boundary. This is explicitly labelled `bbox_only: true` and `status: AWAITING_USER_CONFIRMATION` in the GeoJSON.

**What "locality" vs "ward" means here:** OSM classifies Pattanagere as a **quarter** (locality/neighbourhood), not an administrative ward. The BBMP ward named "Pattanagere" may or may not coincide with this locality. No official BBMP ward shapefile was found in OSM. The student should confirm whether the intended study area is (a) the OSM locality bounding box, (b) the exact BBMP ward boundary (which would need to be sourced from BBMP/Karnataka government GIS), or (c) a custom polygon.

**Landmark labels:** None — all previously uncited landmark labels have been removed.

**Source citation:** OpenStreetMap contributors, ODbL 1.0. Retrieved via Nominatim API (`https://nominatim.openstreetmap.org/lookup?osm_ids=N1588150123`) on 2026-11-10T13:18:24Z.

**Status:** Awaiting student confirmation.

## 2026-11-10 – Study area boundary (Phase 1 Step 1 — ORIGINAL, DISCARDED)

**Decision:** Define the Pattanagere BBMP ward as the study area, using an 8-vertex polygon approximation centred on 12.9143°N, 77.5014°E.

**Rationale:** Pattanagere is the specified project area. The boundary is bounded by:
- **North:** BHEL/BEML Layout edge (~12.930°N)
- **South:** Uttarahalli Main Road (~12.905°N)
- **East:** Kenchanahalli Road / Rajarajeshwari Nagar edge (~77.520°E)
- **West:** Kengeri / Southern Railway corridor (~77.487°E)

**Alternative considered:** Using the exact BBMP ward shapefile from Karnataka Urban Development Dept. This is preferable if the official file is available; the polygon here is a reasonable approximation derived from known ward landmarks.

**Risk:** The approximated polygon may include or exclude a few hundred metres of the true ward boundary. Impact is bounded: Sentinel-2 analyses scale to ~10 m pixels; a ~100 m boundary error affects < 1% of pixels. The polygon must be confirmed by the student before pipeline execution.

**Status:** Awaiting student confirmation.

---

## 2026-11-10 – Composite period selection (Phase 1 Step 2)

**Decision:** Use January–April (dry season) for both 2018 and 2025 composites.

**Rationale:** Bengaluru's monsoon season runs June–September, bringing heavy cloud cover that would mask most Sentinel-2 observations. The dry-season window (Jan–Apr) maximises cloud-free pixels. Sentinel-2 began operations in late 2015, so 2018 data is available. Using the same seasonal window for both years eliminates phenological bias.

**Alternative considered:** Full-year median composites. Rejected because monsoon clouds would reduce valid pixel counts significantly, particularly in 2018 when fewer Sentinel-2 passes were available.

**Risk:** Dry-season NDVI will be lower than monsoon-peak NDVI. This is intentional for inter-year comparability, but should be stated clearly in the final report.

---

## 2026-11-10 – Sentinel-2 collection choice (Phase 1 Step 2)

**Decision:** Use `COPERNICUS/S2_SR_HARMONIZED` (Surface Reflectance, L2A, harmonised).

**Rationale:** L2A provides atmospherically corrected surface reflectance, essential for physically meaningful NDVI/NDBI/NDWI values. The "harmonised" variant corrects the processing baseline discontinuity introduced in January 2022, making 2018 and 2025 data directly comparable.

**Risk:** Some older 2018 tiles may still have minor radiometric differences post-harmonisation. The cloud probability mask (threshold 20%) mitigates artefacts from cloud edges.

---

## 2026-11-10 – Land-cover classification methodology & spatial block validation (Phase 2 — 3-class rerun)

**Decision (3-class rerun):** Use a Random Forest classifier trained on Sentinel-2 surface reflectance bands ($B_2, B_3, B_4, B_8, B_{11}, B_{12}$) and spectral indices ($\text{NDVI}, \text{NDBI}, \text{NDWI}$), supervised by ESA WorldCover 2021 reference labels, evaluated via spatial block cross-validation.

**3-Class Model — Class Mapping Decision (Updated):**
- ESA WorldCover 2021 (v200, 10m native resolution).
- Reclassified into **3 canonical project classes (Other class DROPPED, not merged):**
  - Class 1: **Vegetation** (ESA Tree cover 10, Shrubland 20, Grassland 30)
  - Class 2: **Built-up** (ESA Built-up 50)
  - Class 3: **Water** (ESA Permanent water 80, Wetland 90 `# UNUSED IN BENGALURU`, Mangroves 95 `# UNUSED IN BENGALURU`)
  - **DROPPED — excluded from training AND evaluation (not merged):** Cropland (40), Bare/sparse (60), Moss/lichen (100) → 43,336 px (13.2% of ward)
- **Ecological Verification for Bengaluru (Mangroves & Wetlands):**
  - Bengaluru is situated on the inland Deccan plateau (~900 m elevation); Mangroves (Class 95) do not exist.
  - Direct pixel inspection of `esa_worldcover_2021.tif` over Ward 35 confirms exactly **0 pixels of Class 95 (Mangroves)** and **0 pixels of Class 90 (Herbaceous wetland)**. Mapping 90 and 95 to Class 3 is maintained in `config.py` for global schema compatibility without altering local pixel assignments.
- **Water body at 12.8409°N, 77.5347°E (Vaderahalli quarry lake):** -1/+1 pixel extreme values (NDVI = -1.0, NDBI = +1.0 in 2018) are a **physical property of water** (near-zero NIR reflectance producing mathematical limits in normalized difference formulas). Their 0.11% spatial share does not affect classification results.

**Temporal Mismatch Analysis & Risk:**
- **Training Baseline (2021 WorldCover on 2025 S2):** A 4-year forward gap exists between 2021 labels and 2025 imagery; a 3-year backward gap exists to 2018 imagery.
- **Quantified Risk:**
  - In peri-urban Bengaluru, rapid urbanization converted agricultural fallow and scrubland into built structures between 2018 and 2025.
  - Applying a model trained on 2021 labels to 2018 imagery carries the risk that historical early-stage built-up (unpaved plots, packed earth) may be classified as "Vegetation" rather than "Built-up".
  - Forward risk: Parcels developed after 2021 are labelled as "Vegetation" in WorldCover 2021, creating label mismatches in training blocks. **The extent of this label noise is unquantified** (a previous estimate of "5–8%" was an unverified guess and has been removed from all documents).

**Shadow Claim Correction:**
- Topographic shadowing from quarry faces was identified as a **candidate cause** of water false positives, based on spectral similarity to water (suppressed NIR). No quantitative shadow mask test was performed and no percentage is attributed to shadows. This remains an **untested hypothesis**. Any percentage figure for shadow contribution stated in prior drafts has been removed as unverified.

**Per-Year Accuracy & 2018 Reference Comparison (3-class model):**
- **2025 Test Evaluation (Independent 500m Spatial Blocks, N=67,207 px, 95 test blocks):**
  - Overall Accuracy: **81.25%** | Macro Precision: **70.44%** | Macro Recall: **86.77%** | Macro F1: **75.65%**
  - Vegetation P=90.9% R=77.9% F1=83.9% | Built-up P=71.5% R=86.4% F1=78.3% | Water P=48.9% R=96.0% F1=64.8%
- **2018 Reference Comparison (against Google Dynamic World 2018, proxy reference only):**
  - Overall Agreement: **58.10%** | Macro F1: **52.83%**
  - Vegetation F1=72.6% | Built-up F1=5.3% | Water F1=80.5%
  - **2018 accuracy is UNVERIFIED against field surveys.** No authoritative in-situ ground truth exists for 2018 in this ward. Dynamic World 2018 is an automated deep-learning prediction that heavily over-predicts built-up over dry fallow fields (DW: 181,717 px built-up vs WorldCover: 95,345 px in 2021). The near-zero Built-up F1 reflects reference disagreement between two automated systems, not model failure.

**Investigation of Water Precision (48.9% in 3-class model — water is over-predicted):**
- In 2025 cross-year test blocks (67,207 retained pixels = 23.5% of retained pixels), 953 true water pixels yielded 915 true positives; 888 vegetation and 69 built-up pixels were also predicted as water (of 67,207 test pixels).
- **2025 vs WorldCover 2021 is a cross-year validation, not independent accuracy.**
- **2018 figures are proxy agreement, not accuracy — no authoritative 2018 ground truth exists.**
- Causes identified:
  1. *Reference Label Omission — Vaderahalli quarry basin (confirmed interpretation, Phase 2 approved 2026-11-10):*
     ESA WorldCover labels 66.3% of the Vaderahalli quarry basin as Permanent water (254 of 383 basin pixels, NDWI > 0.3 in 2018, 60 × 60 window centred on 12.8409°N, 77.5347°E). The remaining 129 pixels are labelled as non-water (Shrubland 94, Tree cover 21, Grassland 13, Cropland 1) despite having NDWI 2018 mean = 0.643, B8 mean = 48 DN, and NDVI mean = −0.472 — spectrally indistinguishable from the confirmed-water pixels (NDWI mean = 0.720, B8 mean = 34 DN).

     **Classifier behaviour on the 129 pixels:**
     - 2018 classifier predicted Water for 124 of 129 pixels (96.1%). The remaining 5 pixels fall in a dropped ESA class (Cropland) and were excluded from evaluation, not misclassified.
     - 2025 classifier predicted Water for 112 of 129 pixels (86.8%); 12 pixels predicted Vegetation, consistent with those pixels drying out between 2018 and 2025 (2025 NDWI mean = 0.169 for those 12).
     - **Conclusion: the classifier is correct. These are WorldCover labelling errors, not classifier errors.**

     **Spatial breakdown of the 129 pixels:**
     - **80 pixels (62%) are in the basin interior** (more than 1 pixel from the NDWI > 0.3 edge). Of these, 77 are labelled Shrubland with NDWI mean = 0.733. These are unambiguously open water and cannot be explained by mixed-pixel edge effects.
     - **49 pixels (38%) are on the 1-pixel shoreline ring** (mean NDWI = 0.490). These are genuine sub-pixel land–water mixtures; either label (Water or non-water) is defensible. Recorded as **mixed-pixel ambiguity at the shoreline.**

     **Explanation for the WorldCover labelling error (likely, untested):** ESA WorldCover is composited from multi-year Sentinel-1 and Sentinel-2 observations. Active granite quarry lakes can fluctuate seasonally. It is likely that the 80 interior pixels were not covered by water during the WorldCover compositing period, causing the global classifier to assign the surrounding upland class (Shrubland). This explanation is consistent with the 2025 NDWI data showing lake shrinkage, but it has not been tested against the WorldCover compositing dates or Sentinel-1 backscatter.

  2. *Topographic Shadows (untested hypothesis):* Steep quarry walls and hill slopes may suppress NIR to water-like levels. No shadow mask test performed; no percentage stated.
  3. *Moist channels and low-albedo surfaces (untested hypothesis):* Consistent with spectral signatures but not spatially verified.

**Rasters & Deliverables Exported (3-class model):**
- `data/processed/classification_2018_3c.tif` & `classification_2025_3c.tif`
- `reports/classification_map_3c.png` (4-panel 2×2 figure)
- `reports/classification_metrics_3c.json`
- `pipeline/classify_3class.py`


## 2026-11-10 – Change detection methodology (Phase 3 — approved)

**Denominator:** All change figures use **329,074 ward pixels** as denominator unless stated.

**Class areas (3-class model, superseding 4-class table):**
- 2018: Vegetation 2,309.15 ha | Built-up 927.68 ha | Water 53.91 ha (classifier)
- 2025: Vegetation 1,932.42 ha | Built-up 1,303.92 ha | Water 54.40 ha (classifier)
- Superseded 4-class table (Veg 1,589 ha / Built 729 ha) used different model and class definitions; direct comparison is invalid.

**Transition matrix:** Stable 264,398 px (80.35%) | Changed 64,676 px (19.65%) of 329,074 ward px.
- Key transitions: Vegetation→Built-up 49,754 px (497.54 ha, 15.1%, boundary-dominated, not interpretable as expansion); Built-up→Vegetation 12,283 px (122.83 ha, 3.7%).
- All changes described as "detected between dry-season composites." No cause stated. 2018 accuracy unverified. Interior change: 7,174 px (~71.74 ha, 11.1%), described as stable-interior change, consistent with urban expansion (without attributing cause), while 88.9% (57,502 px) is boundary-adjacent probable classifier noise.

**Water change:** NDWI > 0.3 mask only (not classifier water counts).
- 2018: 1,340 px = 13.40 ha | 2025: 773 px = 7.73 ha | Change: −567 px = −5.67 ha (−42.3% of 2018 water area).
- Stable water: 539 px | Lost: 801 px | Gained: 234 px.

**Stability check:** 88.9% of changed pixels are within 1 pixel of a class boundary in at least one year. Interior changed pixels (not near any boundary): 7,174 px (11.1%, 71.74 ha), representing stable-interior change, consistent with urban expansion, without attributing cause.

**Basin exclusion:** 124 of 129 mislabelled basin pixels are inside the ward. All 12 that changed class are Water↔Vegetation transitions; 0 affect Veg↔Built-up counts.

**Decision:** Use Landsat 8 Collection 2 Tier 1 (Band 10) for 2018 LST; Landsat 9 Collection 2 Tier 1 for 2025 LST.

**Rationale:** Landsat is the standard, operationally calibrated thermal IR source at 30 m. Collection 2 applies updated radiometric calibration and provides a consistent scale factor (0.00341802) and offset (149.0 K). Landsat 9 (launched 2021) is cross-calibrated with Landsat 8 so the two are directly comparable.

**What LST represents:** Satellite-derived **land surface temperature (LST)**, not air temperature. It reflects emitted thermal radiation from the surface and is higher than ambient air temperature on sunny days. This distinction will be stated explicitly in the info panel.

---


## 2026-12-05 – Phase 4.0–4.1: classification layers as a hologram

- **What changed:** the three class layers and the combined overlay are now drawn by one hologram sheet
  (`HologramField` + `UrbanLens/Hologram`) projected 20 m above the terrain, instead of four opaque draped copies.
  StudyAreaManager still owns the state (year, per-class visibility and opacity, combined), so the dashboard and
  hotkeys are unchanged. `H` cycles the styling: A glass, B scan, C pixel field.
- **Data path:** `pipeline/phase4/prepare_holo.py` packs the class masks (R built-up, G vegetation, B water) into
  one texture per year. Per-class pixel counts are asserted equal to `stats.json`. Import: 980 × 920, point-filtered,
  uncompressed, no mipmaps, no power-of-two rescale. The shader reads exactly one texel per 10 m cell. Alpha holds
  boundary flags derived from the same masks (styling aid for edge lines).
- **Styling, not data:** fill, edge glow, scanlines, sweep band, pixel tiles and the close-range fade change only
  how bright a lit cell is. They never light an unlit cell, and edges are drawn inside lit cells. A per-cell random
  twinkle was removed because it could be read as a value.
- **Integrity checks:**
  - Mask fidelity: `Phase4Holo.Fidelity` renders the styled hologram alone, top-down, at 3 px per cell, and
    `pipeline/phase4/mask_fidelity.py` compares cell centres with the source masks. IoU is **1.000** for every
    class, year and style (0 extra, 0 missing cells).
  - Map check with overlays off is unchanged (ΔE76 3.58, chroma 1.035).
- **Performance (laptop):** with all layers on, S1/S2/S3/S5 run at about 31–33 / 32–35 / 36–43 / 33–37 fps.
  The legacy overlays had cost about 8 fps on S2. Changes that recovered it: one sheet, one texture read per pixel,
  and the four legacy drapes no longer built.

## 2026-12-05 – Phase 4.1 check-in and 4.2 change view

- **CHECK-IN 1:** the user chose **A, Glass** as the default hologram style. B (scan) and C (pixel field) stay
  available on `H`.
- **Change view** (`X`, or the dashboard buttons Off / All change / Interior only):
  - `pipeline/phase4/prepare_change.py` builds `holo_change.png` from the two class masks only.
  - It reproduces the approved methodology (2026-11-10) exactly and stops otherwise: ward 329,074; changed 64,676;
    boundary-adjacent 57,502 (88.9 %, 8-neighbour rule, out-of-ward neighbours ignored); interior 7,174;
    veg→built 49,754; built→veg 12,283.
  - Colours: magenta = vegetation → built-up, mint = built-up → vegetation, pale violet = other change involving the
    classifier water class.
  - The water-related transitions (2,639 cells) are drawn but not quantified, because published water change uses the
    NDWI mask. The largest is a 340-cell vegetation → water patch (classifier output, kept as is).
  - Boundary-adjacent cells are dimmed and hatched; interior change is brighter.
  - The dashboard shows counts from `Data/change_counts.json` (pipeline output) with the boundary, accuracy and
    no-cause caveats.
- **Fidelity:** in the top-down render the change view lights exactly the 64,676 changed cells, and interior-only
  exactly the 7,174 interior cells (IoU 1.000, all styles). The class checks stay at 1.000.
- **Fix:** a shader variable named `line` (reserved in HLSL) broke the shader at reimport. Earlier shots had used
  the previously imported version. Renamed, and every check re-run.

## 2026-12-05 – Phase 4.3–4.4: year transition and comparison wipe (one "year front")

- **Mechanism:** one north-south line (`Shaders/YearFront.hlsl`, `Scripts/World/YearFront.cs`) splits the model,
  with one year on each side. The ground, water, new-since-2018 buildings, trees/shrubs and the hologram all read it.
  When the line is inactive every shader keeps its previous single-year path, so the map check and earlier results
  are unaffected.
- **Transition** (on year switch, or `T`): the line sweeps west to east in 2.6 s and the new year replaces the old
  behind it.
  - Buildings new since 2018 rise from their base, or sink.
  - Trees present in only one year grow or shrink.
  - Water and the hologram switch at the line.
  - The caption says it is a transition between two observations with no intermediate data.
  - The soft ramp (700 m) is a visual blend only.
- **Wipe** (`Y` to toggle, `[` `]` or left-drag to move): 2018 west of the line, 2025 east. It carries "2018" and
  "2025" labels and a caption.
- **Buildings:** `UrbanLens/Building` now has its own shadow, depth and depth-normal passes using the same grow
  transform, so hidden or rising buildings leave no ghost shadows, SSAO or depth-of-field artefacts.
- **Integrity check:** `Phase4Holo.WipeCheck` and `pipeline/phase4/wipe_check.py` render the model top-down in 2018,
  in 2025, and wiped at x = 0.
  - West of the line the wipe equals the 2018 render exactly, and east of it the 2025 render (mean difference
    0.000, 0 % of pixels > 8), with and without the hologram.
  - The two years differ in about 70 % of those pixels, so the test is meaningful.
  - Only the line's own glow band (±350 m) is excluded.
  - Trees are drawn per frame and are not in these renders; their rule is the per-tree year flags from `trees.bytes`.
- **Performance (laptop):** about 29–31 fps at S1/S2 with the wipe and all hologram layers on, and 33/34 fps on
  S1/S2 mid-transition.

## 2026-12-05 – Phase 4.5–4.7: in-world annotations, controls, performance and review

- **Ward boundary:** a glowing fence 45 m tall along the BBMP Ward 35 outline.
  - Source: `data/study_area/study_area.geojson`, via `pipeline/phase4/prepare_annotations.py` →
    `Data/annotations.json`, 644 points.
  - Simplification tolerance is 2 m, far below the 10 m data resolution.
- **Callouts:** two of them, and every number comes from an existing source.
  - **Class areas 2018 → 2025**, at the ward centroid: read from `stats.json` at runtime. The callout carries the
    caveat "2018 accuracy unverified; change is boundary-dominated".
  - **Vaderahalli quarry lake**: the approved Phase 2 NDWI record, 3.83 → 2.35 ha (−1.48 ha, −38.6 %) in the
    60 × 60 px window. The name is from OpenStreetMap. Causes are labelled untested hypotheses.
- **Overlay layer:** callout panels are on layer 8 "Annotations", drawn by a RenderObjects feature after
  post-processing (both tier renderers, `AgentScripts/Phase4Overlay.cs`).
  - This keeps them sharp (the tilt-shift depth of field does not blur them) and on top.
  - Panels are screen-aligned and scale with distance.
- **Close-up fades** (all styling, no data effect):
  - Callouts and the fence fade out when the camera's view point is closer than 700 m, so street and tree close-ups
    stay clean.
  - The hologram sheet fades at grazing angles and when the camera is below its 20 m lift. Seen from under the sheet,
    the far sheet otherwise smeared a green band across the horizon in S4.
  - The map check is unaffected, because it hides annotations and the wipe.
- **Controls:**

  | Key | Action |
  |---|---|
  | `H` | hologram style |
  | `X` | change view |
  | `T` | transition |
  | `Y` | wipe |
  | `[` `]` / drag | move the wipe line |
  | `N` | annotations |

  The dashboard lists the keys and has buttons for the change view and the wipe.
- **Performance (laptop, Iris Xe, 1600 × 900):** the laptop throttled heavily in this session.
  - Interleaved runs, hologram off vs on: off 31.0/32.4/41.7/28.6/35.0/32.7 then 23.5/26.6/36.7/24.0/28.7/24.3;
    on 29.2/29.9/39.2/27.1/33.5/25.6 then 24.8/27.2/36.3/23.8/30.8/20.5.
  - So the hologram and annotations cost about 1–2 fps on S1–S5 and about 4–7 fps on the full-frame top-down S6.
    The run-to-run drift (~6 fps) is larger than the overlay cost.
  - Figures on the contact sheet come from a single throttled run. Use the interleaved numbers for comparisons.
- **Review (`reports/phase4_lookdev/p4_00_p3_final_vs_p4_final.jpg`, Phase 3 final vs Phase 4 final, all layers on):**
  - Mask fidelity: IoU 1.000 for every class and year, for the change view (64,676 cells) and for interior-only
    (7,174 cells).
  - Wipe check: pixel-exact on both sides.
  - Map check unchanged (ΔE 3.58, chroma 1.035, hue −4.1°).
- **Known limits:**
  - The hologram is per-10 m cell by design, so edges are blocky up close.
  - The transition shows two observations, not a time series.
  - Water transitions in the change view are neutral and not quantified.

## 2026-12-06 – RTX 4080 Laptop GPU session: performance and integrity on the strong GPU

Run by a separate Claude Code session on an ASUS ROG Strix G814JZ.
- **Hardware:** i9-13980HX; RTX 4080 Laptop GPU, 12 GB, driver 621.01; 16 GB RAM.
- **Unity:** 6000.3.29f1 on Direct3D 12, rendering on the RTX (`SystemInfo.graphicsDeviceName` checked).
- **Code:** HEAD ece0325. VSync off, `targetFrameRate` −1.
- **Method:** LookdevRunner in Editor Play Mode, two rounds in alternating order. Every value below was re-checked
  against the raw `stats.json` contents in the session report.

### Results

- **College tier at 4K (3840 × 2160), S1–S3 ≥ 30 fps target: met in all four runs.**
  - S1 86–114, S2 80–94, S3 82–104 fps.
  - S4, the tree close-up, is the slowest shot at 48–53 fps. Tree LOD and the College tier's mid-LOD shadows are the
    likely cost; this wasn't profiled, because the target was met.
- **College tier at 1600 × 900:** 64–149 fps. S4 is the lowest at 64–73.
- **Laptop tier at 1600 × 900,** against the Iris Xe baseline:
  - overlays off: mean 113.4 vs 33.6 fps (3.4×);
  - overlays on: 123.2 vs 30.8 fps (4.0×).
- **Hologram and annotation cost: below the measurement noise on this GPU.** Means across both rounds, overlays
  off vs on:

  | Configuration | Off | On |
  |---|---|---|
  | Laptop tier 1600 × 900 | 113.4 | 123.2 |
  | College tier 1600 × 900 | 110.1 | 110.6 |
  | College tier 4K | 74.6 | 92.9 |

  The same configuration differs by 10–25 % between rounds, so "on" being faster is noise, not a gain.

### Outliers (kept in the tables, not explained)

- Laptop off r1, S3 = 8.8 fps: the first close-up after entering Play Mode.
- 4K off r2: S5 = 22.9 and S6 = 50.4, against 81.6 and 111.5 in round 1. The GPU log shows low GPU use at that
  moment.
- Neither was re-run.

### Integrity (College tier): all pass

- **Mask fidelity:** IoU 1.00000 in all 8 checks. Lit cells: change 64,676, interior 7,174.
- **Wipe:** pixel-exact on both sides.
- **Map check:** ΔE76 3.53, chroma 1.034, hue −3.86°. The laptop gave 3.58, 1.035 and −4.1°; both pass criteria are
  met.
- So the College tier and a different GPU vendor leave the data presentation unchanged.

### Problems and lessons

- **The machine powered off twice** during College 4K overlays-on shoots while Armoury Crate was on **Silent**.
  - Windows logged Kernel-Power 41 with BugcheckCode 0. There was no driver or WHEA error.
  - After a switch to **Turbo**, with the charger connected, the whole run completed.
  - Most likely a protective power cut on the Silent profile; not confirmed.
- **Uncapped Play Mode left idle** drew up to 189 W and reached 88 °C, with thermal slowdown flagged.
  - For demos, use Turbo and the charger.
  - A frame-rate cap for interactive use is a sensible follow-up. Measurements would still run uncapped.
- **Untitled scene on every editor start:** the fresh clone opened an Untitled scene. Open
  `Assets/Scenes/SampleScene.unity` explicitly. Since ece0325, LookdevRunner refuses with a clear message instead of
  throwing.
- **Unreviewed observations:**
  - White glow spots around the diorama edges in a top-down Play Mode view (screenshot not in the bundle).
  - The tier read Laptop at the end, after College had been set; F9 toggles it.
  - The interactive demo was not done.

## 2026-12-06 – Fix: white glow blow-out on the College tier; lookdev captures now use the tier's MSAA

### White glow spots (seen on the RTX session)

- **Reproduced on the laptop:** on the College tier, on screen, from a fresh Play session, a white bloom blow-out
  with black specks followed the ward outline.
- **Isolated:**
  - MSAA off → clean.
  - Annotations off → clean.
  - Hologram off → still broken.
  - Ward fence off → clean.
- **Cause:** the fence mesh had no vertex colours, but `UrbanLens/HoloLine` multiplies by vertex colour.
  - The missing attribute is undefined, and with 4× MSAA it produced NaN or huge HDR values that bloom spread across
    the frame.
  - The Laptop tier (no MSAA) was not affected.
- **Fix:**
  - The fence mesh now has white vertex colours (`Annotations.FenceMesh`).
  - HoloLine clamps its output to finite values in 0–8.
- **Checked on the College tier, on screen:** top-down, hero view and wipe are all clean.

### Lookdev captures now use the tier's MSAA

- `LookdevRunner` rendered every shot into a texture with `antiAliasing = 1`. With a target texture, URP takes the
  MSAA sample count from the texture.
- **So every College-tier capture before this fix ran without the tier's 4× MSAA,** including the 2026-12-06 RTX 4K
  figures. Those figures are therefore optimistic.
- That is also why the glow never appeared in captures.
- Fixes:
  - The capture texture now uses the pipeline asset's MSAA count. `stats.json` records `"msaa"`; the laptop showed
    College = 4 and Laptop = 1.
  - Laptop-tier numbers are unaffected.
- **To do:** re-measure College 4K on the RTX machine.

### Harness robustness

- The first shot settles for 90 frames instead of 20, to absorb shader and pipeline-state compilation after
  entering Play Mode (the RTX session's one-off 8.8 fps reading).
- `stats.json` also records `fps_median` and `worst_ms` per shot, so a single hitch is visible as a hitch.
- `Begin` rejects a zero size.

### Checks re-run after the fix (Laptop tier)

- Mask fidelity: 8/8 IoU 1.00000.
- Wipe: PASS on both sides.
- Map check: ΔE76 3.58, chroma 1.038, hue −4.12°. Within the criteria; the small chroma change, from 1.035, likely
  comes from the longer settle before the capture.

## 2026-12-06 – RTX 4080: College 4K re-measured with the tier's 4× MSAA

- Harness after 5bae34b. Every `stats.json` reports `"msaa": 4`.
- Four runs in the order off r1, on r1, on r2, off r2.
- **S1–S3 target (≥ 30 fps) still met:** the lowest S1–S3 value is 78.5 fps (S1, overlays on, r2).

| Shot | Mean fps, 4 runs | Median fps, 4 runs | Earlier, without MSAA (mean fps) |
|---|---|---|---|
| S1 | 78.5–93.4 | 98.6–101.1 | 86–114 |
| S2 | 82.4–94.2 | 85.7–97.9 | 80–94 |
| S3 | 87.6–95.8 | 94.4–99.5 | 82–104 |
| S4 (tree close-up, slowest) | 47.5–50.8 | 48.5–51.6 | — |
| S5 | 64.7–78.3 | 69.7–80.9 | — |
| S6 | 98.7–105.8 | 110.0–113.2 | — |

- **MSAA costs:** little at S1–S3; the slowest shot, S4, is about 5 % slower than the earlier S4 figures.
- **Worst single frame:** 81.9 ms (S5, on r2). The median for that shot was 76.7 fps, so it was a hitch, not a slow
  shot.
- **Overlays on vs off:** still within run-to-run noise.
- **White glow:** none in any of the six 4K shots with the overlays on. This confirms the 5bae34b fix on the RTX.
- **Change tour, stop A** (x −2710, z 2230): 2018 shows woodland and open ground, 2025 a new street grid with
  buildings. The user reviewed it live on the College tier and liked it.
  - Roads are not year-aware yet (Phase 5.0b), so in 2018 they still run through the woodland.
- **Change tour, all three stops reviewed live by the user ("looked right"):**
  - Sheet: `reports/phase4_lookdev/p4_rtx_change_tour.jpg`, 2018 vs 2025 with overlays off.
  - **A:** woodland and open ground become a street grid with buildings.
  - **B:** more towers in the high-rise cluster, plus a large flat-roofed building.
  - **C:** towers on open ground. A small water body appears at the upper right, where 2018 was vegetation.
  - What appears in 2025 is Overture footprints (current) hidden in 2018 where the 2018 cell was not built-up. It is
    derived from the classification, not a dated construction record; the existing labelling applies.
- **Demo steps** (reset, layers and styles, annotations, F9): all worked. No white glow, including fully zoomed out
  top-down.
- **Console:** 0 errors and 0 warnings in the session.
- **Phase 5 notes from the sheet:**
  - The text dashboard covers about a third of the view.
  - The tilt-shift depth of field at 650 m blurs most of each stop, so the change-tour stops need their own focus
    distance (5.0b).

## 2026-12-06 – Phase 5.0: inventory, overlay prototypes, HUD layout mock-ups (check-in pending)

- **Inventory:** `reports/phase5_ui_inventory.md` lists every item the current dashboard shows, with its source file.
  The 5.7 UI provenance check uses it to make sure nothing is dropped.
- **Overlay prototypes** (`AgentScripts/Phase5Proto.cs`; sheet `reports/phase5_lookdev/p5_overlay_directions.jpg`):
  - Current glass, plus three directions:
    1. Contour: class edges only, near the ground.
    2. Change glow: classes hidden.
    3. Lens: data only inside a circle.
  - Prototype values go through the renderer's MaterialPropertyBlock and are runtime only; nothing is saved.
  - The lens is a new `_Lens` uniform in `UrbanLens/Hologram`, off by default. The shader now skips unlit cells
    through one path, so the lens ring can be drawn.
  - Mask fidelity re-run after the change: 8/8 IoU 1.00000.
- **HUD layout mock-ups** (`reports/phase5_lookdev/hud_mockups.html`): A rail + card, B corner widgets, C bottom dock.
  - Drawn over the Phase 3 final renders, with CSS backdrop blur for the glass.
  - Every number comes from `stats.json` or `change_counts.json`. Hectares from cells use 0.01 ha per cell.
  - Pencil was not running, so the mock-ups were made in HTML instead.
- **Check-in 1 decided (2026-12-06):**
  - **Overlay: lens + change glow.** The model is photoreal by default, and a movable lens shows the data. Inside
    the lens the change glow is the default, with the classes on demand.
  - **HUD: A, rail + card.** Left control rail, right tabbed results card, and a bottom timeline with Transition,
    Wipe and Tour.

## 2026-12-06 – Phase 5.0b: year-aware roads

- **Rule (same as buildings):** a road stretch is hidden in 2018 when its 10 m cell is not built-up in 2018 and is
  built-up in 2025. Derived from the classification, not a dated road record.
- **Data:** `pipeline/phase5/prepare_road_years.py` writes `Assets/UrbanLens/Data/Phase2/road_new_cells.bytes`
  (a bitmask over the 980 × 920 grid, 50,184 cells). It asserts the vegetation → built-up count against
  `change_counts.json` (49,754).
- **Mesh:** `RoadNetwork.Build` flags each dense road vertex. Runs shorter than 5 vertices are cleared, so single
  noisy boundary cells do not punch gaps into a road. The flag goes to UV1.
- **Shader:** `UrbanLens/Road` clips flagged fragments by `UL_YearHere` (new global `_UL_Year`, or the year front
  while the transition or wipe runs), so the roads draw in with the transition and split at the wipe line. Only the
  lit pass clips; depth priming is off on both tiers and roads cast no shadows, so the depth passes need no change.
- **Result:** 47.7 of 1,589.9 km of road hidden in 2018 (3.0 %). Rail is unchanged.
- **Check at stop A** (`reports/phase5_lookdev/p5_roads_A.jpg`, 2018 / 2025 / wipe): the 2018 woodland no longer has
  the 2025 street grid through it; the grid appears in 2025 and splits correctly at the wipe line.
- **Noted for the tour:** the tilt-shift depth of field still blurs most of the frame at 650 m, so the tour stops get
  their own focus distance.

## 2026-12-06 – Phase 5.0b: change tour

- **Keys:** `F1`–`F3` fly to stops A–C; `Esc` or `R` leaves. Panning more than 700 m away or zooming out past 3×
  the stop distance also leaves. The HUD will get buttons for the same `ChangeTour.Go(i)`.
- **Numbers:** `pipeline/phase5/prepare_tour.py` writes `Assets/UrbanLens/Data/tour_stops.json`. It counts each
  500 m window from the same masks and boundary rule as the change view, asserts the whole-ward totals against the
  published counts, and asserts the interior vegetation → built-up counts found when the stops were picked
  (580, 519, 404).
  - Stop A: 1,180 cells vegetation → built-up (580 away from boundaries), 19 built-up → vegetation. Vegetation
    19.50 → 7.78 ha, built-up 3.93 → 15.54 ha.
  - Labels are only directions (north-west, south-east, south), with no claim about what was built.
- **Caption** (temporary OnGUI until the HUD) carries the classification, 2018-unverified and no-causes caveats.
- **Camera:** new `OrbitCamera.FlyTo` (smooth, log-space zoom, a small arc on long flights; any mouse input
  cancels it).
- **Focus:** at a stop the tilt-shift strength drops from 0.03 to 0.012 and the sharp band widens from 4 % to 30 %
  of the focus distance, so the stop is sharp. Leaving restores the values.
- **Wipe:** turning the wipe on at a stop puts the line on the stop (checked: x = −2710 at A).
- **Check:** `reports/phase5_lookdev/p5_tour_A.jpg`, 2018 vs 2025 at stop A with the overlay off.

## 2026-12-06 – Phase 5.0c: data lens with change glow (check-in 1 choice built)

- **`World/DataLens.cs`** (on the world object):
  - On by default. The model is photoreal and the hologram data shows only inside a circle that follows the cursor
    over the diorama (ray marched onto the terrain).
  - Left click pins or unpins it. `L` turns the lens off, which gives the full-field Phase 4 overlay. `-` and `=`
    resize it; the radius is 0.3 × the camera distance (30–1,800 m) times that scale.
  - Inside the lens the change glow is the default. A class key (`C`, `V`, `B`, `W`) switches the lens to classes,
    and `X` brings change back.
  - At a change-tour stop the lens pins on the stop; leaving the tour unpins it.
  - During lookdev runs an unpinned lens is hidden, so the shots stay deterministic.
- **`HologramField.SetLens`** owns the `_Lens` value; the sheet stays enabled with no layers on, so an empty lens still
  shows its ring.
- **Shader:** the ring is now a thin cyan line (about 2–3 px, lower emission) after the first version bloomed into a
  thick white band. Interior change cells pulse gently (`_Pulse` 0.2, a slow sine on the fill).
- **Mask fidelity after the change:** 8/8 at IoU 1.00000 (`p5_lens`; classes, change 64,676 lit, interior 7,174).
- **Sheets:** `reports/phase5_lookdev/p5_lens_first.jpg` (start view, stop A, S2).

## 2026-12-06 – Phase 5.2–5.3: glass HUD, layout A (first build)

- **Blur:** `Rendering/HudBlurFeature` (renderer feature on both tiers, Render Graph) runs a dual Kawase blur of the
  final frame (after post-processing and the annotation overlay) into the global `_UL_HudBlur`.
  - Laptop: 4 levels, output at quarter resolution. College: 5 levels, output at half resolution.
  - It runs only for the main camera and only while the HUD is visible (`HudBlurFeature.Wanted`), so `Tab` and
    lookdev runs skip it. If the frame goes straight to the back buffer, it logs once and the panels fall back to a
    plain tint.
- **`UrbanLens/GlassPanel`** (uGUI shader) with `UI/GlassGraphic`: rounded corners from a signed distance, tint over
  the blurred frame, top sheen, 1 px rim, frost grain. Pills and swatches use the same shader without the blur.
- **`UI/HudController`** (on the manager, next to the dashboard): left rail (year, data lens, change, classes, style,
  labels, reset, relief), right card with tabs (Overview, Change, Water, Accuracy, About) and a bottom timeline
  (2018 and 2025 as the only two points, a marker that follows the transition front, Transition and Wipe buttons,
  the "no intermediate data" caption). Change tab has the tour buttons. A key strip lists all keys.
  - Every text and number comes from the dashboard's own builders, now shared as static methods
    (`BuildAreaStats`, `BuildWaterStats`, `BuildAccuracy`, `Methodology`, `Limitations`, `TerrainNote`), so the
    wording is identical. The change caveat and "2025 validated against 2021 labels; 2018 unverified" sit on their
    tabs, in caveat style.
  - The old dashboard is hidden and stays as a fallback on `F10` until the 5.7 provenance check passes. `Tab` hides
    the HUD.
  - Text: legacy uGUI Text in IBM Plex Sans Medium (OFL; the font file now ships in `Assets/UrbanLens/Fonts/` with
    `OFL_IBMPlex.txt`, CREDITS updated). Other weights and Plex Mono are not added yet.
- **Fixes found while testing:**
  - The lookdev runner re-enabled every canvas after a run, which would bring back the hidden dashboard; it now
    restores only the canvases it turned off.
  - A hidden lens (during lookdev) sent "no lens", so lookdev shots showed the full change field. A hidden lens now
    lights nothing and the sheet is switched off. `Phase4Holo.Show` turns the lens off, so the Phase 4 renders still
    get the full field.
- **Checks:**
  - HUD cost, interleaved on/off in the Game view (Laptop tier): S1 −0.9 ms, S2 +0.8 ms, within noise; the budget is
    2 ms.
  - Mask fidelity 8/8 IoU 1.00000 (`p5_hud`).
  - Lookdev S1–S6 (HUD hidden) 26–27 / 29 / 30–33 / 23–24 / 21–27 / 23–26 fps, lower than the Phase 3.9 runs
    (35/36/44/32/39/34). The new Phase 5 parts are idle during these shots and switching the hologram sheet off made
    no difference, so this is probably thermal drift (seen before, about 6 fps); to re-measure on a cool machine.
- **Sheets:** `reports/phase5_lookdev/p5_hud_v2.jpg` (overview), `p5_hud_tabs.jpg` (Change and About tabs).
- **Fonts (same day, user approved the download):** IBM Plex Sans Regular and SemiBold and IBM Plex Mono Regular and
  Medium, from IBM's official repository (`packages/plex-sans`, `packages/plex-mono`, raw TTF), with the official
  OFL 1.1 licence replacing the copy made earlier. The HUD now uses SemiBold for titles (instead of faux bold),
  Regular for body text, Medium for buttons, and Mono for the area and NDWI statistics blocks. Plex Mono Medium is
  there for the chart numbers (5.4).

## 2026-12-06 – Phase 5.4: animated charts (check-in 2 decided: all four approved)

- **Transition matrix:** `pipeline/phase4/prepare_change.py` now also writes the full 3 × 3 matrix to
  `change_counts.json` (`m_<from>_<to>` and `m_<from>_<to>_interior`). New asserts: each 2018 row and each 2025 column
  adds up to the per-year pixel counts in `stats.json`; the off-diagonal cells add up to 64,676 changed and 7,174
  interior; vegetation → built-up and built-up → vegetation match the published counts. `holo_change.png` is
  byte-identical after the rerun.
  - Changed cells (all / interior): vegetation → built-up 49,754 / 6,656; built-up → vegetation 12,283 / 151;
    vegetation → water 1,067 / 281; water → vegetation 865 / 59; water → built-up 430 / 17; built-up → water 277 / 10.
- **Charts** (uGUI meshes, no chart library; `UI/HudCharts.cs`, `ChartBar.cs`, `FlowGraphic.cs`):
  - Overview: class area 2018 and 2025 as paired bars per class on one axis from zero; the selected year is solid, the
    other outlined.
  - Change: flow ribbons 2018 class → 2025 class for changed cells only (the unchanged diagonal would dwarf them; said
    on the chart). Widths are linear in cell count on one scale, with a 1 px minimum for the smallest flows. Interior
    cells solid, boundary-adjacent cells faint (the plan said hatched; faint reads better at this size). "Interior
    only" (X) drops the faint part on the same scale. The exact table (all, interior) is under the chart in Plex Mono.
  - Water: NDWI > 0.3 mask, 2018 and 2025, from zero.
  - Accuracy: overall accuracy and per-class precision and recall on a 0–1 axis; water precision in the caveat
    colour with its caveat, plus the "2025 validated against 2021 labels; 2018 unverified" line.
  - Bars grow from zero and count up when a tab opens (0.9 s, staggered); ribbons grow left to right (1.1 s). At
    rest every label is the source value with the dashboard's rounding (F2 hectares, F3 metrics, % with 2
    decimals).
  - All card pages now scroll.
- **Sheet:** `reports/phase5_lookdev/p5_charts_checkin2.jpg` (four tabs at rest).
- **Check-in 2 decided (2026-12-06):** the user approved all four charts as built (class areas, change flows, NDWI
  water, accuracy). The chart set is now fixed; anything extra goes on a later list.

## 2026-12-06 – Phase 5.5: hover readout

- **`UI/HudHover.cs`:** a small glass tooltip at the cursor with the 10 m cell's grid position (column, row from the
  north), its class in 2018 and 2025, and, if it changed, whether the change is boundary-adjacent (probable classifier
  noise) or interior. Outside the ward it says "Outside the study mask".
- **Same data as the hologram:** it reads a CPU copy of `holo_change.png` (now imported readable, same pixels) with the
  shader's cell indexing.
- **Only where data is drawn:** it shows only while the hologram is on, and inside the lens when the lens is on, so it
  never labels the photoreal surface. Hidden over the HUD, while orbiting or panning, and with the HUD (`Tab`).
- **Checks:**
  - The CPU lookup reproduces `prepare_tour.py` exactly for all three stop windows (ward cells, changed, interior,
    vegetation → built-up) and the whole-ward totals (64,676 changed, 7,174 interior, 49,754 vegetation → built-up).
  - Two hovered cells at stop A agree with the pipeline rasters: (220, 238) vegetation → built-up, boundary-adjacent;
    (214, 230) vegetation → built-up, interior.
  - Sheet: `reports/phase5_lookdev/p5_hover_A.jpg`.
- **Test hook:** `DataLens.CursorOverride` (null in normal use) lets agent scripts place a virtual cursor; the Input
  System overwrote a simulated mouse position on the next frame.

## 2026-12-06 – Phase 5.6: onboarding and chart info

- **Key hint** (`UI/HudOnboarding.cs`): a glass panel over the timeline lists every key (keys in the accent colour)
  and the mouse controls. It shows at each start, fades after the first key or click (once it has been up 1.5 s),
  and `?` shows or hides it again. It replaces the small always-on key strip. It is shown every session rather than
  once ever, because demos start fresh.
- **Info (i) expanders** on all four charts: the source file and its caveat, in caveat style, hidden until
  clicked. The flow chart's boundary figure (57,502 of 64,676, 88.9 %) is built from `change_counts.json` at run time,
  like the rest of the card.
- Methodology, Limitations and Accuracy were already in the card unabridged (About and Accuracy tabs, 5.3).
- **Sheet:** `reports/phase5_lookdev/p5_onboarding.jpg` (hint at start; hint faded with the flow-chart info open).

## 2026-12-06 – Phase 5.7: UI provenance, dashboard removed, checks

- **UI provenance check** (`pipeline/phase5/ui_provenance.py`, PASS):
  - Input: `AgentScripts/Phase5Ui.Dump` writes every visible HUD text at rest (charts settled, (i) expanders open,
    key hint up) for 2 states (2025 + all change; 2018 + interior only) × 5 tabs.
  - Every number must match a source value from `stats.json`, `change_counts.json`, `ward_bounds.json` or
    `tour_stops.json`, in a format the UI uses (0–4 decimals, thousands separators, % from a fraction).
  - Otherwise it must come from a listed derivation (area change and %, NDWI net change and %, classified pixel
    totals, boundary share, bounding box km) or be a listed runtime value (DEM 735–942 m, exaggeration ×1.5, road km
    47.7 of 1,589.9). Labels such as years, product names, F-keys and fixed resolutions are listed with reasons.
  - Result: 188 numbers (144 source, 24 derived, 20 runtime), 0 unmatched.
  - Inventory: every sentence of the Phase 1 dashboard (48 texts, frozen in `pipeline/phase5/dashboard_texts.json`)
    is on the HUD or in a short reworded list that says where it went (for example the "Keyboard:" lines went to
    the key hint).
  - Negative test: a dump with one value changed (1932.42 → 1932.43) and an invented sentence fails on both.
  - Rounding note: C# formats 0.7565 as "0.757" (half away from zero on the shortest decimal form). The checker
    accepts that form as well as Python's.
- **Two inventory items had been dropped in 5.3 and are restored:**
  - Per-class opacity sliders (0–1, as before), on each class chip's row in the rail. `HologramField` scales each
    class by the layer opacity, so the control was live.
  - The 9th limitation from the 5.0 inventory (roads hidden in 2018, 47.7 of 1,589.9 km, by the classification rule),
    on the About tab, with the lengths `RoadNetwork` measures at load.
- **Phase 1 dashboard removed:** `DashboardController` was taken out of the scene, then deleted (`git rm`). Its text
  builders moved verbatim to `UI/HudText.cs`. The HUD now makes its own EventSystem (Input System UI module). `F10`
  is gone from the key hint. The agent setup scripts wire `change_counts.json` to the HUD directly.
  A pointer raycast through the EventSystem reaches the right HUD buttons.
- **Checks after removal:**
  - Mask fidelity 8/8 IoU 1.00000 (`p5_ui`; change 64,676 lit, interior 7,174).
  - Wipe check PASS (west = 2018, east = 2025, mean |diff| 0.000).
  - Map check unchanged: ΔE76 3.58, chroma ratio 1.038, hue −4.1°.
- **HUD cost, Laptop tier**, at S1–S6:
  - The first runs alternated on, off, on, off. They charged warm-up after each camera move to the HUD: S1's first
    "on" sample was 43.1 ms and 39.7 ms.
  - The runner now settles 120 frames at each view and measures on, off, off, on (ABBA), so drift cancels.
  - Result: S1 +1.9, S2 +1.4, S3 +0.3, S4 +0.4, S5 −1.4, S6 +0.8 ms. All are within the 2 ms budget; S1 is close
    to it.
  - Measured before the opacity sliders and the roads line were added (three small sliders and one text).
  - 4K on the college GPU is on the checklist (10b).
- **Sheet:** `reports/phase5_lookdev/p5_00_hud_review.jpg` (Overview tab with the rail, About tab with the roads
  bullet, and the check results).
  - The plan named a "dashboard vs HUD" sheet. The dashboard was deleted before it was captured as an image, so
    its record is the frozen text inventory and git history (commit b237b7f and earlier).

## 2026-12-06 – Showcase stills for the report

- Five 1920×1080 stills in `reports/showcase/` (JPG, captions in its README): hero diorama, whole-ward change field,
  comparison wipe at stop B, street close-up, and the full app with the data lens pinned at stop A.
- Taken with `AgentScripts/Phase5Showcase.cs` on the College tier. It fixes the Game view at 1920×1080 by reflection, so
  ScreenCapture includes the HUD at full size, and it changes no data.
- The app shot is staged directly at stop A rather than with the tour, because the tour caption covers the HUD card.
  Statistics callouts are off in the overview shots so they don't cover the model.
- Fix found while shooting: the Slider stretched each handle to its own height plus 14 px, so the knobs drew as tall
  bars. They are now 14 px round knobs (relief and opacity sliders).

## 2026-12-06 – Scope: AR dropped; Phase 6 is the final run on the college GPU

- **AR on Android is out of scope** (user decision). It was removed from the README, the plans and the results
  summary, and the project is called UrbanLens (not "UrbanLens AR") in docs and pipeline titles.
- **Phase 6** (`reports/phase6_plan.md`) is now the final stretch: the college GPU session and the presentation
  runbook. It absorbs `college_session_checklist.md` (removed) and the Phase 5 leftover (HUD cost at 4K).
- **Showreel** (`Scripts/World/Showreel.cs`, key `P`): a 75 s automatic run made only of existing controls:
  1. hero arc;
  2. year transition at the ward centre;
  3. whole-ward change field;
  4. wipe sweep at stop B;
  5. street close-up;
  6. finale on the full HUD at stop A.
  It adds no data or captions of its own. Frame check on the laptop (`ShowreelFrames.Run`): it ran 74.6 s, every
  segment showed as intended, and there were no console errors.
- **Standalone build** (`AgentScripts/Phase6Build.cs`, output `unity/UrbanLens/Build/UrbanLens/`, git-ignored) as a
  presentation fallback.
  - The first build failed: `UniversalRenderPipelineGlobalSettings` had `m_AssetVersion: 11`, written by the newer
    Unity the project was created in before the downgrade to 6000.3.29f1. URP 17.3's last version is 10, so the
    build validator rejected it, while the editor loaded it without complaint.
  - Setting it to 10 changes no settings: URP's migrations only run for lower versions.
  - A build also switches Unity Connect on in `UnityConnectSettings`; that change was reverted.
- **Build result:** succeeded (0 errors, 313 MB, 13.4 min on the laptop). A 45 s windowed smoke run of the build:
  - the world built in 1.3 s, with the same terrain and road figures as the editor;
  - no errors or exceptions in the player log;
  - the tier logic picked Laptop on the Iris Xe.
  The Iris Xe reports 8,034 MB of shared memory, so the Intel check is what keeps it off the College tier.
- **Tier in builds:** standalone builds default to the Laptop quality level. `QualityTier.PickForBuild` now selects
  College in a build (not in the editor) on a discrete GPU with at least 6 GB of video memory. F9 still toggles.
