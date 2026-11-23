using System;
using DigitalTrees.SimNative;

namespace DigitalTrees.View
{
    /// §16: цвет растения (линии). Слой отображения; симуляция цветов не знает. Цвет неизменен всю жизнь растения (§16.4).
    /// Rng берётся из Sim только как генератор: ГСЧ мира не трогается (см. TreeColors).
    ///
    /// DEVIATION от §16.1–16.3: из оттенков исключена полоса [HueBanFrom, HueBanTo) градусов (коричневые, оранжевые
    /// и охристые тона: близки к Ground, Root, Rootlet и жёлтому Seed). Чтобы не отбрасывать выборки и не менять число
    /// обращений к ГСЧ, оттенок хранится в «сжатом» круге длиной HueSpan = 360 − ширина полосы:
    /// H ∈ [0, HueSpan). Настоящий оттенок: H < HueBanFrom ? H : H + ширина полосы. Сдвиг оттенка (§16.3)
    /// идёт по сжатому кругу с замыканием, величина сдвига = p × HueSpan, p ∈ [0,05; 0,30].
    /// Empty (тёмно-синий, L ≈ 7 %) от пастельных L 70–90 % отличается по светлоте, исключать оттенки из-за него не нужно.
    public struct PlantColor
    {
        public const float HueBanFrom = 5f, HueBanTo = 55f;
        public const float HueBanWidth = HueBanTo - HueBanFrom;
        public const float HueSpan = 360f - HueBanWidth;
        public const float SMin = 30f, SMax = 60f, LMin = 70f, LMax = 90f;
        public const float BudLightness = 92f;                  // §16.5: Bud и Rootlet

        public float H, S, L;                                   // H: сжатый оттенок, S и L в процентах

        public PlantColor(float h, float s, float l) { H = h; S = s; L = l; }

        /// Сжатый оттенок → настоящий, градусы [0, 360).
        public static double RealHue(double compressed)
        {
            return compressed < HueBanFrom ? compressed : compressed + HueBanWidth;
        }

        /// §16.2: H, S, L независимо и равномерно в допустимых диапазонах. Три обращения к ГСЧ в порядке H, S, L.
        public static PlantColor Random(Rng r)
        {
            float h = (float)(r.NextDouble() * HueSpan);
            float s = (float)(SMin + r.NextDouble() * (SMax - SMin));
            float l = (float)(LMin + r.NextDouble() * (LMax - LMin));
            return new PlantColor(h, s, l);
        }

        /// §16.3: каждая компонента сдвигается независимо на p × (ширина диапазона), p ∈ [0,05; 0,30],
        /// знак случаен; при выходе из диапазона знак меняется на обратный; оттенок замыкается.
        /// Шесть обращений к ГСЧ: (p, знак) для H, S, L.
        public PlantColor Shifted(Rng r)
        {
            float h = (float)Step(r, H, HueSpan, 0.0, HueSpan, true);
            float s = (float)Step(r, S, SMax - SMin, SMin, SMax, false);
            float l = (float)Step(r, L, LMax - LMin, LMin, LMax, false);
            return new PlantColor(h, s, l);
        }

        static double Step(Rng r, double v, double range, double min, double max, bool wrap)
        {
            double mag = (0.05 + 0.25 * r.NextDouble()) * range;
            double sign = r.NextInt(2) == 0 ? 1.0 : -1.0;
            double n = v + sign * mag;
            if (wrap)
            {
                n %= range;
                if (n < 0) n += range;
                return n;
            }
            if (n < min || n > max) n = v - sign * mag;        // сдвиг ≤ 30 % ширины диапазона, поэтому обратный знак всегда укладывается
            if (n < min) n = min; else if (n > max) n = max;   // страховка от погрешности float
            return n;
        }

        /// Цвет Tree и Root-подобных клеток растения: 0xRRGGBB.
        public uint RgbTree() { return Hsl(RealHue(H), S, L); }

        /// Цвет Bud: тот же оттенок и насыщенность, светлота 92 %.
        public uint RgbBud() { return Hsl(RealHue(H), S, BudLightness); }

        /// Стандартная формула HSL → RGB. h в градусах, s и l в процентах. Результат 0xRRGGBB.
        public static uint Hsl(double h, double s, double l)
        {
            s /= 100.0; l /= 100.0;
            double c = (1.0 - Math.Abs(2.0 * l - 1.0)) * s;
            double hp = (((h % 360.0) + 360.0) % 360.0) / 60.0;
            double x = c * (1.0 - Math.Abs(hp % 2.0 - 1.0));
            double m = l - c / 2.0, r, g, b;
            switch ((int)hp)
            {
                case 0: r = c; g = x; b = 0; break;
                case 1: r = x; g = c; b = 0; break;
                case 2: r = 0; g = c; b = x; break;
                case 3: r = 0; g = x; b = c; break;
                case 4: r = x; g = 0; b = c; break;
                default: r = c; g = 0; b = x; break;
            }
            uint R = Byte(r + m), G = Byte(g + m), B = Byte(b + m);
            return (R << 16) | (G << 8) | B;
        }

        static uint Byte(double v)
        {
            int i = (int)Math.Round(v * 255.0, MidpointRounding.AwayFromZero);
            return (uint)(i < 0 ? 0 : i > 255 ? 255 : i);
        }
    }
}
