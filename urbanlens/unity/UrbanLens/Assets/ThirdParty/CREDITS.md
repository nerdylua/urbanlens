# Third-party assets and data

## 3D assets
| Asset | Source | Author | Licence | Changes |
|---|---|---|---|---|
| Jacaranda Tree (`PolyHaven/JacarandaTree`) | https://polyhaven.com/a/jacaranda_tree | Rico Cilliers, Rob Tuytel | CC0 | Game LODs made in Blender: LOD_A (~52k faces) and LOD_B (~12k faces) keep the main trunk/branch island (decimated) and a random 2.5% / 0.5% of leaf clusters scaled x3 / x6. Impostor images rendered from LOD0; re-baked in Phase 3.6 as unlit albedo + card-space normal atlas (front/side/top). |
| Island Tree 01 (`PolyHaven/IslandTree01`) | https://polyhaven.com/a/island_tree_01 | Rob Tuytel, Rico Cilliers | CC0 | LOD_A (~21k faces) / LOD_B (~6k): leaf islands replaced by single quads, branches and trunk decimated (`pipeline/phase3/blender_tree_lods.py`); impostor atlas from LOD0. Used as an illustrative broadleaf species. |
| "Palm Tree PNG Realistic" (`Sketchfab/CoconutPalm`) | https://sketchfab.com/3d-models/f7127a9fc22547b2880de52de2da7ca2 | 00amza | CC BY 4.0 | Scaled to 16 m, re-exported as FBX; impostor atlas rendered in Blender, top view synthesised from the front-view crown (`palm_top_view.py`). |
| Shrub 04 (`PolyHaven/Shrub04`) | https://polyhaven.com/a/shrub_04 | Rico Cilliers | CC0 | Nine plants clumped and scaled to 1.4 m, rendered to an impostor atlas only (no mesh shipped). Illustrative ground cover. |
| Brown Photostudio 02 HDRI (`PolyHaven/HDRI`) | https://polyhaven.com/a/brown_photostudio_02 | Poly Haven | CC0 | 2k, rotated about the vertical axis so the key light faces north-west (`pipeline/phase3/prep_hdri.py`). |
| Studio Small 08 HDRI (`PolyHaven/HDRI`) | https://polyhaven.com/a/studio_small_08 | Poly Haven | CC0 | 2k, rotated as above. |
| Kloofendal 48d Partly Cloudy (Pure Sky) HDRI (`PolyHaven/HDRI`) | https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky | Poly Haven | CC0 | 2k, rotated as above. |
| Wood Table 001 texture (`PolyHaven/WoodTable`) | https://polyhaven.com/a/wood_table_001 | Dimitrios Savva, Rico Cilliers | CC0 | 2k; ARM map split into URP metallic-smoothness and occlusion maps; also darkened (ebonised) for the diorama plinth and baked under the apron inlays (`pipeline/phase3/prep_plinth.py`). |
| Cinzel font (baked into `UrbanLens/Textures/Plinth/apron_*.png`) | https://github.com/google/fonts/tree/main/ofl/cinzel | Natanael Gama | SIL OFL 1.1 | Nameplate lettering rendered to texture; the font file is not shipped. |
| IBM Plex Sans (Regular, Medium, SemiBold) and IBM Plex Mono (Regular, Medium) | https://github.com/IBM/plex (packages/plex-sans, packages/plex-mono, downloaded 2026-12-06) | IBM Corp. | SIL OFL 1.1 | Plaque and scale-bar lettering (Medium, baked to texture), and since Phase 5 the HUD text. The font files ship in `Assets/UrbanLens/Fonts/` with the official licence `OFL_IBMPlex.txt`. |
| Beige Wall 001 texture (`PolyHaven/BuildingTextures`) | https://polyhaven.com/a/beige_wall_001 | Poly Haven | CC0 | 1k; diffuse converted to a neutral greyscale detail map (`facade_detail_1k.png`, mean 0.5), normal map used as-is. |
| Concrete Floor Worn 001 texture (`PolyHaven/BuildingTextures`) | https://polyhaven.com/a/concrete_floor_worn_001 | Poly Haven | CC0 | 1k diffuse and normal, used for rooftops. |
| Aerial Grass Rock texture (`PolyHaven/GroundTextures`) | https://polyhaven.com/a/aerial_grass_rock | Rob Tuytel | CC0 | 1k; diffuse reduced to high-passed luminance (R of `ground_detail_1k.png`), normal map as-is. |
| Dirt Aerial 02 texture (`PolyHaven/GroundTextures`) | https://polyhaven.com/a/dirt_aerial_02 | Rob Tuytel | CC0 | 1k; as above (G channel). |
| Gravel Concrete texture (`PolyHaven/GroundTextures`) | https://polyhaven.com/a/gravel_concrete | Dario Barresi, Charlotte Baglioni | CC0 | 1k; as above (B channel). |
| Aerial Asphalt 01 texture (`PolyHaven/GroundTextures`) | https://polyhaven.com/a/aerial_asphalt_01 | Rob Tuytel | CC0 | 1k diffuse reduced to high-passed luminance (A channel of `ground_detail_1k.png`), used for road grain. |

## Geodata (see `Assets/UrbanLens/Data/Phase2/*meta*.json` and `reports/decisions.md`)
- Copernicus DEM GLO-30: (c) DLR e.V. 2010-2014 and (c) Airbus Defence and Space GmbH 2014-2018, provided under COPERNICUS by the European Union and ESA.
- Sentinel-2 imagery: contains modified Copernicus Sentinel data [2018, 2025], processed by ESA (via Element 84 Earth Search, AWS Open Data).
- Buildings and roads: (c) Overture Maps Foundation; OpenStreetMap contributors (ODbL); Google Open Buildings (CC BY 4.0); Microsoft Global ML Building Footprints (ODbL).
- Building heights: GHSL GHS-BUILT-H R2023A, European Commission JRC (CC BY 4.0).
