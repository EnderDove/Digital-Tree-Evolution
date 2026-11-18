using System;
using System.Globalization;
using System.Text;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.6: вкладка «Статистика». Обновляется по runner.StatsUpdated (4 раза в секунду, независимо от FPS).
    /// Профиль фаз (доли времени) включается только пока вкладка открыта (OnEnable / OnDisable).
    /// Висит на странице вкладки. summary: моноширинный TMP, Wrapping выкл.; ширина строки 34 символа.
    public sealed class StatsTab : MonoBehaviour
    {
        const int Wd = 34;
        static readonly string[] PhaseNames =
            { "1 свет, ветер, вода", "2 энергия", "3 голодная смерть", "4 связность, обломы", "5 старение", "6 статистика", "7 Seed", "8 геномы + связность" };

        [SerializeField] SimRunner runner;
        [SerializeField] TMP_Text summary;
        [SerializeField] MiniBars ageBars, phaseBars;
        [SerializeField] float charWidthEm = 0.6f;

        readonly StringBuilder sb = new StringBuilder(1024), cell = new StringBuilder(32);
        int lastMaxAge = -1;

        void Awake()
        {
            ageBars.Build(SimStats.AgeBins);
            phaseBars.Build(8);
            for (int i = 0; i < 8; i++) phaseBars.SetLabel(i, PhaseNames[i]);
        }

        void OnEnable()
        {
            runner.Profile = true;
            ClearPhases();
            runner.StatsUpdated += Refresh;
            runner.Restarted += ClearPhases;
            Refresh();
        }

        void OnDisable()
        {
            runner.Profile = false;
            runner.StatsUpdated -= Refresh;
            runner.Restarted -= ClearPhases;
        }

        void ClearPhases() { if (runner.Sim != null) Array.Clear(runner.Sim.PhaseTicks, 0, 8); }

        void Refresh()
        {
            var s = runner.Stats;
            sb.Clear();
            sb.Append("<mspace=").Append(charWidthEm.ToString("0.###", CultureInfo.InvariantCulture)).Append("em>");
            Line("деревьев", s.Trees);
            Line("клеток", s.Cells);
            Line("Seed", s.Seeds);
            Line("вымираний", s.Extinctions);
            Line("дожили до MaxAge", s.EndedTrees);
            sb.Append("<color=").Append(UiTheme.HexDim).Append('>')
              .Append("       ").Append("      мин").Append("     сред").Append("     макс").Append("</color>\n");
            Row3("масса", s.MassMin, s.MassAvg, s.MassMax);
            Row3("высота", s.HeightMin, s.HeightAvg, s.HeightMax);
            Row3("энергия", s.EnergyMin, s.EnergyAvg, s.EnergyMax);
            LineDec("возраст средний", s.AgeAvg);
            LineDec("тики/с", runner.TicksPerSecond);
            LineDec2("ветер", s.Wind);
            Line("корневых клеток", s.RootCells);
            LineDec("дефицит воды, % деревьев", s.ShortageShare * 100.0);
            LineDec("средняя ширина опоры", s.SupportAvg);
            Line("облом клеток, всего", s.BrokenCells);
            Line("событий облома деревьев, всего", s.BrokenTrees);
            Line("облом клеток за 100 тиков", s.BrokenRecentCells);
            Line("событий облома деревьев за 100 тиков", s.BrokenRecentTrees);
            summary.SetText(sb);

            int ma = runner.Sim.P.MaxAge;
            if (ma != lastMaxAge)
            {
                lastMaxAge = ma;
                for (int i = 0; i < SimStats.AgeBins; i++) ageBars.SetLabel(i, "возраст " + (i * ma / SimStats.AgeBins));
            }
            int max = 1;
            for (int i = 0; i < SimStats.AgeBins; i++) if (s.AgeHist[i] > max) max = s.AgeHist[i];
            for (int i = 0; i < SimStats.AgeBins; i++) ageBars.SetInt(i, (float)s.AgeHist[i] / max, s.AgeHist[i]);
            for (int i = 0; i < 8; i++) phaseBars.SetPercent(i, (float)s.PhaseShare[i]);
        }

        // ---------- форматирование без лишних аллокаций ----------

        void Line(string label, long v)
        {
            cell.Clear(); NumFmt.Group(cell, v);
            Pair(label);
        }

        void LineDec(string label, double v)
        {
            cell.Clear(); Dec1(cell, v);
            Pair(label);
        }

        void LineDec2(string label, double v)
        {
            cell.Clear(); Dec2(cell, v);
            Pair(label);
        }

        void Pair(string label)
        {
            sb.Append(label);
            for (int i = label.Length + cell.Length; i < Wd; i++) sb.Append(' ');
            for (int i = 0; i < cell.Length; i++) sb.Append(cell[i]);
            sb.Append('\n');
        }

        void Row3(string label, long mn, double avg, long mx)
        {
            sb.Append(label);
            for (int i = label.Length; i < 7; i++) sb.Append(' ');
            cell.Clear(); NumFmt.Group(cell, mn); Right(9);
            cell.Clear(); Dec1(cell, avg); Right(9);
            cell.Clear(); NumFmt.Group(cell, mx); Right(9);
            sb.Append('\n');
        }

        void Right(int width)
        {
            for (int i = cell.Length; i < width; i++) sb.Append(' ');
            for (int i = 0; i < cell.Length; i++) sb.Append(cell[i]);
        }

        static void Dec1(StringBuilder b, double v)
        {
            long t = (long)Math.Round(v * 10.0);
            if (t < 0) { b.Append('-'); t = -t; }
            NumFmt.Group(b, t / 10).Append('.').Append((char)('0' + (int)(t % 10)));
        }

        static void Dec2(StringBuilder b, double v)
        {
            long t = (long)Math.Round(v * 100.0);
            if (t < 0) { b.Append('-'); t = -t; }
            NumFmt.Group(b, t / 100).Append('.').Append((char)('0' + (int)(t / 10 % 10))).Append((char)('0' + (int)(t % 10)));
        }
    }
}