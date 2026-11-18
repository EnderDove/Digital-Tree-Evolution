using UnityEngine;

namespace DigitalTrees.View
{
    /// Градиент из опорных цветов с таблицей на 256 значений (обращение без аллокаций). Альфа участвует в интерполяции.
    public sealed class ColorRamp
    {
        const int N = 256;
        readonly Color32[] lut = new Color32[N];

        /// pos: позиции опорных цветов 0…1 по возрастанию; col: цвета (та же длина).
        public ColorRamp(float[] pos, Color32[] col)
        {
            int k = 0;
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                while (k < pos.Length - 2 && t > pos[k + 1]) k++;
                float span = Mathf.Max(1e-6f, pos[k + 1] - pos[k]);
                lut[i] = Mix(col[k], col[k + 1], Mathf.Clamp01((t - pos[k]) / span));
            }
        }

        public Color32 At(float t)
        {
            int i = !(t > 0f) ? 0 : t >= 1f ? N - 1 : (int)(t * (N - 1) + 0.5f);   // NaN → 0
            return lut[i];
        }

        public static Color32 Mix(Color32 a, Color32 b, float t)
        {
            return new Color32(
                (byte)(a.r + (b.r - a.r) * t + 0.5f), (byte)(a.g + (b.g - a.g) * t + 0.5f),
                (byte)(a.b + (b.b - a.b) * t + 0.5f), (byte)(a.a + (b.a - a.a) * t + 0.5f));
        }

        /// Цвет over с его альфой поверх непрозрачного under.
        public static Color32 Over(Color32 under, Color32 over)
        {
            float a = over.a / 255f;
            return new Color32(
                (byte)(under.r + (over.r - under.r) * a + 0.5f), (byte)(under.g + (over.g - under.g) * a + 0.5f),
                (byte)(under.b + (over.b - under.b) * a + 0.5f), 255);
        }
    }
}