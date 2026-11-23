// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
namespace DigitalTrees.SimRef
{
    /// §14.6: xoshiro128**, зерно через splitmix64. Один поток, воспроизводим при одном зерне.
    public sealed class Rng
    {
        uint s0, s1, s2, s3;

        public Rng(long seed)
        {
            ulong x = (ulong)seed;
            s0 = SplitMix(ref x); s1 = SplitMix(ref x); s2 = SplitMix(ref x); s3 = SplitMix(ref x);
            if ((s0 | s1 | s2 | s3) == 0) s0 = 1;
        }

        static uint SplitMix(ref ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            ulong z = x;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (uint)((z ^ (z >> 31)) >> 32);
        }

        static uint Rotl(uint v, int k) { return (v << k) | (v >> (32 - k)); }

        public uint NextUInt()
        {
            uint result = Rotl(s1 * 5u, 7) * 9u;
            uint t = s1 << 9;
            s2 ^= s0; s3 ^= s1; s1 ^= s2; s0 ^= s3; s2 ^= t; s3 = Rotl(s3, 11);
            return result;
        }

        /// [0, n)
        public int NextInt(int n) { return (int)(((ulong)NextUInt() * (ulong)(uint)n) >> 32); }

        /// [lo, hiIncl]
        public int Range(int lo, int hiIncl) { return lo + NextInt(hiIncl - lo + 1); }

        public double NextDouble() { return NextUInt() * (1.0 / 4294967296.0); }

        public bool Chance(double p) { return NextDouble() < p; }

        /// Хеш состояния генератора (для FullHash). Случайные числа не расходует.
        public ulong StateHash()
        {
            ulong h = 14695981039346656037UL;
            h = (h ^ s0) * 1099511628211UL; h = (h ^ s1) * 1099511628211UL;
            h = (h ^ s2) * 1099511628211UL; h = (h ^ s3) * 1099511628211UL;
            return h;
        }

        /// Фишер-Йетс по a[start .. start+n)
        public void Shuffle(int[] a, int start, int n)
        {
            for (int i = n - 1; i > 0; i--)
            {
                int j = NextInt(i + 1);
                int t = a[start + i]; a[start + i] = a[start + j]; a[start + j] = t;
            }
        }
    }
}