// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Группа условия (§13). Номер условия 0–63 → (группа, сравнение) через таблицы в Conditions.
    public enum CondKind : byte
    {
        Always, CellH, Mass, Height, Life, PlantEnergy, HeightGap, CellEnergy, Income, IncomeUpkeep,
        Lit, IsTree, Underground, Random, DistDown, DistLeft, DistRight, Neighbor,
        Wind, Lean, DxCom, Margin, WaterQ, WaterBalance, OwnCount, Reserved
    }

    /// §13: условия строки генома. Вычисляются в момент хода клетки.
    public static class Conditions
    {
        public const int OpGt = 0, OpLt = 1, OpEq = 2, OpNone = 3;
        public const int Last = 57;                         // 58–63 зарезервированы (всегда ложны)

        static readonly byte[] kind = new byte[64], op = new byte[64];

        static void Set(int c, CondKind k, int o) { kind[c] = (byte)k; op[c] = (byte)o; }
        static void Pair(int c, CondKind k) { Set(c, k, OpGt); Set(c + 1, k, OpLt); }

        static Conditions()
        {
            for (int c = 0; c < 64; c++) Set(c, CondKind.Reserved, OpNone);
            Set(0, CondKind.Always, OpNone);
            Set(1, CondKind.CellH, OpGt); Set(2, CondKind.CellH, OpLt); Set(3, CondKind.CellH, OpEq);
            Pair(4, CondKind.Mass); Pair(6, CondKind.Height); Pair(8, CondKind.Life); Pair(10, CondKind.PlantEnergy);
            Set(12, CondKind.HeightGap, OpNone);
            Pair(13, CondKind.CellEnergy); Pair(15, CondKind.Income);
            Set(17, CondKind.IncomeUpkeep, OpNone); Set(18, CondKind.Lit, OpNone); Set(19, CondKind.IsTree, OpNone);
            Set(20, CondKind.Underground, OpNone); Set(21, CondKind.Random, OpNone);
            Pair(22, CondKind.DistDown); Pair(24, CondKind.DistLeft); Pair(26, CondKind.DistRight);
            for (int c = 28; c <= 43; c++) Set(c, CondKind.Neighbor, OpNone);
            Pair(44, CondKind.Wind); Pair(46, CondKind.Lean); Pair(48, CondKind.DxCom); Pair(50, CondKind.Margin);
            Pair(52, CondKind.WaterQ); Pair(54, CondKind.WaterBalance); Pair(56, CondKind.OwnCount);
        }

        public static CondKind KindOf(int cond) { return (uint)cond > 63u ? CondKind.Reserved : (CondKind)kind[cond]; }
        public static int OpOf(int cond) { return (uint)cond > 63u ? OpNone : op[cond]; }

        public static bool Eval(World w, int ci, int cond, int prm)
        {
            if (cond == 0) return true;                     // §13: всегда истинно
            if ((uint)cond > 63u) return false;
            var C = w.C; var Tr = w.Tr; var P = w.P;
            int t = C.TreeId[ci], x = C.X[ci], y = C.Y[ci], o = op[cond];
            int h = y - Tr.Y0[t] + 1;                       // высота клетки

            switch ((CondKind)kind[cond])
            {
                case CondKind.CellH: return Cmp(o, h, prm);
                case CondKind.Mass: return Cmp(o, Tr.Mass[t], (long)prm * P.MassFactor);
                case CondKind.Height: return Cmp(o, Tr.Height[t], prm);
                case CondKind.Life: return Cmp(o, P.MaxAge - Tr.Age[t], (long)prm * P.LifeFactor);
                case CondKind.PlantEnergy: return Cmp(o, Tr.Energy[t], (long)prm * P.EnergyFactor);
                case CondKind.HeightGap: return Tr.Height[t] - prm > h;
                case CondKind.CellEnergy: return Cmp(o, C.Energy[ci], (long)prm * P.CellEnergyFactor);
                case CondKind.Income: return Cmp(o, C.Income[ci], prm);
                case CondKind.IncomeUpkeep: return C.Income[ci] < P.Upkeep;
                case CondKind.Lit: return C.Full[ci] != 0;
                case CondKind.IsTree: return C.IsBud[ci] == 0;
                case CondKind.Underground: return C.IsRoot[ci] != 0;
                case CondKind.Random: return w.R.NextInt(64) < prm;     // бросок из общего ГСЧ: p = condParam/64
                case CondKind.DistDown: return Cmp(o, Math.Max(0, Math.Min(y - w.T.Height[x], w.T.SensorMax)), prm);
                case CondKind.DistLeft: return Cmp(o, w.T.DistLeft[y * w.W + x], prm);
                case CondKind.DistRight: return Cmp(o, w.T.DistRight[y * w.W + x], prm);
                case CondKind.Neighbor: { int q = cond - 28; return NeighborState(w, x, y, q >> 2, t) == (q & 3); }
                case CondKind.Wind: return Cmp(o, Rnd(31.0 * w.Wind), prm - 31);
                case CondKind.Lean: return Cmp(o, Rnd(2.0 * Tr.Lean[t]), prm - 31);
                case CondKind.DxCom: return Cmp(o, Rnd(2.0 * (StabilitySystem.Dx(x, Tr.X0[t], w.W) - Tr.Com[t])), prm - 31);
                case CondKind.Margin: return Cmp(o, Rnd(2.0 * Tr.Margin[t]), prm - 31);
                case CondKind.WaterQ: return Cmp(o, w.WaterQ[y], prm);                      // вода строки клетки, без штрафа плотности
                case CondKind.WaterBalance: return Cmp(o, Tr.Supply[t] - Tr.Demand[t], prm - 31);   // баланс воды дерева в этом тике
                case CondKind.OwnCount: return Cmp(o, OwnCount(w, ci), prm);
                default: return false;                      // Reserved
            }
        }

        static long Rnd(double v) { return (long)Math.Round(v, MidpointRounding.AwayFromZero); }

        static bool Cmp(int o, long v, long rf) { return o == OpGt ? v > rf : o == OpLt ? v < rf : v == rf; }

        /// Число своих соседей (0–4), включая корни.
        static int OwnCount(World w, int ci)
        {
            int n = 0;
            for (int d = 0; d < 4; d++) if (Commands.OwnNeighbor(w, ci, d) >= 0) n++;
            return n;
        }

        /// 0 Empty (Seed тоже), 1 своя клетка дерева, 2 чужая, 3 Ground; выше верхней строки считается Ground.
        public static int NeighborState(World w, int x, int y, int d, int tree)
        {
            int ny = y + Dir.DY[d];
            if (ny < 0 || ny >= w.H) return 3;
            int nx = x + Dir.DX[d];
            if (nx < 0) nx = w.W - 1; else if (nx >= w.W) nx = 0;
            int c = w.CellAt[ny * w.W + nx];
            if (c >= 0) return w.C.TreeId[c] == tree ? 1 : 2;   // клетка дерева, в том числе корень в рельефе
            if (ny < w.T.Height[nx]) return 3;
            return 0;
        }
    }
}