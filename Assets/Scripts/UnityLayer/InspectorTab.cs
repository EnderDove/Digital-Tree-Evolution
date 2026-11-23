using System.Globalization;
using System.Text;
using DigitalTrees.SimNative;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.7: вкладка «Инспектор». Скрипт стоит на ВСЕГДА активном объекте (клики по карте работают и при скрытой вкладке).
    /// Данные берутся из runner.Insp (снимок, заполняется на точке синхронизации: 4 раза в секунду и по клику).
    public sealed class InspectorTab : MonoBehaviour
    {
        [SerializeField] SimRunner runner;
        [SerializeField] MapCamera mapCamera;
        [SerializeField] MapRenderer map;
        [SerializeField] SidePanel sidePanel;
        [SerializeField] Toaster toaster;
        [SerializeField] SaveGenomeDialog saveDialog;
        [SerializeField] LoadGenomeDialog loadDialog;

        [SerializeField] GameObject placeholder;
        [SerializeField] GameObject card;
        [SerializeField] Image kindDot;
        [SerializeField] TMP_Text title, info;
        [SerializeField] GenomeTableView table;
        [SerializeField] GameObject genomeActions;
        [SerializeField] Button saveButton, copyButton;
        [SerializeField] GameObject emptyActions;
        [SerializeField] TMP_InputField energyInput;
        [SerializeField] Image energyInputBg;
        [SerializeField] Button loadButton, randomButton, createButton;
        [SerializeField] TMP_Text pickedLabel;

        readonly StringBuilder tsb = new StringBuilder(96), isb = new StringBuilder(256);
        Rng uiRng = new Rng(System.DateTime.UtcNow.Ticks);     // отдельный ГСЧ: не трогает детерминизм симуляции

        bool has, shownBud;
        int sx, sy, shown = -1, shownId = -1, shownGene = -2, curTreeId = -1, curGene;
        Genome shownGenome, picked, lastGenome;
        byte[] lastBytes;
        string pickedName;

        public bool IsOpen { get { return has; } }

        void Awake()
        {
            card.SetActive(false); placeholder.SetActive(true);
            saveButton.onClick.AddListener(SaveCurrent);
            copyButton.onClick.AddListener(CopyCurrent);
            loadButton.onClick.AddListener(() => loadDialog.Open(OnPicked));
            randomButton.onClick.AddListener(OnRandom);
            createButton.onClick.AddListener(OnCreate);
            energyInput.onValueChanged.AddListener(s => energyInputBg.color = UiTheme.Button);
        }

        void OnEnable() { mapCamera.CellClicked += OnCellClicked; runner.Restarted += Close; runner.InspectUpdated += OnInspect; }
        void OnDisable() { mapCamera.CellClicked -= OnCellClicked; runner.Restarted -= Close; runner.InspectUpdated -= OnInspect; }

        // ---------- выбор и закрытие ----------

        void OnCellClicked(int x, int y)
        {
            if (has && x == sx && y == sy) { Close(); return; }
            sx = x; sy = y; has = true;
            shown = -1; shownGenome = null; picked = null; pickedName = null;
            map.SetSelection(x, y);
            placeholder.SetActive(false); card.SetActive(true);
            runner.SetInspect(x, y);
            runner.InspectNow();                    // блокирует главный поток до конца текущей пачки, затем OnInspect
            sidePanel.ShowTab(2);
        }

        public void Close()
        {
            if (!has) return;
            has = false; shown = -1; picked = null; shownGenome = null;
            runner.ClearInspect();
            map.ClearSelection();
            card.SetActive(false); placeholder.SetActive(true);
        }

        // ---------- обновление карточки по снимку ----------

        static bool SameBytes(byte[] a, byte[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        Genome GenomeFor(InspectSnapshot s)
        {
            if (!s.HasGenome) return null;
            if (lastGenome != null && lastBytes != null && SameBytes(s.GenomeBytes, lastBytes)) return lastGenome;
            lastBytes = (byte[])s.GenomeBytes.Clone();
            lastGenome = new Genome((byte[])lastBytes.Clone());
            return lastGenome;
        }

        void OnInspect()
        {
            if (!has || !card.activeInHierarchy) return;
            var s = runner.Insp; var P = runner.Sim.P;
            if (s.X != sx || s.Y != sy) { sx = s.X; sy = s.Y; map.SetSelection(sx, sy); }   // следуем за падающим семенем
            CellKind kind = s.Kind;
            bool plant = kind == CellKind.Tree || kind == CellKind.Bud;
            int id = plant ? s.TreeId : kind == CellKind.Seed ? s.Index : 0;
            if ((int)kind != shown || id != shownId)
            {
                shown = (int)kind; shownId = id;
                shownGenome = null; shownGene = -2; shownBud = false;
                table.gameObject.SetActive(false);
                bool own = plant || kind == CellKind.Seed;
                genomeActions.SetActive(own);
                copyButton.gameObject.SetActive(kind != CellKind.Seed);
                emptyActions.SetActive(kind == CellKind.Empty);
                // §23.9: точка в шапке показывает цвет растения (для Root и Rootlet тоже); на карте они рисуются фиксированными коричневыми.
                if (plant) kindDot.color = MapRenderer.Rgb(kind == CellKind.Bud ? map.Colors.Bud(s.GenomeId) : map.Colors.Tree(s.GenomeId));
                else kindDot.color = Dot(kind);
                if (kind == CellKind.Empty) ResetEmpty();
            }

            Genome g = null; int row = -1; bool bud = false;
            tsb.Clear(); isb.Clear();
            switch (kind)
            {
                case CellKind.Tree:
                case CellKind.Bud:
                {
                    g = GenomeFor(s); row = s.Gene; bud = kind == CellKind.Bud;
                    curTreeId = s.TreeId; curGene = row;
                    tsb.Append(s.IsRoot ? (bud ? "Rootlet #" : "Root #") : (bud ? "Bud #" : "Tree #")).Append(s.TreeId)
                       .Append(" · (").Append(sx).Append(", ").Append(sy).Append(") · ген ").Append(row);
                    isb.Append("E = "); NumFmt.Group(isb, s.Energy);
                    isb.Append("   income = ").Append(s.Income).Append("   h = ").Append(s.CellH);
                    if (s.Sleep > 0) isb.Append("   сон ").Append(s.Sleep);
                    isb.Append("\nage ").Append(s.Age).Append(" / ").Append(P.MaxAge).Append("   масса ");
                    NumFmt.Group(isb, s.Mass);
                    isb.Append("\nвысота дерева ").Append(s.TreeHeight).Append("   энергия дерева ");
                    NumFmt.Group(isb, s.TreeEnergy);
                    isb.Append("\nвода Supply / Demand = ").Append(s.Supply).Append(" / ").Append(s.Demand);
                    if (s.HasSupport)
                    {
                        isb.Append("\nопора [").Append(s.SupMin).Append(", ").Append(s.SupMax).Append("]   CoM "); Dec2(isb, s.Com);
                        isb.Append("   CoMw "); Dec2(isb, s.ComW);
                        isb.Append("   запас "); Dec2(isb, s.Margin);
                    }
                    break;
                }
                case CellKind.Seed:
                    g = GenomeFor(s); curTreeId = -1; curGene = 0;
                    tsb.Append("Seed · (").Append(sx).Append(", ").Append(sy).Append(") · E ").Append(s.SeedEnergy)
                       .Append(" · lifeLeft ").Append(s.SeedLife);
                    isb.Append("Строки генома пока не исполнялись (g = 0 начнёт работать после прорастания)");
                    break;
                case CellKind.Empty:
                {
                    g = picked;
                    tsb.Append("Empty · (").Append(sx).Append(", ").Append(sy).Append(')');
                    int lvl = sy / Mathf.Max(1, P.LevelStep);
                    isb.Append("Здесь можно создать Seed\nуровень света level = ").Append(lvl)
                        .Append("   потенциальный приход level·LightMax = ").Append(lvl * P.LightMax);
                    createButton.interactable = picked != null;
                    break;
                }
                default:
                    tsb.Append("Ground · (").Append(sx).Append(", ").Append(sy).Append(')');
                    isb.Append("height[x] = ").Append(s.GroundHeight).Append("   slope[x] = ").Append(s.Slope);
                    isb.Append("\nвода: WaterQ[y] = ").Append(s.WaterQ).Append("   WaterRate[y] = ").Append(s.WaterRate)
                        .Append("   корень при перенаселении: ").Append(s.WaterRateCrowded);
                    if (!P.WaterEnabled) isb.Append("   (вода выключена)");
                    break;
            }
            title.SetText(tsb); info.SetText(isb);

            if (g != shownGenome || row != shownGene || bud != shownBud)
            {
                shownGenome = g; shownGene = row; shownBud = bud;
                if (g == null) table.gameObject.SetActive(false);
                else { table.gameObject.SetActive(true); table.Show(g, row, bud); }
            }
        }

        static Color32 Dot(CellKind k)
        {
            switch (k)
            {
                case CellKind.Seed: return UiTheme.Seed;
                case CellKind.Ground: return UiTheme.Ground;
                default: return UiTheme.TextDim;
            }
        }

        static void Dec2(StringBuilder b, double v)
        {
            long t = (long)System.Math.Round(v * 100.0);
            if (t < 0) { b.Append('-'); t = -t; }
            NumFmt.Group(b, t / 100).Append('.').Append((char)('0' + (int)(t / 10 % 10))).Append((char)('0' + (int)(t % 10)));
        }

        // ---------- Tree / Bud / Seed: сохранить, скопировать ----------

        Genome CurrentGenome()
        {
            bool own = shown == (int)CellKind.Tree || shown == (int)CellKind.Bud || shown == (int)CellKind.Seed;
            return has && own ? shownGenome : null;
        }

        GenomeIO.Source CurrentSource()
        {
            return new GenomeIO.Source
            {
                treeId = curTreeId, gene = curGene,
                kind = shown == (int)CellKind.Bud ? "Bud" : shown == (int)CellKind.Tree ? "Tree" : "Seed"
            };
        }

        public void SaveCurrent()
        {
            var g = CurrentGenome();
            if (g == null) { toaster.Error("Нет генома для сохранения: выберите Tree, Bud или Seed"); return; }
            saveDialog.Open(g, CurrentSource());
        }

        void CopyCurrent()
        {
            var g = CurrentGenome();
            if (g == null) return;
            GUIUtility.systemCopyBuffer = GenomeIO.ToJson("copy", g, CurrentSource());
            toaster.Info("Геном скопирован в буфер");
        }

        // ---------- Empty: создать Seed ----------

        void ResetEmpty()
        {
            var p = runner.Sim.P;
            int lo = Mathf.Min(p.InitialSeedEnergyMin, p.InitialSeedEnergyMax);
            int hi = Mathf.Max(p.InitialSeedEnergyMin, p.InitialSeedEnergyMax);
            energyInput.SetTextWithoutNotify(Random.Range(lo, hi + 1).ToString(CultureInfo.InvariantCulture));
            energyInputBg.color = UiTheme.Button;
            pickedLabel.SetText(picked == null ? "геном не выбран" : "геном: " + pickedName);
            createButton.interactable = picked != null;
        }

        void OnPicked(Genome g, string name)
        {
            picked = g; pickedName = name;
            pickedLabel.SetText("геном: " + name);
            if (has) OnInspect();
        }

        void OnRandom()
        {
            picked = Genome.Random(ref uiRng); pickedName = "случайный";
            pickedLabel.SetText("геном: случайный");
            if (has) OnInspect();
        }

        void OnCreate()
        {
            if (!has || picked == null) return;
            int e;
            if (!int.TryParse(energyInput.text, NumberStyles.Integer, CultureInfo.InvariantCulture, out e) || e < 0 || e > 1000000)
            {
                energyInputBg.color = UiTheme.ErrorBg;
                toaster.Error("Энергия: целое от 0 до 1 000 000");
                return;
            }
            energyInputBg.color = UiTheme.Button;
            runner.CreateSeed(sx, sy, e, picked);
            runner.InspectNow();                    // карточка покажет фактическое содержимое клетки
        }
    }
}