namespace DigitalTrees.Sim
{
    /// Фазы 5–6 (§9, §21): старение и конец жизни дерева (§10.3); статистики деревьев (§7.2) и данные устойчивости (§18).
    public static class LifeSystem
    {
        /// age++; при age ≥ MaxAge: каждая надземная Bud → Seed с текущей энергией (порог MinSeedEnergy применяет SeedFromParent),
        /// всё остальное (в том числе подземные Bud) удаляется, дерево удаляется.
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
                    bool bud = C.IsBud[ci] != 0 && C.IsRoot[ci] == 0;   // §17.3: подземные Bud Seed не дают
                    w.RemoveCell(ci);                                    // последняя клетка освободит дерево
                    if (bud) w.SeedFromParent(x, y, e, g);
                    ci = next;
                }
            }
            w.NoDirty = false;
        }

        /// 6a: масса и энергия по всем клеткам, высота по надземным (§7.2), нагрузка, опора, CoM, lean, margin (§18).
        public static void Stats(World w)
        {
            var Tr = w.Tr; var C = w.C;
            bool stab = w.P.StabilityEnabled;
            for (int t = 0; t < Tr.High; t++) if (Tr.Alive[t]) Reset(Tr, t);
            for (int i = 0; i < C.High; i++) if (C.Alive[i]) Add(w, i, stab);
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