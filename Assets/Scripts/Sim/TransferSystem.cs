using System;

namespace DigitalTrees.Sim
{
    /// Фаза 2b: постоянная передача энергии по геному (столбцы to и rate).
    /// Клетка отдаёт rate энергии поровну своим существующим соседям в выбранных направлениях (floor(rate/k) каждому,
    /// остаток остаётся у неё). Нет соседей в направлении: доля достаётся остальным; нет ни одного: ничего.
    /// Если энергии на q·k не хватает, клетка отдаёт всё, что есть (поровну), и умирает.
    /// Синхронно: решения по снимку энергии на начало фазы, изменения копятся в XferDelta. Без ГСЧ.
    public static class TransferSystem
    {
        public static void Apply(World w)
        {
            var C = w.C; var Tr = w.Tr;
            int n = C.High;
            if (w.XferDelta.Length < n) Array.Resize(ref w.XferDelta, Math.Max(n, w.XferDelta.Length * 2));
            var delta = w.XferDelta; var nb = w.XferNb;
            Array.Clear(delta, 0, n);
            int dn = 0;
            for (int i = 0; i < n; i++)
            {
                if (!C.Alive[i]) continue;
                byte[] D = Tr.Gen[C.TreeId[i]].D;
                int b = C.Gene[i] * Genome.Cols;
                int rate = D[b + Genome.RateCol];
                if (rate == 0) continue;
                int mask = Genome.ToMask[D[b + Genome.ToCol]];
                if (mask == 0) continue;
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
                int e = C.Energy[i];
                if (e >= q * k)
                {
                    for (int j = 0; j < k; j++) delta[nb[j]] += q;
                    delta[i] -= q * k;
                }
                else
                {
                    int q2 = (e > 0 ? e : 0) / k;               // отдаёт всё, что есть; остаток сгорает
                    if (q2 > 0) for (int j = 0; j < k; j++) delta[nb[j]] += q2;
                    if (dn == w.XferDying.Length) Array.Resize(ref w.XferDying, dn * 2);
                    w.XferDying[dn++] = i;
                }
            }
            for (int i = 0; i < n; i++)
                if (delta[i] != 0 && C.Alive[i]) C.Energy[i] += delta[i];
            for (int j = 0; j < dn; j++) { w.RemoveCell(w.XferDying[j]); w.GiveDeaths++; }   // дерево помечается на связность (фаза 4)
        }
    }
}