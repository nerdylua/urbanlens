using UnityEngine;
using UnityEngine.UI;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.2 glass panel or pill for the HUD (UrbanLens/GlassPanel shader). Writes the rect size, corner radius,
    /// blur mix and rim into the vertices, so one material serves every panel. The canvas must enable the TexCoord1
    /// and TexCoord2 shader channels (HudController does).
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class GlassGraphic : MaskableGraphic
    {
        [SerializeField] private float radius = 16f;
        [SerializeField, Range(0, 1)] private float blurMix = 1f;
        [SerializeField, Range(0, 1)] private float rim = 1f;

        public float Radius { get => radius; set { radius = value; SetVerticesDirty(); } }
        public float BlurMix { get => blurMix; set { blurMix = value; SetVerticesDirty(); } }
        public float Rim { get => rim; set { rim = value; SetVerticesDirty(); } }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            var size = new Vector2(r.width, r.height);
            float rad = Mathf.Min(radius, Mathf.Min(r.width, r.height) * 0.5f);
            var prm = new Vector4(rad, blurMix, rim, 0);
            var c = (Color32)color;
            void V(float x, float y)
            {
                var vert = UIVertex.simpleVert;
                vert.position = new Vector3(r.x + x, r.y + y);
                vert.color = c;
                vert.uv0 = new Vector4(x, y, 0, 0);
                vert.uv1 = new Vector4(size.x, size.y, 0, 0);
                vert.uv2 = prm;
                vh.AddVert(vert);
            }
            V(0, 0); V(0, r.height); V(r.width, r.height); V(r.width, 0);
            vh.AddTriangle(0, 1, 2); vh.AddTriangle(2, 3, 0);
        }
    }
}
