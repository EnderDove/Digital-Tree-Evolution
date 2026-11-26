using System.Globalization;
using System.Text;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DigitalTrees.View
{
    /// §15.7: таблица генома 16×8 в одном TMP_Text (моноширинно, колонки держит <mspace>).
    /// Ширина строки 35 символов. Активная строка подсвечена акцентным фоном, у Bud перед g стоит '*'.
    /// DEVIATION: вместо стрелок в заголовке U R D L, вместо значка почки '*' (нет глифов в базовом шрифте TMP).
    /// В TMP_Text отключить Wrapping и поставить Overflow = Overflow.
    /// Подсказки: при наведении на ячейку (в т. ч. заголовок и номер строки) показывается TooltipView с текстом
    /// GenomeDescriber. Raycast Target у TMP включается в Awake. Текст пересобирается только при смене ячейки,
    /// генома или параметров. Формат строки (LineChars) должен совпадать с Show().
    public sealed class GenomeTableView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        const int LineChars = 43;           // маркер 1 + номер 2 + 8 полей по 4
        const float TipDelay = 0.35f;

        [SerializeField] TMP_Text text;
        [SerializeField] float charWidthEm = 0.6f;
        [SerializeField] SimRunner runner;  // необязательно: иначе находится один раз сам

        readonly StringBuilder sb = new StringBuilder(2048), tsb = new StringBuilder(1024);
        byte[] cur;
        int cellKey = -1;
        string tip;
        bool hover, shown, subscribed;
        float t;

        void Awake() { text.raycastTarget = true; }

        public void Show(Genome g, int activeRow, bool activeIsBud) { Show(g.D, activeRow, activeIsBud); }

        /// activeRow = -1: все строки нейтральны.
        public void Show(byte[] d, int activeRow, bool activeIsBud)
        {
            cur = d; cellKey = -1; tip = null;                  // подсказку пересобрать
            sb.Clear();
            sb.Append("<mspace=").Append(charWidthEm.ToString("0.###", CultureInfo.InvariantCulture)).Append("em>");
            sb.Append("<color=").Append(UiTheme.HexDim).Append(">  g   U   R   D   L cnd par cmd par  to rat</color>\n");
            GenomeReach.Compute(d, out int reach, out int templ);
            for (int r = 0; r < Genome.Rows; r++)
            {
                bool act = r == activeRow, dead = ((reach >> r) & 1) == 0;
                if (act) sb.Append("<mark=#7DD3FC55>");
                if (dead) sb.Append("<color=").Append(UiTheme.HexDead).Append('>');
                sb.Append(act && activeIsBud ? '*' : ' ');
                Pad(r, 2);
                for (int f = 0; f < Genome.Cols; f++) { sb.Append(' '); Pad(d[r * Genome.Cols + f], 3); }
                if (dead) sb.Append("</color>");
                if (act) sb.Append("</mark>");
                if (r < Genome.Rows - 1) sb.Append('\n');
            }
            text.SetText(sb);
        }

        void Pad(int v, int width)
        {
            int digits = v >= 100 ? 3 : v >= 10 ? 2 : 1;
            for (int i = digits; i < width; i++) sb.Append(' ');
            if (v >= 100) sb.Append((char)('0' + v / 100));
            if (v >= 10) sb.Append((char)('0' + v / 10 % 10));
            sb.Append((char)('0' + v % 10));
        }

        // ---------- подсказки ----------

        public void OnPointerEnter(PointerEventData e) { hover = true; t = 0f; Subscribe(); }
        public void OnPointerExit(PointerEventData e) { Leave(); }
        void OnDisable() { Leave(); }

        void Leave() { hover = false; HideTip(); Unsubscribe(); }

        void Update()
        {
            if (!hover || cur == null || TooltipView.Instance == null) return;
            int row, col;
            if (!TryHit(Input.mousePosition, out row, out col)) { HideTip(); t = 0f; return; }
            int key = ((row + 1) << 4) | (col + 1);             // row −1..15, col −1..7
            if (key != cellKey || tip == null)
            {
                cellKey = key;
                tip = BuildTip(row, col);
                if (tip == null) { HideTip(); return; }
            }
            if (!shown) { t += Time.unscaledDeltaTime; if (t < TipDelay) return; }   // между ячейками без задержки
            TooltipView.Instance.Show(tip, Input.mousePosition);
            shown = true;
        }

        void HideTip()
        {
            if (shown && TooltipView.Instance != null) TooltipView.Instance.Hide();
            shown = false;
        }

        string BuildTip(int row, int col)
        {
            var r = Runner();
            if (r == null || r.Sim == null) return null;
            GenomeDescriber.Describe(tsb, cur, row, col, r.Sim.P);
            return tsb.ToString();
        }

        /// Ячейка под курсором. row −1 = заголовок, col −1 = номер строки (g). Строку даёт TMP, столбец считается
        /// по ширине символа этой же строки (origin первого и xAdvance последнего из 35 символов).
        bool TryHit(Vector2 screen, out int row, out int col)
        {
            row = col = 0;
            var ti = text.textInfo;
            if (ti == null || ti.lineCount < Genome.Rows + 1) return false;
            Canvas cv = text.canvas;
            Camera cam = cv != null && cv.renderMode != RenderMode.ScreenSpaceOverlay ? cv.worldCamera : null;
            int line = TMP_TextUtilities.FindNearestLine(text, screen, cam);
            if (line < 0 || line > Genome.Rows) return false;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(text.rectTransform, screen, cam, out local)) return false;
            int first = ti.lineInfo[line].firstCharacterIndex;
            if (first + LineChars > ti.characterCount) return false;
            float x0 = ti.characterInfo[first].origin;
            float adv = (ti.characterInfo[first + LineChars - 1].xAdvance - x0) / LineChars;
            if (adv <= 0f) return false;
            int c = Mathf.FloorToInt((local.x - x0) / adv);
            if (c < 0 || c >= LineChars) return false;
            row = line - 1;
            col = c < 3 ? -1 : (c - 3) / 4;
            return true;
        }

        SimRunner Runner()
        {
            if (runner == null)
            {
#if UNITY_2023_1_OR_NEWER
                runner = FindFirstObjectByType<SimRunner>();
#else
                runner = FindObjectOfType<SimRunner>();
#endif
            }
            return runner;
        }

        void Subscribe()
        {
            var r = Runner();
            if (r != null && !subscribed) { r.ParamsChanged += OnParams; subscribed = true; }
        }

        void Unsubscribe()
        {
            if (subscribed && runner != null) runner.ParamsChanged -= OnParams;
            subscribed = false;
        }

        void OnParams() { cellKey = -1; tip = null; }           // параметры Л изменились: тексты с подстановкой устарели
    }
}