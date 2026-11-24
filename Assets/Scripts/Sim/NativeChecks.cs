using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Collections;
using Unity.Jobs;

namespace DigitalTrees.Sim
{
    public static unsafe class NativeChecks
    {
        /// null, если всё согласовано, иначе описание первой ошибки.
        public static string Invariants(Simulation sim)
        {
            SimData* w = sim.D; int W = w->W;
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref SeedStore S = ref w->S; ref GenomeTable G = ref w->G;
            int cells = 0, seeds = 0, nonEmpty = 0, rowSum = 0;
            for (int i = 0; i < w->CellAt.Len; i++) if (w->CellAt[i] != -1) nonEmpty++;
            var col = new int[W];
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                cells++;
                int x = C.X[i], y = C.Y[i], t = C.TreeId[i];
                if (w->CellAt[y * W + x] != i) return "CellAt не совпадает с клеткой " + i;
                bool root = y < w->Height[x];
                if ((C.IsRoot[i] != 0) != root) return "IsRoot ≠ (y < height[x]) у клетки " + i;
                if ((C.Anch[i] != 0) != ConnectivitySystem.Anchored(w, x, y)) return "Anch неверен у клетки " + i;
                if (C.Energy[i] < 0) return "отрицательная энергия у клетки " + i;
                if (!Tr.Alive[t]) return "клетка " + i + " мёртвого дерева";
                int pos = C.PosInRow[i];
                if (pos >= C.RowCount[y] || C.Rows[y * C.Stride + pos] != i) return "список строки не совпадает у клетки " + i;
                if (!root) col[x]++;
            }
            if (cells != C.Count) return "счётчик клеток " + C.Count + " ≠ " + cells;
            for (int y = 0; y < w->H; y++) rowSum += C.RowCount[y];
            if (rowSum != cells) return "сумма списков строк ≠ числу клеток";
            for (int x = 0; x < W; x++) if (col[x] != w->ColCount[x]) return "ColCount[" + x + "] неверен";
            for (int i = 0; i < S.High; i++)
            {
                if (!S.Alive[i]) continue;
                seeds++;
                if (w->CellAt[S.Y[i] * W + S.X[i]] != -2 - i) return "CellAt не совпадает с Seed " + i;
                if (S.Life[i] <= 0) return "Seed " + i + " с lifeLeft ≤ 0";
                if (S.Y[i] < w->Height[S.X[i]]) return "Seed " + i + " внутри Ground";
            }
            if (seeds != S.Count) return "счётчик Seed " + S.Count + " ≠ " + seeds;
            if (nonEmpty != cells + seeds) return "занятых клеток сетки " + nonEmpty + " ≠ " + (cells + seeds);

            int trees = 0, linked = 0;
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t]) continue;
                trees++; int cnt = 0;
                for (int c = Tr.Head[t]; c >= 0 && cnt <= C.High; c = C.Next[c])
                {
                    if (!C.Alive[c] || C.TreeId[c] != t) return "связный список дерева " + t + " испорчен";
                    cnt++;
                }
                if (cnt != Tr.Cells[t] || cnt == 0) return "дерево " + t + ": в списке " + cnt + ", в счётчике " + Tr.Cells[t];
                linked += cnt;
            }
            if (trees != Tr.Count) return "счётчик деревьев " + Tr.Count + " ≠ " + trees;
            if (linked != cells) return "клеток в списках деревьев " + linked + " ≠ " + cells;

            // независимая заливка от закреплённых клеток
            var seen = new bool[C.High]; var st = new Stack<int>();
            for (int i = 0; i < C.High; i++)
                if (C.Alive[i] && ConnectivitySystem.Anchored(w, C.X[i], C.Y[i])) { seen[i] = true; st.Push(i); }
            while (st.Count > 0)
            {
                int ci = st.Pop();
                for (int d = 0; d < 4; d++)
                {
                    int ny = C.Y[ci] + Dir.Dy(d);
                    if (ny < 0 || ny >= w->H) continue;
                    int nx = C.X[ci] + Dir.Dx(d);
                    if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                    int c = w->CellAt[ny * W + nx];
                    if (c >= 0 && !seen[c] && C.TreeId[c] == C.TreeId[ci]) { seen[c] = true; st.Push(c); }
                }
            }
            for (int i = 0; i < C.High; i++) if (C.Alive[i] && !seen[i]) return "клетка " + i + " не держится (§10.2)";

            // free-списки: нет живых и повторов, High − Count = FreeN
            string e = FreeCheck("клеток", C.FreeStk, C.FreeN, C.High, C.Count, C.Alive);
            if (e != null) return e;
            e = FreeCheck("деревьев", Tr.FreeStk, Tr.FreeN, Tr.High, Tr.Count, Tr.Alive);
            if (e != null) return e;
            e = FreeCheck("Seed", S.FreeStk, S.FreeN, S.High, S.Count, S.Alive);
            if (e != null) return e;

            // refcount геномов: сумма = деревья + Seed, у каждой записи равен числу владельцев, записи не утекают
            var refs = new Dictionary<int, int>();
            for (int t = 0; t < Tr.High; t++) if (Tr.Alive[t]) { int g = Tr.GenId[t]; int v; refs.TryGetValue(g, out v); refs[g] = v + 1; }
            for (int si = 0; si < S.High; si++) if (S.Alive[si]) { int g = S.GenId[si]; int v; refs.TryGetValue(g, out v); refs[g] = v + 1; }
            long sum = 0;
            foreach (var kv in refs)
            {
                int rc = G.Rec(kv.Key)->Ref;
                if (rc != kv.Value) return "refcount генома " + kv.Key + " = " + rc + ", владельцев " + kv.Value;
                sum += rc;
            }
            if (sum != trees + seeds) return "сумма refcount " + sum + " ≠ деревья + Seed " + (trees + seeds);
            if (G.N[2] != refs.Count) return "живых записей геномов " + G.N[2] + ", используется " + refs.Count;
            if (G.N[0] != G.N[2] + G.N[1]) return "выдано id " + G.N[0] + " ≠ живые " + G.N[2] + " + свободные " + G.N[1];
            var fseen = new HashSet<int>();
            for (int k = 0; k < G.N[1]; k++)
            {
                int id = G.FreeIds[k];
                if (refs.ContainsKey(id)) return "свободный id генома " + id + " используется";
                if (!fseen.Add(id)) return "id генома " + id + " дважды в free-списке";
            }
            for (int i = 0; i < w->XferDelta.Len; i++) if (w->XferDelta[i] != 0) return "XferDelta не нулевой в позиции " + i;
            return null;
        }

        static string FreeCheck(string name, Arr<int> f, int n, int high, int count, Arr<bool> alive)
        {
            if (n + count != high) return "free " + name + ": " + n + " + живых " + count + " ≠ High " + high;
            var seen = new HashSet<int>();
            for (int k = 0; k < n; k++)
            {
                int i = f[k];
                if (i < 0 || i >= high) return "free " + name + ": индекс " + i + " вне High";
                if (alive[i]) return "free " + name + ": живой индекс " + i;
                if (!seen.Add(i)) return "free " + name + ": повтор " + i;
            }
            return null;
        }
    }

    public static unsafe class NativeSelfTest
    {
        sealed class Rep
        {
            public readonly StringBuilder Sb = new StringBuilder(); public int Fails;
            public void Ok(bool cond, string name, string detail = null)
            {
                if (!cond) Fails++;
                Sb.Append(cond ? "  OK   " : "  FAIL ").Append(name);
                if (!cond && detail != null) Sb.Append(" — ").Append(detail);
                Sb.AppendLine();
            }
        }

        public static bool Run(out string report) { return Run(null, out report); }

        public static bool Run(Func<float, float, float> perlin, out string report)
        {
            var r = new Rep();
            RoundHalf(r); RoundBurst(r); Tables(r); TerrainTables(r, perlin); Leaks(r); Memory(r); GenomeChunks(r);
            report = "NativeSelfTest: " + (r.Fails == 0 ? "ВСЕ ПРОВЕРКИ ПРОЙДЕНЫ" : r.Fails + " ПРОВАЛ(ОВ)") + "\n" + r.Sb;
            return r.Fails == 0;
        }

        static void RoundHalf(Rep r)
        {
            string err = null; long n = 0;
            double[] edge = { 0.0, -0.0, 0.5, -0.5, 1.5, -1.5, 2.5, -2.5, 0.49999999999999994, -0.49999999999999994, 0.5000000000000001,
                4503599627370495.5, 4503599627370496.0, -4503599627370495.5, 1e15 + 0.5, 1e300, -1e300, double.MaxValue, 123456789.5 };
            for (int i = 0; i < edge.Length && err == null; i++)
            {
                n++;
                if (Rounding.RoundHalfAway(edge[i]) != Math.Round(edge[i], MidpointRounding.AwayFromZero)) err = "граничное значение " + edge[i].ToString("R");
            }
            for (int k = -2000; k <= 2000 && err == null; k++)
                foreach (double d in new[] { k + 0.5, k + 0.5 - 1e-13, k + 0.5 + 1e-13, k + 0.25, k + 0.75 })
                {
                    n++;
                    if (Rounding.RoundHalfAway(d) != Math.Round(d, MidpointRounding.AwayFromZero)) { err = d.ToString("R"); break; }
                }
            var rng = new Rng(2024);
            for (int i = 0; i < 2000000 && err == null; i++)
            {
                double mag = Math.Pow(10.0, rng.NextInt(18) - 6);
                double d = (rng.NextDouble() * 2 - 1) * mag;
                if (i % 5 == 0) d = Math.Floor(d) + 0.5;
                n++;
                if (Rounding.RoundHalfAway(d) != Math.Round(d, MidpointRounding.AwayFromZero)) err = d.ToString("R");
            }
            r.Ok(err == null, "RoundHalfAway = Math.Round(AwayFromZero): граничные и случайные значения (" + n + ")", err);
        }

        /// RoundHalfAway внутри джоба (Burst включён или нет, по текущей настройке) = Math.Round(AwayFromZero).
        static void RoundBurst(Rep r)
        {
            var vals = new List<double>();
            vals.AddRange(new[] { 0.0, 0.5, -0.5, 1.5, -1.5, 2.5, -2.5, 0.49999999999999994, -0.49999999999999994, 0.5000000000000001,
                4503599627370495.5, 4503599627370496.0, -4503599627370495.5, 1e15 + 0.5, 1e300, -1e300, double.MaxValue, 123456789.5 });
            for (int k = -300; k <= 300; k++) { vals.Add(k + 0.5); vals.Add(k + 0.5 - 1e-13); vals.Add(k + 0.5 + 1e-13); vals.Add(k + 0.25); vals.Add(k + 0.75); }
            var rng = new Rng(77);
            for (int i = 0; i < 200000; i++)
            {
                double mag = Math.Pow(10.0, rng.NextInt(18) - 6);
                double d = (rng.NextDouble() * 2 - 1) * mag;
                if (i % 5 == 0) d = Math.Floor(d) + 0.5;
                vals.Add(d);
            }
            var inp = new NativeArray<double>(vals.Count, Allocator.TempJob);
            var outp = new NativeArray<double>(vals.Count, Allocator.TempJob);
            string err = null;
            try
            {
                for (int i = 0; i < vals.Count; i++) inp[i] = vals[i];
                new RoundJob { In = inp, Out = outp }.Schedule().Complete();
                for (int i = 0; i < vals.Count; i++)
                    if (outp[i] != Math.Round(vals[i], MidpointRounding.AwayFromZero)) { err = vals[i].ToString("R"); break; }
            }
            finally { inp.Dispose(); outp.Dispose(); }
            r.Ok(err == null, "RoundHalfAway в джобе = Math.Round(AwayFromZero) (" + vals.Count + " значений)", err);
        }

        static void Tables(Rep r)
        {
            using (var s = new Simulation(new SimParams { Width = 64, Height = 32 }, Terrain.Flat(64, 32, 1, 63), false))
            {
                bool ok = true;
                for (int i = 0; i < 16; i++) if (s.D->ToMask[i] != Genome.ToMask[i]) ok = false;
                for (int i = 0; i < 10; i++) if (s.D->FieldMax[i] != Genome.FieldMax[i]) ok = false;
                for (int i = 0; i < 64; i++) if (s.D->CondKind[i] != (byte)CondTables.KindOf(i) || s.D->CondOp[i] != (byte)CondTables.OpOf(i)) ok = false;
                r.Ok(ok, "таблицы ToMask, FieldMax, условий в SimData совпадают с управляемыми");
            }
        }

        static void Leaks(Rep r)
        {
            int blocks0 = Mem.Blocks; long bytes0 = Mem.Bytes; bool err = false;
            for (int i = 0; i < 50; i++)
                using (var s = new Simulation(new SimParams { Width = 128, Height = 48, RngSeed = i + 1, SeedStartY = 40, InitialSeedsMin = 60, InitialSeedsMax = 60 },
                    Terrain.Flat(128, 48, 3, 63), true))
                {
                    for (int k = 0; k < 40; k++) s.Step();
                    if (NativeChecks.Invariants(s) != null) err = true;
                }
            r.Ok(Mem.Blocks == blocks0 && Mem.Bytes == bytes0 && !err, "50 создан/освобождён: блоков " + (Mem.Blocks - blocks0) + ", байт " + (Mem.Bytes - bytes0) + " сверх начального");
        }

        static void Memory(Rep r)
        {
            using (var s = new Simulation(new SimParams { Width = 1024, Height = 256 }, Terrain.Flat(1024, 256, 40, 63), false))
            {
                double perCell = (double)s.NativeBytes / (1024 * 256);
                double big = perCell * 4096.0 * 2048;
                r.Sb.AppendLine("  info: 1024×256: " + (s.NativeBytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " МБ резерв, " +
                    perCell.ToString("0.0", CultureInfo.InvariantCulture) + " Б на клетку сетки; 4096×2048 по тому же расходу ≈ " +
                    (big / 1073741824.0).ToString("0.00", CultureInfo.InvariantCulture) + " ГБ резерв");
                r.Ok(perCell > 230 && perCell < 270, "расход памяти ≈ 251 Б на клетку сетки (измерено " + perCell.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            }
        }

        static void GenomeChunks(Rep r)
        {
            var p = new SimParams { Width = 4096, Height = 64, RngSeed = 5, InitialSeedsMin = 0, InitialSeedsMax = 0, SeedStartY = 60 };
            using (var s = new Simulation(p, Terrain.Flat(4096, 64, 4, 63), false))
            {
                var rng = new Rng(77); int made = 0;
                for (int y = 40; y < 43 && made < 9000; y++)
                    for (int x = 0; x < 4096 && made < 9000; x++)
                        if (s.TryCreateSeed(x, y, 300, Genome.Random(ref rng))) made++;
                bool grew = s.GenomeChunks >= 3 && s.GenomeLive == made;
                string err = NativeChecks.Invariants(s);
                for (int k = 0; k < 30 && err == null; k++) { s.Step(); err = NativeChecks.Invariants(s); }
                r.Ok(grew && err == null, "9000 геномов: чанков " + s.GenomeChunks + ", живых записей " + s.GenomeLive + "; инварианты после 30 тиков", err);
            }
        }

        static void TerrainTables(Rep r, Func<float, float, float> perlin)
        {
            if (perlin == null) { r.Sb.AppendLine("  SKIP рельеф: делегат шума не передан"); return; }
            var p = new SimParams { Width = 256, Height = 64, TerrainMin = 10, TerrainMax = 30, TerrainWavelength = 64, TerrainSeed = 5 };
            var T = Terrain.Generate(p, perlin);
            int mn = int.MaxValue, mx = int.MinValue;
            for (int x = 0; x < T.W; x++) { int h = T.Height[x]; if (h < mn) mn = h; if (h > mx) mx = h; }
            r.Ok(mn == 10 && mx == 30, "§3.2 рельеф нормирован на [10, 30]", "min " + mn + " max " + mx);

            bool ok = true; int W = T.W, cap = T.SensorMax;
            for (int y = 0; y < T.H && ok; y++)
                for (int x = 0; x < W && ok; x++)
                {
                    int nl = 0, cx = x;
                    while (nl < cap) { cx = cx == 0 ? W - 1 : cx - 1; if (y < T.Height[cx]) break; nl++; }
                    int nr = 0; cx = x;
                    while (nr < cap) { cx = cx == W - 1 ? 0 : cx + 1; if (y < T.Height[cx]) break; nr++; }
                    if (T.DistLeft[y * W + x] != nl || T.DistRight[y * W + x] != nr) ok = false;
                }
            r.Ok(ok, "§3.4 distLeft/distRight совпадают с прямым перебором (замыкание по x)");
        }
    }
}