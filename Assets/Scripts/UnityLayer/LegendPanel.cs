using System.Collections.Generic;
using System.Globalization;
using DigitalTrees.SimNative;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Легенда: кнопка в статус-строке (на месте прежней легенды) раскрывает панель над ней вверх.
    /// Содержимое строится заново при смене режима, параметров и перезапуске; элементы создаются из кода.
    /// Скрипт стоит на ВСЕГДА активном объекте (Legend); сама панель в свёрнутом состоянии неактивна.
    public sealed class LegendPanel : MonoBehaviour
    {
        const string KeyOpen = "dt.legend";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [SerializeField] SimRunner runner;
        [SerializeField] MapRenderer map;
        [SerializeField] Button toggleButton;
        [SerializeField] TMP_Text toggleLabel;
        [SerializeField] RectTransform panel;       // VLG + CSF; дети создаются скриптом
        [SerializeField] TMP_Text fontSource;       // откуда брать шрифт и размер

        readonly List<Texture2D> textures = new List<Texture2D>();
        readonly List<Sprite> sprites = new List<Sprite>();
        TMP_Text dynRight;
        bool open;
        float timer;

        void Awake()
        {
            open = PlayerPrefs.GetInt(KeyOpen, 0) != 0;
            toggleButton.onClick.AddListener(Toggle);
            TooltipTrigger.Attach(toggleButton.gameObject, "Легенда: развернуть / свернуть");
            Apply();
        }

        void OnEnable() { map.ModeChanged += Rebuild; runner.ParamsChanged += Rebuild; runner.Restarted += Rebuild; Rebuild(); }
        void OnDisable() { map.ModeChanged -= Rebuild; runner.ParamsChanged -= Rebuild; runner.Restarted -= Rebuild; }
        void Start() { Rebuild(); }

        void OnDestroy() { ClearAssets(); }

        void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer < 0.25f) return;
            timer = 0f;
            if (dynRight != null && map.Mode == ViewMode.Energy) dynRight.SetText("{0:0}", map.EnergyScale);
        }

        void Toggle()
        {
            open = !open;
            PlayerPrefs.SetInt(KeyOpen, open ? 1 : 0);
            Apply();
        }

        void Apply()
        {
            panel.gameObject.SetActive(open);
            toggleLabel.SetText(open ? "Легенда v" : "Легенда ^");
        }

        // ---------- построение ----------

        void ClearAssets()
        {
            for (int i = 0; i < sprites.Count; i++) if (sprites[i] != null) Destroy(sprites[i]);
            for (int i = 0; i < textures.Count; i++) if (textures[i] != null) Destroy(textures[i]);
            sprites.Clear(); textures.Clear();
        }

        void Rebuild()
        {
            if (runner.Sim == null) return;
            for (int i = panel.childCount - 1; i >= 0; i--)
            {
                Transform c = panel.GetChild(i);
                c.SetParent(null); Destroy(c.gameObject);
            }
            ClearAssets();
            dynRight = null;
             BuildFor(map.Mode, runner.Sim.P, runner.Sim.H);
            if (dynRight != null) dynRight.SetText("{0:0}", map.EnergyScale);
        }

        void BuildFor(ViewMode m, SimParams P, int H)
        {
            Label(panel, ViewModeInfo.Title(m), UiTheme.Text, true);
            switch (m)
            {
                case ViewMode.Normal:
                {
                    var r = NewRow();
                    Swatch(r, UiTheme.Empty, "Empty"); Swatch(r, UiTheme.Ground, "Ground"); Swatch(r, UiTheme.Bud, "Bud");
                    Swatch(r, UiTheme.Tree, "Tree"); Swatch(r, UiTheme.Root, "Root"); Swatch(r, UiTheme.Rootlet, "Rootlet");
                    Swatch(r, UiTheme.Seed, "Seed");
                    Note("Tree цвета растения; Bud того же оттенка, но светлее.");
                    break;
                }
                case ViewMode.Energy:
                    dynRight = Bar(UiTheme.Heat, UiTheme.Empty, "0", "…");
                    Note("Шкала = 2 × сглаженная средняя энергия клетки. Земля, воздух и Seed приглушены.");
                    break;
                case ViewMode.EnergyDelta:
                {
                    var r = NewRow();
                    Swatch(r, UiTheme.DeltaGain, "свет больше содержания"); Swatch(r, UiTheme.DeltaLoss, "содержание больше света");
                    Swatch(r, UiTheme.DeltaRecv, "получила (передача, забор)"); Swatch(r, UiTheme.DeltaGive, "отдала или потратила (передача, рост)");
                    Swatch(r, UiTheme.DeltaNeutral, "новорождённая, нет данных");
                    Note("Яркость растёт с величиной изменения, насыщение при ±" + Fmt(2 * P.Upkeep) + " за тик.");
                    break;
                }
                case ViewMode.Deaths:
                    Bar(UiTheme.Death, UiTheme.Empty, "0", "3 и больше");
                    Note("Счётчик затухает, окно ≈ " + map.DeathWindow + " тиков. Конец жизни и отделение Seed не считаются.");
                    break;
                case ViewMode.LightLevel:
                {
                    int step = Mathf.Max(1, P.LevelStep);
                    Bar(UiTheme.Light, UiTheme.Empty, "0", "level·LightMax = " + Fmt(((H - 1) / step) * P.LightMax));
                    Note("Без затенения. Растения нарисованы поверх.");
                    break;
                }
                case ViewMode.LightAtten:
                    Bar(UiTheme.Light, UiTheme.Empty, "L ≤ 0", "L = LightMax = " + Fmt(P.LightMax));
                    Note("Клетки растений: L на входе в клетку. Воздух: уровень света, приглушённо.");
                    break;
                case ViewMode.SoilWater:
                    Bar(UiTheme.SoilWater, UiTheme.Ground, "0", "WaterIncome = " + Fmt(P.WaterIncome));
                    Note(P.WaterEnabled ? "Пик на y = " + Fmt(P.WaterPeakY) + ", σ = " + Fmt(P.WaterSigma) + "." : "Вода выключена (WaterEnabled).");
                    break;
                case ViewMode.RootWater:
                    Bar(UiTheme.RootWater, UiTheme.Ground, "0", "WaterIncome = " + Fmt(P.WaterIncome));
                    Note("В середине ряда из 3 и более корней: × RootCrowdFactor (" + P.RootCrowdFactor.ToString("0.##", Inv) + "). Остальное приглушено.");
                    break;
                case ViewMode.Gene:
                    for (int row = 0; row < 2; row++)
                    {
                        var r = NewRow();
                        for (int g = row * 8; g < row * 8 + 8; g++) Swatch(r, UiTheme.Gene[g], g.ToString(Inv));
                    }
                    break;
                case ViewMode.Age:
                    Bar(UiTheme.Age, UiTheme.Empty, "0", "MaxAge = " + Fmt(P.MaxAge));
                    Note("Тики с рождения клетки.");
                    break;
                case ViewMode.Sleep:
                {
                    Bar(UiTheme.Sleep, UiTheme.Empty, "1 тик", "63 тика");
                    var r = NewRow(); Swatch(r, ColorRamp.Mix(UiTheme.Tree, UiTheme.Empty, 0.65f), "не спит");
                    break;
                }
                case ViewMode.Stability:
                {
                    Bar(UiTheme.Stability, UiTheme.Empty, "margin ≤ 0", "margin ≥ M = " + P.StabilityMultiplier.ToString("0.##", Inv));
                    var r = NewRow(); Swatch(r, UiTheme.StabilityBreak, "сломается в этом тике");
                    Note(P.StabilityEnabled ? "Нет опоры: считается устойчивым. Корни приглушены." : "Устойчивость выключена: всё приглушено.");
                    break;
                }
            }
        }

        static string Fmt(int v) { return v.ToString(Inv); }

        // ---------- элементы ----------

        Transform NewRow()
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(panel, false);
            var h = go.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 12f; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            return go.transform;
        }

        TMP_Text Label(Transform parent, string s, Color32 color, bool bold = false)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            t.font = fontSource.font; t.fontSize = fontSource.fontSize; t.color = color; t.raycastTarget = false;
            if (bold) t.fontStyle = FontStyles.Bold;
            t.SetText(s);
            return t;
        }

        void Note(string s) { Label(panel, s, UiTheme.TextDim); }

        void Swatch(Transform row, Color32 c, string label)
        {
            var item = new GameObject("Item", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            item.transform.SetParent(row, false);
            var h = item.GetComponent<HorizontalLayoutGroup>();
            h.spacing = 4f; h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            var sw = new GameObject("Swatch", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            sw.transform.SetParent(item.transform, false);
            var img = sw.GetComponent<Image>(); img.color = c; img.raycastTarget = false;
            var le = sw.GetComponent<LayoutElement>(); le.preferredWidth = 10f; le.preferredHeight = 10f;
            Label(item.transform, label, UiTheme.TextDim);
        }

        /// Строка «левая подпись, градиентная шкала, правая подпись». Возвращает правую подпись (для динамического текста).
        TMP_Text Bar(ColorRamp ramp, Color32 under, string left, string right)
        {
            Transform row = NewRow();
            Label(row, left, UiTheme.TextDim);
            var go = new GameObject("Bar", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(row, false);
            var img = go.GetComponent<Image>(); img.sprite = MakeBar(ramp, under); img.raycastTarget = false;
            var le = go.GetComponent<LayoutElement>(); le.preferredWidth = 200f; le.preferredHeight = 10f;
            return Label(row, right, UiTheme.TextDim);
        }

        /// Шкала 64×1; полупрозрачные градиенты (смерти) заранее смешиваются с фоном under.
        Sprite MakeBar(ColorRamp ramp, Color32 under)
        {
            var tx = new Texture2D(64, 1, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[64];
            for (int i = 0; i < 64; i++) px[i] = ColorRamp.Over(under, ramp.At(i / 63f));
            tx.SetPixels32(px); tx.Apply(false);
            var sp = Sprite.Create(tx, new Rect(0, 0, 64, 1), new Vector2(0.5f, 0.5f), 100f);
            textures.Add(tx); sprites.Add(sp);
            return sp;
        }
    }
}