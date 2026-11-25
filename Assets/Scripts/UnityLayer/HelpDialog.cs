using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.11: краткая справка по клавишам (F1 / ?). Текст собирается один раз.
    /// В TMP_Text отключить Wrapping и поставить Overflow = Overflow.
    public sealed class HelpDialog : DialogBase
    {
        static readonly string[] Rows =
        {
            "Space|пауза / продолжить",
            ".  или  N|один тик (только на паузе)",
            "R|перезапуск с тем же зерном (с подтверждением)",
            "Shift+R|перезапуск с новым зерном (с подтверждением)",
            "Tab|свернуть / развернуть правую панель",
            "1 / 2 / 3|вкладки Параметры / Статистика / Инспектор",
            "4 / 5|вкладки Режимы просмотра / Производительность",
            "+ / -|зум на один шаг (к центру вида)",
            "0|вписать карту в окно",
            "Esc|закрыть диалог или инспектор, открыть диалог выхода",
            "S|сохранить геном из открытого инспектора",
            "Enter|подтвердить действие в открытом диалоге",
            "F1  или  ?|открыть справку",
            "F11|полный экран / окно 3/4 экрана",
            "колесо мыши|зум (к центру вида)",
            "ЛКМ + движение|панорама (мир замкнут по x)",
            "клик по клетке|инспектор клетки"
        };

        [SerializeField] TMP_Text text;
        [SerializeField] Button closeButton;

        protected override void Awake()
        {
            base.Awake();
            closeButton.onClick.AddListener(Close);
            var sb = new StringBuilder(1024);
            for (int i = 0; i < Rows.Length; i++)
            {
                int bar = Rows[i].IndexOf('|');
                sb.Append("<color=").Append(UiTheme.HexAccent).Append('>').Append(Rows[i], 0, bar).Append("</color>")
                  .Append("<pos=34%>").Append(Rows[i], bar + 1, Rows[i].Length - bar - 1);
                if (i < Rows.Length - 1) sb.Append('\n');
            }
            text.SetText(sb);
        }

        public void Toggle() { if (IsOpen) Close(); else Show(); }
    }
}