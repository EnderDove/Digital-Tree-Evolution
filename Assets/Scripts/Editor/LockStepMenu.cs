using System.IO;
using System.Text;
using DigitalTrees.LockStep;
using DigitalTrees.SimNative;
using Unity.Burst;
using UnityEditor;
using UnityEngine;

namespace DigitalTrees.EditorTools
{
    public static class LockStepMenu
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
        static void Progress(string name, float f) { EditorUtility.DisplayProgressBar("Native", name, f); }

        [MenuItem("DigitalTrees/Native: SelfTest")]
        static void Self()
        {
            string report;
            bool ok = NativeSelfTest.Run(out report);
            Debug.Log("Burst: " + (GetBurst() ? "on" : "off") + ", SIM_CHECKS: " + (SimChecks.Enabled ? "ВКЛ" : "выкл") + "\n" + report);
            if (!ok) Debug.LogError("NativeSelfTest: есть провалы");
        }

        [MenuItem("DigitalTrees/Native: GATE этапа 3 (10000 тиков, все режимы)")]
        static void Gate()
        {
            bool burst0 = GetBurst(); var sb = new StringBuilder(); bool all = true;
            sb.AppendLine("GATE этапа 3. SIM_CHECKS: " + (SimChecks.Enabled ? "ВКЛ" : "выкл"));
            try
            {
                foreach (var c in Combos)
                {
                    SetBurst(c.Burst);
                    string rep;
                    bool ok = LockStepNative.Run(Mathf.PerlinNoise, 10000, c.Mode, c.Batch,
                        (n, f) => Progress(c.Name + " — " + n, f), out rep);
                    sb.AppendLine("=== " + c.Name + " ===").AppendLine(rep);
                    all &= ok;
                }
                foreach (bool b in new[] { true, false })
                {
                    SetBurst(b);
                    string rep;
                    bool ok = NativeSelfTest.Run(out rep);
                    sb.AppendLine("=== NativeSelfTest, Burst " + (b ? "on" : "off") + " ===").AppendLine(rep);
                    all &= ok;
                }
            }
            finally { SetBurst(burst0); EditorUtility.ClearProgressBar(); }
            string text = (all ? "GATE ЗЕЛЁНЫЙ\n" : "GATE: ЕСТЬ ПРОВАЛЫ\n") + sb;
            string path = Path.Combine(Application.persistentDataPath, "gate3_report.txt");
            File.WriteAllText(path, text);
            if (all) Debug.Log(text + "\n(файл: " + path + ")"); else Debug.LogError(text + "\n(файл: " + path + ")");
        }

        [MenuItem("DigitalTrees/Native: LockStep 20000, Schedule Burst on")]
        static void R20000()
        {
            bool b0 = GetBurst();
            try
            {
                SetBurst(true);
                string rep;
                bool ok = LockStepNative.Run(Mathf.PerlinNoise, 20000, StepMode.Schedule, 1, (n, f) => Progress(n, f), out rep);
                if (ok) Debug.Log(rep); else Debug.LogError(rep);
            }
            finally { SetBurst(b0); EditorUtility.ClearProgressBar(); }
        }

        [MenuItem("DigitalTrees/Native: Bench (Editor: результаты неточные)")]
        static void BenchRun()
        {
            string gpath = Path.Combine(Application.persistentDataPath, "bench_genome.txt");
            string genome = File.Exists(gpath) ? File.ReadAllText(gpath).Trim() : null;
            try { Debug.Log(DigitalTrees.Bench.Bench.Run(genome, 20000, 3000, 500, false)); }
            finally { EditorUtility.ClearProgressBar(); }
        }
    }
}