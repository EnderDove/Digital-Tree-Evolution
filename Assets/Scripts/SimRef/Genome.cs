// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §12.1: неизменяемый геном, byte[160]. Строка r занимает байты 10r..10r+9:
    /// dirs[0..3], cond, condParam, cmd, cmdParam, to, rate.
    public sealed class Genome
    {
        public const int Rows = 16, Cols = 10, Size = 160;
        public const int ToCol = 8, RateCol = 9;
        /// Максимум для каждого из 10 полей строки (§12.2).
        public static readonly int[] FieldMax = { 31, 31, 31, 31, 63, 63, 31, 63, 15, 63 };
        /// to (0–15) → маска направлений (бит d = направление d: 0 вверх, 1 вправо, 2 вниз, 3 влево), §12.3.
        /// 0 никому; 1–4 одному; 5–10 двум; 11–14 трём; 15 всем четырём.
        public static readonly int[] ToMask = { 0, 1, 2, 4, 8, 3, 5, 9, 6, 10, 12, 7, 11, 13, 14, 15 };

        public readonly byte[] D;

        /// Маска строк (бит g), у которых есть постоянная передача (§8.2): to ≠ 0 и rate ≠ 0.
        /// Считается один раз в конструкторе (геном неизменяем); правил не меняет, только ускоряет TransferSystem.
        public readonly ushort XferRows;

        /// Маска строк (бит g), в которых клетка Tree или Root (не Bud) заведомо ничего не делает (§12.4, §14):
        /// команда 0–15, 21 или 27–31 и условие не 21 (единственное условие с броском ГСЧ, остальные без побочных эффектов).
        /// GenomeSystem пропускает для таких клеток вычисление условия.
        public readonly ushort TreeIdleRows;

        /// Родитель в линии мутаций: заполняет только Mutate (у стартовых, загруженных и случайных геномов null).
        /// Нужен слою отображения, чтобы наследовать цвет линии (§16.3). Симуляция его не читает.
        /// Отображение обнуляет ссылку, когда учло геном, чтобы цепочка предков не копилась в памяти.
        public Genome Parent;

        /// Принимает владение массивом (не менять снаружи).
        public Genome(byte[] data)
        {
            D = data;
            int x = 0, idle = 0;
            for (int r = 0; r < Rows; r++)
            {
                int b = r * Cols, cmd = data[b + 6];
                if (data[b + RateCol] != 0 && ToMask[data[b + ToCol]] != 0) x |= 1 << r;
                if (data[b + 4] != 21 && (cmd <= 15 || cmd == 21 || cmd >= 27)) idle |= 1 << r;
            }
            XferRows = (ushort)x; TreeIdleRows = (ushort)idle;
        }

        /// §17.3: каждое из Size чисел равномерно в диапазоне своего поля (§12.2).
        public static Genome Random(Rng r)
        {
            var d = new byte[Size];
            for (int i = 0; i < Size; i++) d[i] = (byte)r.NextInt(FieldMax[i % Cols] + 1);
            return new Genome(d);
        }

        /// §12.7: k из [kMin..kMax] различных строк, в каждой одно из полей заменяется равномерным значением.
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