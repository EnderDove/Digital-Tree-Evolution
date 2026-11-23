using System;
using Unity.Collections.LowLevel.Unsafe;

namespace DigitalTrees.SimNative
{
    public static unsafe class SeedSystem
    {
        /// Фаза 7. Строки сверху вниз, внутри строки случайно (единый поток ГСЧ: не параллелится).
        public static void Step(SimData* w)
        {
            ref SeedStore S = ref w->S;
            if (S.Count == 0) return;
            int H = w->H;
            Arr<int> start = w->SeedStart, fill = w->SeedFill, order = w->SeedOrder;
            for (int i = 0; i <= H; i++) start[i] = 0;
            for (int i = 0; i < H; i++) fill[i] = 0;
            int hi = S.High;
            for (int i = 0; i < hi; i++) if (S.Alive[i]) start[S.Y[i] + 1]++;
            for (int y = 0; y < H; y++) start[y + 1] += start[y];
            for (int i = 0; i < hi; i++)
                if (S.Alive[i]) { int sy = S.Y[i]; order[start[sy] + fill[sy]++] = i; }

            for (int y = H - 1; y >= 0; y--)
            {
                int a = start[y], n = start[y + 1] - a;
                if (n == 0) continue;
                w->R.Shuffle(order, a, n);
                for (int k = 0; k < n; k++)
                {
                    int si = order[a + k];
                    if (S.Alive[si]) One(w, si);
                }
            }
        }

        static void One(SimData* w, int si)
        {
            ref SeedStore S = ref w->S; int tick = w->Tick, W = w->W;
            if (S.Moved[si] == tick) return;
            if (--S.Life[si] <= 0) { WorldOps.RemoveSeed(w, si); return; }

            int x = S.X[si], y = S.Y[si];
            if (y <= w->Height[x])
            {
                if (RollGround(w, si, x, y)) return;
                Germinate(w, si, x, y);
                return;
            }
            int below = w->CellAt[(y - 1) * W + x];
            if (below == -1)
            {
                if (w->Wind != 0.0 && w->R.NextDouble() < Math.Abs(w->Wind) && WindMove(w, si, x, y)) return;
                WorldOps.MoveSeed(w, si, x, y - 1); S.Moved[si] = tick; S.RestAt[si] = -1;
                return;
            }
            int idx = y * W + x;
            if (S.RestAt[si] != idx)
            {
                S.RestAt[si] = idx;
                RollOnObject(w, si, x, y);
                if (S.Moved[si] == tick) return;
            }
            if (w->Wind != 0.0 && w->R.NextDouble() < Math.Abs(w->Wind) * w->P.WindForceOnObject) WindMove(w, si, x, y);
        }

        static bool WindMove(SimData* w, int si, int x, int y)
        {
            int W = w->W;
            int nx = w->Wind > 0 ? (x == W - 1 ? 0 : x + 1) : (x == 0 ? W - 1 : x - 1);
            if (y < w->Height[nx] || w->CellAt[y * W + nx] != -1) return false;
            int ny = (y > w->Height[nx] && w->CellAt[(y - 1) * W + nx] == -1) ? y - 1 : y;
            WorldOps.MoveSeed(w, si, nx, ny);
            w->S.Moved[si] = w->Tick; w->S.RestAt[si] = -1;
            return true;
        }

        static bool RollGround(SimData* w, int si, int x, int y)
        {
            int W = w->W;
            int xl = x == 0 ? W - 1 : x - 1, xr = x == W - 1 ? 0 : x + 1;
            int hl = w->Height[xl], hr = w->Height[xr];
            if (hl == hr) return false;
            double p = Math.Min(w->P.RollMax, w->P.RollFactor * Math.Abs(hr - hl));
            if (p <= 0 || w->R.NextDouble() >= p) return false;
            int nx = hl < hr ? xl : xr;
            if (y < w->Height[nx] || w->CellAt[y * W + nx] != -1) return false;
            WorldOps.MoveSeed(w, si, nx, y); w->S.Moved[si] = w->Tick;
            return true;
        }

        static void RollOnObject(SimData* w, int si, int x, int y)
        {
            double p = w->P.TreeRollFactor;
            if (p <= 0 || w->R.NextDouble() >= p) return;
            int W = w->W;
            int nx = w->R.NextInt(2) == 0 ? (x == 0 ? W - 1 : x - 1) : (x == W - 1 ? 0 : x + 1);
            if (y < w->Height[nx] || w->CellAt[y * W + nx] != -1) return;
            WorldOps.MoveSeed(w, si, nx, y); w->S.Moved[si] = w->Tick;
        }

        /// §11.10. Порядок: временный Ref, удалить Seed (освобождает клетку сетки), создать дерево (берёт свой Ref), снять временный.
        static void Germinate(SimData* w, int si, int x, int y)
        {
            int e = w->S.Energy[si], g = w->S.GenId[si];
            GenomeOps.Ref(w, g);
            WorldOps.RemoveSeed(w, si);
            int t = WorldOps.AllocTree(w, g, y, x);
            GenomeOps.Unref(w, g);
            WorldOps.AddCell(w, t, 0, true, e, x, y);
            w->Tr.Mass[t] = 1; w->Tr.Height[t] = 1; w->Tr.Energy[t] = e;
        }
    }

    public static unsafe class GenomeSystem
    {
        /// Фаза 8. Строки сверху вниз, внутри строки случайно по копии списка; ГСЧ тратится всегда.
        public static void Step(SimData* w)
        {
            ref CellStore C = ref w->C; int tick = w->Tick;
            int hi = Math.Min(C.RowMax, w->H - 1);
            for (int y = hi; y >= C.RowMin; y--)
            {
                int n = C.RowCount[y];
                if (n == 0) continue;
                Arr<int> scratch = w->Scratch;
                SimChecks.Range(scratch.Len, 0, n);
                UnsafeUtility.MemCpy(scratch.P, C.RowPtr(y), (long)n * sizeof(int));
                w->R.Shuffle(scratch, 0, n);
                for (int k = 0; k < n; k++)
                {
                    int ci = scratch[k];
                    if (!C.Alive[ci] || C.BirthTick[ci] == tick) continue;
                    Exec(w, ci);
                }
            }
        }

        static void Exec(SimData* w, int ci)
        {
            ref CellStore C = ref w->C;
            if (C.Sleep[ci] > 0) { C.Sleep[ci]--; return; }
            int g = C.Gene[ci], b = g * 10;
            GenomeRec* gen = w->G.Rec(w->Tr.GenId[C.TreeId[ci]]);
            if (C.IsBud[ci] == 0 && ((gen->TreeIdleRows >> g) & 1) != 0) return;
            if (Conditions.Eval(w, ci, gen->D[b + 4], gen->D[b + 5])) Commands.Run(w, ci, gen->D[b + 6], gen->D[b + 7]);
            else if (C.IsBud[ci] != 0) Growth.Grow(w, ci, g);
        }
    }

    public static unsafe class Growth
    {
        public static void Grow(SimData* w, int ci, int r)
        {
            ref CellStore C = ref w->C; int W = w->W, H = w->H;
            int t = C.TreeId[ci], x = C.X[ci], y = C.Y[ci];
            byte* D = w->G.Rec(w->Tr.GenId[t])->D;
            int b = r * 10, mask = 0, n = 0;

            for (int d = 0; d < 4; d++)
            {
                if (D[b + d] > 15) continue;
                int ny = y + Dir.Dy(d);
                if (ny < 0 || ny >= H) continue;
                int nx = x + Dir.Dx(d);
                if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                if (w->CellAt[ny * W + nx] >= 0) continue;
                mask |= 1 << d; n++;
            }
            if (n == 0) { C.IsBud[ci] = 0; return; }

            int cost = w->P.GrowCost * n;
            if (C.Energy[ci] < cost) return;
            C.Energy[ci] -= cost;

            for (int d = 0; d < 4; d++)
            {
                if (((mask >> d) & 1) == 0) continue;
                int ny = y + Dir.Dy(d);
                int nx = x + Dir.Dx(d);
                if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                int c = w->CellAt[ny * W + nx];
                WorldOps.AddCell(w, t, D[b + d], true, w->P.SproutStartEnergy, nx, ny);
                if (c <= -2) WorldOps.DisplaceSeed(w, -2 - c, nx, ny);
            }
            C.IsBud[ci] = 0;
        }
    }
}