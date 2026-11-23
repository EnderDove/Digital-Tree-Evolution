namespace DigitalTrees.SimNative
{
    /// Клетки. Ёмкость фиксирована (W·H), указатели стабильны. Rows: строка y занимает [y·Stride, y·Stride + W).
    public unsafe struct CellStore
    {
        public Arr<int> TreeId, Energy, Income, BirthTick, Prev, Next, Visit, PosInRow, EStart;
        public Arr<byte> Gene, IsBud, IsRoot, Anch, Full;
        public Arr<ushort> Sleep;
        public Arr<short> X, Y, LightIn;
        public Arr<bool> Alive;
        public Arr<int> Rows, RowCount, FreeStk;
        public int* N;      // 0 High, 1 Count, 2 RowMin, 3 RowMax, 4 FreeN, 5 Stride

        public int High { get { return N[0]; } set { N[0] = value; } }
        public int Count { get { return N[1]; } set { N[1] = value; } }
        public int RowMin { get { return N[2]; } set { N[2] = value; } }
        public int RowMax { get { return N[3]; } set { N[3] = value; } }
        public int FreeN { get { return N[4]; } set { N[4] = value; } }
        public int Stride { get { return N[5]; } }

        public int* RowPtr(int y)
        {
            SimChecks.Range(Rows.Len, y * N[5], N[5]);
            return Rows.P + y * N[5];
        }

        public int Alloc()
        {
            int i;
            if (N[4] > 0) i = FreeStk[--N[4]]; else i = N[0]++;
            N[1]++;
            return i;
        }

        public void Release(int i) { FreeStk[N[4]++] = i; N[1]--; }

        public void RowAdd(int i, int y)
        {
            int n = RowCount[y];
            SimChecks.Range(N[5], 0, n + 1);        // в строке не больше W клеток
            Rows[y * N[5] + n] = i; PosInRow[i] = n; RowCount[y] = n + 1;
            if (y < N[2]) N[2] = y;
            if (y > N[3]) N[3] = y;
        }

        /// Swap-remove за O(1) (порядок как в SimRef).
        public void RowRemove(int i, int y)
        {
            int n = --RowCount[y]; int p = PosInRow[i]; int last = Rows[y * N[5] + n];
            Rows[y * N[5] + p] = last; PosInRow[last] = p;
        }

        public void ShrinkRowBounds()
        {
            while (N[3] >= 0 && RowCount[N[3]] == 0) N[3]--;
            if (N[3] < 0) { N[2] = int.MaxValue; return; }
            while (RowCount[N[2]] == 0) N[2]++;
        }
    }

    public unsafe struct TreeStore
    {
        public Arr<bool> Alive, Dirty;
        public Arr<int> GenId, Age, Y0, Head, Cells, Mass, Height, X0, Supply, Water, Demand, SumDx, LoadN, SupMin, SupMax, FreeStk;
        public Arr<long> Energy;
        public Arr<double> Com, Lean, Margin;
        public int* N;      // 0 High, 1 Count, 2 FreeN

        public int High { get { return N[0]; } }
        public int Count { get { return N[1]; } }
        public int FreeN { get { return N[2]; } }

        public int Alloc(int genId, int y0, int x0)
        {
            int t;
            if (N[2] > 0) t = FreeStk[--N[2]]; else t = N[0]++;
            N[1]++;
            Alive[t] = true; Dirty[t] = false; GenId[t] = genId; Age[t] = 0; Y0[t] = y0;
            Head[t] = -1; Cells[t] = 0; Mass[t] = 0; Height[t] = 1; Energy[t] = 0;
            X0[t] = x0; Supply[t] = 0; Water[t] = 0; Demand[t] = 0;
            SumDx[t] = 0; LoadN[t] = 0; SupMin[t] = int.MaxValue; SupMax[t] = int.MinValue;
            Com[t] = 0; Lean[t] = 0; Margin[t] = 0;
            return t;
        }

        public void Release(int t) { Alive[t] = false; N[1]--; FreeStk[N[2]++] = t; }
    }

    public unsafe struct SeedStore
    {
        public Arr<bool> Alive;
        public Arr<short> X, Y;
        public Arr<int> Energy, Life, Moved, RestAt, GenId, FreeStk;
        public int* N;      // 0 High, 1 Count, 2 FreeN

        public int High { get { return N[0]; } }
        public int Count { get { return N[1]; } }
        public int FreeN { get { return N[2]; } }

        public int Alloc()
        {
            int i;
            if (N[2] > 0) i = FreeStk[--N[2]]; else i = N[0]++;
            N[1]++; RestAt[i] = -1;
            return i;
        }

        public void Release(int i) { FreeStk[N[2]++] = i; N[1]--; }
    }
}