// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace DigitalTrees.SimRef
{
    /// Порядок тика (§18), стартовый посев (§17.2), вымирание (§17.4), API для UI.
    public sealed class Simulation
    {
        public readonly World World;
        public long Extinctions;
        public bool Profile;                                // замер времени фаз для вкладки «Статистика» (§20)
        public readonly long[] PhaseTicks = new long[8];    // Stopwatch-тики по фазам 1–8
        static readonly FieldInfo[] LiveFields = BuildLiveFields();

        public SimParams P { get { return World.P; } }
        public int Tick { get { return World.Tick; } }

        /// Создаёт мир со своей копией параметров, рельефом из шума (§3.2) и стартовым посевом.
        public Simulation(SimParams p, Func<float, float, float> perlin)
            : this(p.Clone(), Terrain.Generate(p, perlin), true) { }

        /// Принимает владение p. Для тестов: autoSeed = false даёт пустой мир.
        public Simulation(SimParams p, Terrain t, bool autoSeed)
        {
            World = new World(p, t, p.RngSeed);             // таблицы воды строятся в конструкторе World
            World.InitWind();                               // §6.3, §17.1: до стартового посева
            if (autoSeed) SeedInitial();
        }

        /// Копирует в активные параметры только поля Л (§19, §23.7). Поля П остаются как при создании.
        public void ApplyLive(SimParams src)
        {
            for (int i = 0; i < LiveFields.Length; i++)
                LiveFields[i].SetValue(World.P, LiveFields[i].GetValue(src));
            World.RebuildWaterTables();
        }

        static FieldInfo[] BuildLiveFields()
        {
            var list = new List<FieldInfo>();
            foreach (var f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var a = (ParamAttribute)Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                if (a != null && a.Live) list.Add(f);
            }
            return list.ToArray();
        }

        public void Step()
        {
            var w = World;
            w.C.ShrinkRowBounds();
            w.RollBrokenWindow();
            if (w.TrackDelta) { w.SnapshotEnergy(); w.DeltaTick = w.Tick; }   // только для режима просмотра «Δ энергии»
            long t0 = Profile ? Stopwatch.GetTimestamp() : 0;
            w.StepWind();                                                   // 0 Ветер (в профиль фазы 1)
            LightSystem.ComputeLight(w);                                    // 1a Свет
            WaterSystem.Apply(w);               Mark(0, ref t0);            // 1b–1c Вода
            TransferSystem.AccrueApply(w);      Mark(1, ref t0);            // 2 Энергия и 2b Передача по геному одним проходом
            EnergySystem.Starve(w);             Mark(2, ref t0);   // 3 Голодная смерть
            ConnectivitySystem.Process(w);      Mark(3, ref t0);   // 4 Связность
            LifeSystem.Age(w);                  Mark(4, ref t0);   // 5 Старение
            LifeSystem.Stats(w);                                            // 6a Статистики и устойчивость
            if (w.P.StabilityEnabled)
            {
                StabilitySystem.Break(w);                                   // 6b Облом
                ConnectivitySystem.Process(w);                              // 6c Связность затронутых деревьев
                StabilitySystem.Recompute(w);                               // 6d Пересчёт их статистик
            }
            Mark(5, ref t0);
            SeedSystem.Step(w);                 Mark(6, ref t0);   // 7 Seed
            GenomeSystem.Step(w);                                  // 8 Геномы
            ConnectivitySystem.Process(w);      Mark(7, ref t0);   //   и связность после смертей и отделений
            w.Tick++;
            if (w.Tr.Count == 0 && w.S.Count == 0) { Extinctions++; SeedInitial(); }   // §17.4
        }

        void Mark(int i, ref long t0)
        {
            if (!Profile) return;
            long t1 = Stopwatch.GetTimestamp();
            PhaseTicks[i] += t1 - t0; t0 = t1;
        }

        /// §17.2. DEVIATION: y = max(SeedStartY, height[x]); при занятой клетке другой столбец (до 64 попыток).
        public void SeedInitial()
        {
            var w = World; var P = w.P; var R = w.R;
            int n = P.OnlyOneSeed ? 1 : R.Range(Math.Min(P.InitialSeedsMin, P.InitialSeedsMax), Math.Max(P.InitialSeedsMin, P.InitialSeedsMax));
            int eLo = Math.Min(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax), eHi = Math.Max(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax);
            for (int i = 0; i < n; i++)
            {
                int x = 0, y = 0; bool ok = false;
                for (int a = 0; a < 64 && !ok; a++)
                {
                    x = R.NextInt(w.W);
                    y = Math.Max(Math.Min(P.SeedStartY, w.H - 1), w.T.Height[x]);
                    ok = y < w.H && w.CellAt[y * w.W + x] == -1;
                }
                if (!ok) continue;
                w.AddSeed(x, y, R.Range(eLo, eHi), Genome.Random(R));   // мутация к стартовым Seed не применяется
            }
        }

        /// Засев мира геномом src по правилам §17.2 (число Seed, случайные столбцы, строка и энергия), но с геномом из файла:
        /// с вероятностью MutationChance Seed получает мутированную копию (§12.7), иначе копию исходного генома.
        /// Каждый Seed получает свой объект генома без Parent: слой отображения видит новую линию и выдаёт новый случайный
        /// цвет (§16.2). Вызывать только между тиками. Возвращает число созданных Seed.
        public int Reseed(Genome src)
        {
            var w = World; var P = w.P; var R = w.R;
            int n = P.OnlyOneSeed ? 1 : R.Range(Math.Min(P.InitialSeedsMin, P.InitialSeedsMax), Math.Max(P.InitialSeedsMin, P.InitialSeedsMax));
            int eLo = Math.Min(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax), eHi = Math.Max(P.InitialSeedEnergyMin, P.InitialSeedEnergyMax);
            int created = 0;
            for (int i = 0; i < n; i++)
            {
                int x = 0, y = 0; bool ok = false;
                for (int a = 0; a < 64 && !ok; a++)
                {
                    x = R.NextInt(w.W);
                    y = Math.Max(Math.Min(P.SeedStartY, w.H - 1), w.T.Height[x]);
                    ok = y < w.H && w.CellAt[y * w.W + x] == -1;
                }
                if (!ok) continue;
                int e = R.Range(eLo, eHi);
                Genome g;
                if (P.MutationChance > 0 && R.NextDouble() < P.MutationChance)
                {
                    g = src.Mutate(R, P.MutRowsMin, P.MutRowsMax);
                    g.Parent = null;                                        // новая линия, не наследует цвет
                }
                else g = new Genome((byte[])src.D.Clone());
                w.AddSeed(x, y, e, g); created++;
            }
            return created;
        }

        // ---------- API для UI (вызывать только между тиками) ----------

        /// §23.9, §11.2: создать Seed в пустой клетке (lifeLeft случайный, §11.4). false, если клетка занята.
        public bool TryCreateSeed(int x, int y, int energy, Genome g)
        {
            var w = World;
            if (x < 0 || x >= w.W || y < 0 || y >= w.H || y < w.T.Height[x] || w.CellAt[y * w.W + x] != -1) return false;
            w.AddSeed(x, y, energy, g);
            return true;
        }

        /// Что лежит в клетке; index это индекс клетки дерева или Seed (иначе −1).
        public CellKind KindAt(int x, int y, out int index)
        {
            index = -1;
            var w = World;
            if (x < 0 || x >= w.W || y < 0 || y >= w.H) return CellKind.Ground;
            int c = w.CellAt[y * w.W + x];
            if (c >= 0) { index = c; return w.C.IsBud[c] != 0 ? CellKind.Bud : CellKind.Tree; }   // в том числе корень в рельефе
            if (y < w.T.Height[x]) return CellKind.Ground;
            if (c == -1) return CellKind.Empty;
            index = -2 - c;
            return CellKind.Seed;
        }
    }
}