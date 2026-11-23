using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Nat = DigitalTrees.SimNative;
using Ref = DigitalTrees.SimRef;
using Debug = UnityEngine.Debug;

namespace DigitalTrees.Bench
{
    /// Этап 3: бенчмарк. Меряйте в Player-сборке (Release, не Development Build). В редакторе результаты неточные.
    /// CLI: -batchmode -nographics -dtbench [-dtgenome ИМЯ] [-dtwarm 20000] [-dtsparse 20000] [-dtdense 20000] [-dtstress 300] [-dtrefdense]
    /// -dtstress 0 отключает состояние stress.
    public static class Bench
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static readonly string[] PhaseNames =
            { "pre", "wind", "light", "water", "accrue+transfer", "starve", "conn(4)", "age", "stats(6a)", "break(6b-d)", "seeds(7)", "genomes(8)", "conn(8')", "post" };

        [Serializable] sealed class GenomeFile { public int schema; public string name; public string[] genome; }

        sealed class Setup { public string Name; public Nat.SimParams P; public int Warm, Tame; public byte[] Genome; }
        sealed class Res { public string State, Impl; public int Ticks, Cells, Trees, Seeds; public long Ext; public double Seconds; public ulong[] Comp; }

        public static byte[] LoadGenome(string name, out string err)
        {
            err = null;
            try
            {
                string path = Path.Combine(Application.persistentDataPath, "SavedGenoms", name + ".json");
                var f = JsonUtility.FromJson<GenomeFile>(File.ReadAllText(path));
                if (f == null || f.schema != 2 || f.genome == null || f.genome.Length != 16) { err = "файл не схемы 2 или не 16 строк: " + path; return null; }
                var d = new byte[160];
                for (int r = 0; r < 16; r++)
                {
                    var parts = f.genome[r].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length != 10) { err = "строка " + r + ": не 10 полей"; return null; }
                    for (int c = 0; c < 10; c++)
                    {
                        int v = int.Parse(parts[c], Inv);
                        if (v < 0 || v > Nat.Genome.FieldMax[c]) { err = "строка " + r + ", поле " + c + ": вне диапазона"; return null; }
                        d[r * 10 + c] = (byte)v;
                    }
                }
                return d;
            }
            catch (Exception e) { err = e.Message; return null; }
        }

        /// «Сгусток»: каждая строка растёт во все 4 стороны с геном 0 (условие 59 всегда ложно), команда 27 (нет действия).
        static byte[] BlobGenome()
        {
            var d = new byte[160];
            for (int r = 0; r < 16; r++)
            {
                int b = r * 10;
                d[b] = 0; d[b + 1] = 0; d[b + 2] = 0; d[b + 3] = 0; d[b + 4] = 59; d[b + 5] = 0; d[b + 6] = 27; d[b + 7] = 0; d[b + 8] = 0; d[b + 9] = 0;
            }
            return d;
        }

        static void CopyParams(object src, object dst)
        {
            foreach (var fi in src.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                dst.GetType().GetField(fi.Name).SetValue(dst, fi.GetValue(src));
        }

        static Nat.Simulation BuildNat(Setup st, short[] hs)
        {
            var p = st.P.Clone();
            var sim = new Nat.Simulation(p, new Nat.Terrain(p.Width, p.Height, (short[])hs.Clone(), p.SensorMax), false);
            sim.Mode = Nat.StepMode.Schedule;                                   // разогрев всегда быстрым путём
            if (st.Genome != null) sim.Reseed(new Nat.Genome((byte[])st.Genome.Clone()));
            for (int k = 0; k < st.Tame; k++)
            {
                int x = (int)((long)k * p.Width / st.Tame) % p.Width;
                sim.TryCreateSeed(x, hs[x], 1500, new Nat.Genome(DigitalTrees.LockStep.LockStepNative.TameGenome(new Ref.Rng(1000 + k))));
            }
            for (int done = 0; done < st.Warm; done += 100) sim.StepBatch(Math.Min(100, st.Warm - done));
            return sim;
        }

        static Res MeasureNat(Setup st, short[] hs, string impl, Nat.StepMode mode, int batch, int ticks)
        {
            var sim = BuildNat(st, hs);
            try
            {
                sim.Mode = mode;
                sim.StepBatch(8);                                               // прогрев выбранного пути (JIT)
                var sw = Stopwatch.StartNew();
                for (int done = 0; done < ticks; done += batch) sim.StepBatch(Math.Min(batch, ticks - done));
                sw.Stop();
                var r = new Res { State = st.Name, Impl = impl, Ticks = ticks, Seconds = sw.Elapsed.TotalSeconds,
                    Cells = sim.CellCount, Trees = sim.TreeCount, Seeds = sim.SeedCount, Ext = sim.Extinctions };
                r.Comp = new ulong[Nat.FullHash.Count];
                Nat.FullHash.Compute(sim, r.Comp, null);
                return r;
            }
            finally { sim.Dispose(); }
        }

        static Res MeasureRef(Setup st, short[] hs, int ticks)
        {
            var pr = new Ref.SimParams(); CopyParams(st.P, pr);
            var sim = new Ref.Simulation(pr, new Ref.Terrain(pr.Width, pr.Height, (short[])hs.Clone(), pr.SensorMax), false);
            if (st.Genome != null) sim.Reseed(new Ref.Genome((byte[])st.Genome.Clone()));
            for (int k = 0; k < st.Tame; k++)
            {
                int x = (int)((long)k * pr.Width / st.Tame) % pr.Width;
                sim.TryCreateSeed(x, hs[x], 1500, new Ref.Genome(DigitalTrees.LockStep.LockStepNative.TameGenome(new Ref.Rng(1000 + k))));
            }
            for (int i = 0; i < st.Warm + 8; i++) sim.Step();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < ticks; i++) sim.Step();
            sw.Stop();
            var r = new Res { State = st.Name, Impl = "ref (SimRef, управляемый эталон)", Ticks = ticks, Seconds = sw.Elapsed.TotalSeconds,
                Cells = sim.World.C.Count, Trees = sim.World.Tr.Count, Seeds = sim.World.S.Count, Ext = sim.Extinctions };
            r.Comp = new ulong[Ref.FullHash.Count];
            Ref.FullHash.Compute(sim, r.Comp, null);
            return r;
        }

        static void Breakdown(StringBuilder sb, StringBuilder csv, Setup st, short[] hs, int ticks, Nat.StepMode mode, string label)
        {
            var sim = BuildNat(st, hs);
            try
            {
                sim.Mode = mode; sim.Profile = true; sim.StepBatch(4);
                Array.Clear(sim.PhaseFine, 0, sim.PhaseFine.Length);
                int n = Math.Max(20, ticks / 20);
                for (int i = 0; i < n; i++) sim.StepBatch(1);
                long tot = 0;
                for (int k = 0; k < sim.PhaseFine.Length; k++) tot += sim.PhaseFine[k];
                sb.AppendLine("  фазы, " + label + " (" + n + " тиков; клеток " + sim.CellCount + ", деревьев " + sim.TreeCount + ", Seed " + sim.SeedCount + "):");
                for (int k = 0; k < sim.PhaseFine.Length; k++)
                {
                    double ms = sim.PhaseFine[k] * 1000.0 / Stopwatch.Frequency / n;
                    double share = tot > 0 ? 100.0 * sim.PhaseFine[k] / tot : 0;
                    sb.AppendLine(string.Format(Inv, "    {0,-18} {1,9:0.0000} мс/тик {2,6:0.0}%", PhaseNames[k], ms, share));
                    csv.AppendLine(string.Format(Inv, "phase,{0},{1},{2},{3:0.0000},{4:0.0}", st.Name, label, PhaseNames[k], ms, share));
                }
            }
            finally { sim.Dispose(); }
        }

        public static string Run(string genomeName, int denseWarm, int sparseTicks, int denseTicks, bool refDense)
        {
            return Run(genomeName, denseWarm, sparseTicks, denseTicks, 300, refDense);
        }

        public static string Run(string genomeName, int denseWarm, int sparseTicks, int denseTicks, int stressTicks, bool refDense)
        {
            var sb = new StringBuilder(); var csv = new StringBuilder();
            csv.AppendLine("kind,state,impl,ticks,seconds,ticks_per_s,cells,trees,seeds");
            sb.AppendLine("Bench: " + (Application.isEditor ? "EDITOR (неточно: отключите Burst Safety Checks и Jobs Debugger)" :
                "PLAYER" + (Debug.isDebugBuild ? " (Development Build: неточно)" : "")) +
                ", SIM_CHECKS " + (Nat.SimChecks.Enabled ? "ВКЛ (неточно)" : "выкл") + ", процессоров " + SystemInfo.processorCount);

            var sparse = new Setup
            {
                Name = "sparse", Warm = 300, Tame = 400,
                P = new Nat.SimParams { Width = 1024, Height = 256, RngSeed = 101, TerrainSeed = 12345, InitialSeedsMin = 0, InitialSeedsMax = 0, Upkeep = 2, RootUpkeep = 2, WaterIncome = 20 }
            };
            byte[] g = null; string gerr = null;
            if (!string.IsNullOrEmpty(genomeName)) g = LoadGenome(genomeName, out gerr);
            var dense = new Setup { Name = "dense", Warm = denseWarm, Genome = g, P = new Nat.SimParams { Width = 1024, Height = 256, RngSeed = 202, TerrainSeed = 12345 } };
            if (g != null) { dense.P.InitialSeedsMin = 400; dense.P.InitialSeedsMax = 400; }
            else
            {
                dense.Tame = 1500; dense.Warm = Math.Min(denseWarm, 3000);
                dense.P.InitialSeedsMin = 0; dense.P.InitialSeedsMax = 0; dense.P.Upkeep = 2; dense.P.RootUpkeep = 2; dense.P.WaterIncome = 20;
                sb.AppendLine("ВНИМАНИЕ: геном не загружен (" + (gerr ?? "имя не задано") + "): «dense» это большой лес «ручных» геномов, а не плотное состояние.");
            }
            // stress: потолок по числу клеток. Сгусток растёт без дохода (GrowCost 1 при ростке 4), устойчивость выключена (иначе облом и непрерывное перестроение).
            var stress = new Setup
            {
                Name = "stress", Warm = 600, Genome = BlobGenome(),
                P = new Nat.SimParams
                {
                    Width = 1024, Height = 256, RngSeed = 303, TerrainSeed = 12345, InitialSeedsMin = 30, InitialSeedsMax = 30, SeedStartY = 100,
                    GrowCost = 1, Upkeep = 0, RootUpkeep = 0, MaxAge = 1000000, MutationChance = 0, StabilityEnabled = false
                }
            };

            var states = new List<Setup> { sparse, dense };
            if (stressTicks > 0) states.Add(stress);
            foreach (var st in states)
            {
                short[] hs = (short[])Nat.Terrain.Generate(st.P, Mathf.PerlinNoise).Height.Clone();
                int ticks = st == sparse ? sparseTicks : st == dense ? denseTicks : stressTicks;
                var rows = new List<Res>();
                if (st == sparse || (refDense && st != stress)) rows.Add(MeasureRef(st, hs, ticks));
                rows.Add(MeasureNat(st, hs, "native-direct (управляемо, указатели)", Nat.StepMode.Direct, 1, ticks));
                rows.Add(MeasureNat(st, hs, "native burst Run, K=1", Nat.StepMode.Run, 1, ticks));
                rows.Add(MeasureNat(st, hs, "native burst Schedule, K=1", Nat.StepMode.Schedule, 1, ticks));
                rows.Add(MeasureNat(st, hs, "native burst Schedule, K=100 (режим S)", Nat.StepMode.Schedule, 100, ticks));

                sb.AppendLine("--- состояние «" + st.Name + "»: " + ticks + " тиков, разогрев " + st.Warm + " ---");
                bool same = true;
                foreach (var r in rows)
                {
                    sb.AppendLine(string.Format(Inv, "  {0,-42} {1,9:0.00} тик/с  ({2:0.000} с; клеток {3}, деревьев {4}, Seed {5}, вымираний всего {6})",
                        r.Impl, r.Ticks / r.Seconds, r.Seconds, r.Cells, r.Trees, r.Seeds, r.Ext));
                    csv.AppendLine(string.Format(Inv, "speed,{0},{1},{2},{3:0.0000},{4:0.00},{5},{6},{7}", r.State, r.Impl, r.Ticks, r.Seconds, r.Ticks / r.Seconds, r.Cells, r.Trees, r.Seeds));
                    for (int k = 0; k < r.Comp.Length; k++) if (r.Comp[k] != rows[0].Comp[k]) same = false;
                }
                sb.AppendLine("  итоговые FullHash всех реализаций: " + (same ? "СОВПАДАЮТ" : "РАЗЛИЧАЮТСЯ (ошибка!)"));
                Breakdown(sb, csv, st, hs, ticks, Nat.StepMode.Direct, "direct (управляемо)");
                Breakdown(sb, csv, st, hs, ticks, Nat.StepMode.Schedule, "burst, сериализованная цепочка");
            }
            sb.AppendLine("Время в режиме сериализованной цепочки завышено (Schedule+Complete на каждую фазу, ≈3–4 мкс на джоб); доли фаз приблизительные.");
            string path = Path.Combine(Application.persistentDataPath, "bench_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", Inv) + ".csv");
            File.WriteAllText(path, csv.ToString());
            sb.AppendLine("CSV: " + path);
            return sb.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Auto()
        {
#if !UNITY_EDITOR
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-dtbench") < 0) return;
            int warm = 20000, sp = 20000, de = 20000, stt = 300; string genome = null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-dtgenome") genome = args[i + 1];
                if (args[i] == "-dtwarm") int.TryParse(args[i + 1], out warm);
                if (args[i] == "-dtsparse") int.TryParse(args[i + 1], out sp);
                if (args[i] == "-dtdense") int.TryParse(args[i + 1], out de);
                if (args[i] == "-dtstress") int.TryParse(args[i + 1], out stt);
            }
            Debug.Log(Run(genome, warm, sp, de, stt, Array.IndexOf(args, "-dtrefdense") >= 0));
            Application.Quit();
#endif
        }
    }
}