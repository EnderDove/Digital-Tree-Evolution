namespace DigitalTrees.Sim
{
    /// Фазы 5–6 (§9): старение и конец жизни дерева (§10.3); статистики деревьев (§7.2).
    public static class LifeSystem
    {
        /// age++; при age ≥ MaxAge: каждая Bud → Seed с текущей энергией (порог MinSeedEnergy не применяется),
        /// каждая Tree удаляется, дерево удаляется.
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
                    bool bud = C.IsBud[ci] != 0;
                    w.RemoveCell(ci);                       // последняя клетка освободит дерево
                    if (bud) w.SeedFromParent(x, y, e, g);
                    ci = next;
                }
            }
            w.NoDirty = false;
        }

        /// Масса, высота дерева (max h) и энергия (сумма E) пересчитываются один раз и замораживаются до следующего тика.
        public static void Stats(World w)
        {
            var Tr = w.Tr; var C = w.C;
            for (int t = 0; t < Tr.High; t++)
                if (Tr.Alive[t]) { Tr.Mass[t] = 0; Tr.Energy[t] = 0; Tr.Height[t] = int.MinValue; }
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                int t = C.TreeId[i];
                Tr.Mass[t]++; Tr.Energy[t] += C.Energy[i];
                int h = C.Y[i] - Tr.Y0[t] + 1;
                if (h > Tr.Height[t]) Tr.Height[t] = h;
            }
        }
    }
}