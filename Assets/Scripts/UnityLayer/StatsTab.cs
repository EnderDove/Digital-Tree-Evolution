using System;
using System.Globalization;
using System.Text;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.6, §20: вкладка «Статистика» (для пользователя). Обновляется по runner.StatsUpdated (4 раза в секунду).
    /// Профиль фаз сюда не относится: он на вкладке «Производительность» (PerfTab), эта вкладка режим симуляции не меняет.
    /// Висит на странице вкладки. summary: моноширинный TMP, Wrapping выкл.; ширина строки 34 символа.
    public sealed class StatsTab : MonoBehaviour
    {
        const int Wd = 34;

        [SerializeField] SimRunner runner;
        [SerializeField] TMP_Text summary;
        [SerializeField] MiniBars ageBars;
        [SerializeField] float charWidthEm = 0.6f;

        readonly StringBuilder sb = new StringBuilder(1024), cell = new StringBuilder(32);
        int lastMaxAge = -1;

        void Awake() { ageBars.Build(SimStats.AgeBins); }

        void OnEnable()
        {
            runner.StatsUpdated += Refresh;
            Refresh();
        }

        void OnDisable() { runner.StatsUpdated -= Refresh; }

        void Refresh()
        {
            if (runner.Sim == null) return;
            var s = runner.Stats;
            sb.Clear();
            sb.Append("<mspace=").Append(charWidthEm.ToString("0.###", CultureInfo.InvariantCulture)).Append("em>");
            Line("деревьев", s.Trees);
            Line("клеток", s.Cells);
            Line("Seed", s.Seeds);
            Line("  из них лежат на объектах", s.SeedsResting);
            Line("вымираний", s.Extinctions);
            Line("дожили до MaxAge", s.EndedTrees);
            Line("событий облома, всего", s.BrokenTrees);
            Line("геномов (записей)", s.Genomes);
            LinePct("Bud и Rootlet, % клеток", s.BudShare * 100.0);
            sb.Append("<color=").Append(UiTheme.HexDim).Append('>')
              .Append("       ").Append("      мин").Append("     сред").Append("     макс").Append("</color>\n");
            Row3("масса", s.MassMin, s.MassAvg, s.MassMax);
            Row3("высота", s.HeightMin, s.HeightAvg, s.HeightMax);
            Row3("энергия", s.EnergyMin, s.EnergyAvg, s.EnergyMax);
            LineDec("возраст средний", s.AgeAvg);
            LineDec2("ветер", s.Wind);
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

        void LinePct(string label, double v)
        {
            cell.Clear(); Dec1(cell, v); cell.Append('%');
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
