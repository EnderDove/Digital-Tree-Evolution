using System;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;

namespace DigitalTrees.View
{
    /// Параметры фона обычного вида. Правятся в инспекторе MapBackground; изменение полей цвета/градиента перестраивает фон на лету.
    [Serializable]
    public sealed class BgSettings
    {
        [Header("Земля")]
        public Color32 GroundTop = new Color32(0x4A, 0x30, 0x1B, 255);
        public Color32 GroundDeep = new Color32(0x1F, 0x13, 0x0B, 255);
        [Tooltip("τ: постоянная затухания яркости от поверхности, клеток")] public float Tau = 25f;
        [Tooltip("Сколько нижних строк карты сходятся к GroundDeep независимо от рельефа (убирает полосы у дна)")] public int BottomRows = 32;
        [Range(0f, 0.1f), Tooltip("Шум яркости земли, доля от яркости клетки (без дизеринга)")] public float Noise = 0.03f;

        [Header("Небо")]
        public Color32 SkyBottom = new Color32(0x0B, 0x12, 0x20, 255);
        public Color32 SkyTop = new Color32(0x14, 0x26, 0x40, 255);
        [Tooltip("Экранный дизеринг Bayer 4×4 для неба")] public bool DitherSky = true;

        [Header("За краями карты")]
        public Color32 GroundAbyss = new Color32(0x12, 0x0B, 0x06, 255);
        [Tooltip("Клеток, на которых градиент за краем карты затухает до ровного цвета (не больше BackgroundPainter.Pad)")] public int EaseRows = 256;
        [Tooltip("Экранный дизеринг Bayer 4×4 для затухания земли в GroundAbyss ниже нижней границы карты")] public bool DitherEdge = true;

        /// Хеш полей: MapBackground сравнивает его каждый кадр и перестраивает фон при изменении (правки в инспекторе на лету).
        public int Signature()
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + C(GroundTop); h = h * 31 + C(GroundDeep); h = h * 31 + C(SkyBottom); h = h * 31 + C(SkyTop); h = h * 31 + C(GroundAbyss);
                h = h * 31 + Tau.GetHashCode(); h = h * 31 + BottomRows; h = h * 31 + Noise.GetHashCode();
                // DitherSky и DitherEdge — параметры материала, не требуют перестройки текстуры.
                h = h * 31 + EaseRows;
                return h;
            }
        }

        static int C(Color32 c) { return (c.r << 16) | (c.g << 8) | c.b; }
    }

    /// Рисует фон обычного вида в два слоя (оба строятся один раз и при смене настроек, не каждый кадр):
    ///   • земля: текстура W×(H+2) по клеткам, непрозрачна только под рельефом (глубина d = Height[x] − 1 − y), остальное прозрачно;
    ///   • небо и «за краями»: полоса StripW×K, не зависящая от x. Ряд k соответствует клетке y = k − Pad. Выше y = H−1 градиент неба
    ///     продолжается и затухает до ровного цвета, ниже y = 0 земля темнеет до GroundAbyss. Цвета полосы
    ///     хранятся без квантования; экранный шейдер применяет Bayer 4×4 отдельно к небу и к земле за краями.
    /// Чистые статические функции над указателями и blittable-значениями: переносятся в Burst-джоб заменой BgSettings на struct.
    /// Цена: земля O(клеток земли) с таблицами по d и y (без exp на клетку) и одним хешем на клетку; полоса O(H + 2·Pad).
    /// Случайность только целочисленный хеш (x, y): SimData.R и UnityEngine.Random не используются.
    public static unsafe class BackgroundPainter
    {
        public const int Pad = 1024;        // строк полосы над и под картой; дальше полоса растягивается (там уже ровный цвет)
        public const int StripW = 4;        // техническая ширина полосы; цвет одинаковый по x

        public static int StripHeight(int H) { return H + 2 * Pad; }

        static Vector3 V(Color32 c) { return new Vector3(c.r, c.g, c.b); }

        static byte Q(float v, float thr)
        {
            int i = (int)(v + thr);                 // v ≥ 0: усечение = floor; thr = 0.5 даёт обычное округление
            return (byte)(i < 0 ? 0 : i > 255 ? 255 : i);
        }

        /// Целочисленный хеш (x, y, salt) → [0, 1).
        static float Hash01(int x, int y, uint salt)
        {
            unchecked
            {
                uint h = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u ^ salt * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h >> 8) * (1f / 16777216f);
            }
        }

        /// Земля. Цвет = Lerp(GroundTop, GroundDeep, t), t = 1 − (1 − t_d)(1 − t_y):
        ///   t_d = 1 − exp(−d/τ) (глубина от поверхности, линии равной глубины повторяют рельеф);
        ///   t_y = smoothstep по высоте на нижних BottomRows строках (1 на y = 0): у дна цвет один для всех колонок, полос нет.
        /// Затем шум яркости ±Noise (в процентах), без дизеринга. Небо и служебные строки прозрачны (alpha 0).
        /// o: W·(H+2) пикселей; клетка (x, y) лежит в строке y + 1.
        public static void PaintGround(Color32* o, short[] height, int W, int H, BgSettings s)
        {
            UnsafeUtility.MemClear(o, (long)W * (H + 2) * sizeof(Color32));
            int hMax = 0;
            for (int x = 0; x < W; x++) if (height[x] > hMax) hMax = height[x];
            float tau = Mathf.Max(0.01f, s.Tau), amp = s.Noise;
            int B = Math.Max(1, s.BottomRows);
            var td = new float[hMax + 1];
            for (int d = 0; d < td.Length; d++) td[d] = 1f - Mathf.Exp(-d / tau);
            var ty = new float[B];
            for (int y = 0; y < B; y++) { float q = (B - y) / (float)B; ty[y] = q * q * (3f - 2f * q); }
            Vector3 top = V(s.GroundTop), deep = V(s.GroundDeep), dv = deep - top;

            for (int y = 0; y < H; y++)
            {
                float tyy = y < B ? ty[y] : 0f;
                Color32* row = o + (y + 1) * W;
                for (int x = 0; x < W; x++)
                {
                    int h = height[x];
                    if (y >= h) continue;
                    float t = 1f - (1f - td[h - 1 - y]) * (1f - tyy);
                    float r = top.x + dv.x * t, g = top.y + dv.y * t, b = top.z + dv.z * t;
                    if (amp > 0f)
                    {
                        float n = 1f + amp * (2f * Hash01(x, y, 7u) - 1f);
                        r *= n; g *= n; b *= n;
                    }
                    row[x] = new Color32(Q(r, 0.5f), Q(g, 0.5f), Q(b, 0.5f), 255);
                }
            }
        }

        /// Полоса неба и «за краями». Цвета пишутся в float-текстуру без 8-битного квантования.
        /// Экранный шейдер применяет ordered dithering после выборки текстуры, поэтому матрица не масштабируется вместе с картой.
        /// Для RGBAFloat (linear=true) в Linear Color Space сохраняем эквивалент старого sRGB-цвета.
        public static void PaintStrip(Color* o, int H, BgSettings s, bool linear)
        {
            int K = StripHeight(H);
            Vector3 bot = V(s.SkyBottom), top = V(s.SkyTop), deep = V(s.GroundDeep), abyss = V(s.GroundAbyss);
            float m = 1f / Math.Max(1, H - 1), ease = Mathf.Clamp(s.EaseRows, 1, Pad);
            const float inv255 = 1f / 255f;
            for (int k = 0; k < K; k++)
            {
                int y = k - Pad;
                Vector3 c;
                if (y < 0)
                {
                    float q = Mathf.Clamp01((-y - 1) / ease);
                    c = Vector3.Lerp(deep, abyss, q * q * (3f - 2f * q));
                }
                else
                {
                    c = bot + (top - bot) * SkyU(y, H - 1, m, ease);
                }

                float r = c.x * inv255, g = c.y * inv255, b = c.z * inv255;
                if (linear)
                {
                    // RGBA32 ground texture is sampled with the hardware sRGB transfer function.
                    // Use that exact transfer curve here too; Mathf's gamma approximation can
                    // produce a visible color step where this strip meets the ground texture.
                    r = SrgbToLinear(r);
                    g = SrgbToLinear(g);
                    b = SrgbToLinear(b);
                }
                Color pixel = new Color(r, g, b, 1f);
                int row = k * StripW;
                for (int x = 0; x < StripW; x++) o[row + x] = pixel;
            }
        }

        static float SrgbToLinear(float c)
        {
            return c <= 0.04045f
                ? c / 12.92f
                : Mathf.Pow((c + 0.055f) / 1.055f, 2.4f);
        }

        /// u(y): 0 на y = 0, линейно до 1 на y = topY; выше наклон m линейно спадает до нуля на ease строках (квадратичный подъём).
        static float SkyU(int y, int topY, float m, float ease)
        {
            if (y <= topY) return y * m;
            float e = y - topY;
            if (e >= ease) return 1f + m * ease * 0.5f;
            return 1f + m * (e - e * e / (2f * ease));
        }
    }
}