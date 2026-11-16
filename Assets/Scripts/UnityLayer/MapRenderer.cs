using System;
using DigitalTrees.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.8, §16.5: одна текстура W×H, один пиксель = одна клетка, фильтр Point.
    /// Tree в воздухе: цвет растения; Bud: тот же оттенок и насыщенность, светлота 92 %; Root и Rootlet: фиксированные
    /// цвета палитры (цвет растения на них не распространяется); Seed: фиксированный жёлтый.
    /// По U текстура замкнута (Repeat, §3.4), по V Clamp. Рельеф рисуется один раз в «подложку».
    public sealed class MapRenderer : MonoBehaviour
    {
        [SerializeField] RawImage target;

        readonly TreeColors colors = new TreeColors();
        Texture2D tex;
        Color32[] buf, back;
        int selX, selY;

        public int Width { get; private set; }
        public int Height { get; private set; }
        public bool Dirty { get; private set; }
        public bool HasSelection { get; private set; }
        public TreeColors Colors { get { return colors; } }

       public int TexHeight { get { return Height + 2; } }

        public void Bind(Simulation sim)
        {
            var w = sim.World; var T = w.T;
            colors.Reset();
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
                target.texture = tex;
            }
            for (int x = 0; x < Width; x++)
            {
                back[x] = UiTheme.Ground;                                   // нижняя служебная строка
                back[(Height + 1) * Width + x] = UiTheme.Empty;             // верхняя служебная строка
            }
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                {
                    back[(y + 1) * Width + x] = y < T.Height[x] ? UiTheme.Ground : UiTheme.Empty;
                    // back[(y + 1) * Width + x] = Color32.Lerp(back[(y + 1) * Width + x], new Color32(0, 0, 255, 255), w.WaterRate[y] / (float) w.P.WaterIncome); // визуализация воды для тестов
                }
            HasSelection = false;
            Dirty = true;
        }

        public void SetSelection(int x, int y) { selX = x; selY = y; HasSelection = true; Dirty = true; }
        public void ClearSelection() { if (HasSelection) { HasSelection = false; Dirty = true; } }

        public void Render(Simulation sim)
        {
            var w = sim.World; var C = w.C; var S = w.S; var Tr = w.Tr;
            int W = Width;
            Array.Copy(back, buf, buf.Length);
            colors.Update(Tr);                              // цвета деревьев, появившихся с прошлой отрисовки
            Color32 seed = UiTheme.Seed;
            Color32 rbud = UiTheme.Rootlet, root = UiTheme.Root;
            for (int i = 0; i < C.High; i++)
            {
                if (!C.Alive[i]) continue;
                bool isBud = C.IsBud[i] != 0;
                Color32 c;
                if (C.IsRoot[i] != 0) c = isBud ? rbud : root;
                else
                {
                    int t = C.TreeId[i];
                    c = Rgb(isBud ? colors.Bud(t) : colors.Tree(t));
                }
                buf[(C.Y[i] + 1) * W + C.X[i]] = c;
            }
            for (int i = 0; i < S.High; i++)
                if (S.Alive[i]) buf[(S.Y[i] + 1) * W + S.X[i]] = seed;
            if (HasSelection) DrawMarker();
            tex.SetPixels32(buf);
            tex.Apply(false);
            Dirty = false;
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