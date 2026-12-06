using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace UrbanLens.UI
{
    /// <summary>
    /// Phase 5.6 onboarding: a key hint over the timeline that shows at start, fades after the first key or click,
    /// and comes back with ?. Each chart has an (i) expander with its source file and caveat.
    /// </summary>
    public partial class HudController
    {
        private CanvasGroup hint;
        private float hintTarget = 1f, hintShownAt;

        /// Show or hide the key hint (the showreel hides it).
        public void SetHint(bool on) { hintTarget = on ? 1f : 0f; hintShownAt = Time.unscaledTime; }

        private void BuildHint()
        {
            var p = Panel(root.transform, "KeyHint", new Vector2(0.5f, 0), new Vector2(0, 104), new Vector2(820, 70), 14f);
            ((RectTransform)p.transform).pivot = new Vector2(0.5f, 0);
            p.raycastTarget = false;
            hint = p.gameObject.AddComponent<CanvasGroup>();
            hint.blocksRaycasts = false; hint.interactable = false;
            const string k = "<color=#66C2FF>", e = "</color>";
            var t = Label(p.transform,
                $"{k}1{e} {k}2{e} year   {k}T{e} transition   {k}Y{e} wipe   {k}X{e} change   {k}L{e} lens (click pins)   {k}F1–F3{e} tour   {k}Esc{e} leave\n" +
                $"{k}V B W C{e} classes   {k}H{e} style   {k}N{e} labels   {k}R{e} reset   {k}Tab{e} hide HUD   {k}F9{e} quality tier   {k}P{e} showreel   {k}?{e} this help\n" +
                "Right-drag orbit · middle-drag pan · scroll zoom", 13, Dim);
            t.supportRichText = true;
            t.alignment = TextAnchor.MiddleCenter;
            var rt = t.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = new Vector2(12, 4); rt.offsetMax = new Vector2(-12, -4);
            hintShownAt = Time.unscaledTime;
        }

        private void UpdateHint()
        {
            if (hint == null) return;
            var kb = Keyboard.current; var mouse = Mouse.current;
            bool help = kb != null && kb.slashKey.wasPressedThisFrame;
            if (help) { hintTarget = hintTarget > 0.5f ? 0f : 1f; hintShownAt = Time.unscaledTime; }
            else if (hintTarget > 0.5f && Time.unscaledTime - hintShownAt > 1.5f)
            {
                bool input = (kb != null && kb.anyKey.wasPressedThisFrame) ||
                             (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame));
                if (input) hintTarget = 0f;
            }
            hint.alpha = Mathf.MoveTowards(hint.alpha, hintTarget, Time.unscaledDeltaTime / 0.6f);
            if (hint.gameObject.activeSelf != hint.alpha > 0.001f) hint.gameObject.SetActive(hint.alpha > 0.001f || hintTarget > 0.5f);
        }

        /// Section head with an (i) toggle that reveals the chart's source and caveat underneath.
        private void SectionInfo(Transform parent, string title, string info)
        {
            Gap(parent, 4);
            var row = HStack(parent, 6);
            ((HorizontalLayoutGroup)row.GetComponent<HorizontalLayoutGroup>()).childForceExpandWidth = false;
            var head = Label(row, title.ToUpperInvariant(), 12, Accent, FontStyle.Bold);
            head.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            var body = new GameObject("Info", typeof(RectTransform), typeof(VerticalLayoutGroup));
            body.transform.SetParent(parent, false);
            var v = body.GetComponent<VerticalLayoutGroup>();
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            CaveatText(body.transform, info);
            body.SetActive(false);
            GlassGraphic btn = null;
            btn = Pill(row, "i", () =>
            {
                body.SetActive(!body.activeSelf);
                On(btn, body.activeSelf);
                LayoutRebuilder.MarkLayoutForRebuild((RectTransform)parent);
            }, 20, 24);
            btn.Radius = 10f;
            btn.GetComponentInChildren<Text>().fontSize = 12;
        }
    }
}
