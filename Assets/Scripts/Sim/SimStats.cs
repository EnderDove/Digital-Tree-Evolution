using System;

namespace DigitalTrees.Sim
{
    /// §20: сводка по деревьям для вкладки «Статистика». Update() не аллоцирует; вызывается на точке синхронизации (~4 раза в секунду).
    /// Профиль фаз сюда не входит: он считается на вкладке «Производительность» прямо из Simulation.PhaseFine.
    public sealed unsafe class SimStats
    {
        public const int AgeBins = 16;
        public long Tick, Extinctions, EndedTrees;
        public long BrokenTrees;                            // события «дерево × тик» (§9.7), всего за прогон
        public int Trees, Seeds, SeedsResting, Cells, Genomes;
        public int MassMin, MassMax, HeightMin, HeightMax;
        public long EnergyMin, EnergyMax;
        public double MassAvg, HeightAvg, EnergyAvg, AgeAvg, Wind;
        public double BudShare;                             // доля клеток с IsBud (Bud и Rootlet) среди всех клеток, 0..1
        public readonly int[] AgeHist = new int[AgeBins];

        public void Update(Simulation s)
        {
            SimData* w = s.D; ref TreeStore Tr = ref w->Tr; ref CellStore C = ref w->C; ref SeedStore Sd = ref w->S;
            Tick = w->Tick; Extinctions = w->Extinctions; EndedTrees = w->EndedTrees; BrokenTrees = w->BrokenTrees;
            Trees = Tr.Count; Seeds = Sd.Count; Cells = C.Count; Wind = w->Wind;
            Genomes = w->G.N[2];

            Array.Clear(AgeHist, 0, AgeBins);
            int n = 0, maxAge = Math.Max(1, w->P.MaxAge);
            long ms = 0, hs = 0, es = 0, ags = 0;
            MassMin = HeightMin = int.MaxValue; MassMax = HeightMax = int.MinValue;
            EnergyMin = long.MaxValue; EnergyMax = long.MinValue;
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t]) continue;
                n++;
                int m = Tr.Mass[t], h = Tr.Height[t]; long e = Tr.Energy[t];
                ms += m; hs += h; es += e; ags += Tr.Age[t];
                if (m < MassMin) MassMin = m; if (m > MassMax) MassMax = m;
                if (h < HeightMin) HeightMin = h; if (h > HeightMax) HeightMax = h;
                if (e < EnergyMin) EnergyMin = e; if (e > EnergyMax) EnergyMax = e;
                int b = (int)((long)Tr.Age[t] * AgeBins / maxAge);
                AgeHist[b >= AgeBins ? AgeBins - 1 : b]++;
            }
            if (n == 0)
            {
                MassMin = MassMax = HeightMin = HeightMax = 0; EnergyMin = EnergyMax = 0;
                MassAvg = HeightAvg = EnergyAvg = AgeAvg = 0;
            }
            else { MassAvg = (double)ms / n; HeightAvg = (double)hs / n; EnergyAvg = (double)es / n; AgeAvg = (double)ags / n; }

            int buds = 0;
            for (int i = 0; i < C.High; i++) if (C.Alive[i] && C.IsBud[i] != 0) buds++;
            BudShare = C.Count > 0 ? (double)buds / C.Count : 0;

            int rest = 0;
            for (int i = 0; i < Sd.High; i++) if (Sd.Alive[i] && Sd.RestAt[i] >= 0) rest++;
            SeedsResting = rest;
        }
    }
}
