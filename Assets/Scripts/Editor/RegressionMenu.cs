using System.IO;
using System.Text;
using DigitalTrees.Sim;
using Unity.Burst;
using UnityEditor;
using UnityEngine;

namespace DigitalTrees.EditorTools
{
    /// Меню DigitalTrees: самопроверка, регрессия по эталонным хешам (GENERATE, быстрая, все режимы), бенчмарк в редакторе.
    public static class RegressionMenu
    {
        sealed class Combo
        {
            public string Name; public StepMode Mode; public bool Burst; public int Batch;
            public Combo(string n, StepMode m, bool b, int k) { Name = n; Mode = m; Burst = b; Batch = k; }
        }

        static readonly Combo[] Combos =
        {
            new Combo("Direct (управляемо)", StepMode.Direct, true, 1),
            new Combo("Run, Burst on", StepMode.Run, true, 1),
            new Combo("Schedule, Burst on", StepMode.Schedule, true, 1),
            new Combo("Run, Burst off", StepMode.Run, false, 1),
            new Combo("Schedule, Burst off", StepMode.Schedule, false, 1),
            new Combo("Batch K=37 Schedule, Burst on", StepMode.Schedule, true, 37),
        };

        static bool GetBurst() { return BurstCompiler.Options.EnableBurstCompilation; }
        static void SetBurst(bool on) { BurstCompiler.Options.EnableBurstCompilation = on; }
        static void Progress(string name, float f) { EditorUtility.DisplayProgressBar("DigitalTrees", name, f); }

        [MenuItem("DigitalTrees/SelfTest")]
        static void Self()
        {
            bool ok = NativeSelfTest.Run(Mathf.PerlinNoise, out string report);
            Debug.Log("Burst: " + (GetBurst() ? "on" : "off") + ", SIM_CHECKS: " + (SimChecks.Enabled ? "ВКЛ" : "выкл") + "\n" + report);
            if (!ok) Debug.LogError("NativeSelfTest: есть провалы");
        }

        [MenuItem("DigitalTrees/Regression: GENERATE golden (Run, Burst on)")]
        static void Generate()
        {
            bool b0 = GetBurst();
            try
            {
                SetBurst(true);
                bool ok = Regression.Run(StepMode.Run, 1, true, (n, f) => Progress("GENERATE — " + n, f), out string rep, out string table);
                string path = Path.Combine(Application.persistentDataPath, "golden_table.txt");
                File.WriteAllText(path, table);
                string msg = rep + "\nТаблица записана: " + path + "\nВставьте её между GENERATED-BEGIN и GENERATED-END в GoldenTable.cs.";
                if (ok) Debug.Log(msg); else Debug.LogError(msg + "\nВНИМАНИЕ: прогон не зелёный (покрытие или инвариант), таблицу не использовать.");
            }
            finally { SetBurst(b0); EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("DigitalTrees/Regression: quick (Run, Burst on)")]
        static void Quick()
        {
            bool b0 = GetBurst();
            try
            {
                SetBurst(true);
                bool ok = Regression.Run(StepMode.Run, 1, false, (n, f) => Progress(n, f), out string rep, out string table);
                if (ok) Debug.Log(rep); else Debug.LogError(rep);
            }
            finally { SetBurst(b0); EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("DigitalTrees/Regression: ALL modes + SelfTest")]
        static void All()
        {
            bool burst0 = GetBurst(); var sb = new StringBuilder(); bool all = true;
            sb.AppendLine("Regression, все режимы. SIM_CHECKS: " + (SimChecks.Enabled ? "ВКЛ" : "выкл"));
            try
            {
                foreach (var c in Combos)
                {
                    SetBurst(c.Burst);
                    bool ok = Regression.Run(c.Mode, c.Batch, false, (n, f) => Progress(c.Name + " — " + n, f), out string rep, out string table);
                    sb.AppendLine("=== " + c.Name + " ===").AppendLine(rep);
                    all &= ok;
                }
                foreach (bool b in new[] { true, false })
                {
                    SetBurst(b);
                    string rep;
                    bool ok = NativeSelfTest.Run(Mathf.PerlinNoise, out rep);
                    sb.AppendLine("=== NativeSelfTest, Burst " + (b ? "on" : "off") + " ===").AppendLine(rep);
                    all &= ok;
                }
            }
            finally { SetBurst(burst0); EditorUtility.ClearProgressBar(); }
            string text = (all ? "REGRESSION ЗЕЛЁНЫЙ\n" : "REGRESSION: ЕСТЬ ПРОВАЛЫ\n") + sb;
            string path = Path.Combine(Application.persistentDataPath, "regression_report.txt");
            File.WriteAllText(path, text);
            if (all) Debug.Log(text + "\n(файл: " + path + ")"); else Debug.LogError(text + "\n(файл: " + path + ")");
        }

        [MenuItem("DigitalTrees/Bench (Editor, результаты неточные)")]
        static void BenchRun()
        {
            string gpath = Path.Combine(Application.persistentDataPath, "bench_genome.txt");
            string genome = File.Exists(gpath) ? File.ReadAllText(gpath).Trim() : null;
            try { Debug.Log(DigitalTrees.Bench.Bench.Run(genome, 20000, 20000, 20000, 300)); }
            finally { EditorUtility.ClearProgressBar(); }
        }
    }
}
