// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// Фаза 2b (§8.2): постоянная передача энергии по геному (столбцы to и rate).
    /// Клетка отдаёт rate энергии поровну своим существующим соседям в выбранных направлениях (floor(rate/k) каждому,
    /// остаток остаётся у неё). Нет соседа в направлении: доля достаётся остальным; нет ни одного: ничего.
    /// Если энергии на q·k не хватает, клетка отдаёт всё, что есть (поровну), и умирает.
    /// Синхронно: решение клетки зависит только от её собственной энергии и наличия соседей, изменения копятся в XferDelta
    /// и применяются после прохода. Без ГСЧ.
    /// AccrueApply делает фазы 2 и 2b одним проходом: энергия клетки обновляется (E += income − upkeep) прямо перед её
    /// решением. Результат тот же, что у EnergySystem.Accrue + Apply (проверка: SelfTest.OptEnergy).
    /// XferDelta между вызовами всегда нулевой: применяются и обнуляются только затронутые клетки (XferTouched).
    public static class TransferSystem
    {
        public static void Apply(World w) { Run(w, false); }

        public static void AccrueApply(World w) { Run(w, true); }

        static void Run(World w, bool accrue)
        {
            var C = w.C; var Tr = w.Tr; var P = w.P;
            int n = C.High;
            if (w.XferDelta.Length < n) Array.Resize(ref w.XferDelta, Math.Max(n, w.XferDelta.Length * 2));
            int[] delta = w.XferDelta, nb = w.XferNb, touched = w.XferTouched;
            bool[] alive = C.Alive; int[] energy = C.Energy, income = C.Income, treeId = C.TreeId;
            byte[] genes = C.Gene, isRoot = C.IsRoot;
            Genome[] gens = Tr.Gen;
            int up = P.Upkeep, ru = P.RootUpkeep, tn = 0, dn = 0;

            for (int i = 0; i < n; i++)
            {
                if (!alive[i]) continue;
                int e = energy[i];
                if (accrue) { e += income[i] - (isRoot[i] != 0 ? ru : up); energy[i] = e; }
                Genome g = gens[treeId[i]];
                int gn = genes[i];
                if (((g.XferRows >> gn) & 1) == 0) continue;                // to = 0 или rate = 0
                byte[] D = g.D;
                int b = gn * Genome.Cols;
                int rate = D[b + Genome.RateCol];
                int mask = Genome.ToMask[D[b + Genome.ToCol]];
                int k = 0;
                for (int d = 0; d < 4; d++)
                {
                    if (((mask >> d) & 1) == 0) continue;
                    int c = Commands.OwnNeighbor(w, i, d);
                    if (c >= 0) nb[k++] = c;
                }
                if (k == 0) continue;
                int q = rate / k;
                if (q == 0) continue;
                if (tn + 5 > touched.Length) { Array.Resize(ref touched, touched.Length * 2); w.XferTouched = touched; }
                if (e >= q * k)
                {
                    for (int j = 0; j < k; j++) { delta[nb[j]] += q; touched[tn++] = nb[j]; }
                    delta[i] -= q * k; touched[tn++] = i;
                }
                else
                {
                    int q2 = (e > 0 ? e : 0) / k;                           // отдаёт всё, что есть; остаток сгорает
                    if (q2 > 0) for (int j = 0; j < k; j++) { delta[nb[j]] += q2; touched[tn++] = nb[j]; }
                    if (dn == w.XferDying.Length) Array.Resize(ref w.XferDying, dn * 2);
                    w.XferDying[dn++] = i;
                }
            }
            for (int j = 0; j < tn; j++)
            {
                int idx = touched[j], d = delta[idx];
                if (d == 0) continue;                                        // повтор в списке или нулевая сумма
                if (alive[idx]) energy[idx] += d;
                delta[idx] = 0;
            }
            for (int j = 0; j < dn; j++) { w.RemoveCell(w.XferDying[j]); w.GiveDeaths++; }   // дерево помечается на связность (фаза 4)
        }
    }
}