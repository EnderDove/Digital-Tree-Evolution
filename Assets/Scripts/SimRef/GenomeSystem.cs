// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Фаза 8 (§18, §12.5): обход строк сверху вниз, внутри строки случайно; каждая живая клетка выполняет §12.4.
    public static class GenomeSystem
    {
        public static void Step(World w)
        {
            var C = w.C; int tick = w.Tick;
            int hi = Math.Min(C.RowMax, w.H - 1);
            for (int y = hi; y >= C.RowMin; y--)
            {
                int n = C.RowCount[y];
                if (n == 0) continue;
                if (w.Scratch.Length < n) Array.Resize(ref w.Scratch, Math.Max(n, w.Scratch.Length * 2));
                Array.Copy(C.Rows[y], w.Scratch, n);        // список строки меняется по ходу: работаем с копией
                w.R.Shuffle(w.Scratch, 0, n);               // ГСЧ расходуется всегда: порядок и детерминизм не меняются
                for (int k = 0; k < n; k++)
                {
                    int ci = w.Scratch[k];
                    // умершая клетка и клетка, родившаяся в этом тике (в том числе на переиспользованном индексе), не действуют
                    if (!C.Alive[ci] || C.BirthTick[ci] == tick) continue;
                    Exec(w, ci);
                }
            }
        }

        /// §12.4: сон; условие строки g; истинно → команда, ложно → Bud растёт по своей строке.
        /// Tree и Root в строке из Genome.TreeIdleRows ничего не делают при любом исходе условия (и условие без ГСЧ),
        /// поэтому условие не вычисляется.
        static void Exec(World w, int ci)
        {
            var C = w.C;
            if (C.Sleep[ci] > 0) { C.Sleep[ci]--; return; }
            int g = C.Gene[ci], b = g * Genome.Cols;
            Genome gen = w.Tr.Gen[C.TreeId[ci]];
            if (C.IsBud[ci] == 0 && ((gen.TreeIdleRows >> g) & 1) != 0) return;
            byte[] D = gen.D;
            if (Conditions.Eval(w, ci, D[b + 4], D[b + 5])) Commands.Run(w, ci, D[b + 6], D[b + 7]);
            else if (C.IsBud[ci] != 0) Growth.Grow(w, ci, g);
        }
    }
}