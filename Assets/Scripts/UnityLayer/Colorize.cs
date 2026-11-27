using System;
using DigitalTrees.Sim;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;

namespace DigitalTrees.View
{
    /// Покраска мира в буфер Color32 (Burst). Режимы: числа как в enum ViewMode (0 Normal … 11 Stability).
    /// Читает SimData и неизменяемые таблицы; пишет только в Out и Result. Ставится ДО пачки тиков (на состояние точки синхронизации).
    [BurstCompile(FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard, CompileSynchronously = true)]
    public unsafe struct ColorizeJob : IJob
    {
        public const int FxEmpty = 0, FxGround = 1, FxSeed = 2, FxSeedDim = 3, FxRoot = 4, FxRootlet = 5, FxNeutral = 6,
            FxGain = 7, FxLoss = 8, FxRecv = 9, FxGive = 10, FxBreak = 11, FxCount = 12;
        public const int RHeat = 0, RLight = 1, RSoil = 2, RRootWater = 3, RAge = 4, RSleep = 5, RStab = 6, RDeath = 7, GeneBase = 2048;

        [NativeDisableUnsafePtrRestriction] public SimData* S;
        public NativeArray<Color32> Out;
        [ReadOnly] public NativeArray<Color32> Back, MBack, Ramps, Fx;
        [ReadOnly] public NativeArray<uint> TreeRgb, BudRgb;
        [ReadOnly] public NativeArray<float> Decay;
        public NativeArray<double> Result;          // [0] сумма энергий клеток, [1] их число (режим «Энергия»)
        public int Mode, W, H;
        public bool UseMBack, DataMode;
        public float InvEnergy, InvDelta, InvMargin, InvMaxAge;

        public void Execute()
        {
            SimData* w = S;
            int n = W * (H + 2);
            Color32* o = (Color32*)Out.GetUnsafePtr();
            Color32* src = UseMBack ? (Color32*)MBack.GetUnsafeReadOnlyPtr() : (Color32*)Back.GetUnsafeReadOnlyPtr();
            UnsafeUtility.MemCpy(o, src, (long)n * 4);
            ref CellStore C = ref w->C; ref SeedStore Sd = ref w->S;

            Color32 seed = DataMode ? Fx[FxSeedDim] : Fx[FxSeed];
            double eSum = 0; int eN = 0;
            int hiC = C.High;
            for (int i = 0; i < hiC; i++)
            {
                if (!C.Alive[i]) continue;
                o[(C.Y[i] + 1) * W + C.X[i]] = Cell(w, i);
                if (Mode == 1) { eSum += C.Energy[i]; eN++; }
            }
            int hiS = Sd.High;
            for (int i = 0; i < hiS; i++)
                if (Sd.Alive[i]) o[(Sd.Y[i] + 1) * W + Sd.X[i]] = seed;
            if (Mode == 3) Deaths(w, o);
            Result[0] = eSum; Result[1] = eN;
        }

        Color32 At(int ramp, float t)
        {
            int i = !(t > 0f) ? 0 : t >= 1f ? 255 : (int)(t * 255f + 0.5f);       // как ColorRamp.At (NaN → 0)
            return Ramps[ramp * 256 + i];
        }

        static Color32 Mix(Color32 a, Color32 b, float t)
        {
            return new Color32((byte)(a.r + (b.r - a.r) * t + 0.5f), (byte)(a.g + (b.g - a.g) * t + 0.5f),
                (byte)(a.b + (b.b - a.b) * t + 0.5f), (byte)(a.a + (b.a - a.a) * t + 0.5f));
        }

        static Color32 Over(Color32 under, Color32 over)
        {
            if (under.a == 0) return over;
            float a = over.a / 255f;
            return new Color32((byte)(under.r + (over.r - under.r) * a + 0.5f), (byte)(under.g + (over.g - under.g) * a + 0.5f),
                (byte)(under.b + (over.b - under.b) * a + 0.5f), 255);
        }

        static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
        Color32 Dimmed(Color32 c) { return Mix(c, Fx[FxEmpty], 0.65f); }

        Color32 Normal(SimData* w, int i)
        {
            ref CellStore C = ref w->C;
            bool bud = C.IsBud[i] != 0;
            if (C.IsRoot[i] != 0) return bud ? Fx[FxRootlet] : Fx[FxRoot];
            int gid = w->Tr.GenId[C.TreeId[i]];
            uint v = (uint)gid < (uint)TreeRgb.Length ? (bud ? BudRgb[gid] : TreeRgb[gid]) : 0x808080u;
            if (v == 0) v = 0x808080u;
            return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }

        Color32 Cell(SimData* w, int i)
        {
            ref CellStore C = ref w->C; ref TreeStore Tr = ref w->Tr;
            bool root = C.IsRoot[i] != 0;
            switch (Mode)
            {
                case 1: return At(RHeat, C.Energy[i] * InvEnergy);
                case 2: return Delta(w, i, root);
                case 5:
                    if (root) return Dimmed(Normal(w, i));
                    return At(RLight, C.LightIn[i] / (float)Math.Max(1, w->P.LightMax));
                case 7:
                {
                    if (!root) return Dimmed(Normal(w, i));
                    if (!w->P.WaterEnabled || w->P.WaterIncome <= 0) return At(RRootWater, 0f);
                    int x = C.X[i], y = C.Y[i], ww = w->W;
                    int l = w->CellAt[y * ww + (x == 0 ? ww - 1 : x - 1)], r = w->CellAt[y * ww + (x == ww - 1 ? 0 : x + 1)];
                    bool crowd = l >= 0 && C.IsRoot[l] != 0 && r >= 0 && C.IsRoot[r] != 0;
                    return At(RRootWater, (crowd ? w->WaterRateCrowded[y] : w->WaterRate[y]) / (float)w->P.WaterIncome);
                }
                case 8: return Ramps[GeneBase + (C.Gene[i] & 15)];
                case 9: return At(RAge, (w->Tick - C.BirthTick[i]) * InvMaxAge);
                case 10: return C.Sleep[i] > 0 ? At(RSleep, C.Sleep[i] / 63f) : Dimmed(Normal(w, i));
                case 11:
                {
                    if (root || !w->P.StabilityEnabled) return Dimmed(Normal(w, i));
                    int t = C.TreeId[i];
                    if (StabilitySystem.WouldBreak(w, t, i)) return Fx[FxBreak];
                    float s = Tr.SupMin[t] > Tr.SupMax[t] ? 1f : (float)Tr.Margin[t] * InvMargin;
                    return At(RStab, s);
                }
                default: return Normal(w, i);       // Normal, Deaths, LightLevel, SoilWater
            }
        }

        Color32 Delta(SimData* w, int i, bool root)
        {
            ref CellStore C = ref w->C;
            if (w->DeltaTick != w->Tick - 1 || C.BirthTick[i] >= w->Tick - 1) return Fx[FxNeutral];
            float net = C.Income[i] - (root ? w->P.RootUpkeep : w->P.Upkeep);
            float flow = (C.Energy[i] - C.EStart[i]) - net;
            float an = Math.Abs(net), af = Math.Abs(flow);
            if (an == 0f && af == 0f) return Fx[FxNeutral];
            Color32 hue; float mag;
            if (af > an) { hue = flow > 0f ? Fx[FxRecv] : Fx[FxGive]; mag = af; }
            else { hue = net >= 0f ? Fx[FxGain] : Fx[FxLoss]; mag = an; }
            return Mix(Fx[FxNeutral], hue, 0.25f + 0.75f * Clamp01(mag * InvDelta));
        }

        void Deaths(SimData* w, Color32* o)
        {
            int len = Decay.Length, tick = w->Tick;
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    float h = w->DeathHeat[row + x];
                    if (h <= 0f) continue;
                    int d = tick - w->DeathTick[row + x];
                    if (d >= len) continue;
                    float v = h * Decay[d < 0 ? 0 : d];
                    if (v < 0.03f) continue;
                    int pi = (y + 1) * W + x;
                    o[pi] = Over(o[pi], At(RDeath, v * (1f / 3f)));
                }
            }
        }
    }
}