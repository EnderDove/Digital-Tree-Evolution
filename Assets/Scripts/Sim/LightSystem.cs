using System;

namespace DigitalTrees.Sim
{
    /// Фаза 1 (§4.1–4.3, §9.1, §14.4): свет и приход каждой клетки дерева.
    public static class LightSystem
    {
        public static void ComputeLight(World w)
        {
            int W = w.W, H = w.H, lmax = w.P.LightMax, step = Math.Max(1, w.P.LevelStep);
            var cellAt = w.CellAt; var C = w.C;
            for (int x = 0; x < W; x++)
            {
                int remaining = w.ColCount[x];
                if (remaining == 0) continue;               // считаются только столбцы с деревьями
                int L = lmax, low = w.T.Height[x];
                for (int y = H - 1; y >= low && remaining > 0; y--)
                {
                    int ci = cellAt[y * W + x];
                    if (ci >= 0)                            // клетка дерева (Bud или Tree)
                    {
                        C.Income[ci] = (y / step) * (L > 0 ? L : 0);   // потенциальный приход (до воды, §17.6)
                        C.Full[ci] = (byte)(L == lmax ? 1 : 0);        // полный свет
                        L--; remaining--;
                    }
                    else if (L < lmax) L++;                 // Empty и Seed: Seed не затеняет (§11.1)
                }
            }
        }
    }
}