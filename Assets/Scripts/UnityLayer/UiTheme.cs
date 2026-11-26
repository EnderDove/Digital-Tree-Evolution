using UnityEngine;

namespace DigitalTrees.View
{
    /// §23: фиксированная палитра клеток, цвета интерфейса и градиенты режимов просмотра.
    public static class UiTheme
    {
        static Color32 H(uint v, byte a = 255) { return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, a); }

        public static readonly Color32 Empty = new Color32(0x0B, 0x12, 0x20, 255);
        public static readonly Color32 Ground = new Color32(0x3B, 0x26, 0x16, 255);
        public static readonly Color32 Bud = new Color32(0xF5, 0xF5, 0xF0, 255);
        public static readonly Color32 Tree = new Color32(0x3F, 0xA3, 0x4D, 255);
        public static readonly Color32 Seed = new Color32(0xF5, 0xC5, 0x42, 255);
        public static readonly Color32 Root = new Color32(0xA9, 0x74, 0x4A, 255);
        public static readonly Color32 Rootlet = new Color32(0xD2, 0xA6, 0x79, 255);

        public static readonly Color32 Accent = new Color32(0x7D, 0xD3, 0xFC, 255);
        public static readonly Color32 Warn = new Color32(0xFB, 0xBF, 0x24, 255);
        public static readonly Color32 Error = new Color32(0xF8, 0x71, 0x71, 255);
        public static readonly Color32 Good = new Color32(0x4A, 0xDE, 0x80, 255);     // бейдж «L», состояние «идёт»
        public static readonly Color32 Text = new Color32(0xE5, 0xE7, 0xEB, 255);
        public static readonly Color32 TextDim = new Color32(0x94, 0xA3, 0xB8, 255);
        public static readonly Color32 Panel = new Color32(0x0F, 0x17, 0x2A, 255);
        public static readonly Color32 Button = new Color32(0x1E, 0x29, 0x3B, 255);
        public static readonly Color32 ErrorBg = new Color32(0x3B, 0x12, 0x12, 255);

        public const string HexWarn = "#FBBF24", HexError = "#F87171", HexDim = "#94A3B8", HexAccent = "#7DD3FC", HexDead = "#475569";

        // ---------- режимы просмотра ----------

        // Δ энергии: четыре «действия» и серый для клеток без данных.
        public static readonly Color32 DeltaNeutral = H(0x334155);
        public static readonly Color32 DeltaGain = H(0x4ADE80);     // свет больше содержания
        public static readonly Color32 DeltaLoss = H(0xF87171);     // содержание больше света
        public static readonly Color32 DeltaRecv = H(0x38BDF8);     // получила энергию (передача, забор)
        public static readonly Color32 DeltaGive = H(0xFB923C);     // отдала или потратила (передача, рост)
        public static readonly Color32 StabilityBreak = H(0xE879F9);

        /// 16 различимых цветов генов (палитра Trubetskoy, серый вместо тёмно-бордового на тёмном фоне).
        public static readonly Color32[] Gene =
        {
            H(0xE6194B), H(0x3CB44B), H(0xFFE119), H(0x4363D8), H(0xF58231), H(0x911EB4), H(0x42D4F4), H(0xF032E6),
            H(0xBFEF45), H(0xFABED4), H(0x469990), H(0xDCBEFF), H(0x9A6324), H(0xFFFAC8), H(0xB7B7B7), H(0xAAFFC3)
        };

        /// Энергия: от тёмно-фиолетового к жёлтому.
        public static readonly ColorRamp Heat = new ColorRamp(
            new[] { 0f, 0.25f, 0.5f, 0.75f, 1f }, new[] { H(0x2B0A3D), H(0x7B1E6B), H(0xD1375C), H(0xF59A3A), H(0xFCEFA0) });
        /// Свет: от тёмно-синего к светло-жёлтому.
        public static readonly ColorRamp Light = new ColorRamp(
            new[] { 0f, 0.4f, 0.75f, 1f }, new[] { H(0x0E1E45), H(0x2F5DA8), H(0xE8D36A), H(0xFFF6C8) });
        /// Вода в земле: от цвета земли к голубому (ноль воды совпадает с обычной землёй).
        public static readonly ColorRamp SoilWater = new ColorRamp(
            new[] { 0f, 0.35f, 0.7f, 1f }, new[] { H(0x3B2616), H(0x26496B), H(0x2C7FB8), H(0x7DD3FC) });
        /// Вода корня: от цвета корня к голубому.
        public static readonly ColorRamp RootWater = new ColorRamp(
            new[] { 0f, 0.5f, 1f }, new[] { H(0x7A5A44), H(0x4A9BD1), H(0xA5F3FC) });
        /// Возраст: молодые жёлтые, старые фиолетовые.
        public static readonly ColorRamp Age = new ColorRamp(
            new[] { 0f, 0.35f, 0.7f, 1f }, new[] { H(0xFDE725), H(0x35B779), H(0x31688E), H(0x440154) });
        /// Сон: от голубого (скоро проснётся) к тёмно-фиолетовому.
        public static readonly ColorRamp Sleep = new ColorRamp(new[] { 0f, 1f }, new[] { H(0x67E8F9), H(0x6D28D9) });
        /// Устойчивость: красный (граница) → жёлтый → зелёный (большой запас).
        public static readonly ColorRamp Stability = new ColorRamp(
            new[] { 0f, 0.5f, 1f }, new[] { H(0xEF4444), H(0xFACC15), H(0x22C55E) });
        /// Смерти: полупрозрачный красный → оранжевый → жёлтый (альфа растёт с величиной).
        public static readonly ColorRamp Death = new ColorRamp(
            new[] { 0f, 0.4f, 0.75f, 1f }, new[] { H(0x7F1D1D, 60), H(0xEF4444, 170), H(0xFB923C, 220), H(0xFDE047, 255) });
    }
}