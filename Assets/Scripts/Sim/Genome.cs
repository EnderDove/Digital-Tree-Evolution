using System;

namespace DigitalTrees.Sim
{
    /// §6, §14.2: неизменяемый геном, byte[160]. Строка r занимает байты 10r..10r+9:
    /// dirs[0..3], cond, condParam, cmd, cmdParam, to, rate.
    public sealed class Genome
    {
        public const int Rows = 16, Cols = 10, Size = 160;
        public const int ToCol = 8, RateCol = 9;
        /// Максимум для каждого из 10 полей строки.
        public static readonly int[] FieldMax = { 31, 31, 31, 31, 63, 63, 31, 63, 15, 63 };
        /// to (0–15) → маска направлений (бит d = направление d: 0 вверх, 1 вправо, 2 вниз, 3 влево).
        /// 0 никому; 1–4 одному; 5–10 двум; 11–14 трём; 15 всем четырём.
        public static readonly int[] ToMask = { 0, 1, 2, 4, 8, 3, 5, 9, 6, 10, 12, 7, 11, 13, 14, 15 };

        public readonly byte[] D;

        /// Родитель в линии мутаций: заполняет только Mutate (у стартовых, загруженных и случайных геномов null).
        /// Нужен слою отображения, чтобы наследовать цвет линии (§16.3). Симуляция его не читает.
        /// Отображение обнуляет ссылку, когда учло геном, чтобы цепочка предков не копилась в памяти.
        public Genome Parent;

        /// Принимает владение массивом (не менять снаружи).
        public Genome(byte[] data) { D = data; }

        /// §12.2: каждое из Size чисел равномерно в диапазоне своего поля.
        public static Genome Random(Rng r)
        {
            var d = new byte[Size];
            for (int i = 0; i < Size; i++) d[i] = (byte)r.NextInt(FieldMax[i % Cols] + 1);
            return new Genome(d);
        }

        /// §12.1: k из [kMin..kMax] различных строк, в каждой одно из полей заменяется равномерным значением.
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
            return new Genome(d) { Parent = this };
        }
    }
}