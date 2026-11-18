using System;
using DigitalTrees.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §23.4, §16.5: одна текстура W×H, один пиксель = одна клетка, фильтр Point.
    /// Tree в воздухе: цвет растения; Bud: тот же оттенок и насыщенность, светлота 92 %; Root и Rootlet: фиксированные
    /// цвета палитры (цвет растения на них не распространяется); Seed: фиксированный жёлтый.
    /// По U текстура замкнута (Repeat, §2.2), по V Clamp. Рельеф рисуется один раз в «подложку».
    /// Режимы просмотра (ViewMode): Normal как раньше; режимы с данными по клетке растения рисуются непрозрачно на приглушённом фоне
    /// (`mback`); «Смерти» рисуются полупрозрачно поверх обычной картинки; фоны «Свет» и «Вода в земле» перекрашивают воздух или землю.
    public sealed class MapRenderer : MonoBehaviour
    {
        [SerializeField] RawImage target;
        [SerializeField, Tooltip("Окно затухания карты смертей, тиков")] int deathWindow = 200;
        [SerializeField, Tooltip("Постоянная времени сглаживания средней энергии (шкала режима «Энергия»), с")] float energySmoothSeconds = 10f;

        static readonly Color32 DimGround = ColorRamp.Mix(UiTheme.Ground, UiTheme.Empty, 0.5f);

        readonly TreeColors colors = new TreeColors();
        Texture2D tex;
        Color32[] buf, back, mback;
        int selX, selY;
        Simulation sim;
        ViewMode mode;
        bool bgDirty = true;
        float emaEnergy = -1f, lastEmaTime;
        float[] decayTab = new float[1];
        int decayN = -1;
        float invEnergy = 1f, invDelta = 1f, invMargin = 1f, invMaxAge = 1f;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool Dirty { get; private set; }
        public bool HasSelection { get; private set; }
        public TreeColors Colors { get { return colors; } }
        public int TexHeight { get { return Height + 2; } }

        public ViewMode Mode { get { return mode; } }
        public event Action ModeChanged;
        /// Верх шкалы режима «Энергия» (для легенды): 2 × сглаженная средняя энергия клетки.
        public float EnergyScale { get { return Mathf.Max(1f, 2f * emaEnergy); } }
        public int DeathWindow { get { return Mathf.Max(1, deathWindow); } }

        public void Bind(Simulation s)
        {
            var w = s.World; var T = w.T;
            sim = s;
            colors.Reset();
            emaEnergy = -1f;
            if (tex == null || w.W != Width || w.H != Height)
            {
                if (tex != null) Destroy(tex);
                Width = w.W; Height = w.H;
                tex = new Texture2D(Width, Height + 2, TextureFormat.RGBA32, false, false)
                {
                    name = "DigitalTreesMap",
                    filterMode = FilterMode.Point,
                    wrapModeU = TextureWrapMode.Repeat,
                    wrapModeV = TextureWrapMode.Clamp
                };
                buf = new Color32[Width * (Height + 2)];
                back = new Color32[Width * (Height + 2)];
                mback = new Color32[Width * (Height + 2)];
                target.texture = tex;
            }
            for (int x = 0; x < Width; x++)
            {
                back[x] = UiTheme.Ground;                                   // нижняя служебная строка
                back[(Height + 1) * Width + x] = UiTheme.Empty;             // верхняя служебная строка
            }
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    back[(y + 1) * Width + x] = y < T.Height[x] ? UiTheme.Ground : UiTheme.Empty;
            HasSelection = false;
            bgDirty = true;
            ApplyTracking();
            Dirty = true;
        }

        public void SetSelection(int x, int y) { selX = x; selY = y; HasSelection = true; Dirty = true; }
        public void ClearSelection() { if (HasSelection) { HasSelection = false; Dirty = true; } }

        /// Включает режим просмотра. Одновременно активен один.
        public void SetMode(ViewMode m)
        {
            if (m == mode) return;
            mode = m; bgDirty = true; Dirty = true;
            ApplyTracking();
            if (ModeChanged != null) ModeChanged();
        }

        /// Параметры изменились (LightMax, LevelStep, вода…): фон режима нужно построить заново.
        public void InvalidateBackgrounds()
        {
            bgDirty = true;
            if (mode == ViewMode.LightLevel || mode == ViewMode.LightAtten || mode == ViewMode.SoilWater) Dirty = true;
        }

        /// Флаги симуляции, нужные режимам: снимок энергий для «Δ энергии», окно карты смертей.
        void ApplyTracking()
        {
            if (sim == null) return;
            var w = sim.World;
            bool delta = mode == ViewMode.EnergyDelta;
            if (delta && !w.TrackDelta) { w.SnapshotEnergy(); w.DeltaTick = -1; }   // до первого тика данных нет: клетки серые
            w.TrackDelta = delta;
            w.DeathWindow = DeathWindow;
        }

        public void Render(Simulation s)
        {
            sim = s;
            var w = s.World; var C = w.C; var S = w.S; var Tr = w.Tr;
            int W = Width;
            if (bgDirty) RebuildBackground(w);
            Array.Copy(mode == ViewMode.Normal || mode == ViewMode.Deaths ? back : mback, buf, buf.Length);
            colors.Update(Tr);                              // цвета деревьев, появившихся с прошлой отрисовки
            PrepareScales(w);

            Color32 seed = ViewModeInfo.IsDataMode(mode) ? ColorRamp.Mix(UiTheme.Seed, UiTheme.Empty, 0.5f) : (Color32)UiTheme.Seed;
            double eSum = 0; int eN = 0;
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                buf[(C.Y[i] + 1) * W + C.X[i]] = CellColor(w, i);
                if (mode == ViewMode.Energy) { eSum += C.Energy[i]; eN++; }
            }
            for (int i = 0; i < S.High; i++)
                if (S.Alive[i]) buf[(S.Y[i] + 1) * W + S.X[i]] = seed;
            if (mode == ViewMode.Deaths) PaintDeaths(w);
            if (mode == ViewMode.Energy && eN > 0) UpdateEma((float)(eSum / eN));
            if (HasSelection) DrawMarker();
            tex.SetPixels32(buf);
            tex.Apply(false);
            Dirty = false;
        }

        // ---------- фоны режимов ----------

        void RebuildBackground(World w)
        {
            bgDirty = false;
            var T = w.T; var P = w.P; int W = Width, H = Height;
            Array.Copy(back, mback, back.Length);
            switch (mode)
            {
                case ViewMode.Energy: case ViewMode.EnergyDelta: case ViewMode.RootWater: case ViewMode.Gene:
                case ViewMode.Age: case ViewMode.Sleep: case ViewMode.Stability:
                    for (int x = 0; x < W; x++) mback[x] = DimGround;
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                            if (y < T.Height[x]) mback[(y + 1) * W + x] = DimGround;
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
                            if (y >= T.Height[x]) mback[(y + 1) * W + x] = c;
                    }
                    for (int x = 0; x < W; x++) mback[(H + 1) * W + x] = c;           // верхняя служебная строка продолжает небо
                    break;
                }
                case ViewMode.SoilWater:
                {
                    float wi = P.WaterEnabled && P.WaterIncome > 0 ? P.WaterIncome : 0f;
                    for (int y = 0; y < H; y++)
                    {
                        Color32 c = UiTheme.SoilWater.At(wi > 0f ? w.WaterRate[y] / wi : 0f);
                        if (y == 0) for (int x = 0; x < W; x++) mback[x] = c;         // нижняя служебная строка продолжает землю
                        for (int x = 0; x < W; x++)
                            if (y < T.Height[x]) mback[(y + 1) * W + x] = c;
                    }
                    break;
                }
            }
        }

        // ---------- шкалы ----------

        void PrepareScales(World w)
        {
            var P = w.P;
            if (mode == ViewMode.Energy && emaEnergy < 0f) emaEnergy = MeanEnergy(w.C);
            invEnergy = 1f / EnergyScale;
            invDelta = 1f / Mathf.Max(1f, 2f * P.Upkeep);
            invMargin = 1f / Mathf.Max(0.5f, (float)P.StabilityMultiplier);
            invMaxAge = 1f / Mathf.Max(1, P.MaxAge);
        }

        static float MeanEnergy(CellStore C)
        {
            double s = 0; int n = 0;
            for (int i = 0; i < C.High; i++) if (C.Alive[i]) { s += C.Energy[i]; n++; }
            return n > 0 ? (float)(s / n) : 1f;
        }

        /// Экспоненциальное сглаживание средней энергии по реальному времени: шкала не прыгает от кадра к кадру.
        void UpdateEma(float mean)
        {
            float now = Time.unscaledTime;
            float dt = Mathf.Clamp(now - lastEmaTime, 0f, 1f);
            lastEmaTime = now;
            float a = 1f - Mathf.Exp(-dt / Mathf.Max(0.1f, energySmoothSeconds));
            emaEnergy += (mean - emaEnergy) * a;
        }

        // ---------- цвет клетки растения ----------

        Color32 NormalColor(World w, int i)
        {
            var C = w.C;
            bool bud = C.IsBud[i] != 0;
            if (C.IsRoot[i] != 0) return bud ? UiTheme.Rootlet : UiTheme.Root;
            int t = C.TreeId[i];
            return Rgb(bud ? colors.Bud(t) : colors.Tree(t));
        }

        static Color32 Dimmed(Color32 c) { return ColorRamp.Mix(c, UiTheme.Empty, 0.65f); }

        Color32 CellColor(World w, int i)
        {
            var C = w.C; var Tr = w.Tr; var P = w.P;
            bool root = C.IsRoot[i] != 0;
            switch (mode)
            {
                case ViewMode.Energy: return UiTheme.Heat.At(C.Energy[i] * invEnergy);
                case ViewMode.EnergyDelta: return DeltaColor(w, i, root);
                case ViewMode.LightAtten:
                    if (root) return Dimmed(NormalColor(w, i));
                    return UiTheme.Light.At(C.LightIn[i] / (float)Math.Max(1, P.LightMax));
                case ViewMode.RootWater:
                {
                    if (!root) return Dimmed(NormalColor(w, i));
                    if (!P.WaterEnabled || P.WaterIncome <= 0) return UiTheme.RootWater.At(0f);
                    int x = C.X[i], y = C.Y[i], W = w.W;
                    int l = w.CellAt[y * W + (x == 0 ? W - 1 : x - 1)], r = w.CellAt[y * W + (x == W - 1 ? 0 : x + 1)];
                    bool crowd = l >= 0 && C.IsRoot[l] != 0 && r >= 0 && C.IsRoot[r] != 0;   // как в WaterSystem
                    return UiTheme.RootWater.At((crowd ? w.WaterRateCrowded[y] : w.WaterRate[y]) / (float)P.WaterIncome);
                }
                case ViewMode.Gene: return UiTheme.Gene[C.Gene[i] & 15];
                case ViewMode.Age: return UiTheme.Age.At((w.Tick - C.BirthTick[i]) * invMaxAge);
                case ViewMode.Sleep:
                    return C.Sleep[i] > 0 ? UiTheme.Sleep.At(C.Sleep[i] / 63f) : Dimmed(NormalColor(w, i));
                case ViewMode.Stability:
                {
                    if (root || !P.StabilityEnabled) return Dimmed(NormalColor(w, i));
                    int t = C.TreeId[i];
                    if (StabilitySystem.WouldBreak(w, t, i)) return UiTheme.StabilityBreak;
                    float s = Tr.SupMin[t] > Tr.SupMax[t] ? 1f : (float)Tr.Margin[t] * invMargin;   // нет опоры: считается устойчивым
                    return UiTheme.Stability.At(s);
                }
                default: return NormalColor(w, i);                 // Normal, Deaths, LightLevel, SoilWater
            }
        }

        /// Что клетка делала в последний тик: свет минус содержание (зелёный, красный) и потоки (синий получила, оранжевый отдала).
        /// Преобладающая компонента задаёт оттенок, величина яркость. Данные верны, если снимок сделан на начало последнего тика.
        Color32 DeltaColor(World w, int i, bool root)
        {
            var C = w.C; var P = w.P;
            if (w.DeltaTick != w.Tick - 1 || C.BirthTick[i] >= w.Tick - 1) return UiTheme.DeltaNeutral;   // нет снимка или новорождённая
            float net = C.Income[i] - (root ? P.RootUpkeep : P.Upkeep);
            float flow = (C.Energy[i] - C.EStart[i]) - net;          // передача, забор, плата за рост
            float an = Mathf.Abs(net), af = Mathf.Abs(flow);
            if (an == 0f && af == 0f) return UiTheme.DeltaNeutral;
            Color32 hue; float mag;
            if (af > an) { hue = flow > 0f ? UiTheme.DeltaRecv : UiTheme.DeltaGive; mag = af; }
            else { hue = net >= 0f ? UiTheme.DeltaGain : UiTheme.DeltaLoss; mag = an; }
            return ColorRamp.Mix(UiTheme.DeltaNeutral, hue, 0.25f + 0.75f * Mathf.Clamp01(mag * invDelta));
        }

        /// Смерти: DeathHeat · exp(−Δt / N), полупрозрачно поверх уже нарисованной картинки.
        void PaintDeaths(World w)
        {
            int W = Width, H = Height, N = DeathWindow;
            if (decayN != N)
            {
                decayN = N;
                decayTab = new float[6 * N + 1];
                for (int d = 0; d < decayTab.Length; d++) decayTab[d] = Mathf.Exp(-d / (float)N);
            }
            float[] heat = w.DeathHeat; int[] dt = w.DeathTick;
            int tick = w.Tick, len = decayTab.Length;
            for (int y = 0; y < H; y++)
            {
                int row = y * W;
                for (int x = 0; x < W; x++)
                {
                    float h = heat[row + x];
                    if (h <= 0f) continue;
                    int d = tick - dt[row + x];
                    if (d >= len) continue;
                    float v = h * decayTab[d < 0 ? 0 : d];
                    if (v < 0.03f) continue;
                    int pi = (y + 1) * W + x;
                    buf[pi] = ColorRamp.Over(buf[pi], UiTheme.Death.At(v * (1f / 3f)));
                }
            }
        }

        /// 0xRRGGBB (PlantColor) → Color32.
        public static Color32 Rgb(uint v)
        {
            return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 255);
        }

        /// Рамка 3×3 вокруг выбранной клетки (замкнута по x).
        void DrawMarker()
        {
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (Mathf.Abs(dx) != 1 && Mathf.Abs(dy) != 1) continue;
                    int y = selY + dy;
                    if (y < 0 || y >= Height) continue;
                    int x = ((selX + dx) % Width + Width) % Width;
                    buf[(y + 1) * Width + x] = Color32.Lerp(buf[(y + 1) * Width + x], UiTheme.Accent, 0.5f);
                }
        }

        void OnDestroy() { if (tex != null) Destroy(tex); }
    }
}