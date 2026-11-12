namespace DigitalTrees.Sim
{
    /// §2: направления 0 вверх, 1 вправо, 2 вниз, 3 влево. Диагоналей нет.
    public static class Dir
    {
        public static readonly int[] DX = { 0, 1, 0, -1 };
        public static readonly int[] DY = { 1, 0, -1, 0 };
    }

    public enum CellKind : byte { Empty, Ground, Tree, Bud, Seed }
}