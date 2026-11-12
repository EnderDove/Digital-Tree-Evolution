using System.Text;

namespace DigitalTrees.View
{
    /// Целые с группировкой разрядов (12 345) без аллокаций: для счётчиков, которые обновляются часто (§15.13).
    public static class NumFmt
    {
        const char Nbsp = '\u00A0';

        public static StringBuilder Group(StringBuilder sb, long v)
        {
            if (v < 0) { sb.Append('-'); v = -v; }
            int digits = 1; long t = v;
            while (t >= 10) { t /= 10; digits++; }
            for (int i = digits - 1; i >= 0; i--)
            {
                long p = 1;
                for (int k = 0; k < i; k++) p *= 10;
                sb.Append((char)('0' + (int)((v / p) % 10)));
                if (i > 0 && i % 3 == 0) sb.Append(Nbsp);
            }
            return sb;
        }
    }
}