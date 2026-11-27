using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Фон обычного вида: два RawImage позади карты деревьев (MapView). Слой земли (текстура W×(H+2)) и слой неба и «за краями»
    /// (полоса 4×K, не зависит от x). Оба растягиваются под вид так же, как карта: uvRect берётся у MapView, который выставляет MapCamera
    /// (поэтому порядок выполнения 100: после MapCamera). Строятся при первой привязке, при рестарте (MapRenderer.BindVersion) и при смене
    /// настроек. Видимы только в Normal и Deaths (MapRenderer.BackdropVisible); в остальных режимах карта непрозрачна и закрывает их.
    /// Изображения фона не должны быть Raycast Target: клики принимает MapView.
    [DefaultExecutionOrder(100)]
    public sealed unsafe class MapBackground : MonoBehaviour
    {
        [SerializeField] MapRenderer map;
        [SerializeField, Tooltip("RawImage карты деревьев (MapView): отсюда берётся uvRect")] RawImage view;
        [SerializeField] RawImage sky, ground;
        [SerializeField] BgSettings bg = new BgSettings();

        Texture2D groundTex, skyTex;
        short[] heights;
        int W, H, K, bindSeen = -1, sig;
        bool built;

        void LateUpdate()
        {
            if (map == null || view == null || sky == null || ground == null) return;
            if (map.Source != null && bindSeen != map.BindVersion)
            {
                heights = map.Source.T.Height;
                bindSeen = map.BindVersion;
                Build();
            }
            if (!built) return;
            if (bg.Signature() != sig) Build();

            bool on = map.BackdropVisible;
            if (sky.enabled != on) { sky.enabled = on; ground.enabled = on; }
            if (!on) return;

            Rect uv = view.uvRect;
            ground.uvRect = uv;                                          // та же раскладка W×(H+2), что у карты
            int th = H + 2;
            float bottom = uv.y * th - 1f, vis = uv.height * th;         // нижний край вида и его высота в клетках (0 = нижняя строка карты)
            float k = 1f / BackgroundPainter.StripW;
            sky.uvRect = new Rect(Mathf.Repeat(uv.x * W * k, 1f), (bottom + BackgroundPainter.Pad) / K, uv.width * W * k, vis / K);
        }

        void Build()
        {
            W = map.Width; H = map.Height; K = BackgroundPainter.StripHeight(H);
            Ensure(ref groundTex, W, H + 2, "DigitalTreesGround");
            Ensure(ref skyTex, BackgroundPainter.StripW, K, "DigitalTreesSky");

            NativeArray<Color32> g = groundTex.GetRawTextureData<Color32>();
            BackgroundPainter.PaintGround((Color32*)g.GetUnsafePtr(), heights, W, H, bg);
            groundTex.Apply(false);

            NativeArray<Color32> s = skyTex.GetRawTextureData<Color32>();
            BackgroundPainter.PaintStrip((Color32*)s.GetUnsafePtr(), H, bg);
            skyTex.Apply(false);

            ground.texture = groundTex; sky.texture = skyTex;
            sig = bg.Signature(); built = true;
        }

        static void Ensure(ref Texture2D t, int w, int h, string name)
        {
            if (t != null && t.width == w && t.height == h) return;
            if (t != null) Destroy(t);
            t = new Texture2D(w, h, TextureFormat.RGBA32, false, false)
            {
                name = name, filterMode = FilterMode.Point, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp
            };
        }

        [ContextMenu("Перестроить фон")]
        void Rebuild() { if (heights != null) Build(); }

        void OnDestroy()
        {
            if (groundTex != null) Destroy(groundTex);
            if (skyTex != null) Destroy(skyTex);
        }
    }
}