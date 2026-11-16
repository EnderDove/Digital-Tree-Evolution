using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DigitalTrees.Sim;

namespace DigitalTrees.View
{
    /// §16: цвета растений. Слой отображения; симуляция цветов не хранит и не знает.
    ///
    /// Цвет линии выводится из генома, который растение несёт:
    ///  • геном без родителя (стартовый, случайный, загруженный): случайный цвет, ГСЧ засеян хешем содержимого генома;
    ///  • геном с родителем (Genome.Parent, ставит Mutate): если байты те же, цвет родителя; иначе цвет родителя,
    ///    сдвинутый по §16.3, ГСЧ засеян хешем содержимого потомка.
    /// Хеш вместо World.R даёт воспроизводимость (один RngSeed → те же цвета) без обращений к ГСЧ мира
    /// и независимо от того, в каком порядке и как часто рисуется карта.
    /// DEVIATION от §16.2/§16.6: загрузка того же файла генома даёт тот же цвет, а не новый случайный.
    ///
    /// Цвет геномов хранится в ConditionalWeakTable (живёт, пока жив геном). Цвет деревьев кэшируется по индексу дерева
    /// и пересчитывается, когда ссылка Tr.Gen[t] изменилась (новое дерево или переиспользованный индекс).
    public sealed class TreeColors
    {
        sealed class Box { public readonly PlantColor Col; public Box(PlantColor c) { Col = c; } }

        readonly ConditionalWeakTable<Genome, Box> table = new ConditionalWeakTable<Genome, Box>();
        readonly List<Genome> chain = new List<Genome>();
        Genome[] gen = new Genome[0];
        uint[] rgbTree = new uint[0], rgbBud = new uint[0];

        /// Новый мир: кэш по индексам деревьев сбрасывается (цвета геномов в таблице остаются, они привязаны к объектам).
        public void Reset() { Array.Clear(gen, 0, gen.Length); }

        /// Один раз перед отрисовкой: цвета всех живых деревьев.
        public void Update(TreeStore Tr)
        {
            Fit(Tr.Alive.Length);
            for (int t = 0; t < Tr.High; t++)
                if (Tr.Alive[t]) Refresh(Tr, t);
        }

        /// Цвет одного дерева (инспектор: дерево могло родиться после последней отрисовки).
        public void Ensure(TreeStore Tr, int t)
        {
            Fit(Tr.Alive.Length);
            Refresh(Tr, t);
        }

        /// 0xRRGGBB: Tree и клетки, закрашиваемые цветом растения. Перед вызовом должен пройти Update или Ensure.
        public uint Tree(int t) { return rgbTree[t]; }

        /// 0xRRGGBB: Bud (тот же оттенок и насыщенность, светлота 92 %).
        public uint Bud(int t) { return rgbBud[t]; }

        void Fit(int n)
        {
            if (gen.Length >= n) return;
            int m = Math.Max(n, gen.Length * 2);
            Array.Resize(ref gen, m); Array.Resize(ref rgbTree, m); Array.Resize(ref rgbBud, m);
        }

        void Refresh(TreeStore Tr, int t)
        {
            var g = Tr.Gen[t];
            if (ReferenceEquals(gen[t], g)) return;
            var c = Resolve(g).Col;
            gen[t] = g; rgbTree[t] = c.RgbTree(); rgbBud[t] = c.RgbBud();
        }

        /// Цвет генома. Цепочка предков обходится циклом (без рекурсии), у учтённых геномов Parent обнуляется.
        Box Resolve(Genome g)
        {
            Box known;
            if (table.TryGetValue(g, out known)) return known;

            chain.Clear();
            Box pb = null;                                  // цвет родителя самого старого генома цепочки
            for (var c = g; c != null; c = c.Parent)
            {
                if (table.TryGetValue(c, out pb)) break;
                chain.Add(c);
            }

            for (int i = chain.Count - 1; i >= 0; i--)      // от старого к новому
            {
                var c = chain[i]; var p = c.Parent;
                Box nb;
                if (p == null || pb == null) nb = new Box(PlantColor.Random(new Rng(Hash(c.D))));
                else if (SameBytes(c.D, p.D)) nb = pb;
                else nb = new Box(pb.Col.Shifted(new Rng(Hash(c.D))));
                table.Add(c, nb);
                c.Parent = null;                            // предки больше не нужны: цвет уже записан
                pb = nb;
            }
            chain.Clear();
            return pb;
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        /// FNV-1a по байтам генома.
        static long Hash(byte[] d)
        {
            ulong h = 14695981039346656037UL;
            for (int i = 0; i < d.Length; i++) { h ^= d[i]; h *= 1099511628211UL; }
            return (long)h;
        }
    }
}
