using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Единственная плашка тултипа (§15.3, §15.5). Скрывается через CanvasGroup.alpha, объект всегда активен.
    /// Корень: Image + HorizontalLayoutGroup + ContentSizeFitter (только Vertical) + CanvasGroup, дочерний TMP_Text с переносом.
    /// Ширина подгоняется под текст при смене текста: не больше min(MaxWidth, 60% экрана), высоту даёт ContentSizeFitter.
    /// Размер в пикселях = rect.size · lossyScale (учитывает canvas.scaleFactor). Blocked = true: ничего не показывать
    /// (перетаскивание диалога).
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class TooltipView : MonoBehaviour
    {
        const float MaxWidth = 420f, MaxScreenShare = 0.6f, Slack = 2f, OffX = 12f, OffY = 16f;

        public static TooltipView Instance { get; private set; }
        public static bool Blocked;

        [SerializeField] TMP_Text label;
        RectTransform rt;
        CanvasGroup group;
        string current;
        float padH;

        void Awake()
        {
            Instance = this; Blocked = false;
            rt = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
            var hlg = GetComponent<HorizontalLayoutGroup>();
            padH = hlg != null ? hlg.padding.horizontal : 12f;
        }

        void OnDestroy() { if (Instance == this) { Instance = null; Blocked = false; } }

        public void Show(string text, Vector2 screen)
        {
            if (Blocked) { group.alpha = 0f; return; }
            if (text != current) { current = text; Fit(text); }

            Vector2 size = Vector2.Scale(rt.rect.size, rt.lossyScale);                  // экранные пиксели
            bool flipX = screen.x + OffX + size.x > Screen.width;
            bool flipY = screen.y - OffY - size.y < 0f;
            Vector2 pivot = new Vector2(flipX ? 1f : 0f, flipY ? 0f : 1f);
            Vector2 pos = screen + new Vector2(flipX ? -OffX : OffX, flipY ? OffY : -OffY);
            float left = Mathf.Clamp(pos.x - pivot.x * size.x, 0f, Mathf.Max(0f, Screen.width - size.x));
            float bottom = Mathf.Clamp(pos.y - pivot.y * size.y, 0f, Mathf.Max(0f, Screen.height - size.y));
            rt.pivot = pivot;
            rt.position = new Vector2(left + pivot.x * size.x, bottom + pivot.y * size.y);   // Overlay: position = экранные пиксели
            group.alpha = 1f;
        }

        public void Hide() { group.alpha = 0f; }

        /// Два прохода: на максимальной ширине узнать ширину самой длинной строки, затем сузить плашку до неё.
        void Fit(string text)
        {
            float scale = Mathf.Max(0.01f, rt.lossyScale.x);
            float maxW = Mathf.Min(MaxWidth, Screen.width * MaxScreenShare / scale);
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, maxW);
            label.SetText(text);
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            label.ForceMeshUpdate();
            float w = Mathf.Ceil(label.renderedWidth) + padH + Slack;
            rt.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(w, maxW));
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
        }
    }
}