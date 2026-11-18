using System;

namespace DigitalTrees.Sim
{
    /// Проверки оптимизаций (свет по спискам строк, фазы 2 и 2b одним проходом, Stats, Dx, пропуск Tree в геномах),
    /// правила корней (§10.2–10.3), карты смертей и засева (Simulation.Reseed).
    /// Эталонные реализации лежат здесь: если оптимизация разойдётся со старым поведением, тест покажет FAIL.
    public static partial class SelfTest
    {
        static void Opt(Rep r)
        {
            OptLight(r); OptEnergy(r); OptStats(r); OptDx(r); OptTreeIdle(r); OptRoots(r); OptReseed(r);
        }

        /// Мир 256×96 с неровным рельефом и случайным стартовым посевом (ветер, вода, устойчивость включены).
        static Simulation OptWorld(Action<SimParams> cfg = null)
        {
            var p = new SimParams { Width = 256, Height = 96, RngSeed = 7, SeedStartY = 80, InitialSeedsMin = 120, InitialSeedsMax = 120 };
            if (cfg != null) cfg(p);
            var h = new short[256];
            for (int x = 0; x < 256; x++) h[x] = (short)(8 + (x * 37 % 11) / 2);
            return new Simulation(p, new Terrain(256, 96, h, 63), true);
        }

        // ---------- свет ----------

        /// Старый алгоритм: столбец сверху вниз от H−1 до рельефа (§4.2).
        static void LightReference(World w, int[] inc, byte[] full)
        {
            int W = w.W, H = w.H, lmax = w.P.LightMax, step = Math.Max(1, w.P.LevelStep);
            var cellAt = w.CellAt;
            for (int x = 0; x < W; x++)
            {
                int remaining = w.ColCount[x];
                if (remaining == 0) continue;
                int L = lmax, low = w.T.Height[x];
                for (int y = H - 1; y >= low && remaining > 0; y--)
                {
                    int ci = cellAt[y * W + x];
                    if (ci >= 0) { inc[ci] = (y / step) * (L > 0 ? L : 0); full[ci] = (byte)(L == lmax ? 1 : 0); L--; remaining--; }
                    else if (L < lmax) L++;
                }
            }
        }

        static void OptLight(Rep r)
        {
            var cases = new Action<SimParams>[] { null, p => { p.LightMax = 5; p.LevelStep = 3; } };
            for (int c = 0; c < cases.Length; c++)
            {
                var s = OptWorld(cases[c]); var w = s.World;
                int cellsChecked = 0; string err = null;
                for (int i = 1; i <= 240 && err == null; i++)
                {
                    s.Step();
                    if (i % 80 != 0) continue;
                    LightSystem.ComputeLight(w);
                    var C = w.C; var inc = new int[C.High]; var full = new byte[C.High];
                    LightReference(w, inc, full);
                    for (int k = 0; k < C.High; k++)
                    {
                        if (!C.Alive[k] || C.IsRoot[k] != 0) continue;
                        cellsChecked++;
                        if (C.Income[k] != inc[k] || C.Full[k] != full[k]) { err = "тик " + i + ", клетка " + k + ": " + C.Income[k] + " вместо " + inc[k]; break; }
                    }
                }
                r.Ok(err == null && cellsChecked > 0, "оптимизация: свет по спискам строк = обход столбцов (вариант " + (c + 1) + ", клеток: " + cellsChecked + ")", err ?? "нет клеток для проверки");
            }
        }

        // ---------- энергия и передача ----------

        static void OptEnergy(Rep r)
        {
            var a = OptWorld(); var b = OptWorld();
            string err = null; int cells = 0;
            for (int round = 0; round < 5 && err == null; round++)
            {
                for (int i = 0; i < 60; i++) { a.Step(); b.Step(); }
                var wa = a.World; var wb = b.World;
                EnergySystem.Accrue(wa); TransferSystem.Apply(wa);           // эталон: две фазы
                TransferSystem.AccrueApply(wb);                              // одним проходом
                if (wa.C.High != wb.C.High || wa.C.Count != wb.C.Count || wa.GiveDeaths != wb.GiveDeaths) { err = "раунд " + round + ": число клеток или смертей от передачи"; break; }
                for (int i = 0; i < wa.C.High; i++)
                {
                    if (wa.C.Alive[i] != wb.C.Alive[i] || (wa.C.Alive[i] && wa.C.Energy[i] != wb.C.Energy[i])) { err = "раунд " + round + ", клетка " + i; break; }
                    if (wa.C.Alive[i]) cells++;
                }
                for (int i = 0; err == null && i < wa.XferDelta.Length; i++) if (wa.XferDelta[i] != 0) err = "XferDelta (эталон) не обнулён";
                for (int i = 0; err == null && i < wb.XferDelta.Length; i++) if (wb.XferDelta[i] != 0) err = "XferDelta не обнулён";
            }
            r.Ok(err == null && cells > 0, "оптимизация: AccrueApply = Accrue + Apply (энергии, смерти, XferDelta чист), клеток: " + cells, err ?? "нет клеток");
        }

        // ---------- Stats и Dx ----------

        static void OptStats(Rep r)
        {
            string err = null; int trees = 0;
            for (int pass = 0; pass < 2 && err == null; pass++)
            {
                bool stab = pass == 0;
                var s = OptWorld(p => p.StabilityEnabled = stab); var w = s.World;
                for (int i = 0; i < 200; i++) s.Step();
                var Tr = w.Tr;
                LifeSystem.Stats(w);
                var mass = (int[])Tr.Mass.Clone(); var hgt = (int[])Tr.Height.Clone(); var en = (long[])Tr.Energy.Clone();
                var sd = (int[])Tr.SumDx.Clone(); var ln = (int[])Tr.LoadN.Clone();
                var smin = (int[])Tr.SupMin.Clone(); var smax = (int[])Tr.SupMax.Clone();
                var com = (double[])Tr.Com.Clone(); var lean = (double[])Tr.Lean.Clone(); var mar = (double[])Tr.Margin.Clone();
                for (int t = 0; t < Tr.High && err == null; t++)
                {
                    if (!Tr.Alive[t]) continue;
                    trees++;
                    LifeSystem.Recompute(w, t);                              // эталон: по связному списку дерева
                    if (mass[t] != Tr.Mass[t] || hgt[t] != Tr.Height[t] || en[t] != Tr.Energy[t] || sd[t] != Tr.SumDx[t] || ln[t] != Tr.LoadN[t]
                        || smin[t] != Tr.SupMin[t] || smax[t] != Tr.SupMax[t] || com[t] != Tr.Com[t] || lean[t] != Tr.Lean[t] || mar[t] != Tr.Margin[t])
                        err = "дерево " + t + " (устойчивость " + (stab ? "вкл" : "выкл") + ")";
                }
            }
            r.Ok(err == null && trees > 0, "оптимизация: Stats одним проходом = Recompute по дереву (деревьев: " + trees + ")", err ?? "нет деревьев");
        }

        static void OptDx(Rep r)
        {
            bool ok = true;
            foreach (int W in new[] { 7, 8, 63, 64, 65 })
                for (int x = 0; x < W; x++)
                    for (int x0 = 0; x0 < W; x0++)
                    {
                        int v = (x - x0 + W / 2) % W; if (v < 0) v += W; v -= W / 2;     // прежняя формула
                        if (StabilitySystem.Dx(x, x0, W) != v) ok = false;
                    }
            r.Ok(ok, "оптимизация: Dx без % совпадает с прежней формулой (W = 7, 8, 63, 64, 65)");
        }

        // ---------- пропуск Tree в генoмах ----------

        static int[] IdleCell(Simulation s, Genome g, int row)
        {
            var w = s.World; int t = w.Tr.Alloc(g, 5, 30);
            int c = PutG(s, t, row, 100, 30, 5);
            return new[] { c, PutG(s, t, 0, 10, 30, 6), PutG(s, t, 0, 10, 31, 5), PutG(s, t, 0, 10, 30, 4), PutG(s, t, 0, 10, 29, 5) };
        }

        static void OptTreeIdle(Rep r)
        {
            var rng = new Rng(2024); int rows = 0; string err = null;
            for (int gi = 0; gi < 60 && err == null; gi++)
            {
                var g = Genome.Random(rng);
                for (int row = 0; row < Genome.Rows && err == null; row++)
                {
                    if (((g.TreeIdleRows >> row) & 1) == 0) continue;
                    rows++;
                    int b = row * Genome.Cols;
                    var sa = Mini(); var sb = Mini();
                    int[] ca = IdleCell(sa, g, row), cb = IdleCell(sb, g, row);
                    var wa = sa.World; var wb = sb.World;
                    if (Conditions.Eval(wa, ca[0], g.D[b + 4], g.D[b + 5])) Commands.Run(wa, ca[0], g.D[b + 6], g.D[b + 7]);   // sb: ничего
                    for (int k = 0; k < 5; k++)
                        if (wa.C.Alive[ca[k]] != wb.C.Alive[cb[k]] || wa.C.Energy[ca[k]] != wb.C.Energy[cb[k]]) err = "геном " + gi + ", строка " + row;
                    if (wa.C.Count != wb.C.Count || wa.S.Count != wb.S.Count || wa.R.NextUInt() != wb.R.NextUInt()) err = "геном " + gi + ", строка " + row + " (число клеток, Seed или ГСЧ)";
                }
            }
            r.Ok(err == null && rows > 0, "оптимизация: в строках TreeIdleRows Tree ничего не меняет и не тратит ГСЧ (строк: " + rows + ")", err ?? "нет строк");
        }

        // ---------- корни: §10.2–10.3 и карта смертей ----------

        static void OptRoots(Rep r)
        {
            {   // корень, потерявший связь с надземной частью, умирает; прилегающий к стволу остаётся
                var s = Mini(); var w = s.World; int W = w.W;
                int t = NewTree(s, 10, 1);
                int a = PutT(s, t, false, 100, 10, 1);
                int ra = PutT(s, t, false, 100, 10, 0);
                int rb = PutT(s, t, false, 100, 30, 0);                  // корень сам по себе, не соединён со стволом
                int v = PutT(s, t, false, 100, 11, 1);
                w.RemoveCell(v);                                         // помечает дерево на проверку связности
                ConnectivitySystem.Process(w);
                r.Ok(w.C.Alive[a] && w.C.Alive[ra] && !w.C.Alive[rb] && w.Tr.Count == 1 && w.C.Count == 2,
                    "§10.2 корень, потерявший связь с надземной частью, умирает; прилегающий к стволу остаётся");
                r.Ok(w.DeathHeat[0 * W + 30] > 0f && w.DeathHeat[1 * W + 11] > 0f, "карта смертей: отвалившаяся и удалённая клетки пишутся в свои позиции");
            }
            {   // дерево из одних корней исчезает целиком, Seed не создаётся
                var s = Mini(); var w = s.World;
                int t = NewTree(s, 40, 1);
                PutT(s, t, false, 100, 40, 0); PutT(s, t, false, 100, 41, 0);
                int v = PutT(s, t, false, 100, 40, 1);
                w.RemoveCell(v);
                ConnectivitySystem.Process(w);
                r.Ok(w.Tr.Count == 0 && w.C.Count == 0 && w.S.Count == 0, "§10.3 дерево без надземных закреплённых клеток исчезает целиком, Seed нет");
            }
            {   // конец жизни смертью не считается
                var s = Mini(); var w = s.World; w.P.MaxAge = 1;
                Put(s, new Genome(Inert()), 20, 2, false, 100);
                LifeSystem.Age(w);
                r.Ok(w.C.Count == 0 && w.DeathHeat[2 * w.W + 20] == 0f, "карта смертей: конец жизни не считается смертью");
            }
        }

        // ---------- засев ----------

        static void OptReseed(Rep r)
        {
            var s = Cfg(Flat(256, 96, 10), p =>
            {
                p.InitialSeedsMin = 150; p.InitialSeedsMax = 150; p.SeedStartY = 80; p.MutationChance = 0.25;
                p.InitialSeedEnergyMin = 250; p.InitialSeedEnergyMax = 300;
            });
            var w = s.World; var src = Genome.Random(new Rng(3));
            int n = s.Reseed(src);
            bool range = true, fresh = true, rowsOk = true; int mutated = 0;
            for (int si = 0; si < w.S.High; si++)
            {
                if (!w.S.Alive[si]) continue;
                if (w.S.Energy[si] < 250 || w.S.Energy[si] > 300) range = false;
                var g = w.S.Gen[si];
                if (ReferenceEquals(g, src) || g.Parent != null) fresh = false;
                int diffRows = 0;
                for (int row = 0; row < Genome.Rows; row++)
                    for (int f = 0; f < Genome.Cols; f++)
                        if (g.D[row * Genome.Cols + f] != src.D[row * Genome.Cols + f]) { diffRows++; break; }
                if (diffRows > 0) mutated++;
                if (diffRows > 3) rowsOk = false;
            }
            r.Ok(n == 150 && w.S.Count == 150 && range && fresh, "засев: 150 Seed, энергия в [250, 300], у каждого свой объект генома без Parent");
            r.Ok(mutated >= 18 && mutated <= 60 && rowsOk, "засев: около MutationChance Seed мутируют, не больше 3 строк", "мутировало " + mutated);
        }
    }
}