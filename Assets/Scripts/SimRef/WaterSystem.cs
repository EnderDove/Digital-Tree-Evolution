// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Фаза 1b–1c (§17.6): предложение воды корнями и её потребление надземными клетками.
    /// Воды в клетках нет: только баланс тика. Порядок «кто успел» = порядок индексов клеток (детерминирован).
    /// без воды приход клетки умножается на DryIncomeFactor
    public static class WaterSystem
    {
        public static void Apply(World w)
        {
            var Tr = w.Tr; var C = w.C; var P = w.P;
            for (int t = 0; t < Tr.High; t++)
                if (Tr.Alive[t]) { Tr.Supply[t] = 0; Tr.Water[t] = 0; Tr.Demand[t] = 0; }
            if (!P.WaterEnabled) return;                    // потенциальный приход сохраняется у всех клеток

            int W = w.W, use = P.WaterUse;
            var cellAt = w.CellAt;
            for (int i = 0; i < C.High; i++)                // 1b: вклад корней
            {
                if (!C.Alive[i] || C.IsRoot[i] == 0) continue;
                int x = C.X[i], y = C.Y[i];
                int l = cellAt[y * W + (x == 0 ? W - 1 : x - 1)], r = cellAt[y * W + (x == W - 1 ? 0 : x + 1)];
                bool crowd = l >= 0 && C.IsRoot[l] != 0 && r >= 0 && C.IsRoot[r] != 0;   // §17.5: середина отрезка из 3+ корней
                Tr.Supply[C.TreeId[i]] += crowd ? w.WaterRateCrowded[y] : w.WaterRate[y];
            }
            for (int t = 0; t < Tr.High; t++)
                if (Tr.Alive[t]) Tr.Water[t] = Tr.Supply[t];

            for (int i = 0; i < C.High; i++)                // 1c: потребление надземными клетками
            {
                if (!C.Alive[i] || C.IsRoot[i] != 0 || C.Income[i] <= 0) continue;
                int t = C.TreeId[i];
                Tr.Demand[t] += use;
                if (Tr.Water[t] >= use) Tr.Water[t] -= use;
                else C.Income[i] = (int)Math.Round(C.Income[i] * P.DryIncomeFactor, MidpointRounding.AwayFromZero); 
            }
        }
    }
}