// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
namespace DigitalTrees.SimRef
{
    /// Фазы 5–6 (§18): старение и конец жизни дерева (§10.4); статистики деревьев (§7.2) и данные устойчивости (§9).
    public static class LifeSystem
    {
        /// age++; при age ≥ MaxAge: каждая надземная Bud → Seed с текущей энергией (порог MinSeedEnergy применяет SeedFromParent),
        /// всё остальное (в том числе подземные Bud) удаляется, дерево удаляется (§10.4). Смертью в карте смертей не считается.
        public static void Age(World w)
        {
            var Tr = w.Tr; var C = w.C;
            w.NoDirty = true;
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t]) continue;
                if (++Tr.Age[t] < w.P.MaxAge) continue;
                w.EndedTrees++;
                var g = Tr.Gen[t];
                for (int ci = Tr.Head[t]; ci >= 0;)
                {
                    int next = C.Next[ci];
                    int x = C.X[ci], y = C.Y[ci], e = C.Energy[ci];
                    bool bud = C.IsBud[ci] != 0 && C.IsRoot[ci] == 0;   // §10.4: подземные Bud Seed не дают
                    w.RemoveCell(ci, false);                             // последняя клетка освободит дерево
                    if (bud) w.SeedFromParent(x, y, e, g);
                    ci = next;
                }
            }
            w.NoDirty = false;
        }

        /// 6a: масса и энергия по всем клеткам, высота по надземным (§7.2), нагрузка, опора, CoM, lean, margin (§9.2).
        /// Один проход по клеткам с локальными ссылками на массивы (внутри нет Alloc). Эквивалентно Recompute для каждого дерева
        /// (проверка: SelfTest.OptStats).
        public static void Stats(World w)
        {
            var Tr = w.Tr; var C = w.C;
            bool stab = w.P.StabilityEnabled;
            for (int t = 0; t < Tr.High; t++) if (Tr.Alive[t]) Reset(Tr, t);

            int W = w.W, n = C.High;
            bool[] alive = C.Alive; int[] treeId = C.TreeId, energy = C.Energy;
            byte[] isRoot = C.IsRoot, anch = C.Anch; short[] xs = C.X, ys = C.Y;
            int[] mass = Tr.Mass, height = Tr.Height, y0 = Tr.Y0, x0 = Tr.X0, sumDx = Tr.SumDx, loadN = Tr.LoadN, supMin = Tr.SupMin, supMax = Tr.SupMax;
            long[] tEnergy = Tr.Energy;
            for (int i = 0; i < n; i++)
            {
                if (!alive[i]) continue;
                int t = treeId[i];
                mass[t]++; tEnergy[t] += energy[i];
                bool root = isRoot[i] != 0;
                if (!root) { int h = ys[i] - y0[t] + 1; if (h > height[t]) height[t] = h; }
                if (!stab) continue;
                int dx = StabilitySystem.Dx(xs[i], x0[t], W);
                if (!root) { sumDx[t] += dx; loadN[t]++; }
                if (anch[i] != 0)
                {
                    if (dx < supMin[t]) supMin[t] = dx;
                    if (dx > supMax[t]) supMax[t] = dx;
                }
            }
            for (int t = 0; t < Tr.High; t++) if (Tr.Alive[t]) Finish(w, t, stab);
        }

        /// 6d: пересчёт одного дерева по списку Head / Next.
        public static void Recompute(World w, int t)
        {
            var Tr = w.Tr; var C = w.C;
            bool stab = w.P.StabilityEnabled;
            Reset(Tr, t);
            for (int ci = Tr.Head[t]; ci >= 0; ci = C.Next[ci]) Add(w, ci, stab);
            Finish(w, t, stab);
        }

        static void Reset(TreeStore Tr, int t)
        {
            Tr.Mass[t] = 0; Tr.Energy[t] = 0; Tr.Height[t] = int.MinValue;
            Tr.SumDx[t] = 0; Tr.LoadN[t] = 0; Tr.SupMin[t] = int.MaxValue; Tr.SupMax[t] = int.MinValue;
        }

        static void Add(World w, int i, bool stab)
        {
            var C = w.C; var Tr = w.Tr; int t = C.TreeId[i];
            Tr.Mass[t]++; Tr.Energy[t] += C.Energy[i];
            bool root = C.IsRoot[i] != 0;
            if (!root) { int h = C.Y[i] - Tr.Y0[t] + 1; if (h > Tr.Height[t]) Tr.Height[t] = h; }
            if (!stab) return;
            int dx = StabilitySystem.Dx(C.X[i], Tr.X0[t], w.W);
            if (!root) { Tr.SumDx[t] += dx; Tr.LoadN[t]++; }
            if (C.Anch[i] != 0)
            {
                if (dx < Tr.SupMin[t]) Tr.SupMin[t] = dx;
                if (dx > Tr.SupMax[t]) Tr.SupMax[t] = dx;
            }
        }

        static void Finish(World w, int t, bool stab)
        {
            var Tr = w.Tr;
            if (Tr.Height[t] == int.MinValue) Tr.Height[t] = 0;     // DEVIATION: остались только корни
            if (stab) StabilitySystem.Finish(w, t);
            else { Tr.Com[t] = 0; Tr.Lean[t] = 0; Tr.Margin[t] = 0; }
        }
    }
}