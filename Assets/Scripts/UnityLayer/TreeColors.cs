using System;
using System.Collections.Generic;
using DigitalTrees.SimNative;
using Unity.Collections;

namespace DigitalTrees.View
{
    /// §16: цвета растений по id генома. Правила те же, что раньше:
    ///  • геном без родителя (стартовый, случайный, загруженный, засев): случайный цвет, ГСЧ засеян хешем байтов;
    ///  • мутант: байты те же, цвет родителя; иначе цвет родителя, сдвинутый по §16.3 (ГСЧ засеян хешем байтов потомка).
    /// События от симуляции (id, родитель, same, хеш) обрабатываются в порядке создания на точке синхронизации.
    /// Таблицы RGB (NativeArray) читает ColorizeJob; растут только на точке синхронизации (джобы не работают).
    public sealed unsafe class TreeColors : IDisposable
    {
        PlantColor[] cols = new PlantColor[0];
        bool[] has = new bool[0];
        NativeArray<uint> treeTab, budTab;
        int cap;

        public NativeArray<uint> TreeTable { get { Init(); return treeTab; } }
        public NativeArray<uint> BudTable { get { Init(); return budTab; } }

        void Init()
        {
            if (treeTab.IsCreated) return;
            cap = 1024;
            treeTab = new NativeArray<uint>(cap, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            budTab = new NativeArray<uint>(cap, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            cols = new PlantColor[cap]; has = new bool[cap];
        }

        /// Новый мир: все слоты недействительны.
        public void Reset()
        {
            Init();
            Array.Clear(has, 0, cap);
            for (int i = 0; i < cap; i++) { treeTab[i] = 0; budTab[i] = 0; }
        }

        public void EnsureCapacity(int n)
        {
            Init();
            if (n <= cap) return;
            int m = Math.Max(n, cap * 2);
            var nt = new NativeArray<uint>(m, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            var nb = new NativeArray<uint>(m, Allocator.Persistent, NativeArrayOptions.ClearMemory);
            NativeArray<uint>.Copy(treeTab, nt, cap); NativeArray<uint>.Copy(budTab, nb, cap);
            treeTab.Dispose(); budTab.Dispose(); treeTab = nt; budTab = nb;
            Array.Resize(ref cols, m); Array.Resize(ref has, m);
            cap = m;
        }

        void Set(int id, PlantColor c)
        {
            cols[id] = c; has[id] = true; treeTab[id] = c.RgbTree(); budTab[id] = c.RgbBud();
        }

        /// rec: n записей по 5 int (id, parent, same, hashLo, hashHi) в порядке создания.
        public void Process(List<int> rec, int n)
        {
            Init();
            for (int k = 0; k < n; k++)
            {
                int b = k * GenomeTable.EvStride;
                int id = rec[b], parent = rec[b + 1];
                bool same = rec[b + 2] != 0;
                long hash = ((long)(uint)rec[b + 4] << 32) | (uint)rec[b + 3];
                EnsureCapacity(id + 1);
                if (parent < 0 || parent >= cap || !has[parent]) Set(id, PlantColor.Random(new Rng(hash)));
                else if (same) Set(id, cols[parent]);
                else Set(id, cols[parent].Shifted(new Rng(hash)));
            }
        }

        /// Запасной путь при переполнении очереди событий: деревьям без цвета выдаётся случайный цвет по хешу байтов.
        public void EnsureTrees(Simulation sim)
        {
            Init();
            SimData* w = sim.D; ref TreeStore Tr = ref w->Tr;
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t]) continue;
                int gid = Tr.GenId[t];
                EnsureCapacity(gid + 1);
                if (has[gid]) continue;
                GenomeRec* r = w->G.Rec(gid);
                Set(gid, PlantColor.Random(new Rng(GenomeOps.Fnv(r->D))));
            }
        }

        /// 0xRRGGBB: Tree и клетки, закрашиваемые цветом растения.
        public uint Tree(int id) { return (uint)id < (uint)cap && has[id] ? treeTab[id] : 0x808080u; }

        /// 0xRRGGBB: Bud (тот же оттенок и насыщенность, светлота 92 %).
        public uint Bud(int id) { return (uint)id < (uint)cap && has[id] ? budTab[id] : 0xB0B0B0u; }

        public void Dispose()
        {
            if (treeTab.IsCreated) treeTab.Dispose();
            if (budTab.IsCreated) budTab.Dispose();
            cap = 0;
        }
    }
}