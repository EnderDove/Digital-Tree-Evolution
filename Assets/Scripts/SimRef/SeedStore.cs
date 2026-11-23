// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §14.2: Seed массивами, растут вдвое при заполнении; индексы стабильны (free-list).
    /// Moved: номер тика последнего движения (§14.3.1: не больше одного движения за тик).
    /// RestAt: индекс клетки (y*W+x), где Seed уже прошёл проверку скатывания при приземлении на объект; −1 если не лежит.
    public sealed class SeedStore
    {
        public bool[] Alive;
        public short[] X, Y;
        public int[] Energy, Life, Moved, RestAt;
        public Genome[] Gen;
        public int High, Count;
        public int[] free; public int freeN;


        public SeedStore(int cap)
        {
            Alive = new bool[cap]; X = new short[cap]; Y = new short[cap];
            Energy = new int[cap]; Life = new int[cap]; Moved = new int[cap]; RestAt = new int[cap]; Gen = new Genome[cap];
            free = new int[64];
        }

        void Grow()
        {
            int n = Alive.Length * 2;
            Array.Resize(ref Alive, n); Array.Resize(ref X, n); Array.Resize(ref Y, n);
            Array.Resize(ref Energy, n); Array.Resize(ref Life, n); Array.Resize(ref Moved, n);
            Array.Resize(ref RestAt, n); Array.Resize(ref Gen, n);
        }

        public int Alloc()
        {
            int i;
            if (freeN > 0) i = free[--freeN];
            else { if (High == Alive.Length) Grow(); i = High++; }
            Count++;
            RestAt[i] = -1;
            return i;
        }

        public void Free(int i)
        {
            if (freeN == free.Length) Array.Resize(ref free, freeN * 2);
            free[freeN++] = i; Count--;
        }
    }
}