using System;

namespace DigitalTrees.Sim
{
    /// Состояние мира + примитивные операции над сеткой, клетками, деревьями и Seed.
    /// Сетка CellAt (§14.2, индекс y*W+x): -1 пусто, >=0 индекс клетки дерева,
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
        readonly int[] d4 = new int[4];

        public World(SimParams p, Terrain t, long rngSeed)
        {
            P = p; T = t; W = t.W; H = t.H; R = new Rng(rngSeed);
            CellAt = new int[W * H];
            for (int i = 0; i < CellAt.Length; i++) CellAt[i] = -1;
            ColCount = new int[W]; SeedStart = new int[H + 1]; SeedFill = new int[H];
            C = new CellStore(H, 1 << 14); Tr = new TreeStore(1 << 12); S = new SeedStore(1 << 12);
        }

        // ---------- клетки ----------

        /// §5.2: клетка занимает место в сетке сразу; действует со следующего тика (BirthTick).
        public int AddCell(int tree, int gene, bool bud, int energy, int x, int y)
        {
            int ci = C.Alloc();
            C.TreeId[ci] = tree; C.Gene[ci] = (byte)gene; C.IsBud[ci] = (byte)(bud ? 1 : 0);
            C.Energy[ci] = energy; C.Sleep[ci] = 0; C.X[ci] = (short)x; C.Y[ci] = (short)y;
            C.Alive[ci] = true; C.Income[ci] = 0; C.BirthTick[ci] = Tick;
            CellAt[y * W + x] = ci; C.RowAdd(ci, y); ColCount[x]++;
            int h = Tr.Head[tree];
            C.Prev[ci] = -1; C.Next[ci] = h;
            if (h >= 0) C.Prev[h] = ci;
            Tr.Head[tree] = ci; Tr.Cells[tree]++;
            return ci;
        }

        /// §10.1: клетка исчезает из сетки сразу; энергия пропадает (если нужно, её раздаёт вызывающий).
        /// Дерево без клеток удаляется. Иначе дерево помечается на проверку связности (§10.2).
        public void RemoveCell(int ci)
        {
            int x = C.X[ci], y = C.Y[ci], t = C.TreeId[ci];
            CellAt[y * W + x] = -1; C.RowRemove(ci, y); ColCount[x]--;
            int p = C.Prev[ci], n = C.Next[ci];
            if (p >= 0) C.Next[p] = n; else Tr.Head[t] = n;
            if (n >= 0) C.Prev[n] = p;
            C.Alive[ci] = false; C.Free(ci);
            if (--Tr.Cells[t] == 0) Tr.Free(t);
            else if (!NoDirty) MarkDirty(t);
        }

        void MarkDirty(int t)
        {
            if (Tr.Dirty[t]) return;
            Tr.Dirty[t] = true;
            if (DirtyN == DirtyList.Length) Array.Resize(ref DirtyList, DirtyN * 2);
            DirtyList[DirtyN++] = t;
        }

        // ---------- Seed ----------

        /// §11.1: lifeLeft случайно в [SeedLifeMin, SeedLifeMax]. Клетка (x,y) должна быть пустой (CellAt == -1).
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

        /// §11.2: Seed от родительского генома; с вероятностью MutationChance геном мутирует (проверка на каждый Seed).
        /// Правило: Bud с E < MinSeedEnergy Seed не создаёт ни при каком способе (команда, конец жизни, распад дерева).
        public void SeedFromParent(int x, int y, int energy, Genome parent)
        {
            if (energy < P.MinSeedEnergy) return;           // энергия пропадает
            var g = parent;
            if (P.MutationChance > 0 && R.NextDouble() < P.MutationChance)
                g = parent.Mutate(R, P.MutRowsMin, P.MutRowsMax);
            AddSeed(x, y, energy, g);
        }

        /// §11.3: ветка выросла в клетку (x,y), где лежало Seed si. Клетка уже занята ростком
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