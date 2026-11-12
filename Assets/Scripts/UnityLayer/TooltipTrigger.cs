using UnityEngine;
using UnityEngine.EventSystems;

namespace DigitalTrees.View
{
    /// Показывает тултип через 0.35 с наведения. Добавляется из кода: TooltipTrigger.Attach(go, "текст").
    public sealed class TooltipTrigger : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const float Delay = 0.35f;
        public string Text;
        float t; bool hover, shown;

        public static TooltipTrigger Attach(GameObject go, string text)
        {
            var tr = go.GetComponent<TooltipTrigger>();
            if (tr == null) tr = go.AddComponent<TooltipTrigger>();
            tr.Text = text;
            return tr;
        }

        public void OnPointerEnter(PointerEventData e) { hover = true; t = 0f; }
        public void OnPointerExit(PointerEventData e) { Hide(); }
        void OnDisable() { Hide(); }

        void Update()
        {
            if (!hover || string.IsNullOrEmpty(Text) || TooltipView.Instance == null) return;
            t += Time.unscaledDeltaTime;
            if (t < Delay) return;
            TooltipView.Instance.Show(Text, Input.mousePosition);     // каждый кадр: плашка следует за курсором
            shown = true;
        }

        void Hide()
        {
            hover = false;
            if (shown && TooltipView.Instance != null) TooltipView.Instance.Hide();
            shown = false;
        }
    }
}