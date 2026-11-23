// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §3: рельеф, крутизна, таблицы расстояний до Ground. Не меняется после создания.
    public sealed class Terrain
    {
        public readonly int W, H, SensorMax;
        public readonly short[] Height;
        public byte[] DistLeft, DistRight;

        public Terrain(int w, int h, short[] height, int sensorMax)
        {
            W = w; H = h; Height = height;
            SensorMax = Math.Min(255, Math.Max(1, sensorMax));
            BuildTables();
        }

        /// Плоский рельеф (для тестов §4.5): Ground при y < level.
        public static Terrain Flat(int w, int h, int level, int sensorMax)
        {
            var a = new short[w];
            for (int i = 0; i < w; i++) a[i] = (short)level;
            return new Terrain(w, h, a, sensorMax);
        }

        /// §3.2: три октавы 2D-шума Перлина по окружности (шов замыкается), нормировка в [TerrainMin, TerrainMax].
        /// perlin подставляет Unity-слой (§14.1).
        public static Terrain Generate(SimParams p, Func<float, float, float> perlin)
        {
            int W = p.Width, H = p.Height;
            var r = new Rng(p.TerrainSeed);
            double oa = r.NextDouble() * 1000.0, ob = r.NextDouble() * 1000.0;
            double[] lam = { p.TerrainWavelength, p.TerrainWavelength / 4.0, p.TerrainWavelength / 10.0 };
            double[] wt = { 1.0, 0.5, 0.25 };
            var v = new double[W];
            double mn = double.MaxValue, mx = double.MinValue;
            for (int x = 0; x < W; x++)
            {
                double ang = 2.0 * Math.PI * x / W, s = 0;
                for (int o = 0; o < 3; o++)
                {
                    double R = W / (2.0 * Math.PI * lam[o]);
                    s += wt[o] * perlin((float)(R * Math.Cos(ang) + oa), (float)(R * Math.Sin(ang) + ob));
                }
                v[x] = s;
                if (s < mn) mn = s;
                if (s > mx) mx = s;
            }
            int lo = Math.Max(1, Math.Min(p.TerrainMin, p.TerrainMax));
            int hi = Math.Min(H - 2, Math.Max(p.TerrainMin, p.TerrainMax));
            if (hi < lo) hi = lo;
            var hgt = new short[W];
            for (int x = 0; x < W; x++)
            {
                double t = mx > mn ? (v[x] - mn) / (mx - mn) : 0.5;
                hgt[x] = (short)Math.Round(lo + t * (hi - lo));
            }
            return new Terrain(W, H, hgt, p.SensorMax);
        }

        /// §3.3: slope(x) = height[x+1] - height[x-1], индексы по модулю W.
        public int Slope(int x) { return Height[x == W - 1 ? 0 : x + 1] - Height[x == 0 ? W - 1 : x - 1]; }

        /// §3.3: distLeft/distRight. 0 = Ground прямо рядом; если Ground нет в пределах SensorMax, то SensorMax.
        /// Линейная рекурренция по кольцу строки (два прохода), мир замкнут по x (§3.4).
        void BuildTables()
        {
            DistLeft = new byte[W * H]; DistRight = new byte[W * H];
            int cap = SensorMax;
            for (int y = 0; y < H; y++)
            {
                int row = y * W, cur = cap;
                for (int i = 0; i < 2 * W; i++)
                {
                    int x = i % W, p = x == 0 ? W - 1 : x - 1;
                    cur = y < Height[p] ? 0 : Math.Min(cap, cur + 1);
                    if (i >= W) DistLeft[row + x] = (byte)cur;
                }
                cur = cap;
                for (int i = 0; i < 2 * W; i++)
                {
                    int x = W - 1 - i % W, p = x == W - 1 ? 0 : x + 1;
                    cur = y < Height[p] ? 0 : Math.Min(cap, cur + 1);
                    if (i >= W) DistRight[row + x] = (byte)cur;
                }
            }
        }
    }
}