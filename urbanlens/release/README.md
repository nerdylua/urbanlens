# UrbanLens – Windows build

`UrbanLens-Windows-x64.zip` is the standalone app (Unity 6000.3.29f1, Windows x64, built 2026-12-06 from the commit
that added this file). It is stored with Git LFS.

**Run:** unzip anywhere and double-click `UrbanLens/UrbanLens.exe`. No Unity install is needed.

- On a discrete GPU with at least 6 GB of video memory it starts on the College quality tier; otherwise the Laptop
  tier. `F9` toggles.
- `P` plays the 75 s showreel; `?` shows every key. `Alt`+`F4` quits.
- Presentation runbook: `reports/phase6_plan.md`.

**Get it:** `git lfs pull` in a clone, or download the zip from the GitHub file page. To clone without it, set
`GIT_LFS_SKIP_SMUDGE=1` before `git clone` / `git pull`.

**Rebuild:** in the Unity editor (Edit Mode), run `AgentScripts/Phase6Build.cs` `Phase6Build.Run`, then zip
`unity/UrbanLens/Build/UrbanLens/` without the `_BurstDebugInformation_DoNotShip` folder.
