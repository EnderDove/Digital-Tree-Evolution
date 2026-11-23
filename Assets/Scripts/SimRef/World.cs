// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Состояние мира + примитивные операции над сеткой, клетками, деревьями и Seed.
    /// Сетка CellAt (§21.3, индекс y*W+x): -1 пусто, >=0 индекс клетки дерева,
    /// <=-2 это Seed с индексом (-2 - значение). DEVIATION: спека не говорит, как Seed отмечается в сетке.
    public sealed class World
    {
        public SimParams P;                         // активные параметры (Л меняются на лету)
        public readonly int W, H;
        public readonly Terrain T;
        public readonly Rng R;
        public readonly int[] CellAt, ColCount, SeedStart, SeedFill;
        public readonly CellStore C;
        public readonly TreeStore Tr;
        public readonly SeedStore S;
        public int Tick, VisitStamp, DirtyN;
        public long EndedTrees;
        public bool NoDirty;                        // true: RemoveCell не помечает дерево на проверку связности
        public int[] DirtyList = new int[256], Stack = new int[1024], Scratch = new int[1024], SeedOrder = new int[1024];
        public double Wind, WindTarget, WindStep;       // §6.1: Wind ∈ [−1, 1], плюс = вправо
        public int WindTicksLeft;
        public int[] WaterRate, WaterRateCrowded, WaterQ;   // §5.1–5.2; WaterQ = round(63·rate/WaterIncome) для условий 52–53
        public long BrokenCells, BrokenTrees;           // §9.7, за прогон. BrokenTrees: события «дерево × тик», не различные деревья
        public readonly int[] BrokenRingC = new int[100], BrokenRingT = new int[100];   // §9.7: окно 100 тиков
        public int BrokenRecentC, BrokenRecentT;
        public int[] Affected = new int[64];            // деревья с обломом в этом тике (для пересчёта 6d)
        public int AffectedN;
        public int[] XferDelta = new int[1024], XferDying = new int[256], XferTouched = new int[1024];   // фаза 2b
        public readonly int[] XferNb = new int[4];
        public long GiveDeaths;                                             // смерти от передачи, за прогон

        // Состояние LightSystem (по столбцам): L после последней обработанной клетки, её строка, метка тика.
        public readonly int[] LightL, LightY, LightStamp;
        public int LightStampN;

        // Карта смертей для режима просмотра (только отображение, на симуляцию не влияет): затухающий счётчик на позицию.
        // Значение в тике t: DeathHeat[p] · exp(−(t − DeathTick[p]) / DeathWindow). DeathWindow задаёт слой отображения.
        public readonly float[] DeathHeat;
        public readonly int[] DeathTick;
        public int DeathWindow = 200;

        // Режим «Δ энергии»: пока TrackDelta, Simulation.Step в начале тика копирует энергии в C.EStart.
        // DeltaTick = тик, на начало которого сделан снимок (данные верны, если DeltaTick == Tick − 1); −1 = снимка нет.
        public bool TrackDelta;
        public int DeltaTick = -1;

        readonly int[] d4 = new int[4];

        public World(SimParams p, Terrain t, long rngSeed)
        {
            P = p; T = t; W = t.W; H = t.H; R = new Rng(rngSeed);
            CellAt = new int[W * H];
            for (int i = 0; i < CellAt.Length; i++) CellAt[i] = -1;
            ColCount = new int[W]; SeedStart = new int[H + 1]; SeedFill = new int[H];
            LightL = new int[W]; LightY = new int[W]; LightStamp = new int[W];
            DeathHeat = new float[W * H]; DeathTick = new int[W * H];
            C = new CellStore(H, 1 << 14); Tr = new TreeStore(1 << 12); S = new SeedStore(1 << 12);
            WaterRate = new int[H]; WaterRateCrowded = new int[H]; WaterQ = new int[H];
            RebuildWaterTables();
        }

        // ---------- клетки ----------
        public int AddCell(int tree, int gene, bool bud, int energy, int x, int y)
        {
            int ci = C.Alloc();
            C.TreeId[ci] = tree; C.Gene[ci] = (byte)gene; C.IsBud[ci] = (byte)(bud ? 1 : 0);
            C.Energy[ci] = energy; C.Sleep[ci] = 0; C.X[ci] = (short)x; C.Y[ci] = (short)y;
            C.Alive[ci] = true; C.Income[ci] = 0; C.BirthTick[ci] = Tick;
            C.EStart[ci] = energy; C.LightIn[ci] = 0;
            bool root = y < T.Height[x];                                            // §3.5: рельеф статичен
            C.IsRoot[ci] = (byte)(root ? 1 : 0);
            C.Anch[ci] = (byte)(ConnectivitySystem.Anchored(this, x, y) ? 1 : 0);   // §10.1
            C.Full[ci] = 0;
            CellAt[y * W + x] = ci; C.RowAdd(ci, y);
            if (!root) ColCount[x]++;                                               // §4.3: только надземные
            if (Tr.X0[tree] < 0) Tr.X0[tree] = x;                                   // DEVIATION: первая клетка дерева задаёт X0 (Germinate передаёт то же x)
            int h = Tr.Head[tree];
            C.Prev[ci] = -1; C.Next[ci] = h;
            if (h >= 0) C.Prev[h] = ci;
            Tr.Head[tree] = ci; Tr.Cells[tree]++;
            return ci;
        }

        /// death = true: удаление считается смертью и пишется в карту смертей (голод, передача, команда 22, облом, отваливание).
        /// death = false: Detach (команда 21), конец жизни и распад дерева в Seed: клетка не погибла, а ушла в Seed или завершила жизнь.
        public void RemoveCell(int ci, bool death = true)
        {
            int x = C.X[ci], y = C.Y[ci], t = C.TreeId[ci];
            if (death) NoteDeath(x, y);
            CellAt[y * W + x] = -1; C.RowRemove(ci, y);
            if (C.IsRoot[ci] == 0) ColCount[x]--;
            int p = C.Prev[ci], n = C.Next[ci];
            if (p >= 0) C.Next[p] = n; else Tr.Head[t] = n;
            if (n >= 0) C.Prev[n] = p;
            C.Alive[ci] = false; C.Free(ci);
            if (--Tr.Cells[t] == 0) Tr.Free(t);
            else if (!NoDirty) MarkDirty(t);
        }

        void NoteDeath(int x, int y)
        {
            int p = y * W + x;
            float h = DeathHeat[p];
            if (h > 0f)
            {
                int d = Tick - DeathTick[p];
                if (d > 0) h *= (float)Math.Exp(-d / (double)Math.Max(1, DeathWindow));
            }
            DeathHeat[p] = h + 1f; DeathTick[p] = Tick;
        }

        /// Копирует энергии живых клеток в C.EStart (режим «Δ энергии»).
        public void SnapshotEnergy()
        {
            var c = C; int n = c.High;
            for (int i = 0; i < n; i++) if (c.Alive[i]) c.EStart[i] = c.Energy[i];
        }

        void MarkDirty(int t)
        {
            if (Tr.Dirty[t]) return;
            Tr.Dirty[t] = true;
            if (DirtyN == DirtyList.Length) Array.Resize(ref DirtyList, DirtyN * 2);
            DirtyList[DirtyN++] = t;
        }

        // ---------- вода (§5.1) ----------

        /// Таблицы по y = 0…H−1. Вызывается из конструктора и из Simulation.ApplyLive.
        public void RebuildWaterTables()
        {
            double wi = P.WaterIncome, sg = Math.Max(1, P.WaterSigma), pk = P.WaterPeakY, cf = P.RootCrowdFactor;
            for (int y = 0; y < H; y++)
            {
                double f = wi * Math.Exp(-(y - pk) * (y - pk) / (2.0 * sg * sg));
                WaterRate[y] = (int)Math.Round(f, MidpointRounding.AwayFromZero);
                WaterRateCrowded[y] = (int)Math.Round(f * cf, MidpointRounding.AwayFromZero);
                WaterQ[y] = wi > 0 ? (int)Math.Round(63.0 * f / wi, MidpointRounding.AwayFromZero) : 0;   // 0 при WaterIncome = 0
            }
        }

        // ---------- ветер (§6) ----------

        /// §6.3: начальное значение по правилам цели; расходует R только при включённом ветре.
        public void InitWind()
        {
            WindStep = 0; WindTicksLeft = 0;
            Wind = P.WindEnabled ? R.NextDouble() + R.NextDouble() - 1.0 : 0.0;
        }

        /// §6.2: шаг 0 тика (§18).
        public void StepWind()
        {
            if (!P.WindEnabled) { Wind = 0; WindStep = 0; WindTicksLeft = 0; return; }
            if (WindTicksLeft == 0) PickWindTarget();
            Wind += WindStep;
            if (--WindTicksLeft == 0) Wind = WindTarget;
        }

        public void PickWindTarget()
        {
            WindTarget = R.NextDouble() + R.NextDouble() - 1.0;
            int a = Math.Max(1, Math.Min(P.WindTravelMin, P.WindTravelMax)), b = Math.Max(1, Math.Max(P.WindTravelMin, P.WindTravelMax));
            int t = R.Range(a, b);
            WindStep = (WindTarget - Wind) / t; WindTicksLeft = t;
        }

        // ---------- облом (§9.7): счётчики и окно 100 тиков ----------

        public void RollBrokenWindow()
        {
            int s = Tick % 100;
            BrokenRecentC -= BrokenRingC[s]; BrokenRecentT -= BrokenRingT[s];
            BrokenRingC[s] = 0; BrokenRingT[s] = 0;
        }

        /// Одно событие «дерево × тик»: дерево с обломом в этом тике считается один раз за тик (Break вызывает по разу на дерево).
        public void AddBroken(int cells, int tree)
        {
            int s = Tick % 100;
            BrokenCells += cells; BrokenTrees++;
            BrokenRingC[s] += cells; BrokenRingT[s]++; BrokenRecentC += cells; BrokenRecentT++;
            if (AffectedN == Affected.Length) Array.Resize(ref Affected, AffectedN * 2);
            Affected[AffectedN++] = tree;
        }

        // ---------- Seed ----------

        /// §11.4: lifeLeft случайно в [SeedLifeMin, SeedLifeMax]. Клетка (x,y) должна быть пустой (CellAt == -1).
        public int AddSeed(int x, int y, int energy, Genome g)
        {
            int si = S.Alloc();
            S.X[si] = (short)x; S.Y[si] = (short)y; S.Energy[si] = energy; S.Gen[si] = g;
            int a = Math.Min(P.SeedLifeMin, P.SeedLifeMax), b = Math.Max(P.SeedLifeMin, P.SeedLifeMax);
            S.Life[si] = R.Range(a, b); S.Moved[si] = int.MinValue; S.Alive[si] = true;
            CellAt[y * W + x] = -2 - si;
            return si;
        }

        public void RemoveSeed(int si, bool clearGrid = true)
        {
            if (clearGrid) CellAt[S.Y[si] * W + S.X[si]] = -1;
            S.Alive[si] = false; S.Gen[si] = null; S.Free(si);
        }

        public void MoveSeed(int si, int nx, int ny)
        {
            CellAt[S.Y[si] * W + S.X[si]] = -1;
            S.X[si] = (short)nx; S.Y[si] = (short)ny;
            CellAt[ny * W + nx] = -2 - si;
        }

        /// §11.2–11.3: Seed от родительского генома; с вероятностью MutationChance геном мутирует (проверка на каждый Seed).
        /// Правило: Bud с E < MinSeedEnergy Seed не создаёт ни при каком способе (команда, конец жизни, распад дерева).
        public void SeedFromParent(int x, int y, int energy, Genome parent)
        {
            if (energy < P.MinSeedEnergy) return;           // энергия пропадает
            var g = parent;
            if (P.MutationChance > 0 && R.NextDouble() < P.MutationChance)
                g = parent.Mutate(R, P.MutRowsMin, P.MutRowsMax);
            AddSeed(x, y, energy, g);
        }

        /// §11.11: ветка выросла в клетку (x,y), где лежало Seed si. Клетка уже занята ростком
        /// (в сетке записан Bud), поэтому Seed удаляется без очистки сетки или сдвигается в случайную
        /// соседнюю Empty-клетку (без Seed). Если таких нет, Seed погибает.
        public void DisplaceSeed(int si, int x, int y)
        {
            int n = 0;
            for (int d = 0; d < 4; d++)
            {
                int nx = x + Dir.DX[d];
                if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                int ny = y + Dir.DY[d];
                if (ny < 0 || ny >= H || ny < T.Height[nx] || CellAt[ny * W + nx] != -1) continue;
                d4[n++] = d;
            }
            if (n == 0) { RemoveSeed(si, false); return; }
            int dd = d4[R.NextInt(n)];
            int tx = x + Dir.DX[dd];
            if (tx < 0) tx = W - 1; else if (tx >= W) tx = 0;
            int ty = y + Dir.DY[dd];
            S.X[si] = (short)tx; S.Y[si] = (short)ty;
            CellAt[ty * W + tx] = -2 - si;
        }
    }
}