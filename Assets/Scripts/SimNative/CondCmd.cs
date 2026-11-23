using System;

namespace DigitalTrees.SimNative
{
    public enum CondKind : byte
    {
        Always, CellH, Mass, Height, Life, PlantEnergy, HeightGap, CellEnergy, Income, IncomeUpkeep,
        Lit, IsTree, Underground, Random, DistDown, DistLeft, DistRight, Neighbor,
        Wind, Lean, DxCom, Margin, WaterQ, WaterBalance, OwnCount, Reserved
    }

    /// Управляемые таблицы условий: строятся один раз и копируются в SimData (в Burst-коде статических таблиц нет).
    public static class CondTables
    {
        public const int OpGt = 0, OpLt = 1, OpEq = 2, OpNone = 3, Last = 57;
        static readonly byte[] kind = new byte[64], op = new byte[64];

        static void Set(int c, CondKind k, int o) { kind[c] = (byte)k; op[c] = (byte)o; }
        static void Pair(int c, CondKind k) { Set(c, k, OpGt); Set(c + 1, k, OpLt); }

        static CondTables()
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
    }

    public static unsafe class Conditions
    {
        public static bool Eval(SimData* w, int ci, int cond, int prm)
        {
            if (cond == 0) return true;
            if ((uint)cond > 63u) return false;
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref Prm P = ref w->P;
            int t = C.TreeId[ci], x = C.X[ci], y = C.Y[ci], o = w->CondOp[cond];
            int h = y - Tr.Y0[t] + 1;

            switch ((CondKind)w->CondKind[cond])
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
                case CondKind.Random: return w->R.NextInt(64) < prm;
                case CondKind.DistDown: return Cmp(o, Math.Max(0, Math.Min(y - w->Height[x], w->SensorMax)), prm);
                case CondKind.DistLeft: return Cmp(o, w->DistLeft[y * w->W + x], prm);
                case CondKind.DistRight: return Cmp(o, w->DistRight[y * w->W + x], prm);
                case CondKind.Neighbor: { int q = cond - 28; return NeighborState(w, x, y, q >> 2, t) == (q & 3); }
                case CondKind.Wind: return Cmp(o, Rnd(31.0 * w->Wind), prm - 31);
                case CondKind.Lean: return Cmp(o, Rnd(2.0 * Tr.Lean[t]), prm - 31);
                case CondKind.DxCom: return Cmp(o, Rnd(2.0 * (StabilitySystem.Dx(x, Tr.X0[t], w->W) - Tr.Com[t])), prm - 31);
                case CondKind.Margin: return Cmp(o, Rnd(2.0 * Tr.Margin[t]), prm - 31);
                case CondKind.WaterQ: return Cmp(o, w->WaterQ[y], prm);
                case CondKind.WaterBalance: return Cmp(o, Tr.Supply[t] - Tr.Demand[t], prm - 31);
                case CondKind.OwnCount: return Cmp(o, OwnCount(w, ci), prm);
                default: return false;
            }
        }

        static long Rnd(double v) { return (long)Rounding.RoundHalfAway(v); }
        static bool Cmp(int o, long v, long rf) { return o == CondTables.OpGt ? v > rf : o == CondTables.OpLt ? v < rf : v == rf; }

        static int OwnCount(SimData* w, int ci)
        {
            int n = 0;
            for (int d = 0; d < 4; d++) if (Commands.OwnNeighbor(w, ci, d) >= 0) n++;
            return n;
        }

        public static int NeighborState(SimData* w, int x, int y, int d, int tree)
        {
            int ny = y + Dir.Dy(d);
            if (ny < 0 || ny >= w->H) return 3;
            int nx = x + Dir.Dx(d);
            if (nx < 0) nx = w->W - 1; else if (nx >= w->W) nx = 0;
            int c = w->CellAt[ny * w->W + nx];
            if (c >= 0) return w->C.TreeId[c] == tree ? 1 : 2;
            if (ny < w->Height[nx]) return 3;
            return 0;
        }
    }

    public static unsafe class Commands
    {
        public static void Run(SimData* w, int ci, int cmd, int prm)
        {
            ref CellStore C = ref w->C;
            if (cmd <= 15) { if (C.IsBud[ci] != 0) Growth.Grow(w, ci, cmd); return; }
            if (cmd <= 19) { Transfer(w, ci, cmd - 16, prm); return; }
            if (cmd == 20) { C.Sleep[ci] = (ushort)prm; return; }
            if (cmd == 21) { Detach(w, ci); return; }
            if (cmd == 22) { Die(w, ci, prm); return; }
            if (cmd <= 26) { Pull(w, ci, cmd - 23, prm); return; }
        }

        public static int OwnNeighbor(SimData* w, int ci, int d)
        {
            int y = w->C.Y[ci] + Dir.Dy(d);
            if (y < 0 || y >= w->H) return -1;
            int x = w->C.X[ci] + Dir.Dx(d);
            if (x < 0) x = w->W - 1; else if (x >= w->W) x = 0;
            int c = w->CellAt[y * w->W + x];
            return c >= 0 && w->C.TreeId[c] == w->C.TreeId[ci] ? c : -1;
        }

        static void Transfer(SimData* w, int ci, int d, int prm)
        {
            int n = OwnNeighbor(w, ci, d);
            if (n < 0) return;
            int a = Math.Min(w->P.TransferFactor * prm, w->C.Energy[ci]);
            if (a <= 0) return;
            w->C.Energy[ci] -= a; w->C.Energy[n] += a;
        }

        static void Pull(SimData* w, int ci, int d, int prm)
        {
            int n = OwnNeighbor(w, ci, d);
            if (n < 0) return;
            int a = Math.Min(w->P.PullFactor * prm, w->C.Energy[n]);
            if (a <= 0) return;
            w->C.Energy[ci] += a; w->C.Energy[n] -= a;
        }

        /// Команда 21. Временный Ref: клетка может быть последней у дерева.
        static void Detach(SimData* w, int ci)
        {
            ref CellStore C = ref w->C;
            if (C.IsBud[ci] == 0 || C.IsRoot[ci] != 0 || C.Energy[ci] < w->P.MinSeedEnergy) return;
            int x = C.X[ci], y = C.Y[ci], e = C.Energy[ci];
            int g = w->Tr.GenId[C.TreeId[ci]];
            GenomeOps.Ref(w, g);
            WorldOps.RemoveCell(w, ci, false);
            WorldOps.SeedFromParent(w, x, y, e, g);
            GenomeOps.Unref(w, g);
        }

        static void Die(SimData* w, int ci, int prm)
        {
            ref CellStore C = ref w->C;
            int amount = (int)((long)C.Energy[ci] * prm / 63);
            int m = 0;
            for (int d = 0; d < 4; d++) if (OwnNeighbor(w, ci, d) >= 0) m++;
            if (m > 0 && amount >= m)
            {
                int share = amount / m;
                for (int d = 0; d < 4; d++)
                {
                    int n = OwnNeighbor(w, ci, d);
                    if (n >= 0) C.Energy[n] += share;
                }
            }
            WorldOps.RemoveCell(w, ci);
        }
    }
}