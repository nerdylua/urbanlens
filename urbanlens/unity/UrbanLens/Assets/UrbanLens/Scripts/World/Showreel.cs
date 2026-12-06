using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UrbanLens.Core;
using UrbanLens.UI;
using Year = UrbanLens.Core.OverlayLayerController.Year;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 6 showreel: press P for a ~75 s automatic camera run through the project, for the presentation opener
    /// and for screen recording. P or Esc stops it. It only drives existing controls (camera flights, year
    /// transition, change view, wipe, data lens, HUD tab), so everything on screen is the same data as in
    /// interactive use, with the same captions. It ends on the full HUD at change-tour stop A, ready to take over.
    /// </summary>
    public class Showreel : MonoBehaviour
    {
        public static bool Playing { get; private set; }

        private StudyAreaManager study;
        private Camera.OrbitCamera orbit;
        private YearFront front;
        private DataLens lens;
        private ChangeTour tour;
        private Annotations notes;
        private HudController hud;
        private Coroutine run;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (FindAnyObjectByType<StudyAreaManager>() == null || FindAnyObjectByType<Showreel>() != null) return;
            new GameObject("Showreel").AddComponent<Showreel>();
        }

        private void Start()
        {
            study = FindFirstObjectByType<StudyAreaManager>();
            front = FindFirstObjectByType<YearFront>();
            lens = FindFirstObjectByType<DataLens>();
            tour = FindFirstObjectByType<ChangeTour>();
            notes = FindFirstObjectByType<Annotations>();
            hud = FindFirstObjectByType<HudController>();
            if (UnityEngine.Camera.main != null) orbit = UnityEngine.Camera.main.GetComponent<Camera.OrbitCamera>();
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (kb.pKey.wasPressedThisFrame) { if (Playing) Stop(); else Play(); }
            else if (Playing && kb.escapeKey.wasPressedThisFrame) Stop();
        }

        public void Play()
        {
            if (Playing || study == null || orbit == null) return;
            run = StartCoroutine(Run());
        }

        public void Stop()
        {
            if (run != null) StopCoroutine(run);
            run = null;
            Finish();
        }

        private void Finish()
        {
            Playing = false;
            DataLens.CursorOverride = null;
            if (front != null && front.Current == YearFront.Mode.Wipe) front.SetWipe(false);
            if (hud != null) hud.SetVisible(true);
        }

        private static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        private IEnumerator Run()
        {
            Playing = true;
            // Clean stage: 2025, no overlays, no lens, HUD and key hint hidden, no hover tooltip.
            if (tour != null && tour.Current >= 0) tour.Leave();
            if (front != null) front.SetWipe(false);
            if (lens != null) lens.SetOn(false);
            DataLens.CursorOverride = new Vector2(-500, -500);
            study.SetChangeView(StudyAreaManager.ChangeView.Off);
            study.SetCombinedVisible(false);
            foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) study.SetLayerVisible(c, false);
            if (notes != null) notes.Visible = false;
            if (hud != null) { hud.SetHint(false); hud.SetVisible(false); }
            study.SetYear(Year.Y2025);

            // 1. Hero: the tabletop model in its studio, slow arc.
            orbit.SetView(-5f, 22f, 12500f, Vector2.zero);
            yield return Wait(0.5f);
            orbit.FlyTo(38f, 31f, 9800f, new Vector2(0, -200), 11f);
            yield return Wait(11f);

            // 2. Year transition over the ward centre: back to 2018, then the sweep to 2025 (buildings rise).
            orbit.FlyTo(30f, 30f, 1900f, new Vector2(2500, -500), 5f);
            study.SetYear(Year.Y2018);
            yield return Wait(5.5f);
            orbit.FlyTo(48f, 29f, 1700f, new Vector2(2500, -500), 7f);
            study.SetYear(Year.Y2025);
            yield return Wait(7f);

            // 3. The 2018 -> 2025 change field over the whole ward.
            study.SetChangeView(StudyAreaManager.ChangeView.All);
            orbit.FlyTo(338f, 40f, 6400f, new Vector2(300, -200), 6f);
            yield return Wait(6f);
            orbit.FlyTo(352f, 44f, 5600f, new Vector2(300, -300), 6f);
            yield return Wait(6f);

            // 4. Comparison wipe at stop B: the line sweeps west to east.
            study.SetChangeView(StudyAreaManager.ChangeView.Off);
            orbit.FlyTo(18f, 33f, 1500f, new Vector2(3830, -2140), 5f);
            yield return Wait(5f);
            if (front != null)
            {
                front.SetWipe(true, 3330f);
                for (float t = 0; t < 8f; t += Time.unscaledDeltaTime)
                {
                    front.SetWipeX(Mathf.Lerp(3330f, 4330f, Mathf.SmoothStep(0, 1, t / 8f)));
                    yield return null;
                }
                yield return Wait(1f);
                front.SetWipe(false);
            }

            // 5. Street scale: buildings, roads and trees.
            orbit.FlyTo(52f, 22f, 300f, new Vector2(3755, -705), 5f);
            yield return Wait(5f);
            orbit.FlyTo(78f, 19f, 250f, new Vector2(3755, -705), 7f);
            yield return Wait(7f);

            // 6. Finale: change-tour stop A with the data lens pinned and the full HUD on the Change tab.
            study.SetChangeView(StudyAreaManager.ChangeView.All);
            orbit.FlyTo(20f, 40f, 1900f, new Vector2(-2710, 2230), 5f);
            yield return Wait(5f);
            if (lens != null) { lens.SetOn(true); lens.PinAt(new Vector2(-2710, 2230)); }
            if (hud != null) { hud.ShowTab(1); hud.SetVisible(true); }
            yield return Wait(1f);
            run = null;
            Finish();
        }
    }
}
