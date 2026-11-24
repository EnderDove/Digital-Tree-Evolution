using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace DigitalTrees.Sim
{
    /// Регрессия: 16 конфигураций × 20 000 тиков, FullHash (комбинированный) в контрольных точках каждые 1000 тиков против GoldenTable.
    /// Заменяет lock-step с удалённым управляемым эталоном. Конфигурации и события детерминированы и не зависят от режима выполнения:
    /// для K > 1 сравнение хешей делается только в конфигурациях без «леса» (пересадка леса после вымирания зависит от границ пачек).
    /// Изменять конфигурации можно только вместе с перегенерацией GoldenTable.
    public static class Regression
    {
        public const int Ticks = 20000, Every = 1000;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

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

        sealed class Cfg
        {
            public string Name;
            public int W = 256, H = 96, Kind, Tame, TameEnergy = 1500;
            public bool Events, Blob;
            public Action<SimParams> P;
        }

        sealed class Cov
        {
            public long Ended, Broken, Give, Ext, Germ, Unstable;
            public int Sleep, Roots, Rootlets, Mass, Height, Rest;
        }

        static List<Cfg> Configs()
        {
            var l = new List<Cfg>();
            l.Add(new Cfg { Name = "всё включено" });
            l.Add(new Cfg { Name = "без устойчивости", P = p => { p.StabilityEnabled = false; p.RngSeed = 11; } });
            l.Add(new Cfg { Name = "без воды и ветра", Kind = 1, P = p => { p.WaterEnabled = false; p.WindEnabled = false; p.RngSeed = 13; } });
            l.Add(new Cfg { Name = "RngSeed 12345, MutationChance 0.5", P = p => { p.RngSeed = 12345; p.MutationChance = 0.5; } });
            l.Add(new Cfg { Name = "плотный старт (до 700 Seed)", Kind = 1, P = p => { p.InitialSeedsMin = 700; p.InitialSeedsMax = 700; p.RngSeed = 21; p.SeedStartY = 40; } });
            l.Add(new Cfg { Name = "OnlyOneSeed", P = p => { p.OnlyOneSeed = true; p.RngSeed = 5; } });
            l.Add(new Cfg { Name = "события: ApplyLive, CreateSeed, Reseed, InvertStability", Kind = 1, Events = true, P = p => p.RngSeed = 3 });
            l.Add(new Cfg
            {
                Name = "короткая жизнь (MaxAge 150, GrowCost 6, StabilityTolerance 2)",
                P = p => { p.MaxAge = 150; p.GrowCost = 6; p.StabilityTolerance = 2; p.SeedLifeMin = 100; p.SeedLifeMax = 200; p.RngSeed = 17; }
            });
            l.Add(new Cfg { Name = "большой мир 1024×256", W = 1024, H = 256, Kind = 2, P = p => { p.RngSeed = 29; p.SeedStartY = 200; } });

            l.Add(new Cfg
            {
                Name = "лес (Upkeep 2, WaterIncome 20)", Tame = 120,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20; p.RngSeed = 31; }
            });
            l.Add(new Cfg
            {
                Name = "лес без воды и ветра", Tame = 120, Kind = 1,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.WaterEnabled = false; p.WindEnabled = false; p.RngSeed = 32; }
            });
            l.Add(new Cfg
            {
                Name = "лес, жёсткая устойчивость (M 0.7, ветер ×6)", Tame = 120,
                P = p =>
                {
                    p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20;
                    p.StabilityMultiplier = 0.7; p.WindStabilityFactor = 6.0; p.RngSeed = 33;
                }
            });
            l.Add(new Cfg
            {
                Name = "лес, короткая жизнь (MaxAge 120, MinSeedEnergy 20, мутации 0.5)", Tame = 150, Kind = 1,
                P = p =>
                {
                    p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20;
                    p.MaxAge = 120; p.MinSeedEnergy = 20; p.MutationChance = 0.5; p.GrowCost = 6; p.RngSeed = 34;
                }
            });
            l.Add(new Cfg
            {
                Name = "лес + события (ApplyLive, CreateSeed, Reseed, InvertStability)", Tame = 120, Events = true,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20; p.RngSeed = 35; }
            });
            l.Add(new Cfg
            {
                Name = "лес, большой мир 1024×256", Tame = 300, W = 1024, H = 256, Kind = 2,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20; p.RngSeed = 36; p.SeedStartY = 200; }
            });
            l.Add(new Cfg
            {
                Name = "сгусток до заполнения сетки (ёмкость W·H)", W = 128, H = 64, Tame = 10, TameEnergy = 300, Blob = true,
                P = p =>
                {
                    p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.GrowCost = 1; p.Upkeep = 0; p.RootUpkeep = 0;
                    p.MaxAge = 1000000; p.MutationChance = 0; p.StabilityEnabled = false; p.RngSeed = 41;
                }
            });
            return l;
        }

        /// Рельеф целочисленными формулами (без шума): 0 и 1 для маленьких миров, 2 для 1024×256.
        static short[] Heights(int kind, int W)
        {
            var h = new short[W];
            for (int x = 0; x < W; x++)
                h[x] = (short)(kind == 0 ? 8 + (x * 37 % 11) / 2
                             : kind == 1 ? 6 + Math.Abs(x * 5 % 48 - 24) / 2
                             : 40 + Math.Abs(x * 13 % 97 - 48) / 2 + (x / 64 % 3) * 8);
            return h;
        }

        static byte[] RandomGenome(long seed) { var r = new Rng(seed); return Genome.Random(ref r).D; }

        /// «Ручной» геном: случайный, но смещённый к жизнеспособности (передача по геному только в ~20% строк, условия чаще ложны,
        /// команды: рост, сон, детач, передача, забор, редко «умереть»). Строка 0 всегда растёт вверх и вниз. Детерминирован по Rng.
        public static byte[] TameGenome(Rng g)
        {
            var d = new byte[Genome.Size];
            for (int r = 0; r < Genome.Rows; r++)
            {
                int b = r * Genome.Cols;
                for (int k = 0; k < 4; k++)
                    d[b + k] = (byte)(g.NextInt(100) < (k == 2 ? 25 : 45) ? g.NextInt(16) : 16 + g.NextInt(16));

                int u = g.NextInt(100), cond, cp = g.NextInt(64);
                if (u < 35) cond = 59;
                else if (u < 50) { cond = 21; cp = 1 + g.NextInt(20); }
                else if (u < 60) { cond = 1 + g.NextInt(3); cp = 1 + g.NextInt(24); }
                else if (u < 70) { cond = 6 + g.NextInt(2); cp = 2 + g.NextInt(30); }
                else if (u < 80) cond = 13 + g.NextInt(2);
                else if (u < 85) cond = 18;
                else if (u < 90) cond = 19;
                else if (u < 95) cond = 28 + g.NextInt(16);
                else cond = 44 + g.NextInt(14);
                d[b + 4] = (byte)cond; d[b + 5] = (byte)cp;

                int v = g.NextInt(100), cmd, cmdp = g.NextInt(64);
                if (v < 25) cmd = g.NextInt(16);
                else if (v < 33) { cmd = 20; cmdp = 1 + g.NextInt(12); }
                else if (v < 45) cmd = 21;
                else if (v < 68) cmd = 27;
                else if (v < 78) cmd = 16 + g.NextInt(4);
                else if (v < 94) cmd = 23 + g.NextInt(4);
                else { cmd = 22; cmdp = g.NextInt(12); }
                d[b + 6] = (byte)cmd; d[b + 7] = (byte)cmdp;

                if (g.NextInt(100) < 20) { d[b + 8] = (byte)(1 + g.NextInt(15)); d[b + 9] = (byte)(1 + g.NextInt(8)); }
            }
            d[0] = (byte)(1 + g.NextInt(15)); d[2] = (byte)g.NextInt(16); d[4] = 59;
            return d;
        }

        /// «Сгусток»: каждая строка растёт во все стороны с геном 0 (условие 59 всегда ложно), команда 27 (нет действия).
        public static byte[] BlobGenome()
        {
            var d = new byte[Genome.Size];
            for (int r = 0; r < Genome.Rows; r++) { int b = r * Genome.Cols; d[b + 4] = 59; d[b + 6] = 27; }
            return d;
        }

        static void Plant(Simulation sim, short[] hs, int count, int energy, int serial, bool blob)
        {
            int W = hs.Length, step = Math.Max(1, W / count);
            for (int k = 0; k < Math.Min(count, W); k++)
            {
                int x = (k * step + (serial * 5 + k) % step) % W, y = hs[x];
                byte[] g = blob ? BlobGenome() : TameGenome(new Rng(1000L + serial * 7919L + k));
                sim.TryCreateSeed(x, y, energy, new Genome(g));
            }
        }

        static void SetFields(object o, Dictionary<string, object> f)
        {
            foreach (var kv in f)
            {
                FieldInfo fi = o.GetType().GetField(kv.Key);
                if (fi == null) throw new ArgumentException("нет поля " + kv.Key);
                fi.SetValue(o, Convert.ChangeType(kv.Value, fi.FieldType, Inv));
            }
        }

        static void Live(Simulation sim, Dictionary<string, object> f)
        {
            var p = sim.P.Clone();
            SetFields(p, f);
            sim.ApplyLive(p);
        }

        /// События конфигураций с Events: на тиках 4000, 8000, 12000, 16000 (после взятия хеша контрольной точки).
        static void ApplyEvent(Simulation sim, Cfg c, int tick, byte[] g1, byte[] g2)
        {
            if (tick == Ticks / 5)
                Live(sim, new Dictionary<string, object>
                {
                    { "LightMax", 4 }, { "Upkeep", 3 }, { "WaterIncome", 14 }, { "MaxAge", 300 }, { "StabilityMultiplier", 1.2 }, { "WindTravelMin", 50 }
                });
            else if (tick == Ticks * 2 / 5) sim.TryCreateSeed(100, c.H - 5, 500, new Genome((byte[])g1.Clone()));
            else if (tick == Ticks * 3 / 5) sim.Reseed(new Genome((byte[])g2.Clone()));
            else if (tick == Ticks * 4 / 5) Live(sim, new Dictionary<string, object> { { "InvertStability", true }, { "MutationChance", 0.5 } });
        }

        static ulong Mix(ulong h, ulong v) { h = unchecked((h ^ v) * 0x9E3779B97F4A7C15UL); return h ^ (h >> 32); }

        /// Свёртка 8 компонентов FullHash в одно число (формат фиксирован: GoldenTable хранит именно его).
        public static ulong Combine(ulong[] comp)
        {
            ulong h = 14695981039346656037UL;
            for (int k = 0; k < comp.Length; k++) h = Mix(h, comp[k]);
            return h;
        }

        static void AppendTable(StringBuilder tb, string name, ulong[] got)
        {
            tb.Append("            { \"").Append(name).Append("\", new ulong[] { ");
            for (int i = 0; i < got.Length; i++) tb.Append(i > 0 ? ", " : "").Append("0x").Append(got[i].ToString("X16", Inv)).Append("UL");
            tb.AppendLine(" } },");
        }

        static bool One(Cfg c, StepMode mode, int batch, bool generate, ulong[] golden, Action<string, float> progress, Cov cov,
            out ulong[] got, out string detail, out string info)
        {
            detail = null; info = null; got = new ulong[Ticks / Every];
            var p = new SimParams { Width = c.W, Height = c.H, RngSeed = 7, SeedStartY = c.H - 16, InitialSeedsMin = 100, InitialSeedsMax = 120 };
            if (c.P != null) c.P(p);
            short[] hs = Heights(c.Kind, c.W);
            byte[] g1 = RandomGenome(9), g2 = RandomGenome(10);
            bool exact = batch == 1, compare = !generate && golden != null && (exact || c.Tame == 0);
            if (compare && golden.Length != got.Length) { detail = "в GoldenTable " + golden.Length + " значений, ожидается " + got.Length; return false; }
            var comp = new ulong[FullHash.Count];
            int maxCells = 0, maxTrees = 0, maxSeeds = 0, pSleep = 0, pRoots = 0, pRootlets = 0, pMass = 0, pHeight = 0, pRest = 0;
            long pGerm = 0, pUnst = 0, lastExt = 0;
            int serial = 0, cp = 0, sinceCheck = 0;

            var sim = new Simulation(p, new Terrain(c.W, c.H, (short[])hs.Clone(), p.SensorMax), true);
            try
            {
                sim.Mode = mode;
                if (c.Tame > 0) Plant(sim, hs, c.Tame, c.TameEnergy, serial++, c.Blob);
                while (true)
                {
                    int t = sim.Tick;
                    if (t % Every == 0)
                    {
                        if (t > 0)
                        {
                            FullHash.Compute(sim, comp, null);
                            ulong h = Combine(comp);
                            got[cp] = h;
                            if (compare && golden[cp] != h)
                            {
                                detail = "тик " + t + ": хеш 0x" + h.ToString("X16", Inv) + ", в GoldenTable 0x" + golden[cp].ToString("X16", Inv);
                                return false;
                            }
                            cp++;
                        }
                        if (c.Events) ApplyEvent(sim, c, t, g1, g2);
                        if (t >= Ticks) break;
                    }
                    int n = Math.Min(batch, Every - t % Every);
                    sim.StepBatch(n);

                    if (SimChecks.Count != 0) { detail = "SIM_CHECKS: " + SimChecks.Last + " (нарушений " + SimChecks.Count + ") к тику " + sim.Tick; return false; }
                    int cells = sim.CellCount, trees = sim.TreeCount, seeds = sim.SeedCount;
                    if (cells > maxCells) maxCells = cells;
                    if (trees > maxTrees) maxTrees = trees;
                    if (seeds > maxSeeds) maxSeeds = seeds;

                    if (!exact || sim.Tick % 10 == 0)
                    {
                        var pk = sim.Probe();
                        if (pk[0] > pSleep) pSleep = pk[0];
                        if (pk[1] > pRoots) pRoots = pk[1];
                        if (pk[2] > pRootlets) pRootlets = pk[2];
                        if (pk[3] > pMass) pMass = pk[3];
                        if (pk[4] > pHeight) pHeight = pk[4];
                        if (pk[5] > pRest) pRest = pk[5];
                        pGerm += pk[6]; pUnst += pk[7];
                    }

                    if (c.Tame > 0 && sim.Extinctions != lastExt)       // вымирание: пересадить лес
                    {
                        lastExt = sim.Extinctions;
                        Plant(sim, hs, c.Tame, c.TameEnergy, serial++, c.Blob);
                    }

                    sinceCheck += n;
                    if (sinceCheck >= 250)
                    {
                        sinceCheck = 0;
                        string err = NativeChecks.Invariants(sim);
                        if (err != null) { detail = "тик " + sim.Tick + ": инвариант нарушен: " + err; return false; }
                    }
                    if (progress != null && sim.Tick % Every == 0) progress(c.Name, (float)sim.Tick / Ticks);
                }
                info = "max клеток " + maxCells + ", деревьев " + maxTrees + ", Seed " + maxSeeds + "; в конце: вымираний " + sim.Extinctions +
                    ", концов жизни " + sim.EndedTrees + ", облом клеток " + sim.BrokenCells + ", смертей от передачи " + sim.GiveDeaths +
                    "\n             зонд: сон max " + pSleep + ", Root " + pRoots + ", Rootlet " + pRootlets + ", масса " + pMass + ", высота " + pHeight +
                    ", Seed на объекте " + pRest + ", прорастаний " + pGerm + ", неустойчивых (сумма) " + pUnst;
                cov.Ended += sim.EndedTrees; cov.Broken += sim.BrokenCells; cov.Give += sim.GiveDeaths; cov.Ext += sim.Extinctions;
                cov.Germ += pGerm; cov.Unstable += pUnst;
                cov.Sleep = Math.Max(cov.Sleep, pSleep); cov.Roots = Math.Max(cov.Roots, pRoots); cov.Rootlets = Math.Max(cov.Rootlets, pRootlets);
                cov.Mass = Math.Max(cov.Mass, pMass); cov.Height = Math.Max(cov.Height, pHeight); cov.Rest = Math.Max(cov.Rest, pRest);
                return true;
            }
            finally { sim.Dispose(); }
        }

        /// generate = true: хеши не сравниваются, а собираются в table (текст для вставки в GoldenTable.cs).
        public static bool Run(StepMode mode, int batch, bool generate, Action<string, float> progress, out string report, out string table)
        {
            SimChecks.Reset();
            var r = new Rep(); var cov = new Cov(); var tb = new StringBuilder();
            batch = Math.Max(1, batch);
            foreach (var c in Configs())
            {
                var sw = Stopwatch.StartNew();
                ulong[] golden = null;
                if (!generate && !GoldenTable.Data.TryGetValue(c.Name, out golden))
                {
                    r.Ok(false, "«" + c.Name + "»: нет эталона в GoldenTable", "запустите «Regression: GENERATE golden» и вставьте таблицу");
                    continue;
                }
                ulong[] got; string detail, info;
                bool ok = One(c, mode, batch, generate, golden, progress, cov, out got, out detail, out info);
                r.Ok(ok, "«" + c.Name + "», " + mode + " K=" + batch + ", " + Ticks + " тиков (" + (sw.ElapsedMilliseconds / 1000.0).ToString("0.0", Inv) + " с)", detail);
                if (info != null) r.Sb.AppendLine("       info: " + info);
                if (ok && generate) AppendTable(tb, c.Name, got);
            }

            if (batch == 1)
            {
                r.Sb.AppendLine("  покрытие: концов жизни " + cov.Ended + ", облом клеток " + cov.Broken + ", смертей от передачи " + cov.Give +
                    ", вымираний " + cov.Ext + ", сон max " + cov.Sleep + ", Root " + cov.Roots + ", Rootlet " + cov.Rootlets + ", масса " + cov.Mass +
                    ", высота " + cov.Height + ", Seed на объекте " + cov.Rest + ", прорастаний " + cov.Germ + ", неустойчивых (сумма) " + cov.Unstable);
                r.Ok(cov.Ended > 0, "ПОКРЫТИЕ: конец жизни (MaxAge) встречается", "EndedTrees = " + cov.Ended);
                r.Ok(cov.Broken > 0, "ПОКРЫТИЕ: облом встречается", "BrokenCells = " + cov.Broken);
                r.Ok(cov.Give > 0, "ПОКРЫТИЕ: смерть при передаче (overdraw) встречается", "GiveDeaths = " + cov.Give);
                r.Ok(cov.Ext > 0, "ПОКРЫТИЕ: вымирание и повторный посев встречаются", "Extinctions = " + cov.Ext);
                r.Ok(cov.Sleep > 0, "ПОКРЫТИЕ: спящие клетки встречаются", "max = " + cov.Sleep);
                r.Ok(cov.Roots > 0 && cov.Rootlets > 0, "ПОКРЫТИЕ: Root и Rootlet встречаются", "Root " + cov.Roots + ", Rootlet " + cov.Rootlets);
                r.Ok(cov.Rest > 0, "ПОКРЫТИЕ: Seed лежат на объектах", "max = " + cov.Rest);
                r.Ok(cov.Germ > 0, "ПОКРЫТИЕ: Seed прорастают", "прорастаний = " + cov.Germ);
                r.Ok(cov.Unstable > 0, "ПОКРЫТИЕ: встречаются неустойчивые деревья (margin < 0)", "сумма = " + cov.Unstable);
                r.Ok(cov.Mass >= 30 && cov.Height >= 12, "ПОКРЫТИЕ: есть крупные деревья (масса ≥ 30, высота ≥ 12)", "масса " + cov.Mass + ", высота " + cov.Height);
            }
            else r.Sb.AppendLine("  покрытие не проверяется при K > 1 (зонд берёт меньше проб)");

            table = tb.ToString();
            report = "Regression " + mode + " K=" + batch + (generate ? " (GENERATE)" : "") + ", SIM_CHECKS " + (SimChecks.Enabled ? "ВКЛ" : "выкл") + ": " +
                (r.Fails == 0 ? "ВСЁ СОВПАДАЕТ" : r.Fails + " ПРОВАЛОВ") + "\n" + r.Sb;
            return r.Fails == 0;
        }
    }
}
