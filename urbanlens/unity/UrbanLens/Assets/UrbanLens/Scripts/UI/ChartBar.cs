using UnityEngine;
using UnityEngine.UI;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.4 animated bar: grows from zero to its share of a shared axis and counts its label up. The animation
    /// only eases toward the exact value; at rest the label is the source value with the dashboard's rounding.
    /// Replays whenever it becomes visible (tab opened).
    /// </summary>
    public class ChartBar : MonoBehaviour
    {
        public RectTransform Fill;
        public Text Value;
        public double Target;
        public float Fraction;               // Target / axis maximum (axis starts at zero)
        public System.Func<double, string> Format;
        public float Seconds = 0.9f, Delay;

        private float t = 1f;

        public void Replay() { t = -Delay / Mathf.Max(Seconds, 0.01f); Apply(0f); }

        private void OnEnable() => Replay();

        private void Update()
        {
            if (t >= 1f) return;
            t += Time.unscaledDeltaTime / Mathf.Max(Seconds, 0.01f);
            float k = Mathf.Clamp01(t);
            k = 1f - (1f - k) * (1f - k) * (1f - k);   // ease out
            Apply(t >= 1f ? 1f : k);
        }

        private void Apply(float k)
        {
            if (Fill != null) Fill.anchorMax = new Vector2(Mathf.Max(Fraction * k, 0.0001f), 1f);
            if (Value != null && Format != null) Value.text = k >= 1f ? Format(Target) : Format(Target * k);
        }
    }
}
