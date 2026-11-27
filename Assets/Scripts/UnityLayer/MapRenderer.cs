using System;
using DigitalTrees.Sim;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §23.4, §16.5: одна текстура W×(H+2), один пиксель = одна клетка, фильтр Point.
    /// Покраска делается ColorizeJob (Burst) в один из двух NativeArray; главный поток только загружает готовый буфер в текстуру
    /// и рисует рамку выделения. Подложки (небо, земля, фоны режимов) строятся на главном потоке при смене режима или параметров.
    /// Все методы, трогающие SimData или NativeArray, вызываются на точке синхронизации (джобы не работают).
    public sealed unsafe class MapRenderer : MonoBehaviour
    {
        [SerializeField] RawImage target;
        [SerializeField, Tooltip("Окно затухания карты смертей, тиков")] int deathWindow = 200;
        [SerializeField, Tooltip("Постоянная времени сглаживания средней энергии (шкала режима «Энергия»), с")] float energySmoothSeconds = 10f;

        static readonly Color32 DimGround = ColorRamp.Mix(UiTheme.Ground, UiTheme.Empty, 0.5f);

        readonly TreeColors colors = new TreeColors();
        Texture2D tex;
        Color32[] scratch;
        NativeArray<Color32> back, mback, ramps, fx;
        readonly NativeArray<Color32>[] outBuf = new NativeArray<Color32>[2];
        readonly NativeArray<double>[] result = new NativeArray<double>[2];
        NativeArray<float> decay;
        int decayN = -1, writeIdx, pendingIdx = -1, readyIdx = -1, selX, selY;
        Simulation sim;
        ViewMode mode;
        bool bgDirty = true, trackDirty = true, inited;
        float emaEnergy = -1f, lastEmaTime;
        float invEnergy = 1f, invDelta = 1f, invMargin = 1f, invMaxAge = 1f;

        /// Вызывается перед освобождением буферов: раннер завершает джобы, которые ими пользуются.
        public Action BeforeRelease;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool Dirty { get; private set; }
        public bool HasSelection { get; private set; }
        public TreeColors Colors { get { return colors; } }
        public int TexHeight { get { return Height + 2; } }
        /// Фон за картой (MapBackground) виден только там, где подложка карты прозрачна: Normal и Deaths.
        public bool BackdropVisible { get { return mode == ViewMode.Normal || mode == ViewMode.Deaths; } }
        public Simulation Source { get { return sim; } }
        /// Растёт при каждом Bind: по нему MapBackground замечает рестарт и перестраивает фон.
        public int BindVersion { get; private set; }

        public ViewMode Mode { get { return mode; } }
        public event Action ModeChanged;
        public float EnergyScale { get { return Mathf.Max(1f, 2f * emaEnergy); } }
        public int DeathWindow { get { return Mathf.Max(1, deathWindow); } }

        // ---------- ресурсы ----------

        void EnsureInit()
        {
            if (inited) return;
            inited = true;
            ramps = new NativeArray<Color32>(ColorizeJob.GeneBase + 16, Allocator.Persistent);
            Fill(ColorizeJob.RHeat, UiTheme.Heat); Fill(ColorizeJob.RLight, UiTheme.Light); Fill(ColorizeJob.RSoil, UiTheme.SoilWater);
            Fill(ColorizeJob.RRootWater, UiTheme.RootWater); Fill(ColorizeJob.RAge, UiTheme.Age); Fill(ColorizeJob.RSleep, UiTheme.Sleep);
            Fill(ColorizeJob.RStab, UiTheme.Stability); Fill(ColorizeJob.RDeath, UiTheme.Death);
            for (int g = 0; g < 16; g++) ramps[ColorizeJob.GeneBase + g] = UiTheme.Gene[g];
            fx = new NativeArray<Color32>(ColorizeJob.FxCount, Allocator.Persistent);
            fx[ColorizeJob.FxEmpty] = UiTheme.Empty; fx[ColorizeJob.FxGround] = UiTheme.Ground; fx[ColorizeJob.FxSeed] = UiTheme.Seed;
            fx[ColorizeJob.FxSeedDim] = ColorRamp.Mix(UiTheme.Seed, UiTheme.Empty, 0.5f);
            fx[ColorizeJob.FxRoot] = UiTheme.Root; fx[ColorizeJob.FxRootlet] = UiTheme.Rootlet;
            fx[ColorizeJob.FxNeutral] = UiTheme.DeltaNeutral; fx[ColorizeJob.FxGain] = UiTheme.DeltaGain; fx[ColorizeJob.FxLoss] = UiTheme.DeltaLoss;
            fx[ColorizeJob.FxRecv] = UiTheme.DeltaRecv; fx[ColorizeJob.FxGive] = UiTheme.DeltaGive; fx[ColorizeJob.FxBreak] = UiTheme.StabilityBreak;
        }

        void Fill(int id, ColorRamp r) { for (int k = 0; k < 256; k++) ramps[id * 256 + k] = r.At(k / 255f); }

        void AllocBuffers(int w, int h)
        {
            FreeBuffers();
            Width = w; Height = h;
            int n = w * (h + 2);
            tex = new Texture2D(w, h + 2, TextureFormat.RGBA32, false, false)
            {
                name = "DigitalTreesMap", filterMode = FilterMode.Point, wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp
            };
            scratch = new Color32[n];
            back = new NativeArray<Color32>(n, Allocator.Persistent);
            mback = new NativeArray<Color32>(n, Allocator.Persistent);
            for (int i = 0; i < 2; i++)
            {
                outBuf[i] = new NativeArray<Color32>(n, Allocator.Persistent);
                result[i] = new NativeArray<double>(2, Allocator.Persistent);
            }
            target.texture = tex;
        }

        void FreeBuffers()
        {
            if (back.IsCreated) back.Dispose();
            if (mback.IsCreated) mback.Dispose();
            for (int i = 0; i < 2; i++)
            {
                if (outBuf[i].IsCreated) outBuf[i].Dispose();
                if (result[i].IsCreated) result[i].Dispose();
            }
            if (tex != null) { Destroy(tex); tex = null; }
        }

        /// Освобождает все native-ресурсы. Идемпотентно. Сначала завершает джобы (BeforeRelease).
        public void Release()
        {
            if (BeforeRelease != null) { var a = BeforeRelease; BeforeRelease = null; a(); }
            FreeBuffers();
            if (decay.IsCreated) decay.Dispose();
            if (ramps.IsCreated) ramps.Dispose();
            if (fx.IsCreated) fx.Dispose();
            inited = false; decayN = -1;
            colors.Dispose();
        }

        void OnDestroy() { Release(); }

        // ---------- привязка и состояние ----------

        public void Bind(Simulation s)
        {
            EnsureInit();
            var T = s.T;
            sim = s;
            colors.Reset();
            emaEnergy = -1f;
            if (tex == null || T.W != Width || T.H != Height) AllocBuffers(T.W, T.H);
            readyIdx = -1; pendingIdx = -1; writeIdx = 0;
            UnsafeUtility.MemClear(back.GetUnsafePtr(), (long)back.Length * 4);   // подложка Normal и Deaths прозрачна: фон рисует MapBackground
            BindVersion++;
            HasSelection = false; bgDirty = true; trackDirty = true; Dirty = true;
        }

        public void SetSelection(int x, int y) { selX = x; selY = y; HasSelection = true; Dirty = true; }
        public void ClearSelection() { if (HasSelection) { HasSelection = false; Dirty = true; } }

        public void SetMode(ViewMode m)
        {
            if (m == mode) return;
            mode = m; bgDirty = true; trackDirty = true; Dirty = true;
            if (ModeChanged != null) ModeChanged();
        }

        public void InvalidateBackgrounds()
        {
            bgDirty = true;
            if (mode == ViewMode.LightLevel || mode == ViewMode.LightAtten || mode == ViewMode.SoilWater) Dirty = true;
        }

        // ---------- точка синхронизации ----------

        /// Применяет отложенные изменения: флаги симуляции для режимов, подложку, шкалы, таблицу затухания.
        public void PrepareFrame(Simulation s)
        {
            sim = s;
            if (trackDirty) { s.SetTracking(mode == ViewMode.EnergyDelta, DeathWindow); trackDirty = false; }
            if (bgDirty) RebuildBackground(s);
            if (mode == ViewMode.Energy && emaEnergy < 0f) emaEnergy = s.MeanEnergy();
            var P = s.P;
            invEnergy = 1f / EnergyScale;
            invDelta = 1f / Mathf.Max(1f, 2f * P.Upkeep);
            invMargin = 1f / Mathf.Max(0.5f, (float)P.StabilityMultiplier);
            invMaxAge = 1f / Mathf.Max(1, P.MaxAge);
            EnsureDecay();
        }

        void EnsureDecay()
        {
            int N = DeathWindow;
            if (decayN == N && decay.IsCreated) return;
            decayN = N;
            if (decay.IsCreated) decay.Dispose();
            decay = new NativeArray<float>(6 * N + 1, Allocator.Persistent);
            for (int d = 0; d < decay.Length; d++) decay[d] = Mathf.Exp(-d / (float)N);
        }

        /// Ставит покраску текущего состояния. Буфер появится в UploadReady после завершения джоба.
        public JobHandle ScheduleColorize(Simulation s, JobHandle dep)
        {
            var job = new ColorizeJob
            {
                S = s.D, Out = outBuf[writeIdx], Back = back, MBack = mback, Ramps = ramps, Fx = fx,
                TreeRgb = colors.TreeTable, BudRgb = colors.BudTable, Decay = decay, Result = result[writeIdx],
                Mode = (int)mode, W = Width, H = Height,
                UseMBack = !(mode == ViewMode.Normal || mode == ViewMode.Deaths), DataMode = ViewModeInfo.IsDataMode(mode),
                InvEnergy = invEnergy, InvDelta = invDelta, InvMargin = invMargin, InvMaxAge = invMaxAge
            };
            pendingIdx = writeIdx; writeIdx ^= 1; Dirty = false;
            return job.Schedule(dep);
        }

        /// Раннер вызывает после Complete: буфер, поставленный на покраску, готов.
        public void OnColorizeComplete()
        {
            if (pendingIdx >= 0) { readyIdx = pendingIdx; pendingIdx = -1; }
        }

        /// Загружает готовый буфер в текстуру (+ рамка выделения, + сглаживание средней энергии). false, если готового буфера нет.
        public bool UploadReady()
        {
            if (readyIdx < 0 || tex == null) return false;
            int i = readyIdx; readyIdx = -1;
            var b = outBuf[i];
            if (HasSelection) DrawMarker((Color32*)b.GetUnsafePtr());
            tex.LoadRawTextureData(b);
            tex.Apply(false);
            if (mode == ViewMode.Energy && result[i][1] > 0) UpdateEma((float)(result[i][0] / result[i][1]));
            return true;
        }

        // ---------- подложки ----------

        void RebuildBackground(Simulation s)
        {
            bgDirty = false;
            var T = s.T; var P = s.P; int W = Width, H = Height;
            PaintFlat(T.Height);
            switch (mode)
            {
                case ViewMode.Energy: case ViewMode.EnergyDelta: case ViewMode.RootWater: case ViewMode.Gene:
                case ViewMode.Age: case ViewMode.Sleep: case ViewMode.Stability:
                    for (int x = 0; x < W; x++) scratch[x] = DimGround;
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                            if (y < T.Height[x]) scratch[(y + 1) * W + x] = DimGround;
                    break;
                case ViewMode.LightLevel: case ViewMode.LightAtten:
                {
                    int step = Math.Max(1, P.LevelStep);
                    float maxLvl = Math.Max(1, (H - 1) / step);
                    bool dim = mode == ViewMode.LightAtten;
                    Color32 c = UiTheme.Empty;
                    for (int y = 0; y < H; y++)
                    {
                        c = UiTheme.Light.At((y / step) / maxLvl);
                        if (dim) c = ColorRamp.Mix(c, UiTheme.Empty, 0.5f);
                        for (int x = 0; x < W; x++)
                            if (y >= T.Height[x]) scratch[(y + 1) * W + x] = c;
                    }
                    for (int x = 0; x < W; x++) scratch[(H + 1) * W + x] = c;
                    break;
                }
                case ViewMode.SoilWater:
                {
                    float wi = P.WaterEnabled && P.WaterIncome > 0 ? P.WaterIncome : 0f;
                    SimData* w = s.D;
                    for (int y = 0; y < H; y++)
                    {
                        Color32 c = UiTheme.SoilWater.At(wi > 0f ? w->WaterRate[y] / wi : 0f);
                        if (y == 0) for (int x = 0; x < W; x++) scratch[x] = c;
                        for (int x = 0; x < W; x++)
                            if (y < T.Height[x]) scratch[(y + 1) * W + x] = c;
                    }
                    break;
                }
            }
            mback.CopyFrom(scratch);
        }

        /// Плоская подложка для режимов данных и «Плоского фона»: Ground при y < height[x], иначе Empty; служебные строки: низ Ground, верх Empty.
        void PaintFlat(short[] height)
        {
            int W = Width, H = Height;
            for (int x = 0; x < W; x++) { scratch[x] = UiTheme.Ground; scratch[(H + 1) * W + x] = UiTheme.Empty; }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    scratch[(y + 1) * W + x] = y < height[x] ? UiTheme.Ground : UiTheme.Empty;
        }

        void UpdateEma(float mean)
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - lastEmaTime, 0f, 1f);
            lastEmaTime = now;
            float a = 1f - Mathf.Exp(-dt / Mathf.Max(0.1f, energySmoothSeconds));
            emaEnergy += (mean - emaEnergy) * a;
        }

        public static Color32 Rgb(uint v) { return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255); }

        /// Рамка 3×3 вокруг выбранной клетки (замкнута по x).
        void DrawMarker(Color32* p)
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (Mathf.Abs(dx) != 1 && Mathf.Abs(dy) != 1) continue;
                    int y = selY + dy;
                    if (y < 0 || y >= Height) continue;
                    int x = ((selX + dx) % Width + Width) % Width;
                    int pi = (y + 1) * Width + x;
                    p[pi] = p[pi].a == 0 ? new Color32(UiTheme.Accent.r, UiTheme.Accent.g, UiTheme.Accent.b, 128) : Color32.Lerp(p[pi], UiTheme.Accent, 0.5f);
                }
        }
    }
}