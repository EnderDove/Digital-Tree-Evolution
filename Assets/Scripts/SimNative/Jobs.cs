using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace DigitalTrees.SimNative
{
    public enum StepMode { Direct, Run, Schedule }

    /// Порядок тика (§18), разбитый на 14 «микро-фаз» для сериализованного профиля. Нумерация фиксирована.
    public static unsafe class TickOps
    {
        public const int PPre = 0, PWind = 1, PLight = 2, PWater = 3, PAccrue = 4, PStarve = 5, PConn4 = 6, PAge = 7,
            PStats = 8, PBreak = 9, PSeeds = 10, PGenomes = 11, PConn8 = 12, PPost = 13, PhaseCount = 14;

        /// Микро-фаза → корзина статистики (8 корзин, как PhaseTicks): −1 не считается в корзины.
        public static readonly int[] Coarse = { -1, 0, 0, 0, 1, 2, 3, 4, 5, 5, 6, 7, 7, -1 };

        public static void Phase(SimData* w, int id)
        {
            switch (id)
            {
                case PPre:
                    w->C.ShrinkRowBounds();
                    WorldOps.RollBrokenWindow(w);
                    if (w->TrackDelta) { WorldOps.SnapshotEnergy(w); w->DeltaTick = w->Tick; }
                    break;
                case PWind: WorldOps.StepWind(w); break;
                case PLight: LightSystem.Run(w); break;
                case PWater: WaterSystem.Run(w); break;
                case PAccrue: TransferSystem.Run(w); break;
                case PStarve: EnergySystem.Starve(w); break;
                case PConn4: ConnectivitySystem.Process(w); break;
                case PAge: LifeSystem.Age(w); break;
                case PStats: LifeSystem.Stats(w); break;
                case PBreak:
                    if (w->P.StabilityEnabled)
                    {
                        StabilitySystem.Break(w);
                        ConnectivitySystem.Process(w);
                        StabilitySystem.Recompute(w);
                    }
                    break;
                case PSeeds: SeedSystem.Step(w); break;
                case PGenomes: GenomeSystem.Step(w); break;
                case PConn8: ConnectivitySystem.Process(w); break;
                case PPost:
                    w->Tick++;
                    if (w->Tr.Count == 0 && w->S.Count == 0) { w->Extinctions++; WorldOps.SeedInitial(w); }
                    break;
            }
        }

        public static void Step(SimData* w)
        {
            Phase(w, PPre); Phase(w, PWind); Phase(w, PLight); Phase(w, PWater); Phase(w, PAccrue); Phase(w, PStarve);
            Phase(w, PConn4); Phase(w, PAge); Phase(w, PStats); Phase(w, PBreak); Phase(w, PSeeds); Phase(w, PGenomes);
            Phase(w, PConn8); Phase(w, PPost);
        }

        public static void Run(SimData* w, int ticks)
        {
            for (int k = 0; k < ticks; k++) Step(w);
        }
    }

    /// Режим S: K полных тиков последовательно в одном джобе.
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard, CompileSynchronously = true)]
    public unsafe struct TickJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public SimData* S;
        public int Ticks;
        public void Execute() { TickOps.Run(S, Ticks); }
    }

    /// Одна микро-фаза (сериализованный профиль, бенчмарк).
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard, CompileSynchronously = true)]
    public unsafe struct PhaseJob : IJob
    {
        [NativeDisableUnsafePtrRestriction] public SimData* S;
        public int Id;
        public void Execute() { TickOps.Phase(S, Id); }
    }

    /// Проверка RoundHalfAway под Burst.
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard, CompileSynchronously = true)]
    struct RoundJob : IJob
    {
        [ReadOnly] public NativeArray<double> In;
        public NativeArray<double> Out;
        public void Execute()
        {
            for (int i = 0; i < In.Length; i++) Out[i] = Rounding.RoundHalfAway(In[i]);
        }
    }
}