// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
namespace DigitalTrees.SimRef
{
    /// §5.1–5.2: рост Bud по направлениям строки r.
    public static class Growth
    {
        public static void Grow(World w, int ci, int r)
        {
            var C = w.C; var T = w.T; int W = w.W, H = w.H;
            int t = C.TreeId[ci], x = C.X[ci], y = C.Y[ci];
            byte[] D = w.Tr.Gen[t].D;
            int b = r * Genome.Cols, mask = 0, n = 0;

            for (int d = 0; d < 4; d++)                     // разрешено: dirs ≤ 15 и клетка Empty/Seed
            {
                if (D[b + d] > 15) continue;
                int ny = y + Dir.DY[d];
                if (ny < 0 || ny >= H) continue;
                int nx = x + Dir.DX[d];
                if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                if (w.CellAt[ny * W + nx] >= 0) continue;
                mask |= 1 << d; n++;
            }
            if (n == 0) { C.IsBud[ci] = 0; return; }      // n = 0: Tree, ничего не платит

            int cost = w.P.GrowCost * n;
            if (C.Energy[ci] < cost) return;                // копит энергию, ничего не платит
            C.Energy[ci] -= cost;

            for (int d = 0; d < 4; d++)
            {
                if (((mask >> d) & 1) == 0) continue;
                int ny = y + Dir.DY[d];
                int nx = x + Dir.DX[d];
                if (nx < 0) nx = W - 1; else if (nx >= W) nx = 0;
                int c = w.CellAt[ny * W + nx];              // перечитываем: сюда мог сдвинуться вытесненный Seed
                w.AddCell(t, D[b + d], true, w.P.SproutStartEnergy, nx, ny);
                if (c <= -2) w.DisplaceSeed(-2 - c, nx, ny);
            }
            C.IsBud[ci] = 0;                              // массивы могли смениться при росте: читаем поле заново
        }
    }
}