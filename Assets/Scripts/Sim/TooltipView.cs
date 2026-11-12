using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Единственная плашка тултипа (§15.3, §15.5). Скрывается через CanvasGroup.alpha, объект всегда активен.
    /// Корень: Image + HorizontalLayoutGroup + ContentSizeFitter + CanvasGroup, дочерний TMP_Text.
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class TooltipView : MonoBehaviour
    {
        public static TooltipView Instance { get; private set; }

        [SerializeField] TMP_Text label;
        RectTransform rt;
        CanvasGroup group;
        string current;

        void Awake()
        {
            Instance = this;
            rt = (RectTransform)transform;
            group = GetComponent<CanvasGroup>();
            group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        public void Show(string text, Vector2 screen)
        {
            if (text != current)
            {
                current = text;
                label.SetText(text);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            bool flipX = screen.x > Screen.width - 280f, flipY = screen.y < 70f;
            rt.pivot = new Vector2(flipX ? 1f : 0f, flipY ? 0f : 1f);
            rt.position = screen + new Vector2(flipX ? -12f : 12f, flipY ? 16f : -16f);   // Overlay: position = экранные пиксели
            group.alpha = 1f;
        }

        public void Hide() { group.alpha = 0f; }
    }
}