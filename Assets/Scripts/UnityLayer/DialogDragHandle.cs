using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Перетаскивание окна диалога за строку заголовка (ЛКМ). Вешается на Title; DialogBase добавляет его сам.
    /// Двигается Window (прямой потомок контейнера диалога). Overlay: position = экранные пиксели,
    /// размер окна в пикселях = rect.size · lossyScale (учитывает canvas.scaleFactor от DpiScaler).
    /// Позиция запоминается на сессию; при показе, смене экрана или масштаба окно возвращается внутрь экрана.
    /// Окно выше/шире экрана остаётся по центру этой оси.
    [RequireComponent(typeof(Graphic))]
    public sealed class DialogDragHandle : MonoBehaviour, IPointerDownHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        RectTransform target;
        Vector2 grab;                   // позиция окна минус позиция курсора в момент нажатия
        bool dragging;
        int lastW, lastH; float lastScale;

        void Awake()
        {
            GetComponent<Graphic>().raycastTarget = true;     // иначе нажатие по заголовку не приходит
            var dlg = GetComponentInParent<DialogBase>(true);
            Transform t = transform;
            if (dlg != null) { while (t.parent != null && t.parent != dlg.transform) t = t.parent; }
            else if (t.parent != null) t = t.parent;
            target = (RectTransform)t;
        }

        void OnEnable() { lastW = 0; }                        // при показе окна вернуть его внутрь экрана
        void OnDisable() { StopDrag(); }                      // окно закрыто посреди перетаскивания (Esc)

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            grab = (Vector2)target.position - e.position;
            if (TooltipView.Instance != null) TooltipView.Instance.Hide();
        }

        public void OnBeginDrag(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            dragging = true; TooltipView.Blocked = true;
            if (TooltipView.Instance != null) TooltipView.Instance.Hide();
        }

        public void OnDrag(PointerEventData e) { if (dragging) SetPosition(e.position + grab); }
        public void OnEndDrag(PointerEventData e) { StopDrag(); }

        void StopDrag()
        {
            if (!dragging) return;
            dragging = false; TooltipView.Blocked = false;
        }

        void LateUpdate()
        {
            if (dragging) return;
            float s = target.lossyScale.x;
            if (Screen.width == lastW && Screen.height == lastH && Mathf.Approximately(s, lastScale)) return;
            lastW = Screen.width; lastH = Screen.height; lastScale = s;
            SetPosition(target.position);
        }

        void SetPosition(Vector2 p)
        {
            Vector2 size = Vector2.Scale(target.rect.size, target.lossyScale);
            Vector2 pv = target.pivot;
            p.x = ClampAxis(p.x, pv.x * size.x, (1f - pv.x) * size.x, Screen.width);
            p.y = ClampAxis(p.y, pv.y * size.y, (1f - pv.y) * size.y, Screen.height);
            target.position = new Vector3(p.x, p.y, target.position.z);
        }

        static float ClampAxis(float v, float below, float above, float screen)
        {
            float lo = below, hi = screen - above;
            return lo > hi ? (lo + hi) * 0.5f : Mathf.Clamp(v, lo, hi);
        }
    }
}