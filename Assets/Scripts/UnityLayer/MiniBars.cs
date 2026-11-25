using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.6: тонкие горизонтальные полосы в цвете акцента, без анимации. Строки создаются из кода.
    /// На объекте-хозяине: VerticalLayoutGroup (Control Child Size: Height вкл., Child Force Expand: Height выкл.)
    /// и ContentSizeFitter (Vertical = Preferred Size).
    public sealed class MiniBars : MonoBehaviour
    {
        [SerializeField] TMP_Text fontSource;             // шрифт и размер подписей берутся отсюда
        [SerializeField] Sprite UiSprite;
        [SerializeField] float rowHeight = 14f, labelWidth = 100f, valueWidth = 40f;

        TMP_Text[] labels, values;
        RectTransform[] fills;

        public void Build(int n)
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            labels = new TMP_Text[n]; values = new TMP_Text[n]; fills = new RectTransform[n];
            for (int i = 0; i < n; i++)
            {
                var row = NewRt("Row" + i, transform);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = rowHeight;

                labels[i] = NewText("Label", row, TextAlignmentOptions.MidlineLeft);
                Anchor((RectTransform)labels[i].transform, 0f, 0f, 1f, new Vector2(labelWidth, 0f));
                values[i] = NewText("Value", row, TextAlignmentOptions.MidlineRight);
                Anchor((RectTransform)values[i].transform, 1f, 1f, 1f, new Vector2(valueWidth, 0f));

                var bg = NewRt("Bar", row);
                bg.anchorMin = new Vector2(0f, 0.2f); bg.anchorMax = new Vector2(1f, 0.8f);
                bg.offsetMin = new Vector2(labelWidth + 4f, 0f); bg.offsetMax = new Vector2(-(valueWidth + 4f), 0f);
                var bgImg = bg.gameObject.AddComponent<Image>();
                bgImg.color = UiTheme.Button; bgImg.raycastTarget = false;
                bgImg.sprite = UiSprite;
                bgImg.pixelsPerUnitMultiplier = 2f;
                bgImg.type = Image.Type.Sliced;

                var fill = NewRt("Fill", bg);
                fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0f, 1f);
                fill.offsetMin = Vector2.zero; fill.offsetMax = Vector2.zero;
                var fImg = fill.gameObject.AddComponent<Image>();
                fImg.color = UiTheme.Accent; fImg.raycastTarget = false;
                fImg.sprite = UiSprite;
                fImg.pixelsPerUnitMultiplier = 2f;
                fImg.type = Image.Type.Sliced;
                fills[i] = fill;
            }
        }

        public void SetLabel(int i, string s) { labels[i].SetText(s); }

        public void SetInt(int i, float frac, int value) { Fill(i, frac); values[i].SetText("{0:0}", value); }

        public void SetPercent(int i, float frac) { Fill(i, frac); values[i].SetText("{0:0}%", frac * 100f); }

        public void SetMs(int i, float frac, float ms) { Fill(i, frac); values[i].SetText("{0:3}", ms); }

        void Fill(int i, float frac) { fills[i].anchorMax = new Vector2(Mathf.Clamp01(frac), 1f); }

        static RectTransform NewRt(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            return r;
        }

        /// Прижать к краю по x (0 лево, 1 право), на всю высоту строки.
        static void Anchor(RectTransform r, float x, float pivotX, float unused, Vector2 size)
        {
            r.anchorMin = new Vector2(x, 0f); r.anchorMax = new Vector2(x, 1f);
            r.pivot = new Vector2(pivotX, 0.5f);
            r.sizeDelta = size; r.anchoredPosition = Vector2.zero;
        }

        TMP_Text NewText(string name, Transform parent, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = fontSource.font; t.fontSize = fontSource.fontSize;
            t.color = UiTheme.TextDim; t.alignment = align; t.raycastTarget = false;
            t.overflowMode = TextOverflowModes.Truncate;
            return t;
        }
    }
}