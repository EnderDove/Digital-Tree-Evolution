using System;
using System.Collections.Generic;
using System.Text;

namespace DigitalTrees.Sim
{
    /// Самопроверка логики без Unity. Unity-слой вызывает Run при Play и пишет report в Console.
    /// perlin можно передать null: тогда тесты рельефа и детерминизма пропускаются.
    public static partial class SelfTest
    {
        sealed class Rep
        {
            public readonly StringBuilder Sb = new StringBuilder();
            public int Fails;
            public void Ok(bool cond, string name, string detail = null)
            {
                if (!cond) Fails++;
                Sb.Append(cond ? "  OK   " : "  FAIL ").Append(name);
                if (!cond && detail != null) Sb.Append(" — ").Append(detail);
                Sb.AppendLine();
            }
        }

        public static bool Run(Func<float, float, float> perlin, out string report)
        {
            var r = new Rep();
            Light(r); Mutation(r); Mechanics(r); Describer(r); Env(r); Opt(r);
            if (perlin != null) { Tables(r, perlin); Determinism(r, perlin); }
            else r.Sb.AppendLine("  SKIP рельеф и детерминизм: делегат шума не передан");
            report = "SelfTest: " + (r.Fails == 0 ? "ВСЕ ПРОВЕРКИ ПРОЙДЕНЫ" : r.Fails + " ПРОВАЛ(ОВ)") + "\n" + r.Sb;
            return r.Fails == 0;
        }

        // ---------- помощники ----------

        /// Геном, в котором все строки ничего не делают: dirs = 16 (не растём), cond = 0, cmd = 27.
        static byte[] Inert()
        {
            var d = new byte[Genome.Size];
            for (int i = 0; i < Genome.Rows; i++) { int b = i * Genome.Cols; d[b] = 16; d[b + 1] = 16; d[b + 2] = 16; d[b + 3] = 16; d[b + 6] = 27; }
            return d;
        }

        static byte[] Row0(byte[] d, int up, int right, int down, int left, int cond, int cp, int cmd, int cmdP)
        {
            d[0] = (byte)up; d[1] = (byte)right; d[2] = (byte)down; d[3] = (byte)left;
            d[4] = (byte)cond; d[5] = (byte)cp; d[6] = (byte)cmd; d[7] = (byte)cmdP;
            return d;
        }

        static Simulation Mini()
        {
            return Cfg(Terrain.Flat(64, 32, 1, 63), null);   // Ground только y = 0; ветер, вода, устойчивость выключены; Upkeep = 2
        }

        static int Put(Simulation s, Genome g, int x, int y, bool bud, int e)
        {
            int t = s.World.Tr.Alloc(g, y);
            int ci = s.World.AddCell(t, 0, bud, e, x, y);
            s.World.C.BirthTick[ci] = -1;               // клетка «старше» текущего тика: действует в первом Step
            return ci;
        }

        static int FirstSeed(World w)
        {
            for (int i = 0; i < w.S.High; i++) if (w.S.Alive[i]) return i;
            return -1;
        }

        // ---------- §4.5 ----------

        static void Light(Rep r)
        {
            var p = new SimParams { LevelStep = 1, LightMax = 3 };
            var s = new Simulation(p, Terrain.Flat(16, 16, 1, 63), false);
            var w = s.World;
            string[] pat = { "######", "#.#.#.", "#####...#" };      // # клетка дерева, . Empty, сверху вниз
            int[][] exp = { new[] { 18, 10, 4, 0, 0, 0 }, new[] { 18, -1, 12, -1, 6, -1 }, new[] { 27, 16, 7, 0, 0, -1, -1, -1, 1 } };
            int[] sums = { 32, 36, 51 };
            var inert = new Genome(Inert());
            var ids = new int[3][];
            for (int c = 0; c < 3; c++)
            {
                int top = pat[c].Length, t = w.Tr.Alloc(inert, 1);
                ids[c] = new int[top];
                for (int i = 0; i < top; i++) ids[c][i] = pat[c][i] == '#' ? w.AddCell(t, 0, false, 0, c, top - i) : -1;
            }
            LightSystem.ComputeLight(w);
            for (int c = 0; c < 3; c++)
            {
                bool ok = true; int sum = 0;
                for (int i = 0; i < ids[c].Length; i++)
                {
                    if (ids[c][i] < 0) continue;
                    int inc = w.C.Income[ids[c][i]];
                    sum += inc;
                    if (inc != exp[c][i]) ok = false;
                }
                r.Ok(ok && sum == sums[c], "§4.5 столбец " + (c + 1) + " (сумма " + sum + ", ожидается " + sums[c] + ")");
            }
        }

        // ---------- §12.1 ----------

        static void Mutation(Rep r)
        {
            var rng = new Rng(99);
            var parent = Genome.Random(rng);
            var copy = (byte[])parent.D.Clone();
            bool okRows = true, okRange = true;
            for (int n = 0; n < 2000; n++)
            {
                var m = parent.Mutate(rng, 1, 3);
                int rows = 0;
                for (int row = 0; row < Genome.Rows; row++)
                {
                    bool diff = false;
                    for (int f = 0; f < Genome.Cols; f++)
                    {
                        int v = m.D[row * Genome.Cols + f];
                        if (v > Genome.FieldMax[f]) okRange = false;
                        if (v != copy[row * Genome.Cols + f]) diff = true;
                    }
                    if (diff) rows++;
                }
                if (rows > 3) okRows = false;
            }
            bool okParent = true;
            for (int i = 0; i < Genome.Size; i++) if (parent.D[i] != copy[i]) okParent = false;
            r.Ok(okRows, "§12.1 мутация затрагивает не больше 3 строк");
            r.Ok(okRange, "§12.1 значения в диапазонах полей §6.1");
            r.Ok(okParent, "§12.1 геном родителя не меняется");
        }

        // ---------- механика ----------

        static void Mechanics(Rep r)
        {
            { // рост через шов x = W−1 → 0; платит 12·n; новая клетка не действует в тик рождения
                var s = Mini(); var w = s.World; int W = w.W;
                var g = new Genome(Row0(Inert(), 16, 5, 16, 16, 0, 0, 0, 0));
                int a = Put(s, g, W - 1, 1, true, 100);
                s.Step();
                int n = w.CellAt[1 * W + 0];
                r.Ok(n >= 0 && w.C.Gene[n] == 5 && w.C.IsBud[n] == 1, "§3.4 §5.1 рост вправо через шов, ген из dirs");
                r.Ok(w.C.IsBud[a] == 0 && w.C.Energy[a] == 86, "§5.1 платит 12·n (100−2−12), Bud → Tree");
                r.Ok(n >= 0 && w.C.Energy[n] == 4 && w.C.BirthTick[n] == 0, "§5.2 росток: E = 4, в тик рождения не действует");
                s.Step();
                r.Ok(n >= 0 && w.C.Energy[n] == 2, "§5.2 росток платит содержание со следующего тика");
            }
            { // n = 0 и «не хватает энергии»
                var s = Mini(); var w = s.World;
                var g1 = new Genome(Row0(Inert(), 16, 16, 16, 16, 59, 0, 27, 0));
                var g2 = new Genome(Row0(Inert(), 15, 16, 16, 16, 59, 0, 27, 0));
                int a = Put(s, g1, 10, 1, true, 50), b = Put(s, g2, 20, 1, true, 5);
                s.Step();
                r.Ok(w.C.IsBud[a] == 0 && w.C.Energy[a] == 48, "§5.1 n = 0: клетка становится Tree и ничего не платит");
                r.Ok(w.C.IsBud[b] == 1 && w.C.Energy[b] == 3 && w.C.Count == 2, "§5.1 E < 12·n: остаётся Bud, копит, не платит");
            }
            { // команда 21: Seed не двигается в тике создания; росток от прорастания не действует в тик рождения
                var s = Mini(); var w = s.World;
                var g = new Genome(Row0(Inert(), 16, 16, 16, 16, 0, 0, 21, 0));
                Put(s, g, 30, 1, true, 50);
                s.Step();
                int sd = FirstSeed(w);
                r.Ok(sd >= 0 && w.S.Count == 1 && w.Tr.Count == 0 && w.S.Life[sd] == 600 && w.S.Y[sd] == 1 && w.S.Energy[sd] == 48,
                    "§9.7 Seed от геном-команды в этом тике не стареет и не двигается");
                s.Step();
                int cell = w.CellAt[1 * w.W + 30];
                r.Ok(w.S.Count == 0 && w.Tr.Count == 1 && cell >= 0 && w.C.Energy[cell] == 48 && w.C.BirthTick[cell] == 1,
                    "§11.5 прорастание на Ground; росток в тик рождения не действует");
            }
            { // падение 1 клетка за тик
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                int s1 = w.AddSeed(50, 7, 100, g), s2 = w.AddSeed(52, 6, 100, g);
                s.Step();
                r.Ok(w.S.Y[s1] == 6 && w.S.Y[s2] == 5 && w.S.Life[s1] == 599 && w.S.Life[s2] == 599, "§11.3 падение на 1 клетку за тик, lifeLeft−1");
            }
            { // голодная смерть → связность: отрезанная клетка отваливается, ствол остаётся
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                int a = Put(s, g, 20, 1, false, 100); int t = w.C.TreeId[a];
                w.AddCell(t, 0, false, 0, 20, 2); w.AddCell(t, 0, false, 100, 20, 3);
                s.Step();
                r.Ok(w.C.Count == 1 && w.Tr.Count == 1 && w.CellAt[2 * w.W + 20] == -1 && w.CellAt[3 * w.W + 20] == -1,
                    "§9.3–9.4 клетка с E<0 умирает, отрезанная верхушка отваливается");
            }
            { // дерево без закреплённых клеток → Bud в Seed; такой Seed двигается в этом же тике
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                int a = Put(s, g, 30, 1, false, 0); int t = w.C.TreeId[a];
                w.AddCell(t, 0, true, 100, 30, 2);
                s.Step();
                int sd = FirstSeed(w);
                r.Ok(w.Tr.Count == 0 && w.S.Count == 1 && sd >= 0 && w.S.Y[sd] == 1 && w.S.Energy[sd] == 98 && w.S.Life[sd] == 599,
                    "§10.2 §9.7 Seed от смерти дерева: энергия сохранена, в этом тике упал и постарел");
            }
            { // передача энергии: сверху вниз, «мгновенно»
                var s = Mini(); var w = s.World;
                var g = new Genome(Row0(Inert(), 16, 16, 16, 16, 0, 0, 16, 10));
                int a = Put(s, g, 40, 1, false, 60); int t = w.C.TreeId[a];
                int b = w.AddCell(t, 0, false, 10, 40, 2);
                s.Step();
                r.Ok(w.C.Energy[a] == 38 && w.C.Energy[b] == 28, "§8 передача вверх: min(2·10, E) = 20 (38 и 28)");
            }
            { // §11.4: скатывание с дерева только при приземлении, а не каждый тик
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                int a = Put(s, g, 9, 1, false, 1000); int t = w.C.TreeId[a];
                w.AddCell(t, 0, false, 1000, 10, 1); w.AddCell(t, 0, false, 1000, 11, 1);
                w.P.TreeRollFactor = 0;
                int sd = w.AddSeed(10, 2, 100, g);
                s.Step();                                   // приземление: p = 0, не скатилось
                w.P.TreeRollFactor = 1;                     // теперь оно просто лежит: проверок быть не должно
                for (int i = 0; i < 5; i++) s.Step();
                r.Ok(w.S.Alive[sd] && w.S.X[sd] == 10 && w.S.Y[sd] == 2, "§11.4 лежащее на дереве Seed не катится повторно");
            }
            { // §10.3 + новое правило: Bud с E < MinSeedEnergy не даёт Seed
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                w.P.MaxAge = 1;
                Put(s, g, 20, 2, true, 100);                // после содержания 98 ≥ 40
                Put(s, g, 40, 2, true, 10);                 // после содержания 8 < 40
                s.Step();
                int sd = FirstSeed(w);
                r.Ok(w.Tr.Count == 0 && w.C.Count == 0 && w.S.Count == 1 && sd >= 0 && w.S.Energy[sd] == 98,
                    "§10.3 конец жизни: Bud с E < MinSeedEnergy не даёт Seed");
            }
            { // §10.2 + новое правило: то же при распаде дерева
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                int a = Put(s, g, 30, 1, false, 0); int t = w.C.TreeId[a];
                w.AddCell(t, 0, true, 30, 30, 2);           // после содержания 28 < 40
                s.Step();
                r.Ok(w.Tr.Count == 0 && w.S.Count == 0 && w.C.Count == 0, "§10.2 распад дерева: Bud с E < MinSeedEnergy не даёт Seed");
            }
        }

        // ---------- подсказки генома (UI) ----------

        static void Describer(Rep r)
        {
            var p = new SimParams();
            var d = Inert();
            d[4] = 4; d[5] = 5;                       // cnd 4: масса дерева > 5·MassFactor
            d[3] = 3;                                 // L = 3: расти влево с геном 3
            var sb = new StringBuilder();
            GenomeDescriber.Describe(sb, d, 0, 4, p);
            r.Ok(sb.ToString().Contains("5·MassFactor(4) = 20"), "подсказка cnd 4: подстановка эталона");
            GenomeDescriber.Describe(sb, d, 0, 3, p);
            string s = sb.ToString();
            r.Ok(s.Contains("влево") && s.Contains("геном 3"), "подсказка столбца L: рост влево с геном 3");
            var g = Genome.Random(new Rng(5));
            bool ok = true;
            for (int row = -1; row < Genome.Rows && ok; row++)
                for (int col = -1; col < Genome.Cols; col++)
                {
                    GenomeDescriber.Describe(sb, g.D, row, col, p);
                    if (sb.Length == 0) { ok = false; break; }
                }
            r.Ok(ok, "подсказки: все ячейки и заголовки дают непустой текст");
        }

        // ---------- §3.3 ----------

        static void Tables(Rep r, Func<float, float, float> perlin)
        {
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
            r.Ok(ok, "§3.3 distLeft/distRight совпадают с прямым перебором (замыкание по x)");
        }

        // ---------- §14.6 + инварианты ----------

        static void Determinism(Rep r, Func<float, float, float> perlin)
        {
            Func<Simulation> make = () => new Simulation(new SimParams
            {
                Width = 256, Height = 96, TerrainMin = 5, TerrainMax = 20, TerrainWavelength = 100,
                TerrainSeed = 3, RngSeed = 7, SeedStartY = 80, InitialSeedsMin = 100, InitialSeedsMax = 100
            }, perlin);
            var a = make(); var b = make();
            string err = null; int maxTrees = 0, maxCells = 0;
            for (int i = 1; i <= 600; i++)
            {
                a.Step(); b.Step();
                if (a.World.Tr.Count > maxTrees) maxTrees = a.World.Tr.Count;
                if (a.World.C.Count > maxCells) maxCells = a.World.C.Count;
                if (i % 50 == 0 && err == null) err = Invariants(a.World);
            }
            r.Ok(err == null, "инварианты сетки, списков, деревьев и связности (600 тиков)", err);
            r.Ok(Hash(a.World) == Hash(b.World) && a.Extinctions == b.Extinctions, "§14.6 один RngSeed → одинаковое состояние");
            r.Sb.AppendLine("  info: макс деревьев " + maxTrees + ", макс клеток " + maxCells + ", вымираний " + a.Extinctions + ", концов жизни " + a.World.EndedTrees);
        }

        static ulong Mix(ulong h, ulong v) { return (h ^ v) * 1099511628211UL; }

        static ulong Hash(World w)
        {
            ulong h = 14695981039346656037UL;
            h = Mix(h, (ulong)BitConverter.DoubleToInt64Bits(w.Wind));
            var C = w.C; var S = w.S;
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                h = Mix(h, (ulong)C.X[i]); h = Mix(h, (ulong)C.Y[i]); h = Mix(h, (uint)C.Energy[i]);
                h = Mix(h, C.Gene[i]); h = Mix(h, C.IsBud[i]); h = Mix(h, (ulong)C.TreeId[i]); h = Mix(h, C.Sleep[i]);
            }
            for (int i = 0; i < S.High; i++)
            {
                if (!S.Alive[i]) continue;
                h = Mix(h, (ulong)S.X[i]); h = Mix(h, (ulong)S.Y[i]); h = Mix(h, (uint)S.Energy[i]); h = Mix(h, (ulong)S.Life[i]);
            }
            return h;
        }

        /// null, если всё согласовано, иначе описание первой найденной ошибки.
        static string Invariants(World w)
        {
            int W = w.W; var C = w.C; var Tr = w.Tr; var S = w.S;
            int cells = 0, seeds = 0, nonEmpty = 0, rowSum = 0;
            for (int i = 0; i < w.CellAt.Length; i++) if (w.CellAt[i] != -1) nonEmpty++;
            var col = new int[W];
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                cells++;
                int x = C.X[i], y = C.Y[i], t = C.TreeId[i];
                if (w.CellAt[y * W + x] != i) return "CellAt не совпадает с клеткой " + i;
                bool root = y < w.T.Height[x];
                if ((C.IsRoot[i] != 0) != root) return "IsRoot ≠ (y < height[x]) у клетки " + i;
                if ((C.Anch[i] != 0) != ConnectivitySystem.Anchored(w, x, y)) return "Anch неверен у клетки " + i;
                if (C.Energy[i] < 0) return "отрицательная энергия у клетки " + i;
                if (!Tr.Alive[t]) return "клетка " + i + " мёртвого дерева";
                int pos = C.PosInRow[i];
                if (pos >= C.RowCount[y] || C.Rows[y][pos] != i) return "список строки не совпадает у клетки " + i;
                if (!root) col[x]++;                      // ColCount считает только надземные клетки
            }
            if (cells != C.Count) return "счётчик клеток " + C.Count + " ≠ " + cells;
            for (int y = 0; y < w.H; y++) rowSum += C.RowCount[y];
            if (rowSum != cells) return "сумма списков строк ≠ числу клеток";
            for (int x = 0; x < W; x++) if (col[x] != w.ColCount[x]) return "ColCount[" + x + "] неверен";
            for (int i = 0; i < S.High; i++)
            {
                if (!S.Alive[i]) continue;
                seeds++;
                if (w.CellAt[S.Y[i] * W + S.X[i]] != -2 - i) return "CellAt не совпадает с Seed " + i;
                if (S.Life[i] <= 0) return "Seed " + i + " с lifeLeft ≤ 0";
                if (S.Y[i] < w.T.Height[S.X[i]]) return "Seed " + i + " внутри Ground";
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

            // независимая заливка от закреплённых клеток: ни одна живая клетка не должна остаться «висящей»
            var seen = new bool[C.High]; var st = new Stack<int>();
            for (int i = 0; i < C.High; i++)
                if (C.Alive[i] && ConnectivitySystem.Anchored(w, C.X[i], C.Y[i])) { seen[i] = true; st.Push(i); }
            while (st.Count > 0)
            {
                int ci = st.Pop();
                for (int d = 0; d < 4; d++)
                {
                    int ny = C.Y[ci] + Dir.DY[d];
                    if (ny < 0 || ny >= w.H) continue;
                    int nx = C.X[ci] + Dir.DX[d];
                    if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                    int c = w.CellAt[ny * W + nx];
                    if (c >= 0 && !seen[c] && C.TreeId[c] == C.TreeId[ci]) { seen[c] = true; st.Push(c); }
                }
            }
            for (int i = 0; i < C.High; i++) if (C.Alive[i] && !seen[i]) return "клетка " + i + " не держится (§10.2)";
            return null;
        }
    }
}