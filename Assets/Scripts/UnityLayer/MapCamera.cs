using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.8: камера карты. Вешается на тот же объект, что и RawImage карты.
    /// Вид задаётся центром (cx, cy) в клетках и масштабом zoom (экранных пикселей на клетку) и превращается в uvRect.
    /// По x вид замкнут (cx берётся по модулю W), по y видимая область не уходит дальше одной клетки за край.
    public sealed class MapCamera : MonoBehaviour, IPointerDownHandler, IScrollHandler, IPointerEnterHandler, IPointerExitHandler
    {
        const float MaxZoom = 32f, WheelStep = 1.15f;

        [SerializeField] SimRunner runner;
        [SerializeField] MapRenderer map;
        [SerializeField] RawImage view;
        [SerializeField] Canvas canvas;
        [SerializeField] TMP_Text zoomLabel;
        [SerializeField] Button fitButton;      // дочерний объект карты; показывается при наведении

        /// Левый клик без перетаскивания по клетке карты (x, y).
        public event Action<int, int> CellClicked;

        RectTransform rt;
        int W, H;
        float zoom = 1f, fitZoom = 1f, cx, cy;
        bool fit = true, hover, pressing;
        Vector2 pressPos, lastPos;
        float travelled;
        long lastKey = long.MinValue;
        readonly StringBuilder sb = new StringBuilder(48);

        void Awake()
        {
            rt = (RectTransform)view.transform;
            if (fitButton != null)
            {
                fitButton.onClick.AddListener(Fit);
                fitButton.gameObject.SetActive(false);
                TooltipTrigger.Attach(fitButton.gameObject, "Вписать карту в окно (0)");
            }
        }

        public void Fit() { fit = true; }

        /// +1 / −1: шаг масштаба 1.15× к центру экрана; дойдя до минимума, возвращается в режим «вписано».
        public void ZoomStep(int dir)
        {
            if (dir == 0 || W == 0) return;
            float z = zoom * Mathf.Pow(WheelStep, dir);
            if (z <= fitZoom * 1.0001f) { Fit(); return; }
            fit = false;
            zoom = Mathf.Min(z, MaxZoom);
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (e.button != PointerEventData.InputButton.Left) return;
            pressing = true; pressPos = e.position; lastPos = e.position; travelled = 0f;
        }

        public void OnScroll(PointerEventData e)
        {
            ZoomStep(e.scrollDelta.y > 0f ? 1 : e.scrollDelta.y < 0f ? -1 : 0);
        }

        public void OnPointerEnter(PointerEventData e) { hover = true; }
        public void OnPointerExit(PointerEventData e) { hover = false; }

        void LateUpdate()
        {
            if (map.Width == 0) return;
            if (map.Width != W || map.Height != H) { W = map.Width; H = map.Height; fit = true; }   // новая карта другого размера

            Vector2 vp = rt.rect.size * canvas.scaleFactor;          // размер вида в экранных пикселях
            if (vp.x < 1f || vp.y < 1f) return;
            fitZoom = Mathf.Min(vp.x / W, vp.y / H);

            HandlePointer();

            if (fit) { zoom = fitZoom; cx = W * 0.5f; cy = H * 0.5f; }
            else zoom = Mathf.Clamp(zoom, fitZoom, MaxZoom);

            float visW = vp.x / zoom, visH = vp.y / zoom;
            cx = Mathf.Repeat(cx, W);                                 // замыкание по x
            cy = visH >= H + 2f ? H * 0.5f : Mathf.Clamp(cy, -1f + visH * 0.5f, H + 1f - visH * 0.5f);
            int th = H + 2;
            view.uvRect = new Rect((cx - visW * 0.5f) / W, (cy + 1f - visH * 0.5f) / th, visW / W, visH / th);

            if (fitButton != null) fitButton.gameObject.SetActive(hover && !fit);
            UpdateLabel();
        }

        /// Панорама ЛКМ (без инерции, пропорционально смещению) и клик: смещение курсора меньше 4 px.
        void HandlePointer()
        {
            if (!pressing) return;
            if (!Input.GetMouseButton(0))
            {
                pressing = false;
                int x, y;
                if (travelled < 4f && TryScreenToCell(pressPos, out x, out y) && CellClicked != null) CellClicked(x, y);
                return;
            }
            Vector2 p = Input.mousePosition, d = p - lastPos;
            lastPos = p;
            if (d == Vector2.zero) return;
            travelled += d.magnitude;
            cx -= d.x / zoom; cy -= d.y / zoom;
            if (travelled >= 4f) fit = false;
        }

        /// Экранная точка → клетка карты (x по модулю W). false, если точка вне вида или вне карты по y.
        public bool TryScreenToCell(Vector2 screen, out int x, out int y)
        {
            x = 0; y = 0;
            if (W == 0) return false;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screen, cam, out local)) return false;
            Rect r = rt.rect;
            float fx = (local.x - r.xMin) / r.width, fy = (local.y - r.yMin) / r.height;
            if (fx < 0f || fx > 1f || fy < 0f || fy > 1f) return false;
            Rect uv = view.uvRect;
            float u = uv.x + fx * uv.width, v = uv.y + fy * uv.height;
            y = Mathf.FloorToInt(v * (H + 2)) - 1;
            if (y < 0 || y >= H) return false;
            x = Mathf.FloorToInt(u * W);
            x = ((x % W) + W) % W;
            return true;
        }

        /// «1.4× · (x 512, y 128)»; «fit» в режиме «вписано», «min» / «32×» на пределах. Строка пересобирается только при изменении.
        void UpdateLabel()
        {
            if (zoomLabel == null) return;
            int hx, hy;
            if (!(hover && TryScreenToCell(Input.mousePosition, out hx, out hy)))
            {
                hx = ((Mathf.FloorToInt(cx) % W) + W) % W;
                hy = Mathf.Clamp(Mathf.FloorToInt(cy), 0, H - 1);
            }
            int zq = Mathf.RoundToInt(zoom * 10f);
            long key = ((long)zq << 40) | ((long)hx << 20) | (long)hy | (fit ? 1L << 60 : 0L);
            if (key == lastKey) return;
            lastKey = key;
            sb.Clear();
            if (fit) sb.Append("fit");
            else if (zoom >= MaxZoom - 0.01f) sb.Append("32×");
            else if (zoom <= fitZoom + 0.001f) sb.Append("min");
            else sb.Append(zq / 10).Append('.').Append(zq % 10).Append('×');
            sb.Append(" · (x ").Append(hx).Append(", y ").Append(hy).Append(')');
            zoomLabel.SetText(sb);
        }
    }
}