using UnityEngine;

namespace UrbanLens.UI
{
    /// <summary>Keeps a HUD panel as tall as its laid-out child stack.</summary>
    public class HeightFromChild : MonoBehaviour
    {
        public RectTransform Child;

        private void LateUpdate()
        {
            if (Child == null) return;
            var rt = (RectTransform)transform;
            float h = Child.rect.height;
            if (Mathf.Abs(rt.sizeDelta.y - h) > 0.5f) rt.sizeDelta = new Vector2(rt.sizeDelta.x, h);
        }
    }
}
