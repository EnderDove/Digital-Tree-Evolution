using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace DigitalTrees.Sim
{
    /// Запись генома: 160 байт + маски (считаются при создании) + refcount + родитель в линии мутаций (−1 нет).
    public unsafe struct GenomeRec
    {
        public fixed byte D[160];
        public ushort XferRows, TreeIdleRows;
        public int Ref, ParentId;
    }

    /// Чанковая таблица: таблица чанков фиксирована, новый чанк создаётся только в последовательном коде. Записи не двигаются.
    public unsafe struct GenomeTable
    {
        public const int ChunkShift = 12, ChunkSize = 1 << 12, ChunkMask = ChunkSize - 1, EvCap = 1 << 16, EvStride = 5;
        public GenomeRec** Chunks; public int ChunkCap;
        public Arr<int> FreeIds, Ev;
        public int* N;      // 0 NextId, 1 FreeN, 2 Live, 3 Chunks, 4 EvCount (пар), 5 EvLost

        public GenomeRec* Rec(int id)
        {
#if SIM_CHECKS
            if ((uint)id >= (uint)N[0]) { SimChecks.Fail(id, N[0]); id = 0; }
#endif
            return Chunks[id >> ChunkShift] + (id & ChunkMask);
        }
    }

    public static unsafe class GenomeOps
    {
        public static int NewId(SimData* w)
        {
            ref GenomeTable G = ref w->G;
            int id;
            if (G.N[1] > 0) id = G.FreeIds[--G.N[1]];
            else
            {
                id = G.N[0]++;
                int ci = id >> GenomeTable.ChunkShift;
                if (G.Chunks[ci] == null)
                {
                    G.Chunks[ci] = (GenomeRec*)UnsafeUtility.Malloc((long)GenomeTable.ChunkSize * sizeof(GenomeRec), 16, Allocator.Persistent);
                    G.N[3]++;
                }
            }
            GenomeRec* r = G.Rec(id);
            r->Ref = 0; r->ParentId = -1; G.N[2]++;
            return id;
        }

        /// FNV-1a 64 по 160 байтам (тот же хеш, что раньше считал TreeColors).
        public static long Fnv(byte* d)
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                for (int i = 0; i < 160; i++) { h ^= d[i]; h *= 1099511628211UL; }
                return (long)h;
            }
        }

        /// Событие для слоя цвета: 5 int (id, parent или −1, «байты как у родителя», хеш lo, хеш hi).
        /// Очередь ограничена EvCap, переполнение считается в G.N[5].
        static void Emit(SimData* w, int id, int parent, bool same, byte* d)
        {
            ref GenomeTable G = ref w->G;
            int n = G.N[4];
            if (n >= GenomeTable.EvCap) { G.N[5]++; return; }
            long h = Fnv(d); int b = n * GenomeTable.EvStride;
            G.Ev[b] = id; G.Ev[b + 1] = parent; G.Ev[b + 2] = same ? 1 : 0;
            G.Ev[b + 3] = unchecked((int)h); G.Ev[b + 4] = unchecked((int)(h >> 32));
            G.N[4] = n + 1;
        }

        static void Finish(SimData* w, GenomeRec* r)
        {
            int x = 0, idle = 0;
            for (int row = 0; row < 16; row++)
            {
                int b = row * 10, cmd = r->D[b + 6];
                if (r->D[b + 9] != 0 && w->ToMask[r->D[b + 8]] != 0) x |= 1 << row;
                if (r->D[b + 4] != 21 && (cmd <= 15 || cmd == 21 || cmd >= 27)) idle |= 1 << row;
            }
            r->XferRows = (ushort)x; r->TreeIdleRows = (ushort)idle;
        }

        public static int Add(SimData* w, byte* d)
        {
            int id = NewId(w); GenomeRec* r = w->G.Rec(id);
            for (int i = 0; i < 160; i++) r->D[i] = d[i];
            Finish(w, r); Emit(w, id, -1, false, r->D);
            return id;
        }

        public static int AddBytes(SimData* w, byte[] d)
        {
            if (d == null || d.Length != 160) throw new ArgumentException("геном: нужно 160 байт");
            fixed (byte* p = d) return Add(w, p);
        }

        public static int Copy(SimData* w, int src)
        {
            int id = NewId(w); GenomeRec* r = w->G.Rec(id), s = w->G.Rec(src);
            for (int i = 0; i < 160; i++) r->D[i] = s->D[i];
            r->XferRows = s->XferRows; r->TreeIdleRows = s->TreeIdleRows;
            Emit(w, id, -1, false, r->D);
            return id;
        }

        public static int Random(SimData* w)
        {
            int id = NewId(w); GenomeRec* r = w->G.Rec(id);
            for (int i = 0; i < 160; i++) r->D[i] = (byte)w->R.NextInt(w->FieldMax[i % 10] + 1);
            Finish(w, r); Emit(w, id, -1, false, r->D);
            return id;
        }

        static int RandomizeDead(SimData* w, GenomeRec* r)
        {
            GenomeReach.Compute(r->D, out int reach, out int templ);
            int live = reach | templ;
            for (int row = 0; row < 16; row++)
            {
                if (((live >> row) & 1) != 0) continue;
                for (int f = 0; f < 10; f++) r->D[row * 10 + f] = (byte)w->R.NextInt(w->FieldMax[f] + 1);
            }
            return live;
        }

        public static int Mutate(SimData* w, int parent, bool newLineage = false)
        {
            int kMin = w->P.MutRowsMin, kMax = w->P.MutRowsMax;
            int id = NewId(w); GenomeRec* r = w->G.Rec(id), pr = w->G.Rec(parent);
            for (int i = 0; i < 160; i++) r->D[i] = pr->D[i];
            int lo = Math.Max(1, Math.Min(kMin, kMax)), hi = Math.Min(16, Math.Max(kMin, kMax));
            if (hi < lo) hi = lo;
            int k = w->R.Range(lo, hi), used = 0;
            for (int i = 0; i < k; i++)
            {
                int row;
                do row = w->R.NextInt(16); while (((used >> row) & 1) != 0);
                used |= 1 << row;
                int f = w->R.NextInt(10);
                r->D[row * 10 + f] = (byte)w->R.NextInt(w->FieldMax[f] + 1);
            }
            Finish(w, r);
            int live = 0xFFFF;
            if (w->P.RandomizeUnreachable) live = RandomizeDead(w, r);
            Finish(w, r);
            bool same = true;
            for (int row = 0; row < 16 && same; row++)
            {
                if (((live >> row) & 1) == 0) continue;
                for (int f = 0; f < 10; f++) if (r->D[row * 10 + f] != pr->D[row * 10 + f]) { same = false; break; }
            }
            r->ParentId = newLineage ? -1 : parent;
            Emit(w, id, r->ParentId, same && !newLineage, r->D);
            return id;
        }

        public static void Ref(SimData* w, int id) { w->G.Rec(id)->Ref++; }

        public static void Unref(SimData* w, int id)
        {
            GenomeRec* r = w->G.Rec(id);
            if (--r->Ref == 0) { w->G.FreeIds[w->G.N[1]++] = id; w->G.N[2]--; }
        }
    }

    /// Статическая достижимость строк генома: граф «ген → гены, которые могут вырасти из клетки с этим геном».
    /// Чистая функция байтов (без ГСЧ и состояния): годится и для Burst, и для UI.
    public static unsafe class GenomeReach
    {
        // 0: условие может быть и истинным, и ложным; 1: всегда истинно; 2: всегда ложно (для Bud)
        static int Kind(int cond, int par)
        {
            if (cond == 0) return 1;
            if (cond >= 58 || cond == 19) return 2;     // 58–63 зарезервированы; 19 «Tree/Root» у почки всегда ложно
            if (cond == 21 && par == 0) return 2;       // случайный бросок с вероятностью 0
            return 0;
        }

        /// reach: маска строк, гены которых могут появиться у клеток (строка исполняется).
        /// templ: маска строк, чьи поля U R D L используются (своя строка или «расти по строке N»); reach ⊆ templ не гарантируется.
        public static void Compute(byte* d, out int reach, out int templ)
        {
            reach = 1; templ = 0; int queue = 1;
            while (queue != 0)
            {
                int g = 0; while (((queue >> g) & 1) == 0) g++;
                queue &= ~(1 << g);
                int b = g * 10, k = Kind(d[b + 4], d[b + 5]), cmd = d[b + 6];
                if (k != 1) Children(d, g, ref reach, ref templ, ref queue);
                if (k != 2 && cmd <= 15) Children(d, cmd, ref reach, ref templ, ref queue);
            }
        }

        static void Children(byte* d, int row, ref int reach, ref int templ, ref int queue)
        {
            templ |= 1 << row;
            for (int i = 0; i < 4; i++)
            {
                int v = d[row * 10 + i];
                if (v > 15 || ((reach >> v) & 1) != 0) continue;
                reach |= 1 << v; queue |= 1 << v;
            }
        }

        public static void Compute(byte[] d, out int reach, out int templ) { fixed (byte* p = d) Compute(p, out reach, out templ); }
    }

    /// Управляемый геном для UI, файлов и тестов. Sim работает с id записей GenomeTable.
    public sealed class Genome
    {
        public const int Rows = 16, Cols = 10, Size = 160, ToCol = 8, RateCol = 9;
        public static readonly int[] FieldMax = { 31, 31, 31, 31, 63, 63, 31, 63, 15, 63 };
        public static readonly int[] ToMask = { 0, 1, 2, 4, 8, 3, 5, 9, 6, 10, 12, 7, 11, 13, 14, 15 };

        public readonly byte[] D;

        public Genome(byte[] data)
        {
            if (data == null || data.Length != Size) throw new ArgumentException("геном: нужно 160 байт");
            D = data;
        }

        public static Genome Random(ref Rng r)
        {
            var d = new byte[Size];
            for (int i = 0; i < Size; i++) d[i] = (byte)r.NextInt(FieldMax[i % Cols] + 1);
            return new Genome(d);
        }
    }
}