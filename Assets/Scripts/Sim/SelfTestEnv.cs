using System;
using System.Text;

namespace DigitalTrees.Sim
{
    /// Проверки дополнения §16–25: ветер, корни и вода, устойчивость, условия 44–58.
    public static partial class SelfTest
    {
        static Simulation Cfg(Terrain t, Action<SimParams> cfg)
        {
            var p = new SimParams
            {
                MutationChance = 0, SeedLifeMin = 600, SeedLifeMax = 600, Upkeep = 2,
                WindEnabled = false, WaterEnabled = false, StabilityEnabled = false
            };
            if (cfg != null) cfg(p);
            return new Simulation(p, t, false);
        }

        static Terrain Flat(int w, int h, int level) { return Terrain.Flat(w, h, level, 63); }
        static int NewTree(Simulation s, int x0, int y0) { return s.World.Tr.Alloc(new Genome(Inert()), y0, x0); }

        static int PutT(Simulation s, int tree, bool bud, int e, int x, int y)
        {
            int ci = s.World.AddCell(tree, 0, bud, e, x, y);
            s.World.C.BirthTick[ci] = -1;
            return ci;
        }

        static bool E(World w, int ci, int cond, int prm) { return Conditions.Eval(w, ci, cond, prm); }

        static void Env(Rep r)
        {
            WindTests(r); Drift(r); Water(r); Roots(r); Anchoring(r); Stability(r); Cond(r); DescriberCond(r); Transfer(r);
        }

        // ---------- §25.1 ветер ----------

        static void WindTests(Rep r)
        {
            var s = Cfg(Flat(64, 32, 1), p => p.WindEnabled = true);
            var w = s.World;
            const int N = 100000; double sum = 0; int big = 0;
            for (int i = 0; i < N; i++) { w.PickWindTarget(); double a = Math.Abs(w.WindTarget); sum += a; if (a > 0.5) big++; }
            r.Ok(Math.Abs(sum / N - 1.0 / 3) < 0.01 && Math.Abs((double)big / N - 0.25) < 0.01,
                "§16.2 цель ветра: среднее |x| ≈ 1/3, P(|x| > 0,5) ≈ 25 %", (sum / N).ToString("0.000") + " / " + ((double)big / N).ToString("0.000"));

            bool okPath = true; int start = -1;
            w.Wind = 0; w.WindTicksLeft = 0;
            for (int i = 0; i < 20000 && okPath; i++)
            {
                int before = w.WindTicksLeft;
                w.StepWind();
                if (before == 0) start = i;
                if (Math.Abs(w.Wind) > 1.0000001) okPath = false;
                if (w.WindTicksLeft == 0)
                {
                    int len = i - start + 1;
                    if (len < 100 || len > 500 || w.Wind != w.WindTarget) okPath = false;
                }
            }
            r.Ok(okPath, "§16.2 путь 100–500 тиков, точное попадание в цель");

            var s0 = Mini(); var w0 = s0.World; w0.Wind = 0.7; w0.StepWind();
            r.Ok(w0.Wind == 0 && w0.R.NextUInt() == new Rng(1).NextUInt(), "§16.1 WindEnabled = false: ветер 0, ГСЧ не тронут");
        }

        // ---------- §25.2–25.3 снос ----------

        static void Drift(Rep r)
        {
            var g = new Genome(Inert());
            {   // (+1, −1), шов
                var s = Mini(); var w = s.World; w.Wind = 1.0;
                int a = w.AddSeed(10, 5, 100, g), b = w.AddSeed(63, 5, 100, g);
                SeedSystem.Step(w);
                r.Ok(w.S.X[a] == 11 && w.S.Y[a] == 4 && w.S.X[b] == 0 && w.S.Y[b] == 4, "§16.4 при w = 1 Seed смещается на (+1, −1), шов 63 → 0");
                var s2 = Mini(); var w2 = s2.World; w2.Wind = -1.0;
                int c = w2.AddSeed(0, 5, 100, g);
                SeedSystem.Step(w2);
                r.Ok(w2.S.X[c] == 63 && w2.S.Y[c] == 4, "§16.4 при w = −1 шов 0 → 63");
            }
            {   // блоки: Ground, дерево, Seed; нет диагонального прохода
                var h = new short[64]; for (int i = 0; i < 64; i++) h[i] = 1; h[11] = 8;
                var s = Cfg(new Terrain(64, 32, h, 63), null); var w = s.World; w.Wind = 1.0;
                int a = w.AddSeed(10, 5, 100, g);                               // справа Ground (y = 5 < 8)
                int b = w.AddSeed(20, 5, 100, g); Put(s, g, 21, 5, false, 100); // справа дерево
                int c = w.AddSeed(30, 5, 100, g);
                int blk = w.AddSeed(31, 5, 100, g); w.S.Moved[blk] = w.Tick;    // справа другой Seed (не двигается)
                int d = w.AddSeed(40, 5, 100, g); Put(s, g, 41, 4, false, 100); // (41,5) свободна, (41,4) занята
                SeedSystem.Step(w);
                r.Ok(w.S.X[a] == 10 && w.S.Y[a] == 4 && w.S.X[b] == 20 && w.S.Y[b] == 4 && w.S.X[c] == 30 && w.S.Y[c] == 4,
                    "§16.4 блок Ground, клеткой дерева и другим Seed: падает вертикально");
                r.Ok(w.S.X[d] == 41 && w.S.Y[d] == 5, "§16.4 Г-образный путь: сдвиг в (nx, y), в занятую (nx, y−1) не падает");
            }
            {   // w = 0: случайные числа не расходуются
                var a = Mini(); var b = Mini(); a.World.Wind = 0;
                a.World.AddSeed(10, 5, 100, g); b.World.AddSeed(10, 5, 100, g);
                SeedSystem.Step(a.World);
                r.Ok(a.World.S.Y[0] == 4 && a.World.R.NextUInt() == b.World.R.NextUInt(), "§16.4 при WindForce = 0 бросков нет");
            }
            {   // §25.3 лежащее Seed: частота ≈ |w|·WindForceOnObject
                var s = Cfg(Flat(64, 32, 1), p => p.TreeRollFactor = 0);
                var w = s.World; w.Wind = 0.5; w.P.WindForceOnObject = 0.1;
                Put(s, g, 20, 1, false, 100);
                int moved = 0; const int N = 40000;
                for (int i = 0; i < N; i++)
                {
                    int si = w.AddSeed(20, 2, 100, g);
                    SeedSystem.Step(w);
                    if (w.S.X[si] != 20) moved++;
                    w.RemoveSeed(si);
                }
                double f = (double)moved / N;
                r.Ok(Math.Abs(f - 0.05) < 0.006, "§16.5 лежащее Seed: частота сдвига ≈ |w|·WindForceOnObject = 0,05", f.ToString("0.0000"));
            }
        }

        // ---------- фаза 2b: передача по геному ----------

        static int PutG(Simulation s, int tree, int gene, int e, int x, int y)
        {
            int ci = s.World.AddCell(tree, gene, false, e, x, y);
            s.World.C.BirthTick[ci] = -1;
            return ci;
        }

        static Genome Give(int to, int rate)      // только строка 0 передаёт, остальные инертны
        {
            var d = Inert(); d[Genome.ToCol] = (byte)to; d[Genome.RateCol] = (byte)rate;
            return new Genome(d);
        }

        /// Центр (10,10) с геном Give (gene 0); соседи с gene 1 (строка 1 инертна). −1 = соседа нет.
        static int[] Star(Simulation s, int to, int rate, int e, bool u, bool r, bool d, bool l, out int center)
        {
            var w = s.World;
            int t = w.Tr.Alloc(Give(to, rate), 10, 10);
            center = PutG(s, t, 0, e, 10, 10);
            return new[]
            {
                u ? PutG(s, t, 1, 0, 10, 11) : -1, r ? PutG(s, t, 1, 0, 11, 10) : -1,
                d ? PutG(s, t, 1, 0, 10, 9) : -1, l ? PutG(s, t, 1, 0, 9, 10) : -1
            };
        }

        static void Transfer(Rep r)
        {
            int c;
            {   // 62 на трёх: по 20, 2 остаётся
                var s = Mini(); var w = s.World; var n = Star(s, 11, 62, 100, true, true, true, false, out c);
                TransferSystem.Apply(w);
                r.Ok(w.C.Energy[n[0]] == 20 && w.C.Energy[n[1]] == 20 && w.C.Energy[n[2]] == 20 && w.C.Energy[c] == 40, "фаза 2b: 62 на трёх соседей: по 20, у клетки остаётся 2");
            }
            {   // 62 на четырёх: по 15; на двух: по 31
                var s = Mini(); var w = s.World; var n = Star(s, 15, 62, 100, true, true, true, true, out c);
                TransferSystem.Apply(w);
                bool a = w.C.Energy[n[0]] == 15 && w.C.Energy[n[1]] == 15 && w.C.Energy[n[2]] == 15 && w.C.Energy[n[3]] == 15 && w.C.Energy[c] == 40;
                var s2 = Mini(); var w2 = s2.World; var m = Star(s2, 5, 62, 100, true, true, false, false, out c);
                TransferSystem.Apply(w2);
                r.Ok(a && w2.C.Energy[m[0]] == 31 && w2.C.Energy[m[1]] == 31 && w2.C.Energy[c] == 38, "фаза 2b: на четырёх по 15, на двух по 31");
            }
            {   // нет соседа в выбранном направлении: доля достаётся остальным; нет ни одного: ничего
                var s = Mini(); var w = s.World; var n = Star(s, 11, 62, 100, true, true, false, false, out c);
                TransferSystem.Apply(w);
                var s2 = Mini(); var w2 = s2.World; Star(s2, 15, 62, 100, false, false, false, false, out int c2);
                TransferSystem.Apply(w2);
                r.Ok(w.C.Energy[n[0]] == 31 && w.C.Energy[n[1]] == 31 && w2.C.Energy[c2] == 100 && w2.C.Alive[c2], "фаза 2b: нет соседа: доля другим; нет никого: ничего");
            }
            {   // не хватает энергии: отдаёт всё и умирает
                var s = Mini(); var w = s.World; var n = Star(s, 5, 62, 10, true, true, false, false, out c);
                TransferSystem.Apply(w);
                r.Ok(!w.C.Alive[c] && w.C.Energy[n[0]] == 5 && w.C.Energy[n[1]] == 5 && w.GiveDeaths == 1, "фаза 2b: передаёт больше, чем есть: отдаёт всё и умирает");
            }
            {   // спасение клетки с E < 0; чужие клетки не получают
                var s = Mini(); var w = s.World; var n = Star(s, 1, 10, 100, true, false, false, false, out c);
                w.C.Energy[n[0]] = -2;
                TransferSystem.Apply(w);
                var s2 = Mini(); var w2 = s2.World; Star(s2, 1, 10, 100, false, false, false, false, out int c2);
                int t2 = NewTree(s2, 10, 11); int foe = PutG(s2, t2, 0, 0, 10, 11);
                TransferSystem.Apply(w2);
                r.Ok(w.C.Energy[n[0]] == 8 && w2.C.Energy[foe] == 0 && w2.C.Energy[c2] == 100, "фаза 2b: помощь до голода; чужим не отдаётся");
            }
            r.Ok(Genome.Size == 160 && Genome.Random(new Rng(1)).D.Length == 160, "геном: 16 строк по 10 полей");
        }

        // ---------- §25.4–25.5 вода ----------

        static void Water(Rep r)
        {
            {   // таблицы
                var s = Cfg(Flat(64, 96, 4), p => p.WaterEnabled = true); var w = s.World;
                bool sym = true;
                for (int k = 1; k <= 30; k++) if (w.WaterRate[30 - k] != w.WaterRate[30 + k]) sym = false;
                r.Ok(w.WaterRate[30] == 10 && w.WaterQ[30] == 63 && w.WaterRateCrowded[30] == 5 && sym && w.WaterRate[59] == 1 && w.WaterRate[60] == 0,
                    "§17.4 WaterRate: пик = WaterIncome, симметрия, нулевой хвост с y = 60");
                var src = w.P.Clone(); src.WaterIncome = 20; s.ApplyLive(src);
                r.Ok(w.WaterRate[30] == 20 && w.WaterQ[30] == 63, "§17.4 таблицы пересобираются после ApplyLive");
            }
            {   // дерево без корней: тень без воды получает 0, полный свет сохраняется
                var s = Cfg(Flat(64, 96, 4), p => { p.WaterEnabled = true; p.LightMax = 10; p.DryIncomeFactor = 0.5; });
                var w = s.World; int t = NewTree(s, 20, 50);
                int top = PutT(s, t, false, 100, 20, 52), mid = PutT(s, t, false, 100, 20, 51);
                LightSystem.ComputeLight(w); WaterSystem.Apply(w);
                r.Ok(w.C.Income[top] == 30 && w.C.Income[mid] == 27, "§17.6 без корней: приход любой клетки × DryIncomeFactor (60 → 30, 54 → 27)", w.C.Income[top] + " / " + w.C.Income[mid]);
            }
            {   // Supply = 2, три запроса: ровно две клетки сохраняют приход
                var s = Cfg(Flat(64, 96, 4), p => { p.WaterEnabled = true; p.LightMax = 10; p.WaterIncome = 2; p.WaterPeakY = 0; p.DryIncomeFactor = 0; });
                var w = s.World; int t = NewTree(s, 10, 50), t2 = NewTree(s, 10, 53);
                PutT(s, t, false, 100, 10, 0);                                  // корень: WaterRate[0] = 2
                int top = PutT(s, t2, false, 100, 10, 53);                      // полный свет, чужое дерево
                int c0 = PutT(s, t, false, 100, 10, 52), c1 = PutT(s, t, false, 100, 10, 51), c2 = PutT(s, t, false, 100, 10, 50);
                LightSystem.ComputeLight(w); WaterSystem.Apply(w);
                r.Ok(w.Tr.Supply[t] == 2 && w.Tr.Demand[t] == 3 && w.C.Income[c0] > 0 && w.C.Income[c1] > 0 && w.C.Income[c2] == 0 && w.C.Income[top] == 0,
                    "§17.6 Supply = 2 и три запроса: две клетки сохраняют приход; чужое дерево без воды, даже при полном свете, теряет приход");
            }
            {   // штраф плотности
                var s = Cfg(Flat(64, 96, 4), p => { p.WaterEnabled = true; p.WaterPeakY = 0; });
                var w = s.World; int ta = NewTree(s, 30, 0), tb = NewTree(s, 40, 0);
                PutT(s, ta, false, 100, 30, 0); PutT(s, ta, false, 100, 31, 0); PutT(s, ta, false, 100, 32, 0);
                PutT(s, tb, false, 100, 40, 0); PutT(s, tb, false, 100, 40, 1); PutT(s, tb, false, 100, 40, 2);
                WaterSystem.Apply(w);
                r.Ok(w.Tr.Supply[ta] == 25 && w.Tr.Supply[tb] == 30, "§17.5 середина отрезка из 3 корней даёт WaterRateCrowded, края и стержень нет",
                    w.Tr.Supply[ta] + " / " + w.Tr.Supply[tb]);
            }
        }

        // ---------- §25.6 корни ----------

        static void Roots(Rep r)
        {
            {
                var s = Mini(); var w = s.World; var C = w.C; int W = w.W;
                var g1 = new Genome(Row0(Inert(), 16, 16, 15, 16, 59, 0, 27, 0));   // вниз, условие всегда ложно → растёт
                int a = Put(s, g1, 10, 1, true, 100);
                int b = Put(s, g1, 20, 0, true, 100);                               // y = 0: ниже карты нельзя
                int c = Put(s, g1, 30, 1, true, 100);
                int blocker = Put(s, new Genome(Inert()), 30, 0, false, 100);       // позиция занята
                s.Step();
                int n = w.CellAt[0 * W + 10];
                r.Ok(n >= 0 && C.IsRoot[n] == 1 && C.IsBud[n] == 1 && C.Gene[n] == 15, "§17.2 Bud растёт в Ground, IsRoot = 1");
                r.Ok(C.IsBud[b] == 0 && C.IsBud[c] == 0 && w.CellAt[0 * W + 30] == blocker && C.Count == 5,
                    "§17.2 не растёт ниже y = 0 и в занятую позицию рельефа");
            }
            {
                var s = Mini(); var w = s.World; var g = new Genome(Inert());
                Put(s, g, 40, 0, false, 100); w.AddSeed(40, 1, 100, g);
                SeedSystem.Step(w);
                r.Ok(w.S.Count == 0 && w.Tr.Count == 2 && w.CellAt[1 * w.W + 40] >= 0, "§17.3 Seed над корнем прорастает");
            }
            {
                var s = Mini(); var w = s.World;
                Put(s, new Genome(Row0(Inert(), 16, 16, 16, 16, 0, 0, 21, 0)), 50, 0, true, 100);
                s.Step();
                r.Ok(w.S.Count == 0 && w.C.Count == 1, "§17.3 команда 21 для корневой Bud не действует");
                var s2 = Mini(); var w2 = s2.World; w2.P.MaxAge = 1;
                Put(s2, new Genome(Inert()), 60, 0, true, 100);
                LifeSystem.Age(w2);
                r.Ok(w2.S.Count == 0 && w2.Tr.Count == 0 && w2.C.Count == 0, "§17.3 конец жизни: подземные Bud исчезают, Seed нет");
            }
            {   // RootUpkeep: корень платит RootUpkeep, надземная клетка Upkeep
                var s = Cfg(Flat(64, 32, 1), p => { p.Upkeep = 4; p.RootUpkeep = 1; }); var w = s.World;
                int rt = Put(s, new Genome(Inert()), 10, 0, false, 100);    // y = 0 < 1: Root
                int ab = Put(s, new Genome(Inert()), 20, 1, false, 100);    // надземная
                EnergySystem.Accrue(w);
                r.Ok(w.C.Energy[rt] == 99 && w.C.Energy[ab] == 96, "RootUpkeep: корень платит 1, надземная клетка 4");
            }
        }

        // ---------- §25.7 закреплённость ----------

        static void Anchoring(Rep r)
        {
            var h = new short[64]; for (int i = 0; i < 64; i++) h[i] = 1; h[0] = 5;
            var s = Cfg(new Terrain(64, 32, h, 63), null); var w = s.World;
            int ci = Put(s, new Genome(Inert()), 10, 0, false, 100);
            r.Ok(w.C.IsRoot[ci] == 1 && w.C.Anch[ci] == 1 && ConnectivitySystem.Anchored(w, 10, 0), "§18.1 корень закреплён сам");
            r.Ok(ConnectivitySystem.Anchored(w, 10, 1) && !ConnectivitySystem.Anchored(w, 10, 2), "§18.1 надземная: закреплена, если сосед в рельефе");
            r.Ok(ConnectivitySystem.Anchored(w, 63, 3) && !ConnectivitySystem.Anchored(w, 30, 31), "§18.1 шов по x закрепляет; граница карты нет");
        }

        // ---------- §25.8 устойчивость ----------

        static void Stability(Rep r)
        {
            {   // CoM через шов
                var s = Cfg(Flat(64, 32, 1), p => p.StabilityEnabled = true); var w = s.World;
                int t = NewTree(s, 63, 1);
                PutT(s, t, false, 100, 63, 1); PutT(s, t, false, 100, 63, 3); PutT(s, t, false, 100, 1, 3);   // dx 0, 0, 2
                LifeSystem.Stats(w);
                r.Ok(Math.Abs(w.Tr.Com[t] - 2.0 / 3) < 1e-9 && w.Tr.SupMin[t] == 0 && w.Tr.SupMax[t] == 0 && w.Tr.Height[t] == 3,
                    "§18.2 CoM через шов x = W−1 → 0, опора [0, 0]");
            }
            {   // сдвиг ветра ∝ высоте; запас в одну клетку; ломать нечего: ничего не меняется
                var s = Cfg(Flat(64, 32, 1), p => p.StabilityEnabled = true); var w = s.World; w.Wind = 0.5;
                int t1 = NewTree(s, 10, 1), t2 = NewTree(s, 30, 1);
                for (int y = 1; y <= 4; y++) PutT(s, t1, false, 100, 10, y);
                for (int y = 1; y <= 8; y++) PutT(s, t2, false, 100, 30, y);
                LifeSystem.Stats(w);
                r.Ok(Math.Abs(w.Tr.Lean[t1] - 0.4) < 1e-9 && Math.Abs(w.Tr.Lean[t2] - 0.8) < 1e-9, "§18.3 сдвиг ветра пропорционален высоте (0,4 и 0,8)");
                bool calm = w.Tr.Margin[t1] > 0 && w.Tr.Margin[t2] > 0;     // CoMw 0,4 и 0,8 внутри [−1,5; 1,5]
                w.Wind = 1.0; LifeSystem.Stats(w);                          // сдвиг 0,8 и 1,6: высокое выходит за 1,5
                int before = w.C.Count;
                StabilitySystem.Break(w);
                r.Ok(calm && w.Tr.Margin[t1] > 0 && w.Tr.Margin[t2] < 0 && w.C.Count == before && w.BrokenCells == 0,
                    "§9.3 запас в одну клетку: неустойчиво только при |CoMw| > M; ломать нечего: ничего не меняется");
            }
            {   // облом свеса: Com = 15/8 = 1,875 > 1,5; корень не ломается; связность и статистики согласованы
                var s = Cfg(Flat(64, 32, 4), p => p.StabilityEnabled = true); var w = s.World;
                int t = NewTree(s, 10, 4);
                int root = PutT(s, t, false, 100, 10, 3);
                PutT(s, t, false, 100, 10, 4); PutT(s, t, false, 100, 10, 5); PutT(s, t, false, 100, 10, 6);
                for (int x = 11; x <= 15; x++) PutT(s, t, false, 100, x, 6);
                s.Step();
                r.Ok(w.C.Count == 4 && w.BrokenCells == 5 && w.BrokenTrees == 1 && w.BrokenRecentC == 5 && w.C.Alive[root], "§18.5 облом свеса: 5 клеток, корень цел");
                r.Ok(w.Tr.Mass[t] == 4 && w.Tr.Height[t] == 3 && w.Tr.Cells[t] == 4, "§18.5 после облома Mass и Height пересчитаны (6d)");
            }
            {   // запас: Com = 1,0 внутри [−1,5; 1,5], свес держится (по старому диапазону [0, 0] он бы обломился)
                var s = Cfg(Flat(64, 32, 4), p => p.StabilityEnabled = true); var w = s.World;
                int t = NewTree(s, 10, 4);
                PutT(s, t, false, 100, 10, 3);
                PutT(s, t, false, 100, 10, 4); PutT(s, t, false, 100, 10, 5); PutT(s, t, false, 100, 10, 6);
                for (int x = 11; x <= 13; x++) PutT(s, t, false, 100, x, 6);
                s.Step();
                r.Ok(w.C.Count == 7 && w.BrokenCells == 0 && w.Tr.Margin[t] > 0, "§9.3 свес с Com = 1,0 держится: облома нет");
            }
        }

        // ---------- §25.9 условия 44–58 ----------

        static void Cond(Rep r)
        {
            var s = Mini(); var w = s.World; var Tr = w.Tr; var C = w.C;
            int a = Put(s, new Genome(Inert()), 12, 30, false, 100); int t = C.TreeId[a];     // Tree в воздухе, h = 1
            w.Wind = 0.5; Tr.X0[t] = 10; Tr.Com[t] = 0.5; Tr.Lean[t] = 1.25; Tr.Margin[t] = -0.5;
            Tr.Mass[t] = 20; Tr.Height[t] = 6; Tr.Energy[t] = 300; Tr.Supply[t] = 10; Tr.Demand[t] = 4;
            C.Income[a] = 10;

            bool cellH = E(w, a, 1, 0) && !E(w, a, 1, 1) && E(w, a, 2, 2) && !E(w, a, 2, 1) && E(w, a, 3, 1) && !E(w, a, 3, 2);
            bool plant = E(w, a, 4, 4) && !E(w, a, 4, 5) && E(w, a, 5, 6) && !E(w, a, 5, 5)             // масса 20 против p·4
                      && E(w, a, 6, 5) && !E(w, a, 6, 6) && E(w, a, 7, 7) && !E(w, a, 7, 6)             // высота 6
                      && E(w, a, 8, 49) && !E(w, a, 8, 50) && E(w, a, 9, 51) && !E(w, a, 9, 50)         // остаток жизни 400 против p·8
                      && E(w, a, 10, 5) && !E(w, a, 10, 6) && E(w, a, 11, 7) && !E(w, a, 11, 6)         // энергия 300 против p·50
                      && E(w, a, 12, 4) && !E(w, a, 12, 5);                                               // 6 − p > h = 1
            bool cellE = E(w, a, 13, 12) && !E(w, a, 13, 13) && E(w, a, 14, 13) && !E(w, a, 14, 12);     // E = 100 против p·8
            bool income = E(w, a, 15, 9) && !E(w, a, 15, 10) && E(w, a, 16, 11) && !E(w, a, 16, 10) && !E(w, a, 17, 0);
            C.Income[a] = 1;
            income = income && E(w, a, 17, 0);                                                           // 1 < Upkeep = 2
            C.Full[a] = 1; bool lit = E(w, a, 18, 0);
            C.Full[a] = 0; lit = lit && !E(w, a, 18, 0);
            int u = Put(s, new Genome(Inert()), 20, 0, true, 10);                                         // Rootlet
            bool kinds = E(w, a, 19, 0) && !E(w, u, 19, 0) && !E(w, a, 20, 0) && E(w, u, 20, 0);

            bool wind = !E(w, a, 44, 47) && E(w, a, 44, 46) && E(w, a, 45, 48) && !E(w, a, 45, 47);     // q = round(15,5) = 16
            bool lean = E(w, a, 46, 33) && !E(w, a, 46, 34) && E(w, a, 47, 35) && !E(w, a, 47, 34);     // q = round(2,5) = 3
            bool pos = E(w, a, 48, 33) && !E(w, a, 48, 34) && E(w, a, 49, 35) && !E(w, a, 49, 34);      // dx = 2, (2 − 0,5)·2 → q = 3
            bool marg = E(w, a, 50, 29) && !E(w, a, 50, 30) && E(w, a, 51, 31) && !E(w, a, 51, 30);     // q = −1
            int b = Put(s, new Genome(Inert()), 14, 1, false, 100);                                       // WaterQ[1] = 3
            bool water = E(w, a, 52, 62) && !E(w, a, 52, 63) && !E(w, a, 53, 63)                         // WaterQ[30] = 63
                      && E(w, b, 52, 2) && !E(w, b, 52, 3) && E(w, b, 53, 4) && !E(w, b, 53, 3);

            bool bal = E(w, a, 54, 36) && !E(w, a, 54, 37) && E(w, a, 55, 38) && !E(w, a, 55, 37);       // 10 − 4 = 6
            Tr.Demand[t] = 14;
            bal = bal && E(w, a, 54, 26) && !E(w, a, 54, 27);                                            // 10 − 14 = −4

            int t2 = NewTree(s, 40, 5); int c0 = PutT(s, t2, false, 100, 40, 5);
            PutT(s, t2, false, 100, 40, 6); PutT(s, t2, false, 100, 41, 5);                               // свои: сверху и справа
            int t3 = NewTree(s, 39, 5); PutT(s, t3, false, 100, 39, 5);                                   // чужая слева: не считается
            bool own = E(w, c0, 56, 1) && !E(w, c0, 56, 2) && E(w, c0, 57, 3) && !E(w, c0, 57, 2);

            int hit = 0, hit0 = 0; const int N = 40000;
            for (int i = 0; i < N; i++) { if (E(w, a, 21, 16)) hit++; if (E(w, a, 21, 0)) hit0++; }
            double f = (double)hit / N;

            r.Ok(cellH && plant, "§13 условия 1–12: высота клетки, статистики дерева (> < и =)");
            r.Ok(cellE && income && lit && kinds, "§13 условия 13–20: энергия клетки, income, освещённость, Tree/Root, подземная");
            r.Ok(hit0 == 0 && Math.Abs(f - 0.25) < 0.01, "§13 условие 21: вероятность condParam/64", f.ToString("0.0000"));
            r.Ok(wind && lean && pos && marg, "§13 условия 44–51: ветер, перекос, положение, запас; квантование 0,5 клетки");
            r.Ok(water && bal, "§13 условия 52–55: вода в строке, водный баланс Supply − Demand");
            r.Ok(own, "§13 условия 56–57: число своих соседей (чужие не считаются)");
            r.Ok(!E(w, a, 58, 0) && !E(w, a, 59, 63) && !E(w, a, 63, 63), "§13 cond 58–63 всегда ложны");
        }

        // ---------- §25.12 подсказки ----------

        static void DescriberCond(Rep r)
        {
            var p = new SimParams(); var sb = new StringBuilder(); bool ok = true;
            for (int c = 1; c <= 63; c++)
            {
                var d = Inert(); d[4] = (byte)c; d[5] = 40;
                bool reserved = c > Conditions.Last;
                for (int col = 4; col <= 5; col++)
                {
                    GenomeDescriber.Describe(sb, d, 0, col, p);
                    bool has = sb.ToString().Contains("арезервировано");
                    if (sb.Length == 0 || has != reserved) ok = false;
                }
            }
            r.Ok(ok, "подсказки: непустой текст для условий 1–57, «зарезервировано» только у 58–63");
        }
    }
}