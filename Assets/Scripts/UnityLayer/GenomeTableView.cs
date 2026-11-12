using System.Globalization;
using System.Text;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.7: таблица генома 16×8 в одном TMP_Text (моноширинно, колонки держит <mspace>).
    /// Ширина строки 35 символов. Активная строка подсвечена акцентным фоном, у Bud перед g стоит '*'.
    /// DEVIATION: вместо стрелок в заголовке U R D L, вместо значка почки '*' (нет глифов в базовом шрифте TMP).
    /// В TMP_Text отключить Wrapping и поставить Overflow = Overflow.
    public sealed class GenomeTableView : MonoBehaviour
    {
        [SerializeField] TMP_Text text;
        [SerializeField] float charWidthEm = 0.6f;

        readonly StringBuilder sb = new StringBuilder(2048);

        public void Show(Genome g, int activeRow, bool activeIsBud) { Show(g.D, activeRow, activeIsBud); }

        /// activeRow = -1: все строки нейтральны.
        public void Show(byte[] d, int activeRow, bool activeIsBud)
        {
            sb.Clear();
            sb.Append("<mspace=").Append(charWidthEm.ToString("0.###", CultureInfo.InvariantCulture)).Append("em>");
            sb.Append("<color=").Append(UiTheme.HexDim).Append(">  g   U   R   D   L cnd par cmd par</color>\n");
            for (int r = 0; r < Genome.Rows; r++)
            {
                bool act = r == activeRow;
                if (act) sb.Append("<mark=#7DD3FC55>");
                sb.Append(act && activeIsBud ? '*' : ' ');
                Pad(r, 2);
                for (int f = 0; f < Genome.Cols; f++) { sb.Append(' '); Pad(d[r * Genome.Cols + f], 3); }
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
    }
}