using System.Globalization;
using System.Text;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.7: вкладка «Инспектор». Скрипт стоит на ВСЕГДА активном объекте: клики по карте
    /// обрабатываются и при скрытой вкладке (клик переключает панель на «Инспектор»).
    /// Выбор клетки дерева привязан к координатам, выбор Seed следует за семенем, пока оно падает.
    /// Содержимое обновляется 4 раза в секунду; смена типа клетки перестраивает карточку.
    public sealed class InspectorTab : MonoBehaviour
    {
        [SerializeField] SimRunner runner;
        [SerializeField] MapCamera mapCamera;
        [SerializeField] MapRenderer map;
        [SerializeField] SidePanel sidePanel;
        [SerializeField] Toaster toaster;
        [SerializeField] SaveGenomeDialog saveDialog;
        [SerializeField] LoadGenomeDialog loadDialog;

        [SerializeField] GameObject placeholder;        // «Кликните по клетке карты»
        [SerializeField] GameObject card;               // вся карточка
        [SerializeField] Image kindDot;                 // точка типа клетки (§15.9)
        [SerializeField] TMP_Text title, info;
        [SerializeField] GenomeTableView table;
        [SerializeField] GameObject genomeActions;      // группа для Tree / Bud / Seed
        [SerializeField] Button saveButton, copyButton;
        [SerializeField] GameObject emptyActions;       // группа для Empty
        [SerializeField] TMP_InputField energyInput;
        [SerializeField] Image energyInputBg;
        [SerializeField] Button loadButton, randomButton, createButton;
        [SerializeField] TMP_Text pickedLabel;

        readonly StringBuilder tsb = new StringBuilder(96), isb = new StringBuilder(256);
        readonly Rng uiRng = new Rng(System.DateTime.UtcNow.Ticks);   // отдельный ГСЧ: не трогает детерминизм симуляции

        bool has, shownBud;
        int sx, sy, shown = -1, shownId = -1, shownGene = -2, seedIdx = -1, curTreeId = -1, curGene;
        Genome shownGenome, picked;
        string pickedName;
        float timer;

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

        void OnEnable() { mapCamera.CellClicked += OnCellClicked; runner.Restarted += Close; }
        void OnDisable() { mapCamera.CellClicked -= OnCellClicked; runner.Restarted -= Close; }

        void Update()
        {
            if (!has || !card.activeInHierarchy) return;
            timer += Time.unscaledDeltaTime;
            if (timer < 0.25f) return;
            timer = 0f;
            Refresh();
        }

        // ---------- выбор и закрытие ----------

        void OnCellClicked(int x, int y)
        {
            if (has && x == sx && y == sy) { Close(); return; }     // повторный клик по той же клетке закрывает
            sx = x; sy = y; has = true;
            shown = -1; seedIdx = -1; picked = null; pickedName = null;
            map.SetSelection(x, y);
            placeholder.SetActive(false); card.SetActive(true);
            Refresh();
            sidePanel.ShowTab(2);
        }

        public void Close()
        {
            if (!has) return;
            has = false; shown = -1; seedIdx = -1; picked = null; shownGenome = null;
            map.ClearSelection();
            card.SetActive(false); placeholder.SetActive(true);
        }

        // ---------- обновление карточки ----------

        void Refresh()
        {
            var sim = runner.Sim; var w = sim.World; var C = w.C; var S = w.S; var Tr = w.Tr;
            int idx; CellKind kind;
            if (shown == (int)CellKind.Seed && seedIdx >= 0 && seedIdx < S.High && S.Alive[seedIdx] && S.Gen[seedIdx] == shownGenome)
            {
                idx = seedIdx; kind = CellKind.Seed;               // следуем за падающим семенем
                if (S.X[idx] != sx || S.Y[idx] != sy) { sx = S.X[idx]; sy = S.Y[idx]; map.SetSelection(sx, sy); }
            }
            else kind = sim.KindAt(sx, sy, out idx);

            int id = (kind == CellKind.Tree || kind == CellKind.Bud) ? C.TreeId[idx] : kind == CellKind.Seed ? idx : 0;
            if ((int)kind != shown || id != shownId)                // содержимое клетки сменилось: перестроить карточку
            {
                shown = (int)kind; shownId = id;
                shownGenome = null; shownGene = -2; shownBud = false;
                seedIdx = kind == CellKind.Seed ? idx : -1;
                table.gameObject.SetActive(false);
                bool own = kind == CellKind.Tree || kind == CellKind.Bud || kind == CellKind.Seed;
                genomeActions.SetActive(own);
                copyButton.gameObject.SetActive(kind != CellKind.Seed);
                emptyActions.SetActive(kind == CellKind.Empty);
                // §23.9: точка в шапке карточки растения показывает цвет растения (для Root и Rootlet тоже: связывает корень с линией).
                // На карте Root и Rootlet рисуются фиксированными коричневыми, цвет растения на них не распространяется.
                if (kind == CellKind.Tree || kind == CellKind.Bud)
                {
                    int dt = C.TreeId[idx];
                    map.Colors.Ensure(Tr, dt);              // дерево могло родиться после последней отрисовки карты
                    kindDot.color = MapRenderer.Rgb(kind == CellKind.Bud ? map.Colors.Bud(dt) : map.Colors.Tree(dt));
                }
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
                    int t = C.TreeId[idx];
                    g = Tr.Gen[t]; row = C.Gene[idx]; bud = kind == CellKind.Bud;
                    bool root = C.IsRoot[idx] != 0;
                    curTreeId = t; curGene = row;
                    int h = sy - Tr.Y0[t] + 1;
                    tsb.Append(root ? (bud ? "Rootlet #" : "Root #") : (bud ? "Bud #" : "Tree #")).Append(t)
                       .Append(" · (").Append(sx).Append(", ").Append(sy).Append(") · ген ").Append(row);
                    isb.Append("E = "); NumFmt.Group(isb, C.Energy[idx]);
                    isb.Append("   income = ").Append(C.Income[idx]).Append("   h = ").Append(h);
                    if (C.Sleep[idx] > 0) isb.Append("   сон ").Append((int)C.Sleep[idx]);
                    isb.Append("\nage ").Append(Tr.Age[t]).Append(" / ").Append(w.P.MaxAge).Append("   масса ");
                    NumFmt.Group(isb, Tr.Mass[t]);
                    isb.Append("\nвысота дерева ").Append(Tr.Height[t]).Append("   энергия дерева ");
                    NumFmt.Group(isb, Tr.Energy[t]);
                    isb.Append("\nвода Supply / Demand = ").Append(Tr.Supply[t]).Append(" / ").Append(Tr.Demand[t]);
                    if (w.P.StabilityEnabled && Tr.SupMax[t] >= Tr.SupMin[t])
                    {
                        isb.Append("\nопора [").Append(Tr.SupMin[t]).Append(", ").Append(Tr.SupMax[t]).Append("]   CoM "); Dec2(isb, Tr.Com[t]);
                        isb.Append("   CoMw "); Dec2(isb, Tr.Com[t] + StabilitySystem.WindShift(w, t));
                        isb.Append("   запас "); Dec2(isb, Tr.Margin[t]);
                    }
                    break;
                }
                case CellKind.Seed:
                    g = S.Gen[idx]; curTreeId = -1; curGene = 0;
                    tsb.Append("Seed · (").Append(sx).Append(", ").Append(sy).Append(") · E ").Append(S.Energy[idx])
                       .Append(" · lifeLeft ").Append(S.Life[idx]);
                    isb.Append("Строки генома пока не исполнялись (g = 0 начнёт работать после прорастания)");
                    break;
                case CellKind.Empty:
                    g = picked;
                    tsb.Append("Empty · (").Append(sx).Append(", ").Append(sy).Append(')');
                    int lvl = sy / Mathf.Max(1, w.P.LevelStep);
                    isb.Append("Здесь можно создать Seed\nуровень света level = ").Append(lvl)
                        .Append("   потенциальный приход level·LightMax = ").Append(lvl * w.P.LightMax);
                    createButton.interactable = picked != null;
                    break;
                default:                                            // Ground: только координаты и рельеф, действий нет
                    tsb.Append("Ground · (").Append(sx).Append(", ").Append(sy).Append(')');
                    isb.Append("height[x] = ").Append((int)w.T.Height[sx]).Append("   slope[x] = ").Append(w.T.Slope(sx));
                    isb.Append("\nвода: WaterQ[y] = ").Append(w.WaterQ[sy]).Append("   WaterRate[y] = ").Append(w.WaterRate[sy])
                        .Append("   корень при перенаселении: ").Append(w.WaterRateCrowded[sy]);
                    if (!w.P.WaterEnabled) isb.Append("   (вода выключена)");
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

        /// Кнопка и горячая клавиша S (§15.11).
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

        /// Колбэк диалога загрузки (часть 5).
        void OnPicked(Genome g, string name)
        {
            picked = g; pickedName = name;
            pickedLabel.SetText("геном: " + name);
            if (has) Refresh();
        }

        void OnRandom()
        {
            picked = Genome.Random(uiRng); pickedName = "случайный";   // §12.2: мутация не применяется
            pickedLabel.SetText("геном: случайный");
            if (has) Refresh();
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
            runner.CreateSeed(sx, sy, e, picked);      // при занятой клетке сам покажет ошибку
            Refresh();                                  // карточка покажет фактическое содержимое клетки
        }
    }
}