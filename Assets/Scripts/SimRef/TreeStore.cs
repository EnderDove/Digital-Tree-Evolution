// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §14.2: деревья массивами. Mass/Height/Energy и поля устойчивости замораживаются в фазе 6 (§7.2, §18).
    /// Cells: живое число клеток; Head: голова связного списка клеток дерева (DEVIATION: нужен для заливки §10.2).
    /// X0: столбец прорастания (точка отсчёта dx, §18.2); −1 = «ещё не задан», тогда его ставит первая AddCell.
    /// Supply/Water/Demand: баланс воды последнего тика (§17.6). SumDx/LoadN: нагрузка; SupMin/SupMax: опора [A, B];
    /// Com/Lean/Margin: §18.3–18.4 и условия 50–55 (Com без ветра).
    public sealed class TreeStore
    {
        public bool[] Alive, Dirty;
        public Genome[] Gen;
        public int[] Age, Y0, Head, Cells, Mass, Height;
        public int[] X0, Supply, Water, Demand, SumDx, LoadN, SupMin, SupMax;
        public double[] Com, Lean, Margin;
        public long[] Energy;
        public int High, Count;
        public int[] free; public int freeN;

        public TreeStore(int cap)
        {
            Alive = new bool[cap]; Dirty = new bool[cap]; Gen = new Genome[cap];
            Age = new int[cap]; Y0 = new int[cap]; Head = new int[cap]; Cells = new int[cap];
            Mass = new int[cap]; Height = new int[cap]; Energy = new long[cap];
            X0 = new int[cap]; Supply = new int[cap]; Water = new int[cap]; Demand = new int[cap];
            SumDx = new int[cap]; LoadN = new int[cap]; SupMin = new int[cap]; SupMax = new int[cap];
            Com = new double[cap]; Lean = new double[cap]; Margin = new double[cap];
            free = new int[64];
        }

        void Grow()
        {
            int n = Alive.Length * 2;
            Array.Resize(ref Alive, n); Array.Resize(ref Dirty, n); Array.Resize(ref Gen, n);
            Array.Resize(ref Age, n); Array.Resize(ref Y0, n); Array.Resize(ref Head, n);
            Array.Resize(ref Cells, n); Array.Resize(ref Mass, n); Array.Resize(ref Height, n);
            Array.Resize(ref Energy, n);
            Array.Resize(ref X0, n); Array.Resize(ref Supply, n); Array.Resize(ref Water, n); Array.Resize(ref Demand, n);
            Array.Resize(ref SumDx, n); Array.Resize(ref LoadN, n); Array.Resize(ref SupMin, n); Array.Resize(ref SupMax, n);
            Array.Resize(ref Com, n); Array.Resize(ref Lean, n); Array.Resize(ref Margin, n);
        }

        public int Alloc(Genome g, int y0, int x0 = -1)
        {
            int t;
            if (freeN > 0) t = free[--freeN];
            else { if (High == Alive.Length) Grow(); t = High++; }
            Count++;
            Alive[t] = true; Dirty[t] = false; Gen[t] = g; Age[t] = 0; Y0[t] = y0;
            Head[t] = -1; Cells[t] = 0; Mass[t] = 0; Height[t] = 1; Energy[t] = 0;
            X0[t] = x0; Supply[t] = 0; Water[t] = 0; Demand[t] = 0;
            SumDx[t] = 0; LoadN[t] = 0; SupMin[t] = int.MaxValue; SupMax[t] = int.MinValue;
            Com[t] = 0; Lean[t] = 0; Margin[t] = 0;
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