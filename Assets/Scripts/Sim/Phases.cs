using System;

namespace DigitalTrees.Sim
{
    /// Фаза 2: свет. Kernel(begin, end): строки [begin, end) в порядке УБЫВАНИЯ y; состояние столбцов (LightL, LightY, LightStamp)
    /// переносится между вызовами, поэтому диапазоны строк обрабатываются последовательно сверху вниз (параллельный вариант: этап 5).
    public static unsafe class LightSystem
    {
        public static void Run(SimData* w)
        {
            w->LightStampN++;
            int hi = Math.Min(w->C.RowMax, w->H - 1), lo = Math.Max(w->C.RowMin, 0);
            if (hi >= lo) Kernel(w, lo, hi + 1);
        }

        public static void Kernel(SimData* w, int begin, int end)
        {
            ref CellStore C = ref w->C;
            int lmax = w->P.LightMax, step = Math.Max(1, w->P.LevelStep);
            int stamp = w->LightStampN;
            for (int y = end - 1; y >= begin; y--)
            {
                int n = C.RowCount[y];
                if (n == 0) continue;
                int* row = C.RowPtr(y);
                int lvl = y / step;
                for (int k = 0; k < n; k++)
                {
                    int ci = row[k];
                    if (C.IsRoot[ci] != 0) continue;
                    int x = C.X[ci], L;
                    if (w->LightStamp[x] != stamp) { L = lmax; w->LightStamp[x] = stamp; }
                    else { L = w->LightL[x] + (w->LightY[x] - y - 1); if (L > lmax) L = lmax; }
                    C.Income[ci] = lvl * (L > 0 ? L : 0);
                    C.Full[ci] = (byte)(L == lmax ? 1 : 0);
                    C.LightIn[ci] = (short)L;
                    w->LightL[x] = L - 1; w->LightY[x] = y;
                }
            }
        }
    }

    /// Фазы 3. Ядра: ClearTrees и CopyWater по деревьям, SupplyCells и ConsumeCells по клеткам.
    /// SupplyCells суммирует в Tr.Supply, ConsumeCells сохраняет приоритет воды = порядок индексов клеток (правило): оба последовательные.
    public static unsafe class WaterSystem
    {
        public static void Run(SimData* w)
        {
            ClearTrees(w, 0, w->Tr.High);
            if (!w->P.WaterEnabled) return;
            SupplyCells(w, 0, w->C.High);
            CopyWater(w, 0, w->Tr.High);
            ConsumeCells(w, 0, w->C.High);
        }

        public static void ClearTrees(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr;
            for (int t = begin; t < end; t++)
                if (Tr.Alive[t]) { Tr.Supply[t] = 0; Tr.Water[t] = 0; Tr.Demand[t] = 0; }
        }

        public static void SupplyCells(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C; int W = w->W;
            for (int i = begin; i < end; i++)
            {
                if (!C.Alive[i] || C.IsRoot[i] == 0) continue;
                int x = C.X[i], y = C.Y[i];
                int l = w->CellAt[y * W + (x == 0 ? W - 1 : x - 1)], r = w->CellAt[y * W + (x == W - 1 ? 0 : x + 1)];
                bool crowd = l >= 0 && C.IsRoot[l] != 0 && r >= 0 && C.IsRoot[r] != 0;
                Tr.Supply[C.TreeId[i]] += crowd ? w->WaterRateCrowded[y] : w->WaterRate[y];
            }
        }

        public static void CopyWater(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr;
            for (int t = begin; t < end; t++) if (Tr.Alive[t]) Tr.Water[t] = Tr.Supply[t];
        }

        public static void ConsumeCells(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C;
            int use = w->P.WaterUse; double dry = w->P.DryIncomeFactor;
            for (int i = begin; i < end; i++)
            {
                if (!C.Alive[i] || C.IsRoot[i] != 0 || C.Income[i] <= 0) continue;
                int t = C.TreeId[i];
                Tr.Demand[t] += use;
                if (Tr.Water[t] >= use) Tr.Water[t] -= use;
                else C.Income[i] = (int)Rounding.RoundHalfAway(C.Income[i] * dry);
            }
        }
    }

    /// Фаза 5. Kernel(yBegin, yEnd): строки по возрастанию, позиции в строке по убыванию (swap-remove не пропускает клетки).
    public static unsafe class EnergySystem
    {
        public static void Starve(SimData* w) { StarveKernel(w, w->C.RowMin, w->C.RowMax + 1); }

        public static void StarveKernel(SimData* w, int begin, int end)
        {
            ref CellStore C = ref w->C;
            for (int y = begin; y < end; y++)
            {
                int* r = C.RowPtr(y);
                for (int i = C.RowCount[y] - 1; i >= 0; i--)
                {
                    int ci = r[i];
                    if (C.Energy[ci] < 0) WorldOps.RemoveCell(w, ci);
                }
            }
        }
    }

    /// Фазы 4a и 4b одним проходом. Kernel(begin, end) по клеткам копит XferDelta/XferTouched (счётчик XferTn в SimData),
    /// Finish применяет дельты. Передача не убивает: клетка отдаёт не больше, чем у неё сверх содержания следующего тика
    /// (Upkeep, у корней RootUpkeep), поэтому после передачи E ≥ содержания. Последовательный вариант; параллельная схема: этап 5.
    public static unsafe class TransferSystem
    {
        public static void Run(SimData* w)
        {
            w->XferTn = 0;
            Pass(w, 0, w->C.High, true);
            Finish(w);
        }

        public static void Kernel(SimData* w, int begin, int end) { Pass(w, begin, end, true); }

        public static void Pass(SimData* w, int begin, int end, bool accrue)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref Prm P = ref w->P;
            int* nb = stackalloc int[4];
            Arr<int> delta = w->XferDelta, touched = w->XferTouched;
            int up = P.Upkeep, ru = P.RootUpkeep, tn = w->XferTn;

            for (int i = begin; i < end; i++)
            {
                if (!C.Alive[i]) continue;
                int e = C.Energy[i];
                if (accrue) { e += C.Income[i] - (C.IsRoot[i] != 0 ? ru : up); C.Energy[i] = e; }
                GenomeRec* g = w->G.Rec(Tr.GenId[C.TreeId[i]]);
                int gn = C.Gene[i];
                if (((g->XferRows >> gn) & 1) == 0) continue;
                int b = gn * 10;
                int rate = g->D[b + 9];
                int mask = w->ToMask[g->D[b + 8]];
                int k = 0;
                for (int d = 0; d < 4; d++)
                {
                    if (((mask >> d) & 1) == 0) continue;
                    int c = Commands.OwnNeighbor(w, i, d);
                    if (c >= 0) nb[k++] = c;
                }
                if (k == 0) continue;
                int free = e - (C.IsRoot[i] != 0 ? ru : up);     // сверх содержания на следующий тик
                if (free <= 0) continue;
                int q = Math.Min(rate / k, free / k);
                if (q == 0) continue;
                for (int j = 0; j < k; j++) { delta[nb[j]] += q; touched[tn++] = nb[j]; }
                delta[i] -= q * k; touched[tn++] = i;
            }
            w->XferTn = tn;
        }

        public static void Finish(SimData* w)
        {
            ref CellStore C = ref w->C;
            Arr<int> delta = w->XferDelta, touched = w->XferTouched;
            int tn = w->XferTn;
            for (int j = 0; j < tn; j++)
            {
                int idx = touched[j], d = delta[idx];
                if (d == 0) continue;
                if (C.Alive[idx]) C.Energy[idx] += d;
                delta[idx] = 0;
            }
            w->XferTn = 0;
        }
    }

    /// Фазы 6, 9b, 12. Kernel(begin, end) по DirtyList; NoDirty выставляет и снимает драйвер Process.
    public static unsafe class ConnectivitySystem
    {
        public static bool Anchored(SimData* w, int x, int y)
        {
            if (y < w->Height[x]) return true;
            for (int d = 0; d < 4; d++)
            {
                int ny = y + Dir.Dy(d);
                if (ny < 0 || ny >= w->H) continue;
                int nx = x + Dir.Dx(d);
                if (nx < 0) nx = w->W - 1; else if (nx >= w->W) nx = 0;
                if (ny < w->Height[nx]) return true;
            }
            return false;
        }

        public static void Process(SimData* w)
        {
            if (w->DirtyN == 0) return;
            w->NoDirty = true;
            Kernel(w, 0, w->DirtyN);
            w->DirtyN = 0;
            w->NoDirty = false;
        }

        public static void Kernel(SimData* w, int begin, int end)
        {
            for (int i = begin; i < end; i++)
            {
                int t = w->DirtyList[i];
                bool was = w->Tr.Dirty[t];
                w->Tr.Dirty[t] = false;
                if (was && w->Tr.Alive[t]) CheckTree(w, t);
            }
        }

        static void CheckTree(SimData* w, int t)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; int W = w->W, H = w->H;
            Arr<int> st = w->Stack;
            int baseStamp = w->VisitStamp + 1;          // Visit >= baseStamp: достигнуто в этой проверке
            int comps = 0, held = 0, best = 0, bestSize = 0;
            bool anyAnch = false;

            for (int s = Tr.Head[t]; s >= 0; s = C.Next[s])
            {
                if (C.Anch[s] == 0) continue;
                anyAnch = true;
                if (C.IsRoot[s] != 0 || C.Visit[s] >= baseStamp) continue;
                int stamp = ++w->VisitStamp, sp = 0, size = 1;
                C.Visit[s] = stamp; st[sp++] = s;
                while (sp > 0)
                {
                    int ci = st[--sp], x = C.X[ci], y = C.Y[ci];
                    for (int d = 0; d < 4; d++)
                    {
                        int ny = y + Dir.Dy(d);
                        if (ny < 0 || ny >= H) continue;
                        int nx = x + Dir.Dx(d);
                        if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                        int c = w->CellAt[ny * W + nx];
                        if (c >= 0 && C.TreeId[c] == t && C.Visit[c] < baseStamp) { C.Visit[c] = stamp; st[sp++] = c; size++; }
                    }
                }
                comps++; held += size;
                if (size > bestSize) { bestSize = size; best = stamp; }   // при равенстве остаётся первая
            }
            if (comps == 0) { Dissolve(w, t, !anyAnch); return; }

            if (held != Tr.Cells[t])
                for (int ci = Tr.Head[t]; ci >= 0;)
                {
                    int next = C.Next[ci];
                    if (C.Visit[ci] < baseStamp) WorldOps.RemoveCell(w, ci);
                    ci = next;
                }
            if (comps == 1) return;

            int last = w->VisitStamp;
            for (int s = baseStamp; s <= last; s++) if (s != best) Split(w, t, s);
            LifeSystem.Recompute(w, t);
        }

        static void Split(SimData* w, int t, int stamp)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr;
            int first = Tr.Head[t];
            while (C.Visit[first] != stamp) first = C.Next[first];
            int nt = WorldOps.AllocTree(w, Tr.GenId[t], Tr.Y0[t], C.X[first]);
            Tr.Age[nt] = Tr.Age[t];
            for (int ci = Tr.Head[t]; ci >= 0;)
            {
                int next = C.Next[ci];
                if (C.Visit[ci] == stamp) WorldOps.MoveCell(w, ci, t, nt);
                ci = next;
            }
            LifeSystem.Recompute(w, nt);
        }
        static void Dissolve(SimData* w, int t, bool seeds)
        {
            ref CellStore C = ref w->C;
            int g = w->Tr.GenId[t];
            GenomeOps.Ref(w, g);
            for (int ci = w->Tr.Head[t]; ci >= 0;)
            {
                int next = C.Next[ci];
                int x = C.X[ci], y = C.Y[ci], e = C.Energy[ci];
                bool bud = seeds && C.IsBud[ci] != 0 && C.IsRoot[ci] == 0;
                WorldOps.RemoveCell(w, ci, !bud);
                if (bud) WorldOps.SeedFromParent(w, x, y, e, g);
                ci = next;
            }
            GenomeOps.Unref(w, g);
        }
    }

    /// Фазы 7 (Age по деревьям), 8 (Reset/Accum/Finish), 9c (Recompute).
    public static unsafe class LifeSystem
    {
        public static void Age(SimData* w)
        {
            w->NoDirty = true;
            AgeKernel(w, 0, w->Tr.High);
            w->NoDirty = false;
        }

        public static void AgeKernel(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C;
            for (int t = begin; t < end; t++)
            {
                if (!Tr.Alive[t]) continue;
                if (++Tr.Age[t] < w->P.MaxAge) continue;
                w->EndedTrees++;
                int g = Tr.GenId[t];
                GenomeOps.Ref(w, g);
                for (int ci = Tr.Head[t]; ci >= 0;)
                {
                    int next = C.Next[ci];
                    int x = C.X[ci], y = C.Y[ci], e = C.Energy[ci];
                    bool bud = C.IsBud[ci] != 0 && C.IsRoot[ci] == 0;
                    WorldOps.RemoveCell(w, ci, false);
                    if (bud) WorldOps.SeedFromParent(w, x, y, e, g);
                    ci = next;
                }
                GenomeOps.Unref(w, g);
            }
        }

        public static void Stats(SimData* w)
        {
            StatsReset(w, 0, w->Tr.High);
            StatsAccum(w, 0, w->C.High);
            StatsFinish(w, 0, w->Tr.High);
        }

        public static void StatsReset(SimData* w, int begin, int end)
        {
            for (int t = begin; t < end; t++) if (w->Tr.Alive[t]) Reset(w, t);
        }

        /// Редукции по деревьям: последовательно (параллельный вариант с частичными суммами: этап 5).
        public static void StatsAccum(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C;
            bool stab = w->P.StabilityEnabled; int W = w->W;
            for (int i = begin; i < end; i++)
            {
                if (!C.Alive[i]) continue;
                int t = C.TreeId[i];
                Tr.Mass[t]++; Tr.Energy[t] += C.Energy[i];
                bool root = C.IsRoot[i] != 0;
                if (!root) { int h = C.Y[i] - Tr.Y0[t] + 1; if (h > Tr.Height[t]) Tr.Height[t] = h; }
                if (!stab) continue;
                int dx = StabilitySystem.Dx(C.X[i], Tr.X0[t], W);
                if (!root) { Tr.SumDx[t] += dx; Tr.LoadN[t]++; }
                if (C.Anch[i] != 0)
                {
                    if (dx < Tr.SupMin[t]) Tr.SupMin[t] = dx;
                    if (dx > Tr.SupMax[t]) Tr.SupMax[t] = dx;
                }
            }
        }

        public static void StatsFinish(SimData* w, int begin, int end)
        {
            bool stab = w->P.StabilityEnabled;
            for (int t = begin; t < end; t++) if (w->Tr.Alive[t]) Finish(w, t, stab);
        }

        /// 6d: пересчёт одного дерева по списку Head → Next.
        public static void Recompute(SimData* w, int t)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C;
            bool stab = w->P.StabilityEnabled;
            Reset(w, t);
            for (int i = Tr.Head[t]; i >= 0; i = C.Next[i])
            {
                Tr.Mass[t]++; Tr.Energy[t] += C.Energy[i];
                bool root = C.IsRoot[i] != 0;
                if (!root) { int h = C.Y[i] - Tr.Y0[t] + 1; if (h > Tr.Height[t]) Tr.Height[t] = h; }
                if (!stab) continue;
                int dx = StabilitySystem.Dx(C.X[i], Tr.X0[t], w->W);
                if (!root) { Tr.SumDx[t] += dx; Tr.LoadN[t]++; }
                if (C.Anch[i] != 0)
                {
                    if (dx < Tr.SupMin[t]) Tr.SupMin[t] = dx;
                    if (dx > Tr.SupMax[t]) Tr.SupMax[t] = dx;
                }
            }
            Finish(w, t, stab);
        }

        static void Reset(SimData* w, int t)
        {
            ref TreeStore Tr = ref w->Tr;
            Tr.Mass[t] = 0; Tr.Energy[t] = 0; Tr.Height[t] = int.MinValue;
            Tr.SumDx[t] = 0; Tr.LoadN[t] = 0; Tr.SupMin[t] = int.MaxValue; Tr.SupMax[t] = int.MinValue;
        }

        static void Finish(SimData* w, int t, bool stab)
        {
            ref TreeStore Tr = ref w->Tr;
            if (Tr.Height[t] == int.MinValue) Tr.Height[t] = 0;
            if (stab) StabilitySystem.Finish(w, t);
            else { Tr.Com[t] = 0; Tr.Lean[t] = 0; Tr.Margin[t] = 0; }
        }
    }

    /// §9. Break и Recompute: драйверы + ядра по деревьям / списку Affected.
    public static unsafe class StabilitySystem
    {
        public const int Reserve = 1;

        public static int Dx(int x, int x0, int W)
        {
            int v = x - x0 + W / 2;
            if (v < 0) v += W; else if (v >= W) v -= W;
            return v - W / 2;
        }

        public static double WindShift(SimData* w, int t)
        {
            return w->Wind * w->P.WindStabilityFactor * w->Tr.Height[t] / Math.Max(1, w->P.WindHeightRef);
        }

        static double Cw(SimData* w, int t)
        {
            double c = w->Tr.Com[t] + WindShift(w, t);
            return w->P.InvertStability ? -c : c;
        }

                /// Сломалась бы клетка ci дерева t в 6b при текущем состоянии (режим просмотра «Устойчивость»). Ничего не меняет.
        public static bool WouldBreak(SimData* w, int t, int ci)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C;
            if (!w->P.StabilityEnabled || C.IsRoot[ci] != 0 || Tr.Margin[t] >= 0 || Tr.SupMin[t] > Tr.SupMax[t]) return false;
            int tol = Math.Max(1, w->P.StabilityTolerance);
            int A = Tr.SupMin[t], B = Tr.SupMax[t];
            int dx = Dx(C.X[ci], Tr.X0[t], w->W);
            bool right = Cw(w, t) > (B + Reserve) * w->P.StabilityMultiplier;
            return right ? dx - B >= tol : A - dx >= tol;
        }

        public static void Finish(SimData* w, int t)
        {
            ref TreeStore Tr = ref w->Tr;
            int n = Tr.LoadN[t];
            Tr.Com[t] = n > 0 ? (double)Tr.SumDx[t] / n : 0.0;
            if (Tr.SupMin[t] > Tr.SupMax[t]) { Tr.Lean[t] = 0; Tr.Margin[t] = 0; return; }
            double A = Tr.SupMin[t], B = Tr.SupMax[t], m = w->P.StabilityMultiplier;
            Tr.Lean[t] = Tr.Com[t] + WindShift(w, t) - (A + B) / 2.0;
            double cw = Cw(w, t);
            Tr.Margin[t] = Math.Min(cw - (A - Reserve) * m, (B + Reserve) * m - cw);
        }

        public static void Break(SimData* w)
        {
            if (!w->P.StabilityEnabled) return;
            BreakKernel(w, 0, w->Tr.High);
        }

        public static void BreakKernel(SimData* w, int begin, int end)
        {
            ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C; int W = w->W;
            int tol = Math.Max(1, w->P.StabilityTolerance);
            double m = w->P.StabilityMultiplier;
            for (int t = begin; t < end; t++)
            {
                if (!Tr.Alive[t] || Tr.Margin[t] >= 0 || Tr.SupMin[t] > Tr.SupMax[t]) continue;
                int A = Tr.SupMin[t], B = Tr.SupMax[t], x0 = Tr.X0[t], removed = 0;
                bool right = Cw(w, t) > (B + Reserve) * m;
                for (int ci = Tr.Head[t]; ci >= 0;)
                {
                    int next = C.Next[ci];
                    if (C.IsRoot[ci] == 0)
                    {
                        int dx = Dx(C.X[ci], x0, W);
                        if (right ? dx - B >= tol : A - dx >= tol) { WorldOps.RemoveCell(w, ci); removed++; }
                    }
                    ci = next;
                }
                if (removed > 0) WorldOps.AddBroken(w, removed, t);
            }
        }

        public static void Recompute(SimData* w)
        {
            RecomputeKernel(w, 0, w->AffectedN);
            w->AffectedN = 0;
        }

        public static void RecomputeKernel(SimData* w, int begin, int end)
        {
            for (int i = begin; i < end; i++)
            {
                int t = w->Affected[i];
                if (w->Tr.Alive[t]) LifeSystem.Recompute(w, t);
            }
        }
    }
}