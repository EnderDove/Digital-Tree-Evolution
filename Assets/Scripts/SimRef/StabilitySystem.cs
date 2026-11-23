// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §9: устойчивость. Расчёт CoM/опоры идёт в LifeSystem.Stats (6a), здесь Finish, облом (6b) и пересчёт (6d).
    public static class StabilitySystem
    {
        public const int Reserve = 1;

        /// §9.1: смещение по x относительно X0 с замыканием, диапазон [−W/2, W/2). Для x, x0 из [0, W): без операции %.
        public static int Dx(int x, int x0, int W)
        {
            int v = x - x0 + W / 2;
            if (v < 0) v += W; else if (v >= W) v -= W;
            return v - W / 2;
        }

        /// §9.2: сдвиг центра масс от ветра, клеток.
        public static double WindShift(World w, int t)
        {
            return w.Wind * w.P.WindStabilityFactor * w.Tr.Height[t] / Math.Max(1, w.P.WindHeightRef);
        }

        /// CoMw для критерия. DEVIATION: при InvertStability критерий зеркалится (−CoMw), сторона облома берётся по тому же знаку.
        static double Cw(World w, int t)
        {
            double c = w.Tr.Com[t] + WindShift(w, t);
            return w.P.InvertStability ? -c : c;
        }

        /// Конец прохода Stats для дерева: Com, Lean, Margin (§9.2–9.3, условия 46–51).
        public static void Finish(World w, int t)
        {
            var Tr = w.Tr;
            int n = Tr.LoadN[t];
            Tr.Com[t] = n > 0 ? (double)Tr.SumDx[t] / n : 0.0;
            if (Tr.SupMin[t] > Tr.SupMax[t]) { Tr.Lean[t] = 0; Tr.Margin[t] = 0; return; }   // нет закреплённых: считаем устойчивым
            double A = Tr.SupMin[t], B = Tr.SupMax[t], m = w.P.StabilityMultiplier;
            Tr.Lean[t] = Tr.Com[t] + WindShift(w, t) - (A + B) / 2.0;                         // lean без зеркала
            double cw = Cw(w, t);
            Tr.Margin[t] = Math.Min(cw - (A - Reserve) * m, (B + Reserve) * m - cw);          // §9.3, множитель M
        }

        /// 6b: у неустойчивых деревьев (margin < 0) удаляются надземные клетки со стороны перекоса,
        /// смещённые от края опоры на StabilityTolerance и больше (§9.4). Корни не ломаются.
        public static void Break(World w)
        {
            if (!w.P.StabilityEnabled) return;
            var Tr = w.Tr; var C = w.C; int W = w.W;
            int tol = Math.Max(1, w.P.StabilityTolerance);
            double m = w.P.StabilityMultiplier;
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t] || Tr.Margin[t] >= 0 || Tr.SupMin[t] > Tr.SupMax[t]) continue;
                int A = Tr.SupMin[t], B = Tr.SupMax[t], x0 = Tr.X0[t], removed = 0;
                bool right = Cw(w, t) > (B + Reserve) * m;              // s = +1, иначе −1
                for (int ci = Tr.Head[t]; ci >= 0;)
                {
                    int next = C.Next[ci];
                    if (C.IsRoot[ci] == 0)
                    {
                        int dx = Dx(C.X[ci], x0, W);
                        if (right ? dx - B >= tol : A - dx >= tol) { w.RemoveCell(ci); removed++; }
                    }
                    ci = next;
                }
                if (removed > 0) w.AddBroken(removed, t);
            }
        }

        /// Сломалась бы клетка ci дерева t в 6b при текущем состоянии (для режима просмотра «Устойчивость»).
        /// Условие то же, что в Break; ничего не меняет.
        public static bool WouldBreak(World w, int t, int ci)
        {
            var Tr = w.Tr; var C = w.C;
            if (!w.P.StabilityEnabled || C.IsRoot[ci] != 0 || Tr.Margin[t] >= 0 || Tr.SupMin[t] > Tr.SupMax[t]) return false;
            int tol = Math.Max(1, w.P.StabilityTolerance);
            int A = Tr.SupMin[t], B = Tr.SupMax[t];
            int dx = Dx(C.X[ci], Tr.X0[t], w.W);
            bool right = Cw(w, t) > (B + Reserve) * w.P.StabilityMultiplier;
            return right ? dx - B >= tol : A - dx >= tol;
        }

        /// 6d: пересчёт статистик деревьев, где был облом (после проверки связности 6c).
        public static void Recompute(World w)
        {
            for (int i = 0; i < w.AffectedN; i++)
            {
                int t = w.Affected[i];
                if (w.Tr.Alive[t]) LifeSystem.Recompute(w, t);
            }
            w.AffectedN = 0;
        }
    }
}