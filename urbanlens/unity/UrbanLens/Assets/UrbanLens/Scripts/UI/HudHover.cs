using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UrbanLens.World;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.5 hover readout: a small glass tooltip at the cursor with the 10 m cell's class in 2018 and 2025,
    /// whether it changed and whether that change is boundary-adjacent, and the cell's grid position. It reads the
    /// CPU copy of holo_change.png, the same texels the hologram draws (cell = floor((x + 4900) / 10),
    /// floor((z + 4600) / 10) from the south-west corner, as in Hologram.shader). It only shows where data is drawn:
    /// with the hologram on, and inside the lens when the lens is on, so it never labels the photoreal surface.
    /// </summary>
    public partial class HudController
    {
        private GlassGraphic hoverPanel;
        private Text hoverText;
        private Color32[] changePixels;
        private int changeW, changeH;

        private static readonly string[] ClassNames = { "outside the study mask", "Vegetation", "Built-up", "Water" };

        private void BuildHover()
        {
            var tex = holo != null ? holo.ChangeTexture : null;
            if (tex != null && tex.isReadable) { changePixels = tex.GetPixels32(); changeW = tex.width; changeH = tex.height; }
            else Debug.LogWarning("[UrbanLens] Hover readout off: holo_change.png is not readable (Phase5Hud.SetupHover).");
            hoverPanel = Glass(root.transform, "Hover", GlassTint, 10f, 1f, 1f);
            hoverPanel.raycastTarget = false;
            var rt = (RectTransform)hoverPanel.transform;
            rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0, 1);
            rt.sizeDelta = new Vector2(250, 92);
            hoverText = Label(hoverPanel.transform, "", 12, Ink);
            var trt = hoverText.rectTransform;
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one; trt.offsetMin = new Vector2(10, 6); trt.offsetMax = new Vector2(-10, -6);
            hoverText.alignment = TextAnchor.UpperLeft;
            hoverPanel.gameObject.SetActive(false);
        }

        private void UpdateHover()
        {
            if (hoverPanel == null) return;
            hoverPanel.gameObject.SetActive(HoverText(out string s, out Vector2 screen));
            if (!hoverPanel.gameObject.activeSelf) return;
            hoverText.text = s;
            var rt = (RectTransform)hoverPanel.transform;
            var parent = (RectTransform)rt.parent;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, null, out var local);
            var pos = local - parent.rect.min + new Vector2(18, -14);
            var size = rt.sizeDelta;
            if (pos.x + size.x > parent.rect.width - 8) pos.x -= size.x + 36;
            if (pos.y - size.y < 8) pos.y += size.y + 28;
            rt.anchoredPosition = pos;
        }

        private bool HoverText(out string s, out Vector2 screen)
        {
            s = null; screen = default;
            var mouse = Mouse.current;
            if (changePixels == null || mouse == null || lens == null || holo == null || holo.Renderer == null || !holo.Renderer.enabled) return false;
            if (mouse.rightButton.isPressed || mouse.middleButton.isPressed) return false;
            if (DataLens.CursorOverride == null && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            screen = DataLens.Cursor(mouse);
            if (!lens.Ground(screen, out var xz)) return false;
            var L = holo.Lens;
            if (L.w > 0.5f && (L.z < 0f || Vector2.Distance(xz, new Vector2(L.x, L.y)) > L.z)) return false;   // outside the lens: no data drawn
            int cx = Mathf.FloorToInt((xz.x + GeoGrid.WidthM * 0.5f) / 10f), cy = Mathf.FloorToInt((xz.y + GeoGrid.HeightM * 0.5f) / 10f);
            if (cx < 0 || cy < 0 || cx >= changeW || cy >= changeH) return false;
            var p = changePixels[cy * changeW + cx];
            int a = Mathf.RoundToInt(p.r / 85f), b = Mathf.RoundToInt(p.g / 85f);
            int row = changeH - 1 - cy;   // grid row from the north, as in the pipeline rasters
            string head = $"Cell {cx}, {row} (column, row from north; 10 m)";
            if (a == 0 || b == 0) { s = head + "\nOutside the study mask."; return true; }
            string change = a == b ? "No class change."
                : $"Changed: {ClassNames[a]} → {ClassNames[b]}" + (p.b > 127 ? "\nBoundary-adjacent: probable classifier noise." : "\nInterior: away from class boundaries.");
            s = $"{head}\n2018: {ClassNames[a]}    2025: {ClassNames[b]}\n{change}";
            return true;
        }
    }
}
