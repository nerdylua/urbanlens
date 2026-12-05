using System;
using UnityEngine;

namespace UrbanLens.Core
{
    /// <summary>
    /// Two render tiers (reports/phase3_plan.md): Laptop for day-to-day work on integrated graphics, College for
    /// the strong campus GPU (demo and cinematic). Each tier is a Quality level with its own URP asset
    /// (Assets/Settings/Tiers). Scripts read the per-tier budgets from here. F9 toggles the tier in Play Mode.
    /// </summary>
    public static class QualityTier
    {
        public enum Tier { Laptop, College }

        public static event Action<Tier> Changed;

        public static Tier Current
        {
            get
            {
                int i = QualitySettings.GetQualityLevel();
                var names = QualitySettings.names;
                return i < names.Length && names[i] == "College" ? Tier.College : Tier.Laptop;
            }
        }

        public static void Set(Tier tier)
        {
            int idx = Array.IndexOf(QualitySettings.names, tier.ToString());
            if (idx < 0) { Debug.LogWarning("[UrbanLens] Quality level '" + tier + "' not found."); return; }
            QualitySettings.SetQualityLevel(idx, true);
            Changed?.Invoke(tier);
        }

        public static void Toggle() => Set(Current == Tier.Laptop ? Tier.College : Tier.Laptop);

        // ---- Budgets ----
        /// <summary>Tree LOD distances in metres: near mesh, mid mesh.</summary>
        public static Vector2 TreeLodDistances => Current == Tier.College ? new Vector2(260f, 700f) : new Vector2(110f, 320f);
        /// <summary>Whether mid-LOD trees cast shadows.</summary>
        public static bool TreeMidShadows => Current == Tier.College;
    }
}
