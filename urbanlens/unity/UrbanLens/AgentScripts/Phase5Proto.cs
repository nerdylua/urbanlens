using UnityEngine;
using UrbanLens.Core;
using UrbanLens.World;

/// Phase 5.0c: overlay look prototypes for the check-in. Play Mode only. Everything goes through the hologram
/// renderer's MaterialPropertyBlock and HologramField.SetLift, so nothing is saved to the material asset or scene.
/// Which cells are lit is unchanged in every look (same shader data path; the fidelity check still applies).
public static class Phase5Proto
{
    /// look: glass (current), contour, change, lens. lensX/lensZ/radius in metres (lens only).
    public static string Look(string look, float lensX, float lensZ, float radius)
    {
        var hf = Object.FindFirstObjectByType<HologramField>();
        var m = Object.FindFirstObjectByType<StudyAreaManager>();
        var mat = hf.Renderer.sharedMaterial;
        var b = new MaterialPropertyBlock();
        hf.Renderer.GetPropertyBlock(b);
        float fill = mat.GetFloat("_Fill"), edgeW = mat.GetFloat("_EdgeWidth"), edgeB = mat.GetFloat("_EdgeBoost"), lift = 20f;
        var lens = Vector4.zero;
        m.SetChangeView(StudyAreaManager.ChangeView.Off);
        m.SetCombinedVisible(true);
        switch (look)
        {
            case "contour":   // class boundaries only, hugging the ground
                fill = 0.02f; edgeW = 2.2f; edgeB = 3.2f; lift = 4f; break;
            case "change":    // classes hidden, only robust change glows
                m.SetCombinedVisible(false);
                foreach (LandCoverClass c in System.Enum.GetValues(typeof(LandCoverClass))) m.SetLayerVisible(c, false);
                m.SetChangeView(StudyAreaManager.ChangeView.All);
                fill = 0.22f; edgeW = 1.4f; edgeB = 2.0f; lift = 4f; break;
            case "lens":      // data only inside a circle
                lens = new Vector4(lensX, lensZ, radius, 1); lift = 6f; break;
        }
        b.SetFloat("_Fill", fill); b.SetFloat("_EdgeWidth", edgeW); b.SetFloat("_EdgeBoost", edgeB); b.SetVector("_Lens", lens);
        hf.Renderer.SetPropertyBlock(b);
        hf.SetLift(lift);
        return $"{look}: fill {fill} edge {edgeW}/{edgeB} lift {lift} lens {lens}";
    }

    /// Shoot the prototype looks at the given shots (e.g. "S1,S2,S5") into tag p5o_<look>.
    public static string Shoot(string look, string only, float lensX, float lensZ, float radius)
    {
        var r = Look(look, lensX, lensZ, radius);
        return r + " | " + UrbanLens.Dev.LookdevRunner.Begin("p5o_" + look, 1600, 900, only);
    }
}
