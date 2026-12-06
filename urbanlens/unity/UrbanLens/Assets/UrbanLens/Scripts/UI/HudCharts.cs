using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using UrbanLens.Core;
using Year = UrbanLens.Core.OverlayLayerController.Year;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.4 charts in the HUD card. Rules (phase5_plan.md): every value comes from stats.json or
    /// change_counts.json; bars start at zero and each chart's bars share one axis; no 3D; legend colours; the
    /// caveat sits on the chart. Animation only eases toward the exact value (ChartBar, FlowGraphic).
    /// </summary>
    public partial class HudController
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        private static string F2(double v) => v.ToString("F2", Inv);
        private static string F3(double v) => v.ToString("F3", Inv);
        private static string N0(double v) => Math.Round(v).ToString("N0", Inv);

        /// Class areas 2018 vs 2025 (classifier, ha): paired bars per class on one axis. The selected year is solid,
        /// the other outlined.
        private void AreaChart(Transform p)
        {
            var s = study.Stats;
            SectionInfo(p, "Class area, 2018 and 2025 (ha, classifier)",
                "Source: stats.json areas_ha, from the per-class classifier masks (10 m cells, 0.01 ha each). The two years " +
                "are separately classified; 2018 accuracy is unverified, and change between classifications is not " +
                "interpreted as verified expansion.");
            double max = 0;
            foreach (LandCoverClass c in Enum.GetValues(typeof(LandCoverClass)))
                max = Math.Max(max, Math.Max(s.AreaHa(2018, c), s.AreaHa(2025, c)));
            int i = 0;
            foreach (var (c, col) in new[] { (LandCoverClass.Vegetation, Veg), (LandCoverClass.BuiltUp, Built), (LandCoverClass.Water, Water) })
            {
                Label(p, DashboardController.ClassName(c), 12, Dim);
                var b18 = Bar(p, "2018", s.AreaHa(2018, c), max, col, F2, 0.06f * i);
                var b25 = Bar(p, "2025", s.AreaHa(2025, c), max, col, F2, 0.06f * i + 0.03f);
                refreshers.Add(() => { Solid(b18, col, study.Year == Year.Y2018); Solid(b25, col, study.Year == Year.Y2025); });
                i++;
            }
            Label(p, "Bars start at zero and share one axis. The selected year is solid. Classification-derived; 2018 accuracy unverified.", 11, Faint);
        }

        /// Change flows 2018 class -> 2025 class, changed cells only, from the transition matrix in change_counts.json.
        private void FlowChart(Transform p, Dictionary<string, object> cc)
        {
            SectionInfo(p, "Flows between classes (changed cells)",
                "Source: change_counts.json (pipeline/phase4/prepare_change.py), the 2018 x 2025 class matrix, asserted " +
                "against the published totals. " + DashboardController.Px(cc, "boundary") + " of " + DashboardController.Px(cc, "changed") +
                " changed cells (" + DashboardController.Pct(cc, "boundary", "changed") + ") are boundary-adjacent and probable classifier " +
                "noise. Causes are not attributed.");
            var box = new GameObject("FlowChart", typeof(RectTransform), typeof(LayoutElement));
            box.transform.SetParent(p, false);
            box.GetComponent<LayoutElement>().preferredHeight = 156;
            var g = new GameObject("Flows", typeof(RectTransform), typeof(CanvasRenderer), typeof(FlowGraphic)).GetComponent<FlowGraphic>();
            g.transform.SetParent(box.transform, false);
            var grt = g.rectTransform;
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one; grt.offsetMin = new Vector2(78, 0); grt.offsetMax = new Vector2(-78, 0);
            g.raycastTarget = false;
            g.NodeColors = new[] { Veg, Built, Water };
            string[] key = { "veg", "built", "water" };
            double changed = 0;
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                {
                    if (a == b) continue;
                    double all = Num(cc, $"m_{key[a]}_{key[b]}"), inner = Num(cc, $"m_{key[a]}_{key[b]}_interior");
                    changed += all;
                    var col = a == 0 && b == 1 ? V2B : a == 1 && b == 0 ? B2V : Other;
                    g.Flows.Add(new FlowGraphic.Flow { From = a, To = b, Interior = (float)inner, Boundary = (float)(all - inner), Color = col });
                }
            g.Flows.Sort((x, y) => (y.Interior + y.Boundary).CompareTo(x.Interior + x.Boundary));
            g.Scale = (156f - 2 * g.Gap - 6 * g.MinPx) / (float)Math.Max(changed, 1);
            g.Layout();
            string[] names = { "Vegetation", "Built-up", "Water" };
            for (int n = 0; n < 3; n++)
            {
                foreach (var (side, ys, hs) in new[] { (0, g.LeftY, g.LeftH), (1, g.RightY, g.RightH) })
                {
                    var t = Label(box.transform, names[n] + (side == 0 ? " 2018" : " 2025"), 11, Dim);
                    t.horizontalOverflow = HorizontalWrapMode.Overflow;
                    var rt = t.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(side, 1); rt.pivot = new Vector2(side, 0.5f);
                    rt.sizeDelta = new Vector2(76, 16);
                    rt.anchoredPosition = new Vector2(0, -(ys[n] + hs[n] * 0.5f));
                    t.alignment = side == 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                }
            }
            refreshers.Add(() =>
            {
                bool io = study.Change == StudyAreaManager.ChangeView.InteriorOnly;
                if (g.InteriorOnly != io) { g.InteriorOnly = io; g.SetVerticesDirty(); }
            });
            // Exact values next to the chart (cells, all and interior).
            var table = Mono(Label(p, "", 12, Ink));
            var sb = new System.Text.StringBuilder("From → to              all   interior\n");
            foreach (var f in g.Flows)
            {
                string k = $"m_{key[f.From]}_{key[f.To]}";
                sb.Append((names[f.From] + " → " + names[f.To]).PadRight(22)).Append(DashboardController.Px(cc, k).PadLeft(7))
                  .Append(DashboardController.Px(cc, k + "_interior").PadLeft(11)).Append('\n');
            }
            table.text = sb.ToString().TrimEnd();
            Label(p, "Ribbon width is the number of 10 m cells, on one scale. Solid: interior cells; faint: boundary-adjacent " +
                     "cells (probable classifier noise). Interior only (X) drops the faint part. Unchanged cells are not drawn.", 11, Faint);
        }

        /// Surface water from the NDWI mask (the canonical water change measure), never from the classifier.
        private void NdwiChart(Transform p)
        {
            var s = study.Stats;
            SectionInfo(p, "NDWI > " + s.NdwiThreshold.ToString("F1", Inv) + " mask (ha)",
                "Source: stats.json ndwi_water_ha, the NDWI mask on the dry-season Sentinel-2 composites. This is the " +
                "canonical water change measure; classifier water is a different measurement and is not used for change.");
            double w18 = s.NdwiWaterHa(2018), w25 = s.NdwiWaterHa(2025), max = Math.Max(w18, w25);
            Bar(p, "2018", w18, max, Water, F2, 0f);
            Bar(p, "2025", w25, max, Water, F2, 0.05f);
        }

        /// 2025 metrics against WorldCover 2021, axis 0 to 1; water precision highlighted.
        private void AccuracyChart(Transform p)
        {
            var s = study.Stats;
            SectionInfo(p, "2025 metrics (axis 0 to 1)",
                "Source: stats.json accuracy_2025, the test split against ESA WorldCover 2021 labels: cross-year " +
                "validation, not independent accuracy. 2018 has no ground truth; proxy agreement is not accuracy.");
            Bar(p, "Overall", s.Accuracy2025Overall, 1, Accent, v => (v * 100).ToString("F2", Inv) + "%", 0f, 64);
            int i = 1;
            foreach (var (cls, col) in new[] { ("Vegetation", Veg), ("Built-up", Built), ("Water", Water) })
            {
                Label(p, cls, 12, Dim);
                foreach (var m in new[] { "precision", "recall" })
                {
                    bool warn = cls == "Water" && m == "precision";
                    var b = Bar(p, m == "precision" ? "Precision" : "Recall", s.Accuracy2025Class(cls, m), 1, warn ? Caveat : col, F3, 0.04f * i++, 64);
                    if (warn) b.Value.color = Caveat;
                }
            }
            CaveatText(p, "Water precision " + F3(s.Accuracy2025Class("Water", "precision")) +
                          ": many predicted water pixels disagree with the reference. Treat classifier water with caution.");
        }

        // ------------------------------------------------------------------ bar row

        private ChartBar Bar(Transform parent, string label, double value, double axisMax, Color c, Func<double, string> fmt, float delay, float labelWidth = 40)
        {
            var row = new GameObject("BarRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(parent, false);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 8; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var l = Label(row.transform, label, 11, Dim); Size(l.gameObject, labelWidth, 16);
            var track = Glass(row.transform, "Track", new Color(1, 1, 1, 0.06f), 3f, 0f, 0f);
            var tle = track.gameObject.AddComponent<LayoutElement>(); tle.flexibleWidth = 1; tle.preferredHeight = 12;
            var fill = Glass(track.transform, "Fill", c, 3f, 0f, 0f);
            var frt = (RectTransform)fill.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(0, 1); frt.offsetMin = frt.offsetMax = Vector2.zero;
            var v = Mono(Label(row.transform, fmt(value), 12, Ink)); Size(v.gameObject, 64, 16);
            v.alignment = TextAnchor.MiddleRight;
            var b = row.AddComponent<ChartBar>();
            b.Fill = frt; b.Value = v; b.Target = value; b.Fraction = axisMax > 0 ? (float)(value / axisMax) : 0f; b.Format = fmt; b.Delay = delay;
            return b;
        }

        private static void Solid(ChartBar b, Color c, bool solid)
        {
            var g = b.Fill.GetComponent<GlassGraphic>();
            g.color = solid ? c : new Color(c.r, c.g, c.b, 0.22f);
            g.Rim = solid ? 0f : 1f;
            b.Value.color = solid ? Ink : Dim;
        }

        private static double Num(Dictionary<string, object> d, string k) =>
            d.TryGetValue(k, out var v) ? Convert.ToDouble(v, Inv) : 0;
    }
}
