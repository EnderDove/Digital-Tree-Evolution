using System;

namespace DigitalTrees.Sim
{
    /// Примитивы над сеткой, клетками, деревьями, Seed (бывший World). Каждый Seed и дерево владеют +1 к refcount генома.
    public static unsafe class WorldOps
    {
        // ---------- деревья ----------
        public static int AllocTree(SimData* w, int genId, int y0, int x0 = -1)
        {
            GenomeOps.Ref(w, genId);
            return w->Tr.Alloc(genId, y0, x0);
        }

        static void FreeTree(SimData* w, int t)
        {
            GenomeOps.Unref(w, w->Tr.GenId[t]);
            w->Tr.Release(t);
        }

        // ---------- клетки ----------
        public static int AddCell(SimData* w, int tree, int gene, bool bud, int energy, int x, int y)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr;
            int ci = C.Alloc();
            C.TreeId[ci] = tree; C.Gene[ci] = (byte)gene; C.IsBud[ci] = (byte)(bud ? 1 : 0);
            C.Energy[ci] = energy; C.Sleep[ci] = 0; C.X[ci] = (short)x; C.Y[ci] = (short)y;
            C.Alive[ci] = true; C.Income[ci] = 0; C.BirthTick[ci] = w->Tick;
            C.EStart[ci] = energy; C.LightIn[ci] = 0; C.Visit[ci] = 0;
            bool root = y < w->Height[x];
            C.IsRoot[ci] = (byte)(root ? 1 : 0);
            C.Anch[ci] = (byte)(ConnectivitySystem.Anchored(w, x, y) ? 1 : 0);
            C.Full[ci] = 0;
            w->CellAt[y * w->W + x] = ci; C.RowAdd(ci, y);
            if (!root) w->ColCount[x]++;
            if (Tr.X0[tree] < 0) Tr.X0[tree] = x;
            int h = Tr.Head[tree];
            C.Prev[ci] = -1; C.Next[ci] = h;
            if (h >= 0) C.Prev[h] = ci;
            Tr.Head[tree] = ci; Tr.Cells[tree]++;
            return ci;
        }

        public static void MoveCell(SimData* w, int ci, int from, int to)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr;
            int p = C.Prev[ci], n = C.Next[ci];
            if (p >= 0) C.Next[p] = n; else Tr.Head[from] = n;
            if (n >= 0) C.Prev[n] = p;
            Tr.Cells[from]--;
            int h = Tr.Head[to];
            C.Prev[ci] = -1; C.Next[ci] = h;
            if (h >= 0) C.Prev[h] = ci;
            Tr.Head[to] = ci; Tr.Cells[to]++;
            C.TreeId[ci] = to;
        }

        /// death = true: карта смертей; false: Detach, конец жизни, распад в Seed.
        public static void RemoveCell(SimData* w, int ci, bool death = true)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr;
            int x = C.X[ci], y = C.Y[ci], t = C.TreeId[ci];
            if (death) NoteDeath(w, x, y);
            w->CellAt[y * w->W + x] = -1; C.RowRemove(ci, y);
            if (C.IsRoot[ci] == 0) w->ColCount[x]--;
            int p = C.Prev[ci], n = C.Next[ci];
            if (p >= 0) C.Next[p] = n; else Tr.Head[t] = n;
            if (n >= 0) C.Prev[n] = p;
            C.Alive[ci] = false; C.Release(ci);
            if (--Tr.Cells[t] == 0) FreeTree(w, t);
            else if (!w->NoDirty) MarkDirty(w, t);
        }

        static void NoteDeath(SimData* w, int x, int y)
        {
            int p = y * w->W + x;
            float h = w->DeathHeat[p];
            if (h > 0f)
            {
                int d = w->Tick - w->DeathTick[p];
                if (d > 0) h *= (float)Math.Exp(-d / (double)Math.Max(1, w->DeathWindow));
            }
            w->DeathHeat[p] = h + 1f; w->DeathTick[p] = w->Tick;
        }

        public static void SnapshotEnergy(SimData* w)
        {
            ref CellStore c = ref w->C; int n = c.High;
            for (int i = 0; i < n; i++) if (c.Alive[i]) c.EStart[i] = c.Energy[i];
        }

        static void MarkDirty(SimData* w, int t)
        {
            if (w->Tr.Dirty[t]) return;
            w->Tr.Dirty[t] = true;
            w->DirtyList[w->DirtyN++] = t;
        }

        // ---------- вода (§5.1), управляемый расчёт ----------
        public static void RebuildWaterTables(SimData* w)
        {
            double wi = w->P.WaterIncome, sg = Math.Max(1, w->P.WaterSigma), pk = w->P.WaterPeakY, cf = w->P.RootCrowdFactor;
            for (int y = 0; y < w->H; y++)
            {
                double f = wi * Math.Exp(-(y - pk) * (y - pk) / (2.0 * sg * sg));
                w->WaterRate[y] = (int)Math.Round(f, MidpointRounding.AwayFromZero);
                w->WaterRateCrowded[y] = (int)Math.Round(f * cf, MidpointRounding.AwayFromZero);
                w->WaterQ[y] = wi > 0 ? (int)Math.Round(63.0 * f / wi, MidpointRounding.AwayFromZero) : 0;
            }
        }

        // ---------- ветер (§6) ----------
        public static void InitWind(SimData* w)
        {
            w->WindStep = 0; w->WindTicksLeft = 0;
            w->Wind = w->P.WindEnabled ? w->R.NextDouble() + w->R.NextDouble() - 1.0 : 0.0;
        }

        public static void StepWind(SimData* w)
        {
            if (!w->P.WindEnabled) { w->Wind = 0; w->WindStep = 0; w->WindTicksLeft = 0; return; }
            if (w->WindTicksLeft == 0) PickWindTarget(w);
            w->Wind += w->WindStep;
            if (--w->WindTicksLeft == 0) w->Wind = w->WindTarget;
        }

        public static void PickWindTarget(SimData* w)
        {
            w->WindTarget = w->R.NextDouble() + w->R.NextDouble() - 1.0;
            int a = Math.Max(1, Math.Min(w->P.WindTravelMin, w->P.WindTravelMax)), b = Math.Max(1, Math.Max(w->P.WindTravelMin, w->P.WindTravelMax));
            int t = w->R.Range(a, b);
            w->WindStep = (w->WindTarget - w->Wind) / t; w->WindTicksLeft = t;
        }

        // ---------- облом (§9.7) ----------
        public static void RollBrokenWindow(SimData* w)
        {
            int s = w->Tick % 100;
            w->BrokenRecentC -= w->BrokenRingC[s]; w->BrokenRecentT -= w->BrokenRingT[s];
            w->BrokenRingC[s] = 0; w->BrokenRingT[s] = 0;
        }

        public static void AddBroken(SimData* w, int cells, int tree)
        {
            int s = w->Tick % 100;
            w->BrokenCells += cells; w->BrokenTrees++;
            w->BrokenRingC[s] += cells; w->BrokenRingT[s]++; w->BrokenRecentC += cells; w->BrokenRecentT++;
            w->Affected[w->AffectedN++] = tree;
        }

        // ---------- Seed ----------
        /// Seed владеет +1 к refcount генома. Клетка (x, y) должна быть пустой.
        public static int AddSeed(SimData* w, int x, int y, int energy, int genId)
        {
            ref SeedStore S = ref w->S;
            int si = S.Alloc();
            S.X[si] = (short)x; S.Y[si] = (short)y; S.Energy[si] = energy; S.GenId[si] = genId;
            GenomeOps.Ref(w, genId);
            int a = Math.Min(w->P.SeedLifeMin, w->P.SeedLifeMax), b = Math.Max(w->P.SeedLifeMin, w->P.SeedLifeMax);
            S.Life[si] = w->R.Range(a, b); S.Moved[si] = int.MinValue; S.Alive[si] = true;
            w->CellAt[y * w->W + x] = -2 - si;
            return si;
        }

        public static void RemoveSeed(SimData* w, int si, bool clearGrid = true)
        {
            ref SeedStore S = ref w->S;
            if (clearGrid) w->CellAt[S.Y[si] * w->W + S.X[si]] = -1;
            S.Alive[si] = false;
            GenomeOps.Unref(w, S.GenId[si]);
            S.Release(si);
        }

        public static void MoveSeed(SimData* w, int si, int nx, int ny)
        {
            ref SeedStore S = ref w->S;
            w->CellAt[S.Y[si] * w->W + S.X[si]] = -1;
            S.X[si] = (short)nx; S.Y[si] = (short)ny;
            w->CellAt[ny * w->W + nx] = -2 - si;
        }

        /// §11.2–11.3. parent: id записи, за которую вызывающий держит ссылку (дерево или временный Ref).
        public static void SeedFromParent(SimData* w, int x, int y, int energy, int parent)
        {
            if (energy < w->P.MinSeedEnergy) return;
            int g = parent;
            if (w->P.MutationChance > 0 && w->R.NextDouble() < w->P.MutationChance) g = GenomeOps.Mutate(w, parent);
            AddSeed(w, x, y, energy, g);
        }

        /// §11.11
        public static void DisplaceSeed(SimData* w, int si, int x, int y)
        {
            int* d4 = stackalloc int[4]; int n = 0, W = w->W, H = w->H;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + Dir.Dx(d);
                if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                int ny = y + Dir.Dy(d);
                if (ny < 0 || ny >= H || ny < w->Height[nx] || w->CellAt[ny * W + nx] != -1) continue;
                d4[n++] = d;
            }
            if (n == 0) { RemoveSeed(w, si, false); return; }
            int dd = d4[w->R.NextInt(n)];
            int tx = x + Dir.Dx(dd);
            if (tx < 0) tx = W - 1; else if (tx >= W) tx = 0;
            int ty = y + Dir.Dy(dd);
            w->S.X[si] = (short)tx; w->S.Y[si] = (short)ty;
            w->CellAt[ty * W + tx] = -2 - si;
        }

        // ---------- посев (§17.2, §17.6) ----------
        static int PickCount(SimData* w)
        {
            ref Prm P = ref w->P;
            return P.OnlyOneSeed ? 1 : w->R.Range(Math.Min(P.InitialSeedsMin, P.InitialSeedsMax), Math.Max(P.InitialSeedsMin, P.InitialSeedsMax));
        }

        static bool PickCell(SimData* w, out int x, out int y)
        {
            x = 0; y = 0; bool ok = false;
            for (int a = 0; a < 64 && !ok; a++)
            {
                x = w->R.NextInt(w->W);
                y = Math.Max(Math.Min(w->P.SeedStartY, w->H - 1), w->Height[x]);
                ok = y < w->H && w->CellAt[y * w->W + x] == -1;
            }
            return ok;
        }

        public static void SeedInitial(SimData* w)
        {
            ref Prm P = ref w->P;
            int n = PickCount(w);
            int eLo = Math.Min(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax), eHi = Math.Max(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax);
            for (int i = 0; i < n; i++)
            {
                int x, y;
                if (!PickCell(w, out x, out y)) continue;
                int e = w->R.Range(eLo, eHi);
                int g = GenomeOps.Random(w);
                AddSeed(w, x, y, e, g);
            }
        }

        /// srcId: запись исходного генома (refcount 0 допустим: временный Ref держится на время вызова).
        public static int Reseed(SimData* w, int srcId)
        {
            ref Prm P = ref w->P;
            int n = PickCount(w);
            int eLo = Math.Min(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax), eHi = Math.Max(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax);
            int created = 0;
            GenomeOps.Ref(w, srcId);
            for (int i = 0; i < n; i++)
            {
                int x, y;
                if (!PickCell(w, out x, out y)) continue;
                int e = w->R.Range(eLo, eHi);
                int g = (P.MutationChance > 0 && w->R.NextDouble() < P.MutationChance) ? GenomeOps.Mutate(w, srcId, true) : GenomeOps.Copy(w, srcId);
                AddSeed(w, x, y, e, g); created++;
            }
            GenomeOps.Unref(w, srcId);
            return created;
        }
    }
}