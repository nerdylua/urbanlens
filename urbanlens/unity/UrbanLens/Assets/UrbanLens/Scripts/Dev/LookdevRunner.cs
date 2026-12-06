using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UrbanLens.Camera;

namespace UrbanLens.Dev
{
    /// <summary>
    /// Development tool: renders the fixed Phase 3 lookdev shots (reports/phase3_plan.md, S1-S6) in Play Mode
    /// at a fixed resolution and measures the frame rate at each one. Output goes to Screenshots/lookdev/&lt;tag&gt;/
    /// (gitignored) with a stats.json; tools/contact_sheet.py turns that into a contact sheet.
    /// Usage: LookdevRunner.Begin("p3_00_baseline") while playing. Destroys itself when finished.
    /// </summary>
    public class LookdevRunner : MonoBehaviour
    {
        public struct Shot
        {
            public string Id, Label; public float Yaw, Pitch, Distance; public Vector2 Pan;
            public Shot(string id, string label, float yaw, float pitch, float dist, float px, float pz)
            { Id = id; Label = label; Yaw = yaw; Pitch = pitch; Distance = dist; Pan = new Vector2(px, pz); }
        }

        // World metres, origin = bbox centre. Targets from the Phase 2 data (see phase3_plan.md).
        public static readonly Shot[] Shots =
        {
            new Shot("S1", "Hero overview",            20f, 32f, 10500f,     0f,     0f),
            new Shot("S2", "Oblique mid, ward centre", 30f, 30f,  1800f,  2500f,  -500f),
            new Shot("S3", "Street close-up, dense",   45f, 20f,   180f,  3755f,  -705f),
            new Shot("S4", "Trees, vegetation edge",  200f, 12f,    90f,  -935f,  2555f),
            new Shot("S5", "Largest water body",       60f, 32f,   900f, -2538f,  1171f),
            new Shot("S6", "Top-down map",              0f, 89.9f,  8600f,   0f,     0f),
        };

        public static bool Running { get; private set; }
        public static string LastOutput { get; private set; }

        private string shotTag;
        private int width = 1600, height = 900;
        private string only;

        /// <param name="only">Optional comma-separated shot ids (e.g. "S6"); null or empty = all.</param>
        public static string Begin(string tag, int width = 1600, int height = 900, string only = null)
        {
            if (!Application.isPlaying) return "error: enter Play Mode first";
            if (Running) return "error: already running (Lookdev.Reset clears a stuck run)";
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
            var cam = UnityEngine.Camera.main;
            if (cam == null) return $"error: no Main Camera in scene '{scene}'. Open Assets/Scenes/SampleScene.unity";
            if (cam.GetComponent<OrbitCamera>() == null)
                return $"error: Main Camera in scene '{scene}' has no OrbitCamera. Open Assets/Scenes/SampleScene.unity " +
                       "(a fresh clone may open an Untitled scene) and check the console for compile errors";
            var go = new GameObject("LookdevRunner") { hideFlags = HideFlags.DontSave };
            var r = go.AddComponent<LookdevRunner>();
            r.shotTag = tag; r.width = width; r.height = height; r.only = only;
            Running = true; LastOutput = null;
            return "started " + tag;
        }

        /// Clears a stuck run: destroys leftover runner objects and resets the flags. The project disables domain
        /// reload on entering Play Mode, so statics survive between play sessions.
        public static string ResetState()
        {
            int n = 0;
            foreach (var r in Resources.FindObjectsOfTypeAll<LookdevRunner>())
                if (r != null) { n++; if (Application.isPlaying) Destroy(r.gameObject); else DestroyImmediate(r.gameObject); }
            Running = false; LastOutput = null;
            return $"reset: removed {n} runner(s)";
        }

        // Domain reload is off (EditorSettings), so reset the statics at the start of every play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Running = false; LastOutput = null; }

        private IEnumerator Start()
        {
            var cam = UnityEngine.Camera.main;
            var orbit = cam.GetComponent<OrbitCamera>();
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "lookdev", shotTag));
            Directory.CreateDirectory(dir);

            var canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            foreach (var c in canvases) c.enabled = false;
            RenderTexture rt = null;
            bool ok = false;
            try
            {
            var json = new StringBuilder("{\n  \"tag\": \"" + shotTag + "\",\n  \"quality\": \"" +
                QualitySettings.names[QualitySettings.GetQualityLevel()] + "\",\n  \"resolution\": \"" + width + "x" + height + "\",\n  \"shots\": [\n");
            rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var list = new System.Collections.Generic.List<Shot>();
            foreach (var sh in Shots)
                if (string.IsNullOrEmpty(only) || System.Array.IndexOf(only.Split(','), sh.Id) >= 0) list.Add(sh);
            var world = FindFirstObjectByType<UrbanLens.World.UrbanLensWorld>();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                orbit.SetView(s.Yaw, s.Pitch, s.Distance, s.Pan);
                for (int f = 0; f < 20; f++) yield return null;               // let LOD buckets / streaming settle

                cam.targetTexture = rt;
                float t = 0f; int frames = 30;
                for (int f = 0; f < frames; f++) { yield return null; t += Time.unscaledDeltaTime; }
                yield return new WaitForEndOfFrame();

                var prev = RenderTexture.active; RenderTexture.active = rt;
                var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0); tex.Apply();
                RenderTexture.active = prev; cam.targetTexture = null;
                File.WriteAllBytes(Path.Combine(dir, s.Id + ".png"), tex.EncodeToPNG());
                Destroy(tex);

                float fps = frames / Mathf.Max(t, 1e-4f);
                // Screen position (pixels, origin top-left) of the diorama's grid corners NW, NE, SE, SW on the terrain.
                var corners = new StringBuilder();
                float hx = UrbanLens.World.GeoGrid.WidthM * 0.5f, hz = UrbanLens.World.GeoGrid.HeightM * 0.5f;
                Vector2[] cw = { new(-hx, hz), new(hx, hz), new(hx, -hz), new(-hx, -hz) };
                cam.targetTexture = rt;
                for (int k = 0; k < 4; k++)
                {
                    float y = world != null && world.Terrain != null ? world.Terrain.HeightAt(cw[k].x * 0.999f, cw[k].y * 0.999f) : 0f;
                    var sp = cam.WorldToScreenPoint(new Vector3(cw[k].x, y, cw[k].y));
                    corners.Append((k > 0 ? ", " : "") + "[" + sp.x.ToString("F1", inv) + ", " + (height - sp.y).ToString("F1", inv) + "]");
                }
                cam.targetTexture = null;
                json.Append($"    {{\"id\": \"{s.Id}\", \"label\": \"{s.Label}\", \"fps\": {fps.ToString("F1", inv)}, \"corners\": [{corners}]}}{(i < list.Count - 1 ? "," : "")}\n");
            }
            json.Append("  ]\n}\n");
            File.WriteAllText(Path.Combine(dir, "stats.json"), json.ToString());
            ok = true;
            }
            finally
            {
                // Runs on success and when a shot throws, so a failure never leaves Running stuck.
                if (cam != null) cam.targetTexture = null;
                if (rt != null) { rt.Release(); Destroy(rt); }
                foreach (var c in canvases) if (c != null) c.enabled = true;
                LastOutput = ok ? dir : "error: shoot failed, see the Unity console";
                Running = false;
                Destroy(gameObject);
            }
        }

        private void OnDestroy() { Running = false; }
    }
}
