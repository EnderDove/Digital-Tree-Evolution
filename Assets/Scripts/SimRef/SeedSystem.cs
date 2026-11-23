// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Фаза 7 (§9, §11, §14.3.1): падение, скатывание, прорастание, срок жизни Seed.
    public static class SeedSystem
    {
        public static void Step(World w)
        {
            var S = w.S;
            if (S.Count == 0) return;
            int H = w.H;
            var start = w.SeedStart; var fill = w.SeedFill;
            Array.Clear(start, 0, H + 1); Array.Clear(fill, 0, H);

            // счётная сортировка индексов Seed по строке y (§14.3.1)
            for (int i = 0; i < S.High; i++) if (S.Alive[i]) start[S.Y[i] + 1]++;
            for (int y = 0; y < H; y++) start[y + 1] += start[y];
            if (w.SeedOrder.Length < S.Count) Array.Resize(ref w.SeedOrder, Math.Max(S.Count, w.SeedOrder.Length * 2));
            var order = w.SeedOrder;
            for (int i = 0; i < S.High; i++)
                if (S.Alive[i]) { int sy = S.Y[i]; order[start[sy] + fill[sy]++] = i; }

            for (int y = H - 1; y >= 0; y--)                // строки сверху вниз, внутри строки случайно
            {
                int a = start[y], n = start[y + 1] - a;
                if (n == 0) continue;
                w.R.Shuffle(order, a, n);
                for (int k = 0; k < n; k++)
                {
                    int si = order[a + k];
                    if (S.Alive[si]) One(w, si);            // индексы стабильны: новых Seed в фазе 7 не появляется
                }
            }
        }

        static void One(World w, int si)
        {
            var S = w.S; int tick = w.Tick, W = w.W;
            if (S.Moved[si] == tick) return;                // не больше одного движения за тик
            if (--S.Life[si] <= 0) { w.RemoveSeed(si); return; }

            int x = S.X[si], y = S.Y[si];
            if (y <= w.T.Height[x])                         // под ним Ground (§11.3); ветер здесь не действует (§16.4)
            {
                if (RollGround(w, si, x, y)) return;
                Germinate(w, si, x, y);
                return;
            }
            int below = w.CellAt[(y - 1) * W + x];
            if (below == -1)                                // падает; ветер добавляется к падению (§16.4)
            {
                if (w.Wind != 0.0 && w.R.NextDouble() < Math.Abs(w.Wind) && WindMove(w, si, x, y)) return;
                w.MoveSeed(si, x, y - 1); S.Moved[si] = tick; S.RestAt[si] = -1;
                return;
            }
            int idx = y * W + x;                            // лежит над деревом или другим Seed
            if (S.RestAt[si] != idx)                        // проверка при приземлении (§11.4): один раз
            {
                S.RestAt[si] = idx;
                RollOnObject(w, si, x, y);
                if (S.Moved[si] == tick) return;            // сдвинулось при приземлении: одно движение за тик
            }
            // §16.5: каждый тик, пока лежит
            if (w.Wind != 0.0 && w.R.NextDouble() < Math.Abs(w.Wind) * w.P.WindForceOnObject) WindMove(w, si, x, y);
        }

        /// §16.4 пп. 2–3: сдвиг по ветру в свободную (nx, y), затем падение в (nx, y−1), если она свободна.
        /// Путь Г-образный: диагонального прохода между касающимися клетками нет.
        static bool WindMove(World w, int si, int x, int y)
        {
            int W = w.W;
            int nx = w.Wind > 0 ? (x == W - 1 ? 0 : x + 1) : (x == 0 ? W - 1 : x - 1);
            if (y < w.T.Height[nx] || w.CellAt[y * W + nx] != -1) return false;     // Ground, дерево или Seed
            int ny = (y > w.T.Height[nx] && w.CellAt[(y - 1) * W + nx] == -1) ? y - 1 : y;
            w.MoveSeed(si, nx, ny);
            w.S.Moved[si] = w.Tick; w.S.RestAt[si] = -1;
            return true;
        }

        /// §11.4, приземление на Ground: p = min(RollMax, RollFactor·|slope|), сдвиг в сторону понижения,
        /// при равных высотах соседей не скатывается; сдвиг только в Empty-клетку той же строки.
        static bool RollGround(World w, int si, int x, int y)
        {
            var T = w.T; int W = w.W;
            int xl = x == 0 ? W - 1 : x - 1, xr = x == W - 1 ? 0 : x + 1;
            int hl = T.Height[xl], hr = T.Height[xr];
            if (hl == hr) return false;
            double p = Math.Min(w.P.RollMax, w.P.RollFactor * Math.Abs(hr - hl));
            if (p <= 0 || w.R.NextDouble() >= p) return false;
            int nx = hl < hr ? xl : xr;
            if (y < T.Height[nx] || w.CellAt[y * W + nx] != -1) return false;
            w.MoveSeed(si, nx, y); w.S.Moved[si] = w.Tick;
            return true;
        }

        /// §11.4, приземление на дерево (и на другой Seed, DEVIATION): p = TreeRollFactor, сторона равновероятно.
        static void RollOnObject(World w, int si, int x, int y)
        {
            double p = w.P.TreeRollFactor;
            if (p <= 0 || w.R.NextDouble() >= p) return;
            int W = w.W;
            int nx = w.R.NextInt(2) == 0 ? (x == 0 ? W - 1 : x - 1) : (x == W - 1 ? 0 : x + 1);
            if (y < w.T.Height[nx] || w.CellAt[y * W + nx] != -1) return;
            w.MoveSeed(si, nx, y); w.S.Moved[si] = w.Tick;
        }

        /// §11.5: Bud с g = 0, энергия Seed, новый treeId, геном Seed, age = 0, y0 = y.
        /// BirthTick = Tick, поэтому в этом тике росток не действует.
        static void Germinate(World w, int si, int x, int y)
        {
            int e = w.S.Energy[si]; var g = w.S.Gen[si];
            w.RemoveSeed(si);
            int t = w.Tr.Alloc(g, y, x);
            w.AddCell(t, 0, true, e, x, y);
            w.Tr.Mass[t] = 1; w.Tr.Height[t] = 1; w.Tr.Energy[t] = e;
        }
    }
}