using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UrbanLens.Core;
using UrbanLens.Rendering;
using UrbanLens.World;
using Year = UrbanLens.Core.OverlayLayerController.Year;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.3 glass HUD, layout A (check-in 1): a slim control rail on the left, a tabbed results card on the
    /// right and a timeline along the bottom. Built in code like the Phase 1 dashboard and bound to the same APIs
    /// (StudyAreaManager, YearFront, HologramField, DataLens, ChangeTour, Annotations); it holds no state of its own.
    /// Every text and number comes from HudText and HudCharts; pipeline/phase5/ui_provenance.py traces each number on
    /// screen to its source (5.7), after which the Phase 1 dashboard was removed. Tab hides the HUD (and its blur pass).
    /// </summary>
    public partial class HudController : MonoBehaviour
    {
        [SerializeField] private StudyAreaManager study;
        [SerializeField] private TextAsset changeCounts;
        [SerializeField] private Material glassMaterial;
        [SerializeField] private Font font;          // IBM Plex Sans Medium: buttons, chips
        [SerializeField] private Font fontRegular;   // body text
        [SerializeField] private Font fontSemiBold;  // titles and section heads (instead of faux bold)
        [SerializeField] private Font fontMono;      // IBM Plex Mono: number blocks, so digits line up

        // Palette (hologram legend colours, as in Hologram.mat).
        private static readonly Color Ink = new(0.93f, 0.95f, 0.97f), Dim = new(0.76f, 0.80f, 0.85f), Faint = new(0.60f, 0.65f, 0.71f);
        private static readonly Color Accent = new(0.40f, 0.76f, 1f), Caveat = new(1f, 0.82f, 0.48f);
        private static readonly Color GlassTint = new(0.055f, 0.07f, 0.10f, 0.42f), ChipTint = new(1f, 1f, 1f, 0.05f), OnTint = new(0.40f, 0.76f, 1f, 0.24f);
        private static readonly Color Veg = new(0.18f, 0.80f, 0.44f), Built = new(0.91f, 0.30f, 0.24f), Water = new(0.20f, 0.60f, 0.86f);
        private static readonly Color V2B = new(1f, 0.22f, 0.78f), B2V = new(0.2f, 1f, 0.65f), Other = new(0.72f, 0.7f, 0.9f);

        private Canvas canvas;
        private GameObject root;
        private bool visible = true;
        private readonly List<Action> refreshers = new();
        private readonly string[] tabNames = { "Overview", "Change", "Water", "Accuracy", "About" };
        private readonly List<GameObject> tabPages = new();
        private readonly List<GlassGraphic> tabButtons = new();
        private int tab;
        private RectTransform timelineMarker;
        private float markerK;

        private YearFront front;
        private HologramField holo;
        private DataLens lens;
        private ChangeTour tour;
        private Annotations notes;
        private UrbanLensWorld world;
        private Camera.OrbitCamera orbit;

        public bool Visible => visible;

        private void Start()
        {
            if (study == null) study = FindAnyObjectByType<StudyAreaManager>();
            if (study == null || study.Stats == null) { Debug.LogError("[UrbanLens] HUD: StudyAreaManager or stats missing."); return; }
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (fontRegular == null) fontRegular = font;
            if (fontSemiBold == null) fontSemiBold = font;
            if (fontMono == null) fontMono = fontRegular;
            front = FindFirstObjectByType<YearFront>();
            holo = FindFirstObjectByType<HologramField>();
            lens = FindFirstObjectByType<DataLens>();
            tour = FindFirstObjectByType<ChangeTour>();
            notes = FindFirstObjectByType<Annotations>();
            world = FindFirstObjectByType<UrbanLensWorld>();
            if (UnityEngine.Camera.main != null) orbit = UnityEngine.Camera.main.GetComponent<Camera.OrbitCamera>();
            EnsureEventSystem();
            Build();
            study.StateChanged += Refresh;
            Refresh();
        }

        /// uGUI needs an EventSystem driven by the Input System package (not the legacy StandaloneInputModule).
        private static void EnsureEventSystem()
        {
            var es = FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es == null)
            {
                new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                return;
            }
            var legacy = es.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            if (legacy != null) Destroy(legacy);
            if (es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
        }

        private void OnDestroy()
        {
            if (study != null) study.StateChanged -= Refresh;
            HudBlurFeature.Wanted = false;
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) SetVisible(!visible);
            // Blur only while glass is on screen (lookdev runs disable the canvas).
            HudBlurFeature.Wanted = visible && canvas != null && canvas.enabled;
            if (!visible) return;
            // The marker follows the transition front (west to east), so it moves with the sweep on the model.
            float target = study.Year == Year.Y2025 ? 1f : 0f;
            if (front != null && YearFront.Active && front.Current == YearFront.Mode.Transition)
            {
                float k = Mathf.InverseLerp(-GeoGrid.WidthM * 0.5f, GeoGrid.WidthM * 0.5f, YearFront.X);
                target = study.Year == Year.Y2025 ? k : 1f - k;
            }
            markerK = Mathf.MoveTowards(markerK, target, Time.unscaledDeltaTime * 3f);
            if (timelineMarker != null) timelineMarker.anchorMin = timelineMarker.anchorMax = new Vector2(markerK, 0.5f);
            if (Time.frameCount % 10 == 0) Refresh();   // lens, wipe, tour and style live outside StateChanged
            UpdateHover();
            UpdateHint();
        }

        public void SetVisible(bool on)
        {
            visible = on;
            if (root != null) root.SetActive(on);
        }

        // ------------------------------------------------------------------ build

        private void Build()
        {
            var existing = GameObject.Find("UrbanLensHUD");
            if (existing != null) Destroy(existing);
            var go = new GameObject("UrbanLensHUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;
            root = new GameObject("Root", typeof(RectTransform));
            root.transform.SetParent(go.transform, false);
            Stretch((RectTransform)root.transform);

            BuildRail();
            BuildCard();
            BuildTimeline();
            BuildHint();
            BuildHover();
        }

        private void BuildRail()
        {
            var rail = Panel(root.transform, "Rail", new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(224, 0), 18f);
            var rt = (RectTransform)rail.transform;
            rt.pivot = new Vector2(0, 0.5f);
            var v = VStack(rail.transform, 14, 8);
            Fit(rail, v);

            Label(v, "UrbanLens", 19, Ink, FontStyle.Bold);
            Label(v, "Ward 35 · Hemmigepura", 13, Dim);
            Gap(v, 4);

            Section(v, "Year");
            var yr = HStack(v, 4);
            var b18 = Pill(yr, "2018", () => study.SetYear(Year.Y2018), 30);
            var b25 = Pill(yr, "2025", () => study.SetYear(Year.Y2025), 30);
            refreshers.Add(() => { On(b18, study.Year == Year.Y2018); On(b25, study.Year == Year.Y2025); });

            Section(v, "Data lens  L");
            var lensRow = HStack(v, 4);
            var lOn = Pill(lensRow, "Lens", () => { if (lens != null) lens.SetOn(!lens.On); }, 28);
            Pill(lensRow, "−", () => { if (lens != null) lens.Scale = Mathf.Max(0.25f, lens.Scale / 1.25f); }, 28, 34);
            Pill(lensRow, "+", () => { if (lens != null) lens.Scale = Mathf.Min(4f, lens.Scale * 1.25f); }, 28, 34);
            refreshers.Add(() => On(lOn, lens != null && lens.On));
            var lensNote = Label(v, "", 12, Faint);
            refreshers.Add(() => lensNote.text = lens == null ? "" : !lens.On ? "Off: data over the whole model." :
                lens.Pinned ? "Pinned. Click the model to release." : "Follows the cursor. Click to pin.");

            Section(v, "Change  X");
            var cr = HStack(v, 4);
            var cOff = Pill(cr, "Off", () => study.SetChangeView(StudyAreaManager.ChangeView.Off), 28);
            var cAll = Pill(cr, "All", () => study.SetChangeView(StudyAreaManager.ChangeView.All), 28);
            var cInt = Pill(cr, "Interior", () => study.SetChangeView(StudyAreaManager.ChangeView.InteriorOnly), 28, 64);
            refreshers.Add(() => { var c = study.Change; On(cOff, c == StudyAreaManager.ChangeView.Off); On(cAll, c == StudyAreaManager.ChangeView.All); On(cInt, c == StudyAreaManager.ChangeView.InteriorOnly); });

            Section(v, "Classes");
            Chip(v, "Vegetation  V", Veg, LandCoverClass.Vegetation);
            Chip(v, "Built-up  B", Built, LandCoverClass.BuiltUp);
            Chip(v, "Water  W", Water, LandCoverClass.Water);
            var comb = Pill(v, "All classes  C", () => ClassesOn(() => study.SetCombinedVisible(!study.CombinedVisible)), 26);
            refreshers.Add(() => On(comb, study.CombinedVisible));

            Section(v, "View");
            var vr = HStack(v, 4);
            var style = Pill(vr, "Style", () => { if (holo != null) holo.SetStyle((HologramField.Style)(((int)holo.CurrentStyle + 1) % 3)); }, 28);
            var lab = Pill(vr, "Labels", () => { if (notes != null) notes.Visible = !notes.Visible; }, 28);
            Pill(vr, "Reset", () => study.ResetCamera(), 28);
            refreshers.Add(() => { SetText(style, holo != null ? holo.CurrentStyle.ToString() : "Style"); On(lab, notes != null && notes.Visible); });
            var ex = Label(v, "", 12, Faint);
            var slider = AddSlider(v, 1f, 5f, world != null ? world.Exaggeration : 1.5f, x => { if (world != null) world.SetExaggeration(x); });
            refreshers.Add(() => { ex.text = "Relief ×" + HudText.Fmt(world != null ? world.Exaggeration : 1, "F1"); slider.SetValueWithoutNotify(world != null ? world.Exaggeration : 1); });
        }

        // A class chip also switches the lens from change to classes (classes on demand, check-in 1).
        private void ClassesOn(Action a)
        {
            if (study.Change != StudyAreaManager.ChangeView.Off) study.SetChangeView(StudyAreaManager.ChangeView.Off);
            a();
        }

        private void Chip(Transform parent, string label, Color dot, LandCoverClass c)
        {
            var row = HStack(parent, 6);
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;   // the chip takes the free width
            var p = Pill(row, label, () => ClassesOn(() => study.SetLayerVisible(c, !study.GetLayer(c).IsVisible)), 26);
            var t = p.GetComponentInChildren<Text>();
            t.alignment = TextAnchor.MiddleLeft;
            ((RectTransform)t.transform).offsetMin = new Vector2(26, 0);
            var d = Glass(p.transform, "Dot", dot, 5f, 0f, 0f);
            var drt = (RectTransform)d.transform;
            drt.anchorMin = drt.anchorMax = new Vector2(0, 0.5f);
            drt.sizeDelta = new Vector2(10, 10); drt.anchoredPosition = new Vector2(14, 0);
            refreshers.Add(() => { bool on = study.GetLayer(c).IsVisible || study.CombinedVisible; On(p, on && study.Change == StudyAreaManager.ChangeView.Off); d.color = on ? dot : new Color(dot.r, dot.g, dot.b, 0.3f); });
            // Per-class opacity (0 to 1, as the Phase 1 dashboard), on the chip's row: HologramField scales the class by it.
            var op = AddSlider(row, 0f, 1f, study.GetLayer(c).Opacity, x => study.SetLayerOpacity(c, x));
            op.gameObject.name = "Opacity";
            var ole = op.GetComponent<LayoutElement>(); ole.preferredWidth = 52; ole.flexibleWidth = 0;
            refreshers.Add(() => op.SetValueWithoutNotify(study.GetLayer(c).Opacity));
        }

        private void BuildCard()
        {
            var card = Panel(root.transform, "Card", new Vector2(1, 1), new Vector2(-16, -16), new Vector2(430, 560), 18f);
            ((RectTransform)card.transform).pivot = new Vector2(1, 1);
            var tabs = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabs.transform.SetParent(card.transform, false);
            var trt = (RectTransform)tabs.transform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.offsetMin = new Vector2(10, -44); trt.offsetMax = new Vector2(-10, -10);
            var h = tabs.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 2; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            for (int i = 0; i < tabNames.Length; i++)
            {
                int k = i;
                var b = Pill(tabs.transform, tabNames[i], () => SelectTab(k), 30);
                b.GetComponentInChildren<Text>().fontSize = 12;
                tabButtons.Add(b);
            }

            var s = study.Stats;
            var cc = ChangeCounts();
            Page(card.transform, p =>
            {
                Label(p, "Land-cover change 2018 → 2025", 17, Ink, FontStyle.Bold);
                Label(p, s.StudyArea + ", Bengaluru, Karnataka, India", 13, Dim);
                Label(p, "Grid " + s.GridCols + " x " + s.GridRows + " px at 10 m, " + s.Crs + ". Bounding box " +
                         HudText.Fmt(s.WidthM / 1000.0, "F2") + " km x " + HudText.Fmt(s.HeightM / 1000.0, "F2") +
                         " km. Scene units: 1 unit = 1 m.", 12, Faint);
                AreaChart(p);
                Section(p, "Area statistics (hectares, classifier)");
                Mono(Label(p, HudText.BuildAreaStats(s), 13, Ink));
                Section(p, "Legend");
                Legend(p, Veg, "Vegetation (classifier mask)");
                Legend(p, Built, "Built-up (classifier mask)");
                Legend(p, Water, "Water (classifier mask)");
                Label(p, "Transparent areas: outside the study mask. Masks are classification-derived, not continuous NDVI/NDBI/NDWI.", 12, Faint);
                var ys = Label(p, "", 13, Dim, FontStyle.Italic);
                refreshers.Add(() => ys.text = "Showing " + (study.Year == Year.Y2018 ? "2018" : "2025") +
                    " classification. Classes at 2018 and 2025 are separate models; see Accuracy.");
            });
            Page(card.transform, p =>
            {
                Label(p, "Change between the two classifications", 17, Ink, FontStyle.Bold);
                Legend(p, V2B, "Vegetation to built-up: " + HudText.Px(cc, "veg_to_built") + " cells (" + HudText.Px(cc, "veg_to_built_interior") + " interior)");
                Legend(p, B2V, "Built-up to vegetation: " + HudText.Px(cc, "built_to_veg") + " cells (" + HudText.Px(cc, "built_to_veg_interior") + " interior)");
                Legend(p, Other, "Other change involving the water class: " + HudText.Px(cc, "other_involving_water") + " cells (not quantified; water change is reported from NDWI)");
                FlowChart(p, cc);
                CaveatText(p, "Per-pixel class differences between two separately classified years, detected between dry-season composites. " +
                    HudText.Px(cc, "boundary") + " of " + HudText.Px(cc, "changed") + " changed cells (" +
                    HudText.Pct(cc, "boundary", "changed") + ") lie next to a class boundary in either year and are probable classifier noise; " +
                    "they are drawn dimmed and hatched. Interior only shows the " + HudText.Px(cc, "interior") +
                    " cells away from any boundary. 2018 accuracy is unverified. Causes are not attributed.");
                var st = Label(p, "", 13, Dim, FontStyle.Italic);
                refreshers.Add(() => st.text = study.Change == StudyAreaManager.ChangeView.Off ? "Change view off: layers show the selected year."
                    : "Change view on: shows 2018 to 2025 differences, independent of the year selected.");
                Section(p, "Change tour  F1–F3");
                var tr = HStack(p, 4);
                if (tour != null)
                    for (int i = 0; i < tour.Stops.Count; i++)
                    {
                        int k = i;
                        var b = Pill(tr, "Stop " + tour.Stops[i].Id, () => tour.Go(k), 28);
                        refreshers.Add(() => On(b, tour.Current == k));
                    }
                Label(p, "Each stop shows its own counts for a 500 m window. Esc leaves the tour.", 12, Faint);
            });
            Page(card.transform, p =>
            {
                Label(p, "Surface water (NDWI mask, canonical change measure)", 17, Ink, FontStyle.Bold);
                NdwiChart(p);
                Mono(Label(p, HudText.BuildWaterStats(s), 13, Ink));
                CaveatText(p, "Classifier water and NDWI water are different measurements and are reported separately. Change is reported from the NDWI mask.");
            });
            Page(card.transform, p =>
            {
                Label(p, "Accuracy and validation", 17, Ink, FontStyle.Bold);
                AccuracyChart(p);
                Label(p, HudText.BuildAccuracy(s), 14, Ink);
                CaveatText(p, "2025 validated against 2021 labels; 2018 unverified.");
            });
            Page(card.transform, p =>
            {
                Section(p, "Methodology");
                Label(p, HudText.Methodology, 13, Ink);
                Section(p, "Limitations");
                Label(p, HudText.Limitations, 13, Ink);
                var roads = Label(p, "", 13, Ink);
                refreshers.Add(() => roads.text = HudText.RoadsNote());
                Section(p, "Terrain");
                var tn = Label(p, "", 13, Ink);
                refreshers.Add(() => tn.text = HudText.TerrainNote(world));
                Section(p, "Camera controls");
                Label(p, "Right-drag: orbit   Middle-drag: pan   Scroll: zoom   R: reset view", 13, Ink);
            }, scroll: true);
            SelectTab(0);
        }

        private void BuildTimeline()
        {
            var tl = Panel(root.transform, "Timeline", new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(780, 78), 18f);
            ((RectTransform)tl.transform).pivot = new Vector2(0.5f, 0);
            var row = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(tl.transform, false);
            var rrt = (RectTransform)row.transform;
            rrt.anchorMin = new Vector2(0, 1); rrt.anchorMax = new Vector2(1, 1); rrt.pivot = new Vector2(0.5f, 1);
            rrt.offsetMin = new Vector2(16, -50); rrt.offsetMax = new Vector2(-16, -10);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 12; h.childAlignment = TextAnchor.MiddleLeft; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;

            var y18 = Label(row.transform, "2018", 15, Ink, FontStyle.Bold); Size(y18.gameObject, 40, 24);
            var track = new GameObject("Track", typeof(RectTransform), typeof(LayoutElement));
            track.transform.SetParent(row.transform, false);
            var le = track.GetComponent<LayoutElement>(); le.flexibleWidth = 1; le.preferredHeight = 24;
            var bar = Glass(track.transform, "Bar", new Color(1, 1, 1, 0.16f), 2f, 0f, 0f);
            var brt = (RectTransform)bar.transform;
            brt.anchorMin = new Vector2(0, 0.5f); brt.anchorMax = new Vector2(1, 0.5f); brt.sizeDelta = new Vector2(0, 4);
            foreach (float x in new[] { 0f, 1f })   // the only two observations; no ticks in between
            {
                var o = Glass(track.transform, "Obs", Ink, 5f, 0f, 0f);
                var ort = (RectTransform)o.transform;
                ort.anchorMin = ort.anchorMax = new Vector2(x, 0.5f); ort.sizeDelta = new Vector2(10, 10);
            }
            var m = Glass(track.transform, "Marker", Accent, 8f, 0f, 0f);
            timelineMarker = (RectTransform)m.transform;
            timelineMarker.sizeDelta = new Vector2(16, 16);
            var y25 = Label(row.transform, "2025", 15, Ink, FontStyle.Bold); Size(y25.gameObject, 40, 24);

            var tb = Pill(row.transform, "Transition  T", () =>
            {
                if (front != null && front.Current == YearFront.Mode.Wipe) return;
                study.SetYear(study.Year == Year.Y2018 ? Year.Y2025 : Year.Y2018);
            }, 30, 112);
            var wb = Pill(row.transform, "Wipe  Y", () =>
            {
                if (front == null) return;
                bool on = front.Current != YearFront.Mode.Wipe;
                front.SetWipe(on, orbit != null ? orbit.FocusPoint.x : 0f);
            }, 30, 84);
            refreshers.Add(() => { On(tb, front != null && front.Current == YearFront.Mode.Transition); On(wb, front != null && front.Current == YearFront.Mode.Wipe); });

            var cap = Label(tl.transform, "Only two years were observed; the transition and the wipe are visual blends, not intermediate data.", 12, Faint);
            var crt = cap.rectTransform;
            crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(1, 0); crt.pivot = new Vector2(0.5f, 0);
            crt.offsetMin = new Vector2(16, 6); crt.offsetMax = new Vector2(-16, 22);
            cap.alignment = TextAnchor.MiddleCenter;
        }

        /// Open a card tab (0 Overview, 1 Change, 2 Water, 3 Accuracy, 4 About); used by the showreel.
        public void ShowTab(int i) => SelectTab(i);

        private void SelectTab(int i)
        {
            tab = i;
            for (int k = 0; k < tabPages.Count; k++) tabPages[k].SetActive(k == i);
            for (int k = 0; k < tabButtons.Count; k++) On(tabButtons[k], k == i);
        }

        // ------------------------------------------------------------------ refresh

        private void Refresh()
        {
            if (study == null) return;
            foreach (var r in refreshers) r();
        }

        private Dictionary<string, object> ChangeCounts() =>
            changeCounts == null ? new Dictionary<string, object>() : (Dictionary<string, object>)Data.MiniJson.Parse(changeCounts.text);

        // ------------------------------------------------------------------ widgets

        private GlassGraphic Glass(Transform parent, string name, Color tint, float radius, float blur, float rim)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(GlassGraphic));
            go.transform.SetParent(parent, false);
            var g = go.GetComponent<GlassGraphic>();
            g.material = glassMaterial;
            g.color = tint; g.Radius = radius; g.BlurMix = blur; g.Rim = rim;
            return g;
        }

        private GlassGraphic Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, float radius)
        {
            var g = Glass(parent, name, GlassTint, radius, 1f, 1f);
            var rt = (RectTransform)g.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            return g;
        }

        private static Transform VStack(Transform parent, int pad, float spacing)
        {
            var go = new GameObject("Stack", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var v = go.GetComponent<VerticalLayoutGroup>();
            v.padding = new RectOffset(pad, pad, pad, pad); v.spacing = spacing;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            go.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return go.transform;
        }

        // The rail panel takes the height of its content.
        private static void Fit(GlassGraphic panel, Transform stack)
        {
            var f = panel.gameObject.AddComponent<HeightFromChild>();
            f.Child = (RectTransform)stack;
        }

        private static Transform HStack(Transform parent, float spacing)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(parent, false);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.spacing = spacing; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = false;
            return go.transform;
        }

        private void Page(Transform card, Action<Transform> fill, bool scroll = true)
        {
            var page = new GameObject("Page", typeof(RectTransform));
            page.transform.SetParent(card, false);
            var rt = (RectTransform)page.transform;
            Stretch(rt); rt.offsetMax = new Vector2(0, -48);
            Transform content;
            if (scroll)
            {
                var sv = new GameObject("Scroll", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect), typeof(Image));
                sv.transform.SetParent(page.transform, false);
                sv.GetComponent<Image>().color = new Color(0, 0, 0, 0.001f);
                Stretch((RectTransform)sv.transform);
                content = VStack(sv.transform, 16, 6);
                var sr = sv.GetComponent<ScrollRect>();
                sr.viewport = (RectTransform)sv.transform; sr.content = (RectTransform)content; sr.horizontal = false; sr.scrollSensitivity = 30;
                sr.movementType = ScrollRect.MovementType.Clamped;
            }
            else content = VStack(page.transform, 16, 6);
            fill(content);
            tabPages.Add(page);
        }

        private Text Label(Transform parent, string s, int size, Color c, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            // Real weights: Bold -> SemiBold face, Normal -> Regular face (Medium for buttons, set in Pill).
            t.font = style == FontStyle.Bold ? fontSemiBold : fontRegular;
            t.fontStyle = style == FontStyle.Bold ? FontStyle.Normal : style;
            t.fontSize = size; t.color = c; t.text = s;
            t.lineSpacing = 1.1f;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        private Text Mono(Text t) { t.font = fontMono; return t; }

        private void Section(Transform parent, string title)
        {
            Gap(parent, 4);
            Label(parent, title.ToUpperInvariant(), 12, Accent, FontStyle.Bold);
        }

        private void CaveatText(Transform parent, string s)
        {
            var row = new GameObject("Caveat", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            var bar = Glass(row.transform, "Bar", new Color(Caveat.r, Caveat.g, Caveat.b, 0.7f), 1f, 0f, 0f);
            Size(bar.gameObject, 2, 0);
            var t = Label(row.transform, s, 13, Caveat);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        }

        private void Legend(Transform parent, Color c, string label)
        {
            var row = new GameObject("Legend", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childAlignment = TextAnchor.UpperLeft; h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var sw = Glass(row.transform, "Swatch", c, 3f, 0f, 0f);
            Size(sw.gameObject, 12, 12);
            var t = Label(row.transform, label, 14, Ink);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        }

        private static void Gap(Transform parent, float h)
        {
            var go = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = h;
        }

        private GlassGraphic Pill(Transform parent, string label, UnityAction onClick, float height, float width = -1)
        {
            var g = Glass(parent, "Pill", ChipTint, 9f, 0f, 0.8f);
            var le = g.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            if (width > 0) { le.preferredWidth = width; le.flexibleWidth = 0; } else le.flexibleWidth = 1;
            var b = g.gameObject.AddComponent<Button>();
            b.targetGraphic = g;
            var cb = b.colors; cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1); cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1); b.colors = cb;
            b.onClick.AddListener(onClick);
            var t = Label(g.transform, label, 13, Ink);
            t.font = font;
            t.alignment = TextAnchor.MiddleCenter;
            Stretch(t.rectTransform);
            return g;
        }

        private static void On(GlassGraphic g, bool on)
        {
            if (g == null) return;
            g.color = on ? OnTint : ChipTint;
            var t = g.GetComponentInChildren<Text>();
            if (t != null) t.color = on ? Ink : Dim;
        }

        private static void SetText(GlassGraphic g, string s) { var t = g.GetComponentInChildren<Text>(); if (t != null) t.text = s; }

        private Slider AddSlider(Transform parent, float min, float max, float value, UnityAction<float> onChange)
        {
            var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 16;
            var sl = go.GetComponent<Slider>();
            sl.minValue = min; sl.maxValue = max;
            var bg = Glass(go.transform, "Track", new Color(1, 1, 1, 0.14f), 2f, 0f, 0f);
            var brt = (RectTransform)bg.transform; brt.anchorMin = new Vector2(0, 0.5f); brt.anchorMax = new Vector2(1, 0.5f); brt.sizeDelta = new Vector2(0, 4);
            var area = new GameObject("Handle Area", typeof(RectTransform));
            area.transform.SetParent(go.transform, false);
            Stretch((RectTransform)area.transform);
            ((RectTransform)area.transform).offsetMin = new Vector2(7, 0); ((RectTransform)area.transform).offsetMax = new Vector2(-7, 0);
            var handle = Glass(area.transform, "Handle", Ink, 7f, 0f, 0f);
            var hrt = (RectTransform)handle.transform; hrt.sizeDelta = new Vector2(14, -2);   // the Slider stretches the handle to its height (16): -2 makes a 14 px knob
            hrt.anchorMin = new Vector2(0, 0.5f); hrt.anchorMax = new Vector2(0, 0.5f);
            sl.handleRect = hrt; sl.targetGraphic = handle;
            sl.SetValueWithoutNotify(value);
            sl.onValueChanged.AddListener(onChange);
            return sl;
        }

        private static void Size(GameObject go, float w, float h)
        {
            var le = go.GetComponent<LayoutElement>() ?? go.AddComponent<LayoutElement>();
            if (w > 0) le.preferredWidth = w;
            if (h > 0) le.preferredHeight = h;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
    }
}
