// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §14: команды строки генома.
    public static class Commands
    {
        public static void Run(World w, int ci, int cmd, int prm)
        {
            var C = w.C;
            if (cmd <= 15) { if (C.IsBud[ci] != 0) Growth.Grow(w, ci, cmd); return; }
            if (cmd <= 19) { Transfer(w, ci, cmd - 16, prm); return; }
            if (cmd == 20) { C.Sleep[ci] = (ushort)prm; return; }
            if (cmd == 21) { Detach(w, ci); return; }
            if (cmd == 22) { Die(w, ci, prm); return; }
            if (cmd <= 26) { Pull(w, ci, cmd - 23, prm); return; }
            // 27–31: нет действия
        }

        /// Соседняя клетка того же дерева в направлении d или −1.
        internal static int OwnNeighbor(World w, int ci, int d)
        {
            int y = w.C.Y[ci] + Dir.DY[d];
            if (y < 0 || y >= w.H) return -1;
            int x = w.C.X[ci] + Dir.DX[d];
            if (x < 0) x = w.W - 1; else if (x >= w.W) x = 0;
            int c = w.CellAt[y * w.W + x];
            return c >= 0 && w.C.TreeId[c] == w.C.TreeId[ci] ? c : -1;
        }

        static void Transfer(World w, int ci, int d, int prm)
        {
            int n = OwnNeighbor(w, ci, d);
            if (n < 0) return;
            int a = Math.Min(w.P.TransferFactor * prm, w.C.Energy[ci]);
            if (a <= 0) return;
            w.C.Energy[ci] -= a; w.C.Energy[n] += a;
        }

        static void Pull(World w, int ci, int d, int prm)
        {
            int n = OwnNeighbor(w, ci, d);
            if (n < 0) return;
            int a = Math.Min(w.P.PullFactor * prm, w.C.Energy[n]);
            if (a <= 0) return;
            w.C.Energy[ci] += a; w.C.Energy[n] -= a;
        }

        /// Команда 21: Bud с E ≥ MinSeedEnergy отделяется и становится Seed со всей энергией.
        static void Detach(World w, int ci)
        {
            var C = w.C;
            if (C.IsBud[ci] == 0 || C.IsRoot[ci] != 0 || C.Energy[ci] < w.P.MinSeedEnergy) return;   // §11.2, §14
            int x = C.X[ci], y = C.Y[ci], e = C.Energy[ci];
            var g = w.Tr.Gen[C.TreeId[ci]];                 // до RemoveCell: последняя клетка освободит дерево
            w.RemoveCell(ci, false); // клетка ушла в Seed: смертью не считается.
            w.SeedFromParent(x, y, e, g);
        }

        /// Команда 22: floor(E·cmdParam/63) делится поровну между своими соседями (остаток сгорает), клетка умирает.
        static void Die(World w, int ci, int prm)
        {
            var C = w.C;
            int amount = (int)((long)C.Energy[ci] * prm / 63);
            int m = 0;
            for (int d = 0; d < 4; d++) if (OwnNeighbor(w, ci, d) >= 0) m++;
            if (m > 0 && amount >= m)
            {
                int share = amount / m;
                for (int d = 0; d < 4; d++)
                {
                    int n = OwnNeighbor(w, ci, d);
                    if (n >= 0) C.Energy[n] += share;
                }
            }
            w.RemoveCell(ci);
        }
    }
}