using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using Nat = DigitalTrees.SimNative;
using Ref = DigitalTrees.SimRef;

namespace DigitalTrees.LockStep
{
    /// Этап 2: lock-step SimNative (a) против замороженного SimRef (b). FullHash после КАЖДОГО тика.
    public static class LockStepNative
    {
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

        interface ILock
        {
            int Tick { get; }
            void StepN(int n);
            void Hash(ulong[] comp, List<ulong>[] elems);
            string Describe(int comp, int idx);
            string Check();
            long[] Counters();                  // клетки, деревья, Seed, вымирания, концы жизни, облом, смерти от передачи
            int[] Probe();                      // зонд покрытия (null у эталона)
            void ApplyLive(Dictionary<string, object> f);
            bool CreateSeed(int x, int y, int e, byte[] g);
            int Reseed(byte[] g);
        }

        static void SetFields(object o, Dictionary<string, object> f)
        {
            foreach (var kv in f)
            {
                var fi = o.GetType().GetField(kv.Key);
                if (fi == null) throw new ArgumentException("нет поля " + kv.Key);
                fi.SetValue(o, Convert.ChangeType(kv.Value, fi.FieldType, Inv));
            }
        }

        static void CopyFields(object src, object dst)
        {
            foreach (var fi in src.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var fd = dst.GetType().GetField(fi.Name);
                if (fd == null || fd.FieldType != fi.FieldType) throw new InvalidOperationException("SimParams разошлись в поле " + fi.Name);
                fd.SetValue(dst, fi.GetValue(src));
            }
        }

        sealed class LockNat : ILock
        {
            readonly Nat.Simulation s;
            public LockNat(Nat.Simulation s, Nat.StepMode mode) { this.s = s; s.Mode = mode; }
            public int Tick { get { return s.Tick; } }
            public void StepN(int n) { s.StepBatch(n); }
            public void Hash(ulong[] comp, List<ulong>[] elems) { Nat.FullHash.Compute(s, comp, elems); }
            public string Describe(int comp, int idx) { return Nat.FullHash.Describe(s, comp, idx); }
            public string Check() { return Nat.NativeChecks.Invariants(s); }
            public long[] Counters() { return new long[] { s.CellCount, s.TreeCount, s.SeedCount, s.Extinctions, s.EndedTrees, s.BrokenCells, s.GiveDeaths }; }
            public int[] Probe() { return s.Probe(); }
            public void ApplyLive(Dictionary<string, object> f) { var p = s.P.Clone(); SetFields(p, f); s.ApplyLive(p); }
            public bool CreateSeed(int x, int y, int e, byte[] g) { return s.TryCreateSeed(x, y, e, new Nat.Genome((byte[])g.Clone())); }
            public int Reseed(byte[] g) { return s.Reseed(new Nat.Genome((byte[])g.Clone())); }
        }

        sealed class LockRef : ILock
        {
            readonly Ref.Simulation s;
            public LockRef(Ref.Simulation s) { this.s = s; }
            public int Tick { get { return s.Tick; } }
            public void StepN(int n) { for (int i = 0; i < n; i++) s.Step(); }
            public void Hash(ulong[] comp, List<ulong>[] elems) { Ref.FullHash.Compute(s, comp, elems); }
            public string Describe(int comp, int idx) { return Ref.FullHash.Describe(s, comp, idx); }
            public string Check() { return null; }
            public long[] Counters()
            {
                var w = s.World;
                return new long[] { w.C.Count, w.Tr.Count, w.S.Count, s.Extinctions, w.EndedTrees, w.BrokenCells, w.GiveDeaths };
            }
            public int[] Probe() { return null; }
            public void ApplyLive(Dictionary<string, object> f) { var p = s.P.Clone(); SetFields(p, f); s.ApplyLive(p); }
            public bool CreateSeed(int x, int y, int e, byte[] g) { return s.TryCreateSeed(x, y, e, new Ref.Genome((byte[])g.Clone())); }
            public int Reseed(byte[] g) { return s.Reseed(new Ref.Genome((byte[])g.Clone())); }
        }

        sealed class LsCfg
        {
            public string Name;
            public int W = 256, H = 96, Kind, Tame, TameEnergy = 1500;
            public bool Perlin, Events, Blob;
            public Action<Ref.SimParams> P;
        }

        sealed class LsCov
        {
            public long Ended, Broken, Give, Ext, Germ, Unstable;
            public int Sleep, Roots, Rootlets, Mass, Height, Rest;
        }

        static List<LsCfg> LsConfigs(bool withPerlin)
        {
            var l = new List<LsCfg>();
            l.Add(new LsCfg { Name = "всё включено" });
            l.Add(new LsCfg { Name = "без устойчивости", P = p => { p.StabilityEnabled = false; p.RngSeed = 11; } });
            l.Add(new LsCfg { Name = "без воды и ветра", Kind = 1, P = p => { p.WaterEnabled = false; p.WindEnabled = false; p.RngSeed = 13; } });
            l.Add(new LsCfg { Name = "RngSeed 12345, MutationChance 0.5", P = p => { p.RngSeed = 12345; p.MutationChance = 0.5; } });
            l.Add(new LsCfg { Name = "плотный старт (до 700 Seed)", Kind = 1, P = p => { p.InitialSeedsMin = 700; p.InitialSeedsMax = 700; p.RngSeed = 21; p.SeedStartY = 40; } });
            l.Add(new LsCfg { Name = "OnlyOneSeed", P = p => { p.OnlyOneSeed = true; p.RngSeed = 5; } });
            l.Add(new LsCfg { Name = "события: ApplyLive, CreateSeed, Reseed, InvertStability", Kind = 1, Events = true, P = p => p.RngSeed = 3 });
            l.Add(new LsCfg
            {
                Name = "короткая жизнь (MaxAge 150, GrowCost 6, StabilityTolerance 2)",
                P = p => { p.MaxAge = 150; p.GrowCost = 6; p.StabilityTolerance = 2; p.SeedLifeMin = 100; p.SeedLifeMax = 200; p.RngSeed = 17; }
            });
            if (withPerlin)
                l.Add(new LsCfg { Name = "рельеф Перлина 1024×256", W = 1024, H = 256, Perlin = true, P = p => { p.RngSeed = 29; p.TerrainSeed = 777; p.SeedStartY = 200; } });

            l.Add(new LsCfg
            {
                Name = "лес (Upkeep 2, WaterIncome 20)", Tame = 120,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20; p.RngSeed = 31; }
            });
            l.Add(new LsCfg
            {
                Name = "лес без воды и ветра", Tame = 120, Kind = 1,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.WaterEnabled = false; p.WindEnabled = false; p.RngSeed = 32; }
            });
            l.Add(new LsCfg
            {
                Name = "лес, жёсткая устойчивость (M 0.7, ветер ×6)", Tame = 120,
                P = p =>
                {
                    p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20;
                    p.StabilityMultiplier = 0.7; p.WindStabilityFactor = 6.0; p.RngSeed = 33;
                }
            });
            l.Add(new LsCfg
            {
                Name = "лес, короткая жизнь (MaxAge 120, MinSeedEnergy 20, мутации 0.5)", Tame = 150, Kind = 1,
                P = p =>
                {
                    p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20;
                    p.MaxAge = 120; p.MinSeedEnergy = 20; p.MutationChance = 0.5; p.GrowCost = 6; p.RngSeed = 34;
                }
            });
            l.Add(new LsCfg
            {
                Name = "лес + события (ApplyLive, CreateSeed, Reseed, InvertStability)", Tame = 120, Events = true,
                P = p => { p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20; p.RngSeed = 35; }
            });
            if (withPerlin)
                l.Add(new LsCfg
                {
                    Name = "лес, рельеф Перлина 1024×256", Tame = 300, W = 1024, H = 256, Perlin = true,
                    P = p =>
                    {
                        p.InitialSeedsMin = 0; p.InitialSeedsMax = 0; p.Upkeep = 2; p.RootUpkeep = 2; p.WaterIncome = 20;
                        p.RngSeed = 36; p.TerrainSeed = 4242; p.SeedStartY = 200;
                    }
                });
            l.Add(new LsCfg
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

        static short[] LsHeights(int kind, int W)
        {
            var h = new short[W];
            for (int x = 0; x < W; x++)
                h[x] = (short)(kind == 0 ? 8 + (x * 37 % 11) / 2 : 6 + Math.Abs(x * 5 % 48 - 24) / 2);
            return h;
        }

        /// «Ручной» геном (как в этапе 1b): случайный, но смещённый к жизнеспособности. Детерминирован по переданному Rng.
        public static byte[] TameGenome(Ref.Rng g)
        {
            var d = new byte[Ref.Genome.Size];
            for (int r = 0; r < Ref.Genome.Rows; r++)
            {
                int b = r * Ref.Genome.Cols;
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

        static bool blobMode;
        static byte[] BlobGenome()
        {
            var d = new byte[160];
            for (int r = 0; r < 16; r++) { int b = r * 10; d[b + 4] = 59; d[b + 6] = 27; }   // растёт во все стороны с геном 0
            return d;
        }

        static string PlantTame(ILock a, ILock b, short[] hs, int count, int energy, int serial)
        {
            int W = hs.Length, step = Math.Max(1, W / count);
            for (int k = 0; k < Math.Min(count, W); k++)
            {
                int x = (k * step + (serial * 5 + k) % step) % W, y = hs[x];
                byte[] g = blobMode ? BlobGenome() : TameGenome(new Ref.Rng(1000L + serial * 7919L + k));
                bool ra = a.CreateSeed(x, y, energy, g), rb = b.CreateSeed(x, y, energy, g);
                if (ra != rb) return "CreateSeed(" + x + "," + y + ") вернул " + ra + " и " + rb;
            }
            return null;
        }

        public static bool Run(Func<float, float, float> perlin, int ticks, Nat.StepMode mode, int batch, Action<string, float> onProgress, out string report)
        {
            var r = new Rep(); var cov = new LsCov();
            foreach (var c in LsConfigs(perlin != null))
            {
                var sw = Stopwatch.StartNew();
                string detail, info;
                bool ok = One(c, ticks, perlin, mode, batch, onProgress, cov, out detail, out info);
                r.Ok(ok, "lock-step Native↔Ref " + mode + " K=" + batch + " «" + c.Name + "», " + ticks + " тиков (" + (sw.ElapsedMilliseconds / 1000.0).ToString("0.0", Inv) + " с)", detail);
                if (info != null) r.Sb.AppendLine("       info: " + info);
            }
            r.Sb.AppendLine("  покрытие: концов жизни " + cov.Ended + ", облом клеток " + cov.Broken + ", смертей от передачи " + cov.Give +
                ", вымираний " + cov.Ext + ", сон max " + cov.Sleep + ", Root " + cov.Roots + ", Rootlet " + cov.Rootlets + ", масса " + cov.Mass +
                ", высота " + cov.Height + ", Seed на объекте " + cov.Rest + ", прорастаний " + cov.Germ + ", неустойчивых (сумма) " + cov.Unstable);
            r.Ok(cov.Ended > 0 && cov.Broken > 0 && cov.Give > 0 && cov.Ext > 0 && cov.Sleep > 0 && cov.Roots > 0 && cov.Rootlets > 0 &&
                 cov.Rest > 0 && cov.Germ > 0 && cov.Unstable > 0 && cov.Mass >= 30 && cov.Height >= 12, "ПОКРЫТИЕ достаточное (те же пороги, что в этапе 1b)");
            report = "LockStep SimNative ↔ SimRef, " + mode + " K=" + batch + ", SIM_CHECKS " + (Nat.SimChecks.Enabled ? "ВКЛ" : "выкл") + ", " + ticks + " тиков: " + (r.Fails == 0 ? "ВСЕ КОНФИГУРАЦИИ СОВПАДАЮТ" : r.Fails + " ПРОВАЛОВ") + "\n" + r.Sb;
            return r.Fails == 0;
        }

        static bool One(LsCfg c, int ticks, Func<float, float, float> perlin, Nat.StepMode mode, int batch, Action<string, float> progress, LsCov cov, out string detail, out string info)
        {
            detail = null; info = null;
            blobMode = c.Blob;
            var pRef = new Ref.SimParams { Width = c.W, Height = c.H, RngSeed = 7, SeedStartY = c.H - 16, InitialSeedsMin = 100, InitialSeedsMax = 120 };
            if (c.P != null) c.P(pRef);
            var pNat = new Nat.SimParams();
            CopyFields(pRef, pNat);

            short[] hs = c.Perlin ? (short[])Ref.Terrain.Generate(pRef, perlin).Height.Clone() : LsHeights(c.Kind, c.W);

            var natSim = new Nat.Simulation(pNat, new Nat.Terrain(c.W, c.H, (short[])hs.Clone(), pNat.SensorMax), true);
            try
            {
                ILock a = new LockNat(natSim, mode);
                ILock b = new LockRef(new Ref.Simulation(pRef, new Ref.Terrain(c.W, c.H, (short[])hs.Clone(), pRef.SensorMax), true));

                var ca = new ulong[Nat.FullHash.Count]; var cb = new ulong[Nat.FullHash.Count];
                byte[] g1 = Ref.Genome.Random(new Ref.Rng(9)).D, g2 = Ref.Genome.Random(new Ref.Rng(10)).D;
                int maxCells = 0, maxTrees = 0, maxSeeds = 0, serial = 0, step = Math.Max(1, batch), sinceCheck = 0;
                int pSleep = 0, pRoots = 0, pRootlets = 0, pMass = 0, pHeight = 0, pRest = 0;
                long pGerm = 0, pUnst = 0, lastExt = 0;
                bool ev1 = false, ev2 = false, ev3 = false, ev4 = false;

                if (c.Tame > 0)
                {
                    string e0 = PlantTame(a, b, hs, c.Tame, c.TameEnergy, serial++);
                    if (e0 != null) { detail = "посадка леса: " + e0; return false; }
                }

                for (int i = 0; i < ticks; i += step)
                {
                    int n = Math.Min(step, ticks - i);
                    if (c.Events)
                    {
                        string ev = null;
                        if (!ev1 && i >= ticks / 5)
                        {
                            ev1 = true;
                            var f = new Dictionary<string, object>
                            {
                                { "LightMax", 4 }, { "Upkeep", 3 }, { "WaterIncome", 14 }, { "MaxAge", 300 }, { "StabilityMultiplier", 1.2 }, { "WindTravelMin", 50 }
                            };
                            a.ApplyLive(f); b.ApplyLive(f);
                        }
                        else if (!ev2 && i >= ticks * 2 / 5)
                        {
                            ev2 = true;
                            bool ra = a.CreateSeed(100, c.H - 5, 500, g1), rb = b.CreateSeed(100, c.H - 5, 500, g1);
                            if (ra != rb) ev = "CreateSeed вернул " + ra + " и " + rb;
                        }
                        else if (!ev3 && i >= ticks * 3 / 5)
                        {
                            ev3 = true;
                            int ra = a.Reseed(g2), rb = b.Reseed(g2);
                            if (ra != rb) ev = "Reseed создал " + ra + " и " + rb + " Seed";
                        }
                        else if (!ev4 && i >= ticks * 4 / 5)
                        {
                            ev4 = true;
                            var f = new Dictionary<string, object> { { "InvertStability", true }, { "MutationChance", 0.5 } };
                            a.ApplyLive(f); b.ApplyLive(f);
                        }
                        if (ev != null) { detail = "тик " + a.Tick + ": " + ev + " (Native / Ref)"; return false; }
                    }

                    a.StepN(n); b.StepN(n);
                    if (Nat.SimChecks.Count != 0) { detail = "SIM_CHECKS: " + Nat.SimChecks.Last + " (нарушений " + Nat.SimChecks.Count + ") к тику " + a.Tick; return false; }
                    a.Hash(ca, null); b.Hash(cb, null);
                    for (int k = 0; k < Nat.FullHash.Count; k++)
                        if (ca[k] != cb[k]) { detail = Diverge(a, b, k); return false; }

                    var cnt = a.Counters();
                    if (cnt[0] > maxCells) maxCells = (int)cnt[0];
                    if (cnt[1] > maxTrees) maxTrees = (int)cnt[1];
                    if (cnt[2] > maxSeeds) maxSeeds = (int)cnt[2];

                    var pk = a.Probe();
                    if (pk[0] > pSleep) pSleep = pk[0];
                    if (pk[1] > pRoots) pRoots = pk[1];
                    if (pk[2] > pRootlets) pRootlets = pk[2];
                    if (pk[3] > pMass) pMass = pk[3];
                    if (pk[4] > pHeight) pHeight = pk[4];
                    if (pk[5] > pRest) pRest = pk[5];
                    pGerm += pk[6]; pUnst += pk[7];

                    if (c.Tame > 0 && cnt[3] != lastExt)
                    {
                        lastExt = cnt[3];
                        string e1 = PlantTame(a, b, hs, c.Tame, c.TameEnergy, serial++);
                        if (e1 != null) { detail = "тик " + a.Tick + ", пересадка леса: " + e1; return false; }
                    }

                    sinceCheck += n;
                    if (sinceCheck >= 250)
                    {
                        sinceCheck = 0;
                        string err = a.Check();
                        if (err != null) { detail = "тик " + a.Tick + ": инвариант Native нарушен: " + err; return false; }
                    }
                    if (progress != null && i / 100 != (i + n) / 100) progress(c.Name, (float)i / ticks);
                }
                var fin = a.Counters();
                info = "max клеток " + maxCells + ", деревьев " + maxTrees + ", Seed " + maxSeeds + "; в конце: вымираний " + fin[3] + ", концов жизни " + fin[4] +
                    ", облом клеток " + fin[5] + ", смертей от передачи " + fin[6] +
                    "\n             зонд: сон max " + pSleep + ", Root " + pRoots + ", Rootlet " + pRootlets + ", масса " + pMass + ", высота " + pHeight +
                    ", Seed на объекте " + pRest + ", прорастаний " + pGerm + ", неустойчивых (сумма) " + pUnst;
                cov.Ended += fin[4]; cov.Broken += fin[5]; cov.Give += fin[6]; cov.Ext += fin[3]; cov.Germ += pGerm; cov.Unstable += pUnst;
                cov.Sleep = Math.Max(cov.Sleep, pSleep); cov.Roots = Math.Max(cov.Roots, pRoots); cov.Rootlets = Math.Max(cov.Rootlets, pRootlets);
                cov.Mass = Math.Max(cov.Mass, pMass); cov.Height = Math.Max(cov.Height, pHeight); cov.Rest = Math.Max(cov.Rest, pRest);
                return true;
            }
            finally { natSim.Dispose(); }
        }

        static string Diverge(ILock a, ILock b, int k)
        {
            var ca = new ulong[Nat.FullHash.Count]; var cb = new ulong[Nat.FullHash.Count];
            var ea = new List<ulong>[Nat.FullHash.Count]; var eb = new List<ulong>[Nat.FullHash.Count];
            a.Hash(ca, ea); b.Hash(cb, eb);
            List<ulong> la = ea[k], lb = eb[k];
            int n = Math.Min(la.Count, lb.Count), idx = -1;
            for (int j = 0; j < n; j++) if (la[j] != lb[j]) { idx = j; break; }
            if (idx < 0 && la.Count != lb.Count) idx = n;
            var sb = new StringBuilder();
            sb.Append("первое расхождение: тик ").Append(a.Tick).Append(", компонент ").Append(Nat.FullHash.Names[k]);
            sb.Append(" (элементов ").Append(la.Count).Append(" и ").Append(lb.Count).Append(')');
            var others = new StringBuilder();
            for (int j = 0; j < Nat.FullHash.Count; j++) if (j != k && ca[j] != cb[j]) others.Append(others.Length > 0 ? ", " : "").Append(Nat.FullHash.Names[j]);
            if (others.Length > 0) sb.Append("; тоже различаются: ").Append(others);
            if (idx >= 0)
            {
                sb.Append("\n       первый индекс ").Append(idx);
                sb.Append("\n       Native: ").Append(a.Describe(k, idx));
                sb.Append("\n       Ref:    ").Append(b.Describe(k, idx));
            }
            return sb.ToString();
        }
    }
}