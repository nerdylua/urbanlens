# College GPU session checklist (Phase 3.9, Phase 4 steps added)

Everything that needs the strong campus GPU. On the laptop (Intel Iris Xe) the College tier renders correctly but
slowly (measured 19 fps on S3 and 5 fps on S4 at 1600×900), so final captures wait for this session.

## Before the session
- [ ] Pull `main` from `nerdylua/urbanlens`. Open `unity/UrbanLens` in **Unity 6000.3.29f1** (the same editor version as the laptop; a different version will re-import and may upgrade assets).
- [ ] Wait for the first import to finish. It covers shaders, the 8k plinth textures and the tree FBXs, about 10–20 min on first open.
- [ ] Bring this checklist and `reports/phase3_plan.md`.

## Tier settings (already in the project, nothing to edit)
| | Laptop | College |
|---|---|---|
| Quality level / URP asset | `Laptop` / `UrbanLens_Laptop_RP` | `College` / `UrbanLens_College_RP` |
| MSAA | off | 4× |
| Main-light shadows | 2048, 2 cascades, range 1.4 × camera distance | 8192, 4 cascades, range 3.2 × camera distance |
| SSAO | half-res, 1 sample set | full-res, 2 sample sets, longer falloff |
| Tilt-shift DOF samples | 22 | 64 |
| Tree LOD near / mid | 110 m / 320 m | 260 m / 700 m |
| Mid-LOD tree shadows | off | on |

## In the session
1. Open `Assets/Scenes/SampleScene.unity` and enter Play Mode.
2. Switch to the College tier: press **F9** in the Game view, or run `unity command script run --file AgentScripts/Lookdev.cs --entry Lookdev.Tier --args '["College"]'`.
3. Set the Game view to **3840×2160** (4K) for interactive checks.
4. Take the 4K lookdev set:
   `Lookdev.ShootAt` with args `["p3_college_4k", 3840, 2160]`. Output goes to `Screenshots/lookdev/p3_college_4k/`.
5. Run the integrity check on the College tier:
   `Lookdev.MapCheck ["p3_college_mapcheck"]`, then `python pipeline/phase3/map_check.py p3_college_mapcheck`. Expect ΔE76 ≈ 3.6 and chroma ≈ 1.03. The College tier must not change the map colours.
6. Record S1–S6 fps from `stats.json`. Target is ≥ 30 fps at 4K on S1–S3; if lower, lower MSAA to 2× first.
7. Cinematic: Phase 6, not built yet. Skip it in this session.
8. Phase 4 overlays at 4K: `unity command script run --file AgentScripts/Phase4Holo.cs --entry Phase4Holo.ShootAt --args '["p4_college_4k","all",3840,2160]'`.
   Repeat with `"change"` in place of `"all"` (tag `p4_college_4k_change`). Output goes to `Screenshots/lookdev/<tag>/`.
9. Phase 4 integrity on the College tier (it must match the laptop exactly):
   - `Phase4Holo.Fidelity ["college",0]`, then `python pipeline/phase4/mask_fidelity.py college`. Expect IoU 1.00000 on all 8 lines.
   - `Phase4Holo.WipeCheck ["college_all","all"]`, then `python pipeline/phase4/wipe_check.py college_all`. Expect PASS on both sides.
10. Interactive check at 4K: press `T` (transition), `Y` (wipe, then drag), `X` (change view) and `N` (annotations), and note any stutter.
10b. Phase 5.7, glass HUD at 4K: `unity command script run --file AgentScripts/Phase5Hud.cs --entry Phase5HudPerf.Run`
   (HUD on vs off at S1–S6; writes `Screenshots/lookdev/p5_hud_perf.json` after about 3 minutes). Budget 2 ms.
   Then check that the HUD text is sharp at 4K and the blur has no seams.
11. Copy `Screenshots/lookdev/p3_college_4k/`, `p4_college_4k*/` and the cinematic back to the laptop. Screenshots are not in git.

## Results so far (RTX 4080 Laptop GPU, 2026-12-06; details in `decisions.md`)
- 4K College tier: S1–S3 at 80–114 fps (target ≥ 30 met), S4 48–53 fps. All three integrity checks pass.
- **Before a session on a gaming laptop:** set the vendor power profile to Turbo/Performance with the charger in.
  The machine powered off twice on the Silent profile during 4K shoots.
- Unity opens an Untitled scene on a fresh clone: open `Assets/Scenes/SampleScene.unity` first.
- If `uv run` fails with "Missing expected target directory for Python minor version link", pass
  `--python <path to the uv-managed python.exe>`.
- The white glow spots were a College-tier MSAA bug in the ward fence, fixed 2026-12-06.
- College 4K re-measured with 4× MSAA (2026-12-06): S1–S3 at 78.5 fps or more, S4 about 48–51 fps. The target is
  still met.
- Demo walkthrough and change tour done on the RTX (2026-12-06): all steps looked right. Sheet: `reports/phase4_lookdev/p4_rtx_change_tour.jpg`.

## Not needed on the college GPU
- Data pipeline and Blender steps: all outputs are already committed to the Unity project.
- The Laptop tier meets its targets on the laptop (S1/S2 ≥ 30 fps, S3 ≥ 24 fps; measured 35/36/44/32/39/34 for S1–S6).
