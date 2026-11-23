namespace DigitalTrees.SimNative
{
    /// Снимок клетки для инспектора: заполняется на точке синхронизации (Simulation.Inspect), UI читает только его.
    public sealed class InspectSnapshot
    {
        public CellKind Kind; public int Index, X, Y, Tick;
        public bool IsRoot, IsBud, HasSupport, HasGenome;
        public int TreeId, Gene, Energy, Income, Sleep, CellH, Age, Mass, TreeHeight, Supply, Demand, SupMin, SupMax, Y0;
        public long TreeEnergy;
        public double Com, ComW, Margin;
        public int SeedEnergy, SeedLife;
        public int GenomeId = -1;
        public readonly byte[] GenomeBytes = new byte[160];
        public int GroundHeight, Slope, WaterQ, WaterRate, WaterRateCrowded;
    }
}