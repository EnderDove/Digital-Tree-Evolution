using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.9: фиксированная палитра клеток и цвета интерфейса.
    public static class UiTheme
    {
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

        public const string HexWarn = "#FBBF24", HexError = "#F87171", HexDim = "#94A3B8", HexAccent = "#7DD3FC";
    }
}