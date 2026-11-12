using System;

namespace DigitalTrees.Sim
{
    /// §6, §14.2: неизменяемый геном, byte[128]. Строка r занимает байты 8r..8r+7:
    /// dirs[0..3], cond, condParam, cmd, cmdParam.
    public sealed class Genome
    {
        public const int Rows = 16, Cols = 8, Size = 128;
        /// Максимум для каждого из 8 полей строки (§6.1).
        public static readonly int[] FieldMax = { 31, 31, 31, 31, 63, 63, 31, 63 };

        public readonly byte[] D;

        /// Принимает владение массивом (не менять снаружи).
        public Genome(byte[] data) { D = data; }

        /// §12.2: каждое из 128 чисел равномерно в диапазоне своего поля.
        public static Genome Random(Rng r)
        {
            var d = new byte[Size];
            for (int i = 0; i < Size; i++) d[i] = (byte)r.NextInt(FieldMax[i & 7] + 1);
            return new Genome(d);
        }

        /// §12.1: k из [kMin..kMax] различных строк, в каждой одно из 8 полей заменяется равномерным значением.
        public Genome Mutate(Rng r, int kMin, int kMax)
        {
            var d = (byte[])D.Clone();
            int lo = Math.Max(1, Math.Min(kMin, kMax));
            int hi = Math.Min(Rows, Math.Max(kMin, kMax));
            if (hi < lo) hi = lo;
            int k = r.Range(lo, hi), used = 0;
            for (int i = 0; i < k; i++)
            {
                int row;
                do row = r.NextInt(Rows); while (((used >> row) & 1) != 0);
                used |= 1 << row;
                int f = r.NextInt(Cols);
                d[row * Cols + f] = (byte)r.NextInt(FieldMax[f] + 1);
            }
            return new Genome(d);
        }
    }
}