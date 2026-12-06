using System;
using System.Globalization;
using System.Text;
using UrbanLens.Core;

namespace UrbanLens.UI
{
    /// <summary>
    /// The HUD's text builders, moved verbatim from the Phase 1 DashboardController when it was removed (Phase 5.7,
    /// after pipeline/phase5/ui_provenance.py passed). Every number is formatted here or in HudCharts, from
    /// stats.json, change_counts.json or the scene (terrain range, exaggeration).
    /// </summary>
    public static class HudText
    {
        public static string Px(System.Collections.Generic.Dictionary<string, object> d, string k) =>
            d.TryGetValue(k, out var v) ? Convert.ToInt64(v).ToString("N0", CultureInfo.InvariantCulture) : "n/a";

        public static string Pct(System.Collections.Generic.Dictionary<string, object> d, string num, string den) =>
            d.TryGetValue(num, out var a) && d.TryGetValue(den, out var b) && Convert.ToDouble(b) > 0
                ? (Convert.ToDouble(a) / Convert.ToDouble(b) * 100.0).ToString("F1", CultureInfo.InvariantCulture) + "%" : "n/a";

        public static string BuildAreaStats(UrbanLens.Data.UrbanLensStats s)
        {
            var sb = new StringBuilder();
            long total18 = 0, total25 = 0;
            foreach (LandCoverClass c in Enum.GetValues(typeof(LandCoverClass)))
            {
                double a18 = s.AreaHa(2018, c), a25 = s.AreaHa(2025, c);
                double d = a25 - a18;
                double pct = a18 != 0 ? d / a18 * 100.0 : 0;
                total18 += s.PixelCount(2018, c);
                total25 += s.PixelCount(2025, c);
                sb.AppendLine(ClassName(c) + ": 2018 " + Fmt(a18, "F2") + " ha, 2025 " + Fmt(a25, "F2") + " ha");
                sb.AppendLine("   change " + Signed(d, "F2") + " ha (" + Signed(pct, "F1") + "%)");
            }
            sb.AppendLine("Classified pixels: 2018 " + total18.ToString("N0", CultureInfo.InvariantCulture) +
                ", 2025 " + total25.ToString("N0", CultureInfo.InvariantCulture));
            sb.Append("Change between classifications is not interpreted as verified expansion. See Limitations.");
            return sb.ToString();
        }

        public static string BuildWaterStats(UrbanLens.Data.UrbanLensStats s)
        {
            double w18 = s.NdwiWaterHa(2018), w25 = s.NdwiWaterHa(2025);
            return "NDWI > " + Fmt(s.NdwiThreshold, "F1") + " mask: 2018 " + Fmt(w18, "F2") + " ha, 2025 " +
                   Fmt(w25, "F2") + " ha.\nNet change " + Signed(s.NdwiNetChangeHa, "F2") + " ha (" +
                   Signed(s.NdwiChangePct, "F1") + "%).";
        }

        public static string BuildAccuracy(UrbanLens.Data.UrbanLensStats s)
        {
            return "2025 vs ESA WorldCover 2021: cross-year validation, not independent accuracy.\n" +
                   "Overall accuracy " + Fmt(s.Accuracy2025Overall * 100, "F2") + "%, macro F1 " +
                   Fmt(s.Accuracy2025MacroF1, "F3") + ".\n" +
                   "Vegetation F1 " + Fmt(s.Accuracy2025Class("Vegetation", "f1"), "F3") + ".  " +
                   "Built-up F1 " + Fmt(s.Accuracy2025Class("Built-up", "f1"), "F3") + ".  " +
                   "Water F1 " + Fmt(s.Accuracy2025Class("Water", "f1"), "F3") + " (precision " +
                   Fmt(s.Accuracy2025Class("Water", "precision"), "F3") + ", recall " +
                   Fmt(s.Accuracy2025Class("Water", "recall"), "F3") + ").\n\n" +
                   "2018: " + s.Accuracy2018Status.ToUpperInvariant() + ". No authoritative 2018 ground truth exists. " +
                   "Agreement with the Dynamic World 2018 proxy is " + Fmt(s.Accuracy2018Agreement * 100, "F2") +
                   "% (macro F1 " + Fmt(s.Accuracy2018MacroF1, "F3") + "). Proxy agreement is not accuracy.";
        }

        public const string Methodology =
            "Source: Copernicus Sentinel-2 L2A surface reflectance. Dry-season composites per year, cloud-masked.\n" +
            "Indices: NDVI, NDBI and NDWI. Classification: supervised classifier on spectral bands and indices, " +
            "exported as per-class masks for 2018 and 2025.\n" +
            "Reference labels: ESA WorldCover 2021, mapped to Vegetation, Built-up and Water. " +
            "Exact model parameters and sampling are documented in the processing pipeline, not repeated here.";

        public const string Limitations =
            "- 2025 accuracy is cross-year validation against 2021 labels, not independent accuracy.\n" +
            "- 2018 accuracy is unverified. The 58.1% figure is agreement with a Dynamic World proxy, not ground-truth accuracy.\n" +
            "- 88.9% of changed pixels lie at or next to a class boundary. Vegetation to built-up totals are boundary-dominated and are not interpreted as verified expansion.\n" +
            "- Causes of change are not attributed.\n" +
            "- Water precision is 0.489 against WorldCover, so many predicted water pixels disagree with the reference. Treat water classifier totals with caution.\n" +
            "- Terrain is the Copernicus GLO-30 surface model (30 m, includes buildings and canopy), shown with vertical exaggeration.\n" +
            "- 3D buildings are Overture Maps footprints. Per-building heights are illustrative (GHSL 100 m neighbourhood averages). " +
            "Buildings hidden in 2018 are those not on a 2018 built-up pixel of this project's classification, not dated observations.\n" +
            "- Presentation detail is illustrative, not observed: facades and rooftops, ground and road surface texture, tree species, " +
            "shrubs, wind, water ripples, the cut-section geology and the studio setting. Colour comes only from Sentinel-2; " +
            "tree, shrub and water placement follow this project's NDVI and classification. The scale bar and north arrow are true.";

        /// 9th limitation (Phase 5.0b roads), with the lengths RoadNetwork measured when it built the roads.
        public static string RoadsNote()
        {
            string km = UrbanLens.World.RoadNetwork.LastTotalM > 0
                ? " (" + Fmt(UrbanLens.World.RoadNetwork.LastNewM / 1000.0, "F1") + " of " + Fmt(UrbanLens.World.RoadNetwork.LastTotalM / 1000.0, "N1") + " km)"
                : "";
            return "- Roads are current Overture Maps data. Stretches on cells that were not built-up in 2018 and are built-up " +
                   "in 2025 are hidden in 2018" + km + ", by the same classification rule as buildings; they are not dated observations.";
        }

        public static string TerrainNote(UrbanLens.World.UrbanLensWorld world)
        {
            if (world == null || world.Terrain == null)
                return "Terrain exaggeration is unavailable: the DEM terrain is not loaded.";
            return "Copernicus GLO-30 DEM, " + Fmt(world.Terrain.MinElevationM, "F0") + " to " +
                   Fmt(world.Terrain.MaxElevationM, "F0") + " m a.s.l. Vertical exaggeration x" + Fmt(world.Exaggeration, "F1") + ".";
        }

        public static string ClassName(LandCoverClass c)
        {
            switch (c)
            {
                case LandCoverClass.Vegetation: return "Vegetation";
                case LandCoverClass.BuiltUp: return "Built-up";
                default: return "Water (classifier)";
            }
        }

        public static string Fmt(double v, string format) =>
            v.ToString(format, CultureInfo.InvariantCulture);

        public static string Signed(double v, string format) =>
            (v >= 0 ? "+" : "") + v.ToString(format, CultureInfo.InvariantCulture);
    }
}
