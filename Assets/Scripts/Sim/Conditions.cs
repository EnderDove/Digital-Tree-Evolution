using System;

namespace DigitalTrees.Sim
{
    /// §7: условия строки генома. Вычисляются в момент хода клетки.
    public static class Conditions
    {
        public static bool Eval(World w, int ci, int cond, int prm)
        {
            if (cond == 0) return true;                     // §7.3
            if (cond > 58) return false;                    // 59–63 зарезервированы
            var C = w.C; var Tr = w.Tr; var P = w.P;
            int t = C.TreeId[ci], x = C.X[ci], y = C.Y[ci];
            int h = y - Tr.Y0[t] + 1;                       // высота клетки

            if (cond <= 15)                                 // 1–15: тройки > < =
            {
                int k = (cond - 1) / 3, cmp = (cond - 1) % 3;
                long v, rf;
                if (k == 0) { v = h; rf = prm; }
                else if (k == 1) { v = Tr.Mass[t]; rf = (long)prm * P.MassFactor; }
                else if (k == 2) { v = Tr.Height[t]; rf = prm; }
                else if (k == 3) { v = P.MaxAge - Tr.Age[t]; rf = (long)prm * P.LifeFactor; }
                else { v = Tr.Energy[t]; rf = (long)prm * P.EnergyFactor; }
                return Cmp(cmp, v, rf);
            }
            if (cond == 16) return Tr.Height[t] - prm > h;
            if (cond == 17) return C.Income[ci] < P.Upkeep;
            if (cond == 18) return C.Income[ci] == 0;
            if (cond <= 27)                                 // 19–27: расстояния до Ground (§7.5)
            {
                int k = (cond - 19) / 3, cmp = (cond - 19) % 3, v;
                if (k == 0) v = Math.Max(0, Math.Min(y - w.T.Height[x], w.T.SensorMax));
                else if (k == 1) v = w.T.DistLeft[y * w.W + x];
                else v = w.T.DistRight[y * w.W + x];
                return Cmp(cmp, v, prm);
            }
            if (cond <= 43)                                 // 28–43: состояние соседа
            {
                int q = cond - 28;
                return NeighborState(w, x, y, q >> 2, t) == (q & 3);
            }
            return Sensor(w, ci, cond, prm);                // 44–58
        }

        static long Rnd(double v) { return (long)Math.Round(v, MidpointRounding.AwayFromZero); }

        /// §19: условия 44–58. Ветер, перекос, запас, положение: q против condParam − 31.
        /// Вода: q = WaterQ[y] = round(63·вода/WaterIncome) в строке клетки против condParam (0 даёт 0, 63 даёт WaterIncome).
        static bool Sensor(World w, int ci, int cond, int prm)
        {
            var C = w.C; var Tr = w.Tr;
            int t = C.TreeId[ci], x = C.X[ci], y = C.Y[ci];
            int k = (cond - 44) / 3, cmp = (cond - 44) % 3;
            switch (k)
            {
                case 0: return Cmp(cmp, Rnd(31.0 * w.Wind), prm - 31);
                case 1: return Cmp(cmp, w.WaterQ[y], prm);
                case 2: return Cmp(cmp, Rnd(2.0 * Tr.Lean[t]), prm - 31);
                case 3: return Cmp(cmp, Rnd(2.0 * Tr.Margin[t]), prm - 31);
                default: return Cmp(cmp, Rnd(2.0 * (StabilitySystem.Dx(x, Tr.X0[t], w.W) - Tr.Com[t])), prm - 31);
            }
        }

        static bool Cmp(int cmp, long v, long rf) { return cmp == 0 ? v > rf : cmp == 1 ? v < rf : v == rf; }

        /// 0 Empty (Seed тоже), 1 своя клетка дерева, 2 чужая, 3 Ground; выше верхней строки считается Ground.
        public static int NeighborState(World w, int x, int y, int d, int tree)
        {
            int ny = y + Dir.DY[d];
            if (ny < 0 || ny >= w.H) return 3;
            int nx = x + Dir.DX[d];
            if (nx < 0) nx = w.W - 1; else if (nx >= w.W) nx = 0;
            int c = w.CellAt[ny * w.W + nx];
            if (c >= 0) return w.C.TreeId[c] == tree ? 1 : 2;   // клетка дерева, в том числе корень в рельефе (§22)
            if (ny < w.T.Height[nx]) return 3;
            return 0;
        }
    }
}