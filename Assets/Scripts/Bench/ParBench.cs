using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DigitalTrees.Bench
{
    static unsafe class ParWork
    {
        /// work регулирует стоимость на клетку: цепочка зависимых операций (≈1,3 нс на шаг).
        public static void Body(int* e, int* inc, int begin, int end, int work)
        {
            for (int i = begin; i < end; i++)
            {
                int v = e[i] + inc[i] - 4;
                for (int k = 0; k < work; k++) v = unchecked(v * 31 + (v >> 3));
                e[i] = v;
            }
        }
    }

    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard, CompileSynchronously = true)]
    unsafe struct SerialJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public int* E;
        [NativeDisableUnsafePtrRestriction] public int* Inc;
        public int N, Work;
        public void Execute() { ParWork.Body(E, Inc, 0, N, Work); }
    }

    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard, CompileSynchronously = true)]
    unsafe struct ParallelJob : IJobFor
    {
        [NativeDisableUnsafePtrRestriction] public int* E;
        [NativeDisableUnsafePtrRestriction] public int* Inc;
        public int N, Chunk, Work;
        public void Execute(int c)
        {
            int b = c * Chunk;
            ParWork.Body(E, Inc, b, Math.Min(N, b + Chunk), Work);
        }
    }

    /// Меряйте в Player (Release). CLI: -batchmode -nographics -dtparbench -logFile parbench.log
    public static unsafe class ParBench
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// Медиана из 5 серий, мкс на вызов.
        static double Time(Action a, int reps)
        {
            var t = new double[5];
            for (int s = 0; s < 5; s++)
            {
                long t0 = Stopwatch.GetTimestamp();
                for (int i = 0; i < reps; i++) a();
                t[s] = (Stopwatch.GetTimestamp() - t0) * 1e6 / Stopwatch.Frequency / reps;
            }
            Array.Sort(t);
            return t[2];
        }

        static int Reps(Action a)
        {
            double est = Time(a, 10);
            return (int)Math.Max(20, Math.Min(20000, 30000.0 / Math.Max(est, 1.0)));
        }

        public static string Run()
        {
            var sb = new StringBuilder();
            sb.AppendLine("ParBench: " + (Application.isEditor ? "EDITOR (неточно)" : "PLAYER") + ", воркеров Jobs " + JobsUtility.JobWorkerCount +
                " из " + JobsUtility.JobWorkerMaximumCount + ", процессоров " + SystemInfo.processorCount);
            const int maxN = 262144;
            int* e = (int*)UnsafeUtility.Malloc(maxN * 4L, 16, Allocator.Persistent);
            int* inc = (int*)UnsafeUtility.Malloc(maxN * 4L, 16, Allocator.Persistent);
            try
            {
                var rng = new System.Random(1);
                for (int i = 0; i < maxN; i++) { e[i] = rng.Next(1000); inc[i] = rng.Next(8); }

                // фиксированные накладные (пустая работа)
                var one = new SerialJob { E = e, Inc = inc, N = 1, Work = 0 };
                Action a1 = () => one.Schedule().Complete();
                sb.AppendLine(string.Format(Inv, "накладные: IJob Schedule+Complete = {0:0.00} мкс", Time(a1, Reps(a1))));
                foreach (int c in new[] { 8, 32 })
                {
                    var pj = new ParallelJob { E = e, Inc = inc, N = c, Chunk = 1, Work = 0 };
                    Action ap = () => pj.ScheduleParallel(c, 1, default(JobHandle)).Complete();
                    sb.AppendLine(string.Format(Inv, "накладные: IJobFor ScheduleParallel({0} чанков) + Complete = {1:0.00} мкс", c, Time(ap, Reps(ap))));
                }

                int[] ns = { 500, 1000, 2000, 5000, 10000, 20000, 50000, 100000, 262144 };
                int[] chunks = { 256, 1024 };
                foreach (int work in new[] { 2, 6 })
                {
                    sb.AppendLine("--- работа на клетку: work=" + work + " (≈" + (work == 2 ? "2–3" : "7–8") + " нс) ---");
                    sb.AppendLine("       N   serial,мкс  нс/клетку | чанк 256: мкс   ускорение | чанк 1024: мкс   ускорение");
                    foreach (int n in ns)
                    {
                        var sj = new SerialJob { E = e, Inc = inc, N = n, Work = work };
                        Action sa = () => sj.Schedule().Complete();
                        double ts = Time(sa, Reps(sa));
                        var line = new StringBuilder(string.Format(Inv, "{0,8} {1,12:0.0} {2,10:0.00} |", n, ts, ts * 1000.0 / n));
                        foreach (int ch in chunks)
                        {
                            var pj = new ParallelJob { E = e, Inc = inc, N = n, Chunk = ch, Work = work };
                            int nch = (n + ch - 1) / ch;
                            Action pa = () => pj.ScheduleParallel(nch, 1, default(JobHandle)).Complete();
                            double tp = Time(pa, Reps(pa));
                            line.Append(string.Format(Inv, " {0,10:0.0} {1,10:0.00}× |", tp, ts / tp));
                        }
                        sb.AppendLine(line.ToString());
                    }
                }
            }
            finally { UnsafeUtility.Free(e, Allocator.Persistent); UnsafeUtility.Free(inc, Allocator.Persistent); }
            return sb.ToString();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Auto()
        {
#if !UNITY_EDITOR
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-dtparbench") < 0) return;
            Debug.Log(Run());
            Application.Quit();
#endif
        }
    }
}