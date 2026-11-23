// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §10.2: связность деревьев. Проверяются только деревья, где кто-то умер или отделился (Dirty).
    public static class ConnectivitySystem
    {
        /// §10.1: клетка закреплена, если хотя бы один из 4 соседей это Ground (с замыканием по x), либо сама в рельефе.
        /// Граница мира сама клетку не закрепляет: сосед вне карты не считается Ground.
        public static bool Anchored(World w, int x, int y)
        {
            if (y < w.T.Height[x]) return true;             // §10.1: сама внутри рельефа (Root, Rootlet)
            for (int d = 0; d < 4; d++)
            {
                int ny = y + Dir.DY[d];
                if (ny < 0 || ny >= w.H) continue;
                int nx = x + Dir.DX[d];
                if (nx < 0) nx = w.W - 1; else if (nx >= w.W) nx = 0;
                if (ny < w.T.Height[nx]) return true;
            }
            return false;
        }

        public static void Process(World w)
        {
            if (w.DirtyN == 0) return;
            w.NoDirty = true;                               // удаления внутри проверки не помечают деревья заново
            for (int i = 0; i < w.DirtyN; i++)
            {
                int t = w.DirtyList[i];
                bool was = w.Tr.Dirty[t];
                w.Tr.Dirty[t] = false;
                if (was && w.Tr.Alive[t]) CheckTree(w, t);
            }
            w.DirtyN = 0;
            w.NoDirty = false;
        }

        /// Заливка по своим клеткам (включая Root и Rootlet) от НАДЗЕМНЫХ закреплённых клеток. Всё, до чего заливка
        /// не дошла, удаляется: отвалившаяся крона и корни, потерявшие связь с надземной частью (иначе они
        /// продолжали бы поставлять воду, §5.3). Любая надземная клетка рядом с корнем закреплена сама (сосед в рельефе),
        /// поэтому корни, прилегающие к стволу, всегда достижимы.
        static void CheckTree(World w, int t)
        {
            var C = w.C; var Tr = w.Tr; int W = w.W, H = w.H;
            int need = Tr.Cells[t];
            if (w.Stack.Length < need) Array.Resize(ref w.Stack, Math.Max(need, w.Stack.Length * 2));
            int[] st = w.Stack;
            int stamp = ++w.VisitStamp, sp = 0;
            bool anyAnch = false;

            for (int ci = Tr.Head[t]; ci >= 0; ci = C.Next[ci])
                if (C.Anch[ci] != 0)
                {
                    anyAnch = true;
                    if (C.IsRoot[ci] == 0) { C.Visit[ci] = stamp; st[sp++] = ci; }
                }
            if (sp == 0) { Dissolve(w, t, !anyAnch); return; }

            int held = sp;
            while (sp > 0)
            {
                int ci = st[--sp], x = C.X[ci], y = C.Y[ci];
                for (int d = 0; d < 4; d++)
                {
                    int ny = y + Dir.DY[d];
                    if (ny < 0 || ny >= H) continue;
                    int nx = x + Dir.DX[d];
                    if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                    int c = w.CellAt[ny * W + nx];
                    if (c >= 0 && C.TreeId[c] == t && C.Visit[c] != stamp)
                    { C.Visit[c] = stamp; st[sp++] = c; held++; }
                }
            }
            if (held == Tr.Cells[t]) return;

            // не держатся: отваливаются, энергия сгорает (Seed не создаются, §10.5)
            for (int ci = Tr.Head[t]; ci >= 0;)
            {
                int next = C.Next[ci];
                if (C.Visit[ci] != stamp) w.RemoveCell(ci);
                ci = next;
            }
        }

        /// Дерево без надземных закреплённых клеток исчезает целиком (§10.3).
        /// seeds = true (нет ни одной закреплённой клетки): надземные Bud становятся Seed (§10.3, §11.2).
        /// seeds = false (закреплены только Root и Rootlet): крона оторвана, поэтому Seed не создаются (§10.5).
        static void Dissolve(World w, int t, bool seeds)
        {
            var C = w.C; var g = w.Tr.Gen[t];               // после удаления последней клетки Gen обнулится
            for (int ci = w.Tr.Head[t]; ci >= 0;)
            {
                int next = C.Next[ci];
                int x = C.X[ci], y = C.Y[ci], e = C.Energy[ci];
                bool bud = seeds && C.IsBud[ci] != 0 && C.IsRoot[ci] == 0;
                w.RemoveCell(ci, !bud);                     // Bud, ушедшая в Seed, смертью не считается
                if (bud) w.SeedFromParent(x, y, e, g);
                ci = next;
            }
        }
    }
}