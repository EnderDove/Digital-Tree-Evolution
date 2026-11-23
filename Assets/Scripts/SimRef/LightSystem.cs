// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Фаза 1 (§4.1–4.3, §4.5, §18): свет и потенциальный приход каждой надземной клетки.
    /// Обход по спискам строк C.Rows сверху вниз, а не по столбцам: память читается последовательно, воздух над
    /// деревьями не сканируется. Состояние столбца (L после последней клетки и её строка) лежит в World.LightL/LightY.
    /// Между двумя надземными клетками одного столбца есть только Empty и Seed (корни лежат ниже поверхности),
    /// поэтому L = min(LightMax, L_prev − 1 + число пустых строк между ними). Результат совпадает с построчным
    /// обходом столбцов (проверка: SelfTest.OptLight). Пишет также C.LightIn: L на входе в клетку.
    /// Внутри нет Alloc клеток, поэтому ссылки на массивы хранилища можно держать локально.
    public static class LightSystem
    {
        public static void ComputeLight(World w)
        {
            var C = w.C;
            int lmax = w.P.LightMax, step = Math.Max(1, w.P.LevelStep);
            int[] colL = w.LightL, colY = w.LightY, colStamp = w.LightStamp;
            int stamp = ++w.LightStampN;
            int[] income = C.Income; byte[] full = C.Full, isRoot = C.IsRoot; short[] xs = C.X, lightIn = C.LightIn;
            int hi = Math.Min(C.RowMax, w.H - 1), lo = Math.Max(C.RowMin, 0);
            for (int y = hi; y >= lo; y--)
            {
                int n = C.RowCount[y];
                if (n == 0) continue;
                int[] row = C.Rows[y];
                int lvl = y / step;                                         // §4.1: level(y)
                for (int k = 0; k < n; k++)
                {
                    int ci = row[k];
                    if (isRoot[ci] != 0) continue;                          // §4.3: Root и Rootlet не получают свет и не затеняют
                    int x = xs[ci], L;
                    if (colStamp[x] != stamp) { L = lmax; colStamp[x] = stamp; }          // выше в столбце клеток нет
                    else { L = colL[x] + (colY[x] - y - 1); if (L > lmax) L = lmax; }    // пустые строки возвращают свет
                    income[ci] = lvl * (L > 0 ? L : 0);                     // потенциальный приход (до воды, §5)
                    full[ci] = (byte)(L == lmax ? 1 : 0);                   // полный свет
                    lightIn[ci] = (short)L;
                    colL[x] = L - 1; colY[x] = y;                           // после клетки L уменьшается на 1
                }
            }
        }
    }
}