namespace DigitalTrees.SimNative
{
    /// Всё состояние мира в одном unmanaged-блоке. Указатели стабильны, ёмкости фиксированы.
    public unsafe struct SimData
    {
        public int W, H, SensorMax;
        public Prm P;
        public Rng R;
        public CellStore C; public TreeStore Tr; public SeedStore S; public GenomeTable G;

        public Arr<int> CellAt, ColCount, SeedStart, SeedFill, SeedOrder, DirtyList, Stack, Scratch, Affected;
        public Arr<int> XferDelta, XferDying, XferTouched, LightL, LightY, LightStamp;
        public Arr<int> WaterRate, WaterRateCrowded, WaterQ, BrokenRingC, BrokenRingT, DeathTick, ToMask, FieldMax;
        public Arr<float> DeathHeat;
        public Arr<short> Height;
        public Arr<byte> DistLeft, DistRight, CondKind, CondOp;

        public int Tick, VisitStamp, DirtyN, AffectedN, LightStampN, DeathWindow, DeltaTick, BrokenRecentC, BrokenRecentT, WindTicksLeft;
        public int XferTn, XferDn;      // счётчики списков touched/dying между вызовами ядер передачи
        public long Extinctions, EndedTrees, BrokenCells, BrokenTrees, GiveDeaths;
        public double Wind, WindTarget, WindStep;
        public bool NoDirty, TrackDelta;
    }
}