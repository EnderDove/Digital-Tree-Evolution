using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.13: интерфейс одинаково аккуратен на 1280×720 и на 4K. Коэффициент берётся из DPI и высоты экрана.
    [RequireComponent(typeof(CanvasScaler))]
    public sealed class DpiScaler : MonoBehaviour
    {
        CanvasScaler scaler;
        int lastH; float lastDpi;

        void Awake()
        {
            scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            Apply();
        }

        void Update()
        {
            if (Screen.height != lastH || !Mathf.Approximately(Screen.dpi, lastDpi)) Apply();
        }

        void Apply()
        {
            lastH = Screen.height; lastDpi = Screen.dpi;
            float byDpi = Screen.dpi > 0f ? Screen.dpi / 96f : 1f;
            float s = Mathf.Max(byDpi, Screen.height / 1080f);
            scaler.scaleFactor = Mathf.Clamp(Mathf.Round(s * 4f) / 4f, 1f, 4f);
        }
    }
}