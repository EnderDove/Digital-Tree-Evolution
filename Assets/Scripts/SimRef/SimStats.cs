// Р—РђРњРћР РћР–Р•РќРћ (СЌС‚Р°Рї 1): СЌС‚Р°Р»РѕРЅ СѓРїСЂР°РІР»СЏРµРјРѕР№ СЂРµР°Р»РёР·Р°С†РёРё. РќРµ РїСЂР°РІРёС‚СЊ. РЈРґР°Р»СЏРµС‚СЃСЏ РЅР° СЌС‚Р°РїРµ 6.
using System;

namespace DigitalTrees.SimRef
{
    /// §20: сводка по деревьям. Update() не аллоцирует, UI вызывает его ~4 раза в секунду.
    public sealed class SimStats
    {
        public const int AgeBins = 16;
        public long Tick, Extinctions, EndedTrees;
        public int Trees, Seeds, Cells;
        public int MassMin, MassMax, HeightMin, HeightMax;
        public long EnergyMin, EnergyMax;
        public double MassAvg, HeightAvg, EnergyAvg, AgeAvg;
        public readonly int[] AgeHist = new int[AgeBins];
        public readonly double[] PhaseShare = new double[8];   // доли времени фаз 1–8 (нужен Simulation.Profile = true)
        public double Wind, ShortageShare, SupportAvg;          // ветер, доля деревьев с Demand > Supply, средняя ширина опоры
        public int RootCells, BrokenRecentCells, BrokenRecentTrees;   // BrokenRecentTrees: события «дерево × тик» за 100 тиков
        public long BrokenCells, BrokenTrees;                   // облом за прогон; Recent: за последние 100 тиков (§9.7)
        // BrokenTrees и BrokenRecentTrees считают события «дерево × тик»: дерево с обломом в тике учитывается один раз за тик,
        // а то же дерево, ломавшееся в нескольких тиках, учитывается каждый раз. Это не число различных деревьев.
        public long GiveDeaths;

        public void Update(Simulation s)
        {
            var w = s.World; var Tr = w.Tr;
            Tick = w.Tick; Extinctions = s.Extinctions; EndedTrees = w.EndedTrees;
            Trees = Tr.Count; Seeds = w.S.Count; Cells = w.C.Count;
            Array.Clear(AgeHist, 0, AgeBins);
            int n = 0, maxAge = Math.Max(1, w.P.MaxAge);
            long ms = 0, hs = 0, es = 0, ags = 0, supSum = 0;
            int shortN = 0, supN = 0;
            MassMin = HeightMin = int.MaxValue; MassMax = HeightMax = int.MinValue;
            EnergyMin = long.MaxValue; EnergyMax = long.MinValue;
            for (int t = 0; t < Tr.High; t++)
            {
                if (!Tr.Alive[t]) continue;
                n++;
                int m = Tr.Mass[t], h = Tr.Height[t]; long e = Tr.Energy[t];
                ms += m; hs += h; es += e; ags += Tr.Age[t];
                if (Tr.Demand[t] > Tr.Supply[t]) shortN++;
                if (Tr.SupMax[t] >= Tr.SupMin[t]) { supSum += Tr.SupMax[t] - Tr.SupMin[t] + 1; supN++; }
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

            ShortageShare = n > 0 ? (double)shortN / n : 0;
            SupportAvg = supN > 0 ? (double)supSum / supN : 0;
            Wind = w.Wind; BrokenCells = w.BrokenCells; BrokenTrees = w.BrokenTrees;
            GiveDeaths = w.GiveDeaths;
            BrokenRecentCells = w.BrokenRecentC; BrokenRecentTrees = w.BrokenRecentT;
            int roots = 0;
            for (int i = 0; i < w.C.High; i++) if (w.C.Alive[i] && w.C.IsRoot[i] != 0) roots++;
            RootCells = roots;

            long tot = 0;
            for (int i = 0; i < 8; i++) tot += s.PhaseTicks[i];
            for (int i = 0; i < 8; i++) PhaseShare[i] = tot > 0 ? (double)s.PhaseTicks[i] / tot : 0;
        }
    }
}