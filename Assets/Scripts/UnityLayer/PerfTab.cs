using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Вкладка «Производительность»: скорость симуляции, конвейер кадра, время 14 микро-фаз тика, память.
    /// Обновляется по runner.StatsUpdated (4 раза в секунду).
    /// Профиль фаз включается только пока вкладка открыта и включён переключатель (по умолчанию включён; запоминается).
    /// В профиле тики идут синхронной цепочкой фаз на главном потоке (SimRunner.Schedule), пачек и ожидания Complete нет:
    /// строки «размер пачки» и «ожидание» показывают «—». Выключите профиль, чтобы увидеть их, полосы фаз при этом замирают.
    /// Висит на странице вкладки. summary: моноширинный TMP, Wrapping выкл.; ширина строки 34 символа.
    public sealed class PerfTab : MonoBehaviour
    {
        const int Wd = 34, N = TickOps.PhaseCount;
        const string KeyProfile = "dt.perf.profile";
        static readonly string[] PhaseNames =
        {
            "подготовка", "ветер", "свет", "вода", "энергия", "голод", "связность 1",
            "старение", "статистика", "облом", "Seed", "геномы", "связность 2", "конец тика"
        };

        [SerializeField] SimRunner runner;
        [SerializeField] TMP_Text summary;
        [SerializeField] MiniBars phaseBars;
        [SerializeField] Toggle profileToggle;
        [SerializeField] float charWidthEm = 0.6f;

        readonly StringBuilder sb = new StringBuilder(768), cell = new StringBuilder(32);
        readonly long[] prev = new long[N];
        readonly float[] smooth = new float[N];
        int prevTick;
        bool haveSmooth;
        float total;

        void Awake()
        {
            phaseBars.Build(N);
            for (int i = 0; i < N; i++) phaseBars.SetLabel(i, PhaseNames[i]);
            profileToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt(KeyProfile, 1) != 0);
            profileToggle.onValueChanged.AddListener(OnProfileToggle);
            TooltipTrigger.Attach(profileToggle.gameObject,
                "Профиль фаз: тики идут по одной фазе с замером времени, симуляция медленнее. Выключите, чтобы увидеть пачку и ожидание");
        }

        void OnEnable()
        {
            runner.Profile = profileToggle.isOn;
            ResetPhases();
            runner.StatsUpdated += Refresh;
            runner.Restarted += ResetPhases;
            Refresh();
        }

        void OnDisable()
        {
            runner.Profile = false;
            runner.StatsUpdated -= Refresh;
            runner.Restarted -= ResetPhases;
        }

        void OnProfileToggle(bool on)
        {
            PlayerPrefs.SetInt(KeyProfile, on ? 1 : 0);
            runner.Profile = on;
            if (on) ResetPhases();
            Refresh();
        }

        void ResetPhases()
        {
            var sim = runner.Sim;
            if (sim != null) Array.Clear(sim.PhaseFine, 0, N);
            Array.Clear(prev, 0, N); Array.Clear(smooth, 0, N);
            prevTick = runner.Tick; haveSmooth = false; total = 0f;
            for (int i = 0; i < N; i++) phaseBars.SetMs(i, 0f, 0f);
        }

        void Refresh()
        {
            var sim = runner.Sim;
            if (sim == null) return;
            bool prof = runner.Profile;
            if (prof) UpdatePhases(sim);
            BuildSummary(sim, prof);
        }

        /// Мс на тик по каждой фазе за период с прошлого обновления, с экспоненциальным сглаживанием; полоса = доля фазы в сумме.
        void UpdatePhases(Simulation sim)
        {
            int dt = runner.Tick - prevTick;
            if (dt < 0) { ResetPhases(); return; }
            if (dt == 0) return;                                   // пауза: показываем последние значения
            double k = 1000.0 / Stopwatch.Frequency / dt;
            long[] f = sim.PhaseFine;
            float sum = 0f;
            for (int i = 0; i < N; i++)
            {
                float v = (float)((f[i] - prev[i]) * k);
                prev[i] = f[i];
                smooth[i] = haveSmooth ? smooth[i] * 0.7f + v * 0.3f : v;
                sum += smooth[i];
            }
            haveSmooth = true; prevTick = runner.Tick; total = sum;
            for (int i = 0; i < N; i++) phaseBars.SetMs(i, sum > 0f ? smooth[i] / sum : 0f, smooth[i]);
        }

        void BuildSummary(Simulation sim, bool prof)
        {
            var r = runner; var st = r.Stats;
            double frameMs = r.Fps > 0.5f ? 1000.0 / r.Fps : 0.0;
            sb.Clear();
            sb.Append("<mspace=").Append(charWidthEm.ToString("0.###", CultureInfo.InvariantCulture)).Append("em>");
            Num("тики/с", (long)(r.TicksPerSecond + 0.5f));
            Dec2Line("клетки × тики/с, млн", st.Cells * (double)r.TicksPerSecond / 1e6);
            if (prof)
            {
                Dash("размер пачки, тиков");
                Dash("ожидание симуляции, мс");
                Dash("ожидание симуляции, % кадра");
            }
            else
            {
                Num("размер пачки, тиков", r.BatchTicks);
                Dec2Line("ожидание симуляции, мс", r.WaitMs);
                Num("ожидание симуляции, % кадра", frameMs > 0.0 ? (long)(r.WaitMs / frameMs * 100.0 + 0.5) : 0L);
            }
            Dec1Line("кадр, мс", frameMs);
            if (prof && haveSmooth) Dec2Line("тик целиком (сумма фаз), мс", total); else Dash("тик целиком (сумма фаз), мс");
            Dec1Line("память мира, МБ", Mem.Bytes / 1048576.0);
            Num("записей геномов", sim.GenomeLive);
            Num("чанков геномов", sim.GenomeChunks);
            if (prof)
                sb.Append("\n<color=#FBBF24>профиль включён: тики идут по фазам</color>");
            else if (haveSmooth)
                sb.Append("\n<color=").Append(UiTheme.HexDim).Append(">профиль выключен: последние замеры</color>");
            summary.SetText(sb);
        }

        // ---------- форматирование без лишних аллокаций ----------

        void Num(string label, long v) { cell.Clear(); NumFmt.Group(cell, v); Pair(label); }
        void Dash(string label) { cell.Clear(); cell.Append('—'); Pair(label); }
        void Dec1Line(string label, double v) { cell.Clear(); Dec1(cell, v); Pair(label); }
        void Dec2Line(string label, double v) { cell.Clear(); Dec2(cell, v); Pair(label); }

        void Pair(string label)
        {
            sb.Append(label);
            for (int i = label.Length + cell.Length; i < Wd; i++) sb.Append(' ');
            for (int i = 0; i < cell.Length; i++) sb.Append(cell[i]);
            sb.Append('\n');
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
