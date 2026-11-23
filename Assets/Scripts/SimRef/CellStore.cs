// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §21.3: клетки как структура массивов + free-list + списки клеток по строкам.
    /// Массивы растут удвоением: нигде не кэшировать ссылки на них поперёк вызовов, которые могут добавить клетку.
    /// LightIn: L на входе в клетку (до её собственного уменьшения), пишет LightSystem; нужен режиму просмотра «Аттенюация».
    /// EStart: энергия на начало тика, пишется только при World.TrackDelta (режим просмотра «Δ энергии») и в AddCell.
    public sealed class CellStore
    {
        public int[] TreeId, Energy, Income, BirthTick, Prev, Next, Visit, PosInRow, EStart;
        public byte[] Gene, IsBud, IsRoot, Anch, Full;
        public ushort[] Sleep;
        public short[] X, Y, LightIn;
        public bool[] Alive;
        public int High, Count;
        public int RowMin = int.MaxValue, RowMax = -1;
        public readonly int[][] Rows;
        public readonly int[] RowCount;
        public int[] free; public int freeN;

        public CellStore(int h, int cap)
        {
            Rows = new int[h][]; RowCount = new int[h];
            TreeId = new int[cap]; Energy = new int[cap]; Income = new int[cap]; BirthTick = new int[cap];
            Prev = new int[cap]; Next = new int[cap]; Visit = new int[cap]; PosInRow = new int[cap]; EStart = new int[cap];
            Gene = new byte[cap]; IsBud = new byte[cap]; Sleep = new ushort[cap];
            IsRoot = new byte[cap]; Anch = new byte[cap]; Full = new byte[cap];
            X = new short[cap]; Y = new short[cap]; LightIn = new short[cap]; Alive = new bool[cap];
            free = new int[256];
        }

        void Grow()
        {
            int n = TreeId.Length * 2;
            Array.Resize(ref TreeId, n); Array.Resize(ref Energy, n); Array.Resize(ref Income, n);
            Array.Resize(ref BirthTick, n); Array.Resize(ref Prev, n); Array.Resize(ref Next, n);
            Array.Resize(ref Visit, n); Array.Resize(ref PosInRow, n); Array.Resize(ref Gene, n);
            Array.Resize(ref IsBud, n); Array.Resize(ref Sleep, n); Array.Resize(ref X, n);
            Array.Resize(ref Y, n); Array.Resize(ref Alive, n);
            Array.Resize(ref IsRoot, n); Array.Resize(ref Anch, n); Array.Resize(ref Full, n);
            Array.Resize(ref EStart, n); Array.Resize(ref LightIn, n);
        }

        public int Alloc()
        {
            int i;
            if (freeN > 0) i = free[--freeN];
            else { if (High == TreeId.Length) Grow(); i = High++; }
            Count++;
            return i;
        }

        public void Free(int i)
        {
            if (freeN == free.Length) Array.Resize(ref free, freeN * 2);
            free[freeN++] = i; Count--;
        }

        public void RowAdd(int i, int y)
        {
            var r = Rows[y]; int n = RowCount[y];
            if (r == null) { r = new int[16]; Rows[y] = r; }
            else if (n == r.Length) { Array.Resize(ref r, n * 2); Rows[y] = r; }
            r[n] = i; PosInRow[i] = n; RowCount[y] = n + 1;
            if (y < RowMin) RowMin = y;
            if (y > RowMax) RowMax = y;
        }

        /// Swap-remove за O(1).
        public void RowRemove(int i, int y)
        {
            var r = Rows[y]; int n = --RowCount[y]; int p = PosInRow[i]; int last = r[n];
            r[p] = last; PosInRow[last] = p;
        }

        /// §21.3: сжать границы занятых строк (пустые строки пропускаются).
        public void ShrinkRowBounds()
        {
            while (RowMax >= 0 && RowCount[RowMax] == 0) RowMax--;
            if (RowMax < 0) { RowMin = int.MaxValue; return; }
            while (RowCount[RowMin] == 0) RowMin++;
        }
    }
}