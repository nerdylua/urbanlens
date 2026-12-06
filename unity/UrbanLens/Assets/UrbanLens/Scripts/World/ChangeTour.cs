using System.Collections.Generic;
using UnityEngine;
using UrbanLens.Camera;

namespace UrbanLens.World
{
    /// <summary>
    /// Phase 5.0b change tour: F1-F3 fly the camera to the stops in Data/tour_stops.json (places with much
    /// vegetation -> built-up change away from class boundaries; numbers from pipeline/phase5/prepare_tour.py).
    /// While at a stop the depth of field widens so the stop is sharp, the wipe (Y) starts on the stop, and a caption
    /// shows the stop's own counts. Esc, R or moving well away leaves the tour and restores the depth of field.
    /// </summary>
    public class ChangeTour : MonoBehaviour
    {
        public struct Stop
        {
            public string Id, Label;
            public float X, Z, Yaw, Pitch, Distance;
            public string Caption;
        }

        [SerializeField] private TextAsset tourJson;
        [Tooltip("Depth of field while at a stop: blur strength and sharp band (fraction of focus distance).")]
        [SerializeField] private float stopStrength = 0.012f;
        [SerializeField] private float stopFocusRange = 0.3f;
        [SerializeField] private float flySeconds = 2.5f;

        private readonly List<Stop> stops = new();
        private OrbitCamera orbit;
        private TiltShiftController tilt;
        private YearFront front;
        private float savedStrength, savedRange;
        private YearFront.Mode lastMode;

        public IReadOnlyList<Stop> Stops => stops;
        /// <summary>Index of the stop the camera is at or flying to, or -1.</summary>
        public int Current { get; private set; } = -1;
        public bool CaptionVisible { get; set; } = true;

        private void Awake()
        {
            if (tourJson == null) { Debug.LogWarning("[UrbanLens] ChangeTour: no tour_stops.json assigned"); return; }
            var root = (Dictionary<string, object>)Data.MiniJson.Parse(tourJson.text);
            foreach (Dictionary<string, object> s in (List<object>)root["stops"])
            {
                float F(string k) => System.Convert.ToSingle(s[k], System.Globalization.CultureInfo.InvariantCulture);
                int I(string k) => System.Convert.ToInt32(s[k]);
                var a18 = (Dictionary<string, object>)s["area_ha_2018"];
                var a25 = (Dictionary<string, object>)s["area_ha_2025"];
                string Ha(Dictionary<string, object> d, string k) =>
                    System.Convert.ToDouble(d[k], System.Globalization.CultureInfo.InvariantCulture).ToString("N2", System.Globalization.CultureInfo.InvariantCulture);
                var st = new Stop
                {
                    Id = (string)s["id"], Label = (string)s["label"],
                    X = F("x"), Z = F("z"), Yaw = F("yaw"), Pitch = F("pitch"), Distance = F("distance"),
                };
                st.Caption =
                    $"Stop {st.Id} ({st.Label}), {I("window_m")} m x {I("window_m")} m window\n" +
                    $"Vegetation → built-up: {I("veg_to_built"):N0} cells ({I("veg_to_built_interior"):N0} away from class boundaries). " +
                    $"Built-up → vegetation: {I("built_to_veg"):N0}.\n" +
                    $"Vegetation {Ha(a18, "vegetation")} → {Ha(a25, "vegetation")} ha, built-up {Ha(a18, "builtup")} → {Ha(a25, "builtup")} ha (2018 → 2025).\n" +
                    "Classification-derived; 2018 accuracy unverified; causes not attributed.   1 / 2 year · T transition · Y wipe · Esc leave";
                stops.Add(st);
            }
        }

        private void Start()
        {
            var cam = UnityEngine.Camera.main;
            if (cam != null) { orbit = cam.GetComponent<OrbitCamera>(); tilt = cam.GetComponent<TiltShiftController>(); }
            front = FindFirstObjectByType<YearFront>();
        }

        /// <summary>Fly to stop i (0-based).</summary>
        public void Go(int i)
        {
            if (orbit == null || i < 0 || i >= stops.Count) return;
            if (Current < 0 && tilt != null) { savedStrength = tilt.Strength; savedRange = tilt.FocusRange; }
            Current = i;
            var s = stops[i];
            orbit.FlyTo(s.Yaw, s.Pitch, s.Distance, new Vector2(s.X, s.Z), flySeconds);
            if (tilt != null) { tilt.Strength = stopStrength; tilt.FocusRange = stopFocusRange; }
            if (front != null && front.Current == YearFront.Mode.Wipe) front.SetWipeX(s.X);
            var lens = FindFirstObjectByType<DataLens>();
            if (lens != null && lens.On) lens.PinAt(new Vector2(s.X, s.Z));   // the data lens sits on the stop
        }

        /// <summary>Leave the tour: restore the depth of field (the camera stays where it is).</summary>
        public void Leave()
        {
            if (Current < 0) return;
            Current = -1;
            var lens = FindFirstObjectByType<DataLens>();
            if (lens != null) lens.Pinned = false;
            if (tilt != null) { tilt.Strength = savedStrength; tilt.FocusRange = savedRange; }
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null)
            {
                if (kb.f1Key.wasPressedThisFrame) Go(0);
                if (kb.f2Key.wasPressedThisFrame) Go(1);
                if (kb.f3Key.wasPressedThisFrame) Go(2);
                if (kb.escapeKey.wasPressedThisFrame || kb.rKey.wasPressedThisFrame) Leave();
            }
            if (Current < 0 || orbit == null) { lastMode = front != null ? front.Current : YearFront.Mode.Off; return; }

            var s = stops[Current];
            // Moving well away (pan or zoom out) ends the tour stop.
            if (!orbit.Flying && ((orbit.Pan - new Vector2(s.X, s.Z)).magnitude > 700f || orbit.Distance > s.Distance * 3f)) { Leave(); return; }
            // Turning the wipe on at a stop puts the line across the stop instead of the grid centre.
            if (front != null)
            {
                if (front.Current == YearFront.Mode.Wipe && lastMode != YearFront.Mode.Wipe) front.SetWipeX(s.X);
                lastMode = front.Current;
            }
        }

        private void OnGUI()
        {
            if (Current < 0 || !CaptionVisible) return;
            float h = Screen.height;
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(h * 0.018f), wordWrap = true };
            var r = new Rect(Screen.width * 0.22f, h * 0.02f, Screen.width * 0.56f, h * 0.12f);
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(r, stops[Current].Caption, st);
        }
    }
}
