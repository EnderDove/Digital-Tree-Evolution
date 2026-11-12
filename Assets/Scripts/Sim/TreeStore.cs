using System;

namespace DigitalTrees.Sim
{
    /// §14.2: деревья массивами. Mass/Height/Energy: статистики, замораживаются в фазе 6 (§7.2).
    /// Cells: живое число клеток; Head: голова связного списка клеток дерева (DEVIATION: нужен для заливки §10.2).
    public sealed class TreeStore
    {
        public bool[] Alive, Dirty;
        public Genome[] Gen;
        public int[] Age, Y0, Head, Cells, Mass, Height;
        public long[] Energy;
        public int High, Count;
        int[] free; int freeN;

        public TreeStore(int cap)
        {
            Alive = new bool[cap]; Dirty = new bool[cap]; Gen = new Genome[cap];
            Age = new int[cap]; Y0 = new int[cap]; Head = new int[cap]; Cells = new int[cap];
            Mass = new int[cap]; Height = new int[cap]; Energy = new long[cap];
            free = new int[64];
        }

        void Grow()
        {
            int n = Alive.Length * 2;
            Array.Resize(ref Alive, n); Array.Resize(ref Dirty, n); Array.Resize(ref Gen, n);
            Array.Resize(ref Age, n); Array.Resize(ref Y0, n); Array.Resize(ref Head, n);
            Array.Resize(ref Cells, n); Array.Resize(ref Mass, n); Array.Resize(ref Height, n);
            Array.Resize(ref Energy, n);
        }

        public int Alloc(Genome g, int y0)
        {
            int t;
            if (freeN > 0) t = free[--freeN];
            else { if (High == Alive.Length) Grow(); t = High++; }
            Count++;
            Alive[t] = true; Dirty[t] = false; Gen[t] = g; Age[t] = 0; Y0[t] = y0;
            Head[t] = -1; Cells[t] = 0; Mass[t] = 0; Height[t] = 1; Energy[t] = 0;
            return t;
        }

        public void Free(int t)
        {
            Alive[t] = false; Gen[t] = null; Count--;
            if (freeN == free.Length) Array.Resize(ref free, freeN * 2);
            free[freeN++] = t;
        }
    }
}