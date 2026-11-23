using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace DigitalTrees.SimNative
{
    /// Порядок тика (§18) на SimData. Освобождать через Dispose (утечки native-памяти недопустимы).
    public sealed unsafe class Simulation : IDisposable
    {
        public SimData* D;
        readonly Arena arena;
        readonly SimParams p;
        public readonly Terrain T;
        public bool Profile;
        public readonly long[] PhaseTicks = new long[8];
        public readonly long[] PhaseFine = new long[TickOps.PhaseCount];   // микро-фазы (14), для бенчмарка
        public StepMode Mode = StepMode.Direct;
        int chunksCounted;
        static readonly FieldInfo[] LiveFields = BuildLiveFields();

        public SimParams P { get { return p; } }
        public int Tick { get { Guard(); return D->Tick; } }
        public long Extinctions { get { Guard(); return D->Extinctions; } }
        public long EndedTrees { get { Guard(); return D->EndedTrees; } }
        public long BrokenCells { get { Guard(); return D->BrokenCells; } }
        public long GiveDeaths { get { Guard(); return D->GiveDeaths; } }
        public int CellCount { get { Guard(); return D->C.Count; } }
        public int TreeCount { get { Guard(); return D->Tr.Count; } }
        public int SeedCount { get { Guard(); return D->S.Count; } }
        public long NativeBytes { get { return arena.Bytes; } }
        public int GenomeLive { get { return D->G.N[2]; } }
        public int GenomeChunks { get { return D->G.N[3]; } }
        public int GenomeEventsLost { get { return D->G.N[5]; } }

        public Simulation(SimParams p, Func<float, float, float> perlin) : this(p.Clone(), Terrain.Generate(p, perlin), true) { }

        /// Принимает владение p. autoSeed = false даёт пустой мир.
        public Simulation(SimParams p, Terrain t, bool autoSeed)
        {
            this.p = p; T = t;
            arena = new Arena();
            int W = t.W, H = t.H, cap = checked(W * H);

            D = (SimData*)arena.New<SimData>(1, true).P;
            ref SimData d = ref *D;
            d.W = W; d.H = H; d.SensorMax = t.SensorMax; d.P = Prm.From(p); d.R = new Rng(p.RngSeed);
            d.DeathWindow = 200; d.DeltaTick = -1;

            ref CellStore C = ref d.C;
            C.TreeId = arena.New<int>(cap, false); C.Energy = arena.New<int>(cap, false); C.Income = arena.New<int>(cap, false);
            C.BirthTick = arena.New<int>(cap, false); C.Prev = arena.New<int>(cap, false); C.Next = arena.New<int>(cap, false);
            C.Visit = arena.New<int>(cap, false); C.PosInRow = arena.New<int>(cap, false); C.EStart = arena.New<int>(cap, false);
            C.Gene = arena.New<byte>(cap, false); C.IsBud = arena.New<byte>(cap, false); C.IsRoot = arena.New<byte>(cap, false);
            C.Anch = arena.New<byte>(cap, false); C.Full = arena.New<byte>(cap, false); C.Sleep = arena.New<ushort>(cap, false);
            C.X = arena.New<short>(cap, false); C.Y = arena.New<short>(cap, false); C.LightIn = arena.New<short>(cap, false);
            C.Alive = arena.New<bool>(cap, false);
            C.Rows = arena.New<int>(cap, false); C.RowCount = arena.New<int>(H, true); C.FreeStk = arena.New<int>(cap, false);
            C.N = arena.New<int>(8, true).P; C.N[2] = int.MaxValue; C.N[3] = -1; C.N[5] = W;

            ref TreeStore Tr = ref d.Tr;
            Tr.Alive = arena.New<bool>(cap, false); Tr.Dirty = arena.New<bool>(cap, false);
            Tr.GenId = arena.New<int>(cap, false); Tr.Age = arena.New<int>(cap, false); Tr.Y0 = arena.New<int>(cap, false);
            Tr.Head = arena.New<int>(cap, false); Tr.Cells = arena.New<int>(cap, false); Tr.Mass = arena.New<int>(cap, false);
            Tr.Height = arena.New<int>(cap, false); Tr.X0 = arena.New<int>(cap, false); Tr.Supply = arena.New<int>(cap, false);
            Tr.Water = arena.New<int>(cap, false); Tr.Demand = arena.New<int>(cap, false); Tr.SumDx = arena.New<int>(cap, false);
            Tr.LoadN = arena.New<int>(cap, false); Tr.SupMin = arena.New<int>(cap, false); Tr.SupMax = arena.New<int>(cap, false);
            Tr.FreeStk = arena.New<int>(cap, false); Tr.Energy = arena.New<long>(cap, false);
            Tr.Com = arena.New<double>(cap, false); Tr.Lean = arena.New<double>(cap, false); Tr.Margin = arena.New<double>(cap, false);
            Tr.N = arena.New<int>(4, true).P;

            ref SeedStore S = ref d.S;
            S.Alive = arena.New<bool>(cap, false); S.X = arena.New<short>(cap, false); S.Y = arena.New<short>(cap, false);
            S.Energy = arena.New<int>(cap, false); S.Life = arena.New<int>(cap, false); S.Moved = arena.New<int>(cap, false);
            S.RestAt = arena.New<int>(cap, false); S.GenId = arena.New<int>(cap, false); S.FreeStk = arena.New<int>(cap, false);
            S.N = arena.New<int>(4, true).P;

            ref GenomeTable G = ref d.G;
            int chunkCap = (int)((2L * cap + GenomeTable.ChunkSize) / GenomeTable.ChunkSize + 2);
            G.ChunkCap = chunkCap;
            G.Chunks = (GenomeRec**)arena.New<IntPtr>(chunkCap, true).P;
            G.FreeIds = arena.New<int>((long)chunkCap * GenomeTable.ChunkSize, false);
            G.Ev = arena.New<int>((long)GenomeTable.EvStride * GenomeTable.EvCap, false);
            G.N = arena.New<int>(8, true).P;

            d.CellAt = arena.New<int>(cap, false);
            for (int i = 0; i < cap; i++) d.CellAt[i] = -1;
            d.ColCount = arena.New<int>(W, true); d.SeedStart = arena.New<int>(H + 1, true); d.SeedFill = arena.New<int>(H, true);
            d.SeedOrder = arena.New<int>(cap, false); d.DirtyList = arena.New<int>(cap, false); d.Stack = arena.New<int>(cap, false);
            d.Scratch = arena.New<int>(W, false); d.Affected = arena.New<int>(cap, false);
            d.XferDelta = arena.New<int>(cap, true); d.XferDying = arena.New<int>(cap, false); d.XferTouched = arena.New<int>(5L * cap, false);
            d.LightL = arena.New<int>(W, true); d.LightY = arena.New<int>(W, true); d.LightStamp = arena.New<int>(W, true);
            d.WaterRate = arena.New<int>(H, true); d.WaterRateCrowded = arena.New<int>(H, true); d.WaterQ = arena.New<int>(H, true);
            d.BrokenRingC = arena.New<int>(100, true); d.BrokenRingT = arena.New<int>(100, true);
            d.DeathHeat = arena.New<float>(cap, true); d.DeathTick = arena.New<int>(cap, true);
            d.Height = arena.New<short>(W, false); d.DistLeft = arena.New<byte>(cap, false); d.DistRight = arena.New<byte>(cap, false);
            d.CondKind = arena.New<byte>(64, true); d.CondOp = arena.New<byte>(64, true);
            d.ToMask = arena.New<int>(16, true); d.FieldMax = arena.New<int>(10, true);

            for (int x = 0; x < W; x++) d.Height[x] = t.Height[x];
            fixed (byte* a = t.DistLeft) UnsafeUtility.MemCpy(d.DistLeft.P, a, (long)cap);
            fixed (byte* a = t.DistRight) UnsafeUtility.MemCpy(d.DistRight.P, a, (long)cap);
            for (int i = 0; i < 64; i++) { d.CondKind[i] = (byte)CondTables.KindOf(i); d.CondOp[i] = (byte)CondTables.OpOf(i); }
            for (int i = 0; i < 16; i++) d.ToMask[i] = Genome.ToMask[i];
            for (int i = 0; i < 10; i++) d.FieldMax[i] = Genome.FieldMax[i];

            WorldOps.RebuildWaterTables(D);
            WorldOps.InitWind(D);
            if (autoSeed) WorldOps.SeedInitial(D);
            SyncMem();
        }

        public void Dispose()
        {
            if (D == null) return;
            SyncMem();
            ref GenomeTable G = ref D->G;
            for (int i = 0; i < G.ChunkCap; i++)
                if (G.Chunks[i] != null) UnsafeUtility.Free(G.Chunks[i], Allocator.Persistent);
            long bytes = (long)GenomeTable.ChunkSize * sizeof(GenomeRec);
            Mem.Blocks -= chunksCounted; Mem.Bytes -= chunksCounted * bytes; chunksCounted = 0;
            arena.Dispose();
            D = null;
        }

        /// Чанки геномов могут создаваться внутри джобов: учёт в Mem обновляется на главном потоке после каждой пачки.
        void SyncMem()
        {
            int c = D->G.N[3];
            if (c == chunksCounted) return;
            long bytes = (long)GenomeTable.ChunkSize * sizeof(GenomeRec);
            Mem.Blocks += c - chunksCounted; Mem.Bytes += (c - chunksCounted) * bytes;
            chunksCounted = c;
        }

        /// Копирует в активные параметры только поля Л; native-копия и таблицы воды обновляются.
        public void ApplyLive(SimParams src)
        {
            for (int i = 0; i < LiveFields.Length; i++) LiveFields[i].SetValue(p, LiveFields[i].GetValue(src));
            D->P = Prm.From(p);
            WorldOps.RebuildWaterTables(D);
        }

        static FieldInfo[] BuildLiveFields()
        {
            var list = new List<FieldInfo>();
            foreach (var f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var a = (ParamAttribute)Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                if (a != null && a.Live) list.Add(f);
            }
            return list.ToArray();
        }

        public void Step() { StepBatch(1); }

        /// n полных тиков. Direct: управляемо; Run: джоб на вызывающем потоке; Schedule: джоб на воркере (Complete внутри).
        /// При Profile тики идут сериализованной цепочкой микро-фаз (медленнее): общее время завышено, доли фаз точные.
        public void StepBatch(int n)
        {
            if (n <= 0) return;
            SimData* w = D;
            if (Profile) { for (int k = 0; k < n; k++) StepProfiled(); }
            else if (Mode == StepMode.Direct) TickOps.Run(w, n);
            else
            {
                var job = new TickJob { S = w, Ticks = n };
                if (Mode == StepMode.Run) job.Run(); else job.Schedule().Complete();
            }
            SyncMem();
        }

        void StepProfiled()
        {
            SimData* w = D;
            for (int id = 0; id < TickOps.PhaseCount; id++)
            {
                long t0 = Stopwatch.GetTimestamp();
                if (Mode == StepMode.Direct) TickOps.Phase(w, id);
                else
                {
                    var j = new PhaseJob { S = w, Id = id };
                    if (Mode == StepMode.Run) j.Run(); else j.Schedule().Complete();
                }
                long dt = Stopwatch.GetTimestamp() - t0;
                PhaseFine[id] += dt;
                int c = TickOps.Coarse[id];
                if (c >= 0) PhaseTicks[c] += dt;
            }
        }

        public bool TryCreateSeed(int x, int y, int energy, Genome g)
        {
            SimData* w = D;
            if (x < 0 || x >= w->W || y < 0 || y >= w->H || y < w->Height[x] || w->CellAt[y * w->W + x] != -1) return false;
            WorldOps.AddSeed(w, x, y, energy, GenomeOps.AddBytes(w, g.D));
            SyncMem();
            return true;
        }

        public int Reseed(Genome src) { int n = WorldOps.Reseed(D, GenomeOps.AddBytes(D, src.D)); SyncMem(); return n; }

        /// Очередь событий геномов (newId, parentId или −1) для слоя цвета; очищает очередь.
         /// Очередь событий геномов (по 5 int: id, parentId или −1, same, хеш lo, хеш hi); очищает очередь. lost: накопленное число потерянных событий.
        public int DrainGenomeEvents(List<int> rec, out int lost)
        {
            Guard(); ref GenomeTable G = ref D->G;
            int n = G.N[4], m = n * GenomeTable.EvStride;
            for (int i = 0; i < m; i++) rec.Add(G.Ev[i]);
            G.N[4] = 0; lost = G.N[5];
            return n;
        }

        /// Зонд покрытия для тестов: спящие, Root, Rootlet, макс. масса, макс. высота, Seed на объекте, свежие деревья, неустойчивые.
        public int[] Probe()
        {
            SimData* w = D; ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref SeedStore S = ref w->S;
            int sleep = 0, roots = 0, rootlets = 0, mass = 0, hgt = 0, rest = 0, germ = 0, unst = 0;
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                if (C.Sleep[i] > 0) sleep++;
                if (C.IsRoot[i] != 0) { if (C.IsBud[i] != 0) rootlets++; else roots++; }
            }
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t]) continue;
                if (Tr.Mass[t] > mass) mass = Tr.Mass[t];
                if (Tr.Height[t] > hgt) hgt = Tr.Height[t];
                if (Tr.Age[t] == 0) germ++;
                if (Tr.Margin[t] < 0) unst++;
            }
            for (int si = 0; si < S.High; si++) if (S.Alive[si] && S.RestAt[si] >= 0) rest++;
            return new[] { sleep, roots, rootlets, mass, hgt, rest, germ, unst };
        }

                // ---------- этап 4: асинхронный конвейер и снимки ----------

        bool busy, guardWarned;
        public int W { get { return T.W; } }
        public int H { get { return T.H; } }
        public bool Busy { get { return busy; } }
        public void SetBusy(bool b) { busy = b; }
        public void EndAsync() { busy = false; SyncMem(); }

        /// Ставит TickJob на n тиков после dep. До EndAsync главный поток не читает и не пишет SimData.
        public JobHandle ScheduleTicks(int n, JobHandle dep)
        {
            busy = true;
            return new TickJob { S = D, Ticks = n }.Schedule(dep);
        }

        /// Ловит чтение SimData, пока джобы работают (гонка). Только в редакторе или при SIM_CHECKS.
        [Conditional("UNITY_EDITOR"), Conditional("SIM_CHECKS")]
        void Guard()
        {
            if (!busy || guardWarned) return;
            guardWarned = true;
            UnityEngine.Debug.LogError("SimData читается, пока джобы выполняются. Читайте снимки runner.Stats / runner.Insp.\n" + Environment.StackTrace);
        }

        public CellKind KindAt(int x, int y, out int index)
        {
            Guard();
            index = -1; SimData* w = D;
            if (x < 0 || x >= w->W || y < 0 || y >= w->H) return CellKind.Ground;
            int c = w->CellAt[y * w->W + x];
            if (c >= 0) { index = c; return w->C.IsBud[c] != 0 ? CellKind.Bud : CellKind.Tree; }
            if (y < w->Height[x]) return CellKind.Ground;
            if (c == -1) return CellKind.Empty;
            index = -2 - c;
            return CellKind.Seed;
        }

        /// Снимок клетки для инспектора. followSeed >= 0 и тот же геном: следовать за семенем.
        public void Inspect(InspectSnapshot s, int x, int y, int followSeed, int followGenome)
        {
            Guard();
            SimData* w = D; ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr; ref SeedStore S = ref w->S;
            int idx; CellKind kind;
            if (followSeed >= 0 && followSeed < S.High && S.Alive[followSeed] && S.GenId[followSeed] == followGenome)
            { idx = followSeed; kind = CellKind.Seed; x = S.X[idx]; y = S.Y[idx]; }
            else kind = KindAt(x, y, out idx);
            s.Kind = kind; s.Index = idx; s.X = x; s.Y = y; s.Tick = w->Tick;
            s.HasGenome = false; s.GenomeId = -1; s.HasSupport = false;
            int gid = -1;
            switch (kind)
            {
                case CellKind.Tree:
                case CellKind.Bud:
                {
                    int t = C.TreeId[idx]; gid = Tr.GenId[t];
                    s.TreeId = t; s.IsBud = C.IsBud[idx] != 0; s.IsRoot = C.IsRoot[idx] != 0; s.Gene = C.Gene[idx];
                    s.Energy = C.Energy[idx]; s.Income = C.Income[idx]; s.Sleep = C.Sleep[idx]; s.CellH = y - Tr.Y0[t] + 1;
                    s.Age = Tr.Age[t]; s.Mass = Tr.Mass[t]; s.TreeHeight = Tr.Height[t]; s.TreeEnergy = Tr.Energy[t];
                    s.Supply = Tr.Supply[t]; s.Demand = Tr.Demand[t]; s.SupMin = Tr.SupMin[t]; s.SupMax = Tr.SupMax[t];
                    s.Com = Tr.Com[t]; s.ComW = Tr.Com[t] + StabilitySystem.WindShift(w, t); s.Margin = Tr.Margin[t]; s.Y0 = Tr.Y0[t];
                    s.HasSupport = w->P.StabilityEnabled && Tr.SupMax[t] >= Tr.SupMin[t];
                    break;
                }
                case CellKind.Seed:
                    gid = S.GenId[idx]; s.SeedEnergy = S.Energy[idx]; s.SeedLife = S.Life[idx];
                    break;
                case CellKind.Ground:
                    if (x >= 0 && x < w->W) { s.GroundHeight = w->Height[x]; s.Slope = T.Slope(x); }
                    if (y >= 0 && y < w->H) { s.WaterQ = w->WaterQ[y]; s.WaterRate = w->WaterRate[y]; s.WaterRateCrowded = w->WaterRateCrowded[y]; }
                    break;
            }
            if (gid >= 0)
            {
                s.GenomeId = gid; s.HasGenome = true;
                GenomeRec* r = w->G.Rec(gid);
                for (int i = 0; i < 160; i++) s.GenomeBytes[i] = r->D[i];
            }
        }

        /// Режимы просмотра: снимок энергий для «Δ энергии» и окно карты смертей (только данные отображения).
        public void SetTracking(bool delta, int deathWindow)
        {
            Guard(); SimData* w = D;
            if (delta && !w->TrackDelta) { WorldOps.SnapshotEnergy(w); w->DeltaTick = -1; }
            w->TrackDelta = delta; w->DeathWindow = deathWindow;
        }

        public float MeanEnergy()
        {
            Guard(); ref CellStore C = ref D->C;
            double s = 0; int n = 0;
            for (int i = 0; i < C.High; i++) if (C.Alive[i]) { s += C.Energy[i]; n++; }
            return n > 0 ? (float)(s / n) : 1f;
        }
    }
}