using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.4, §15.9, §15.12: статус-строка (28 px) и легенда. Текст пересобирается 4 раза в секунду без аллокаций.
    public sealed class StatusBar : MonoBehaviour
    {
        const string Sep = " • ";

        [SerializeField] SimRunner runner;
        [SerializeField] Image dot;
        [SerializeField] TMP_Text text;


        readonly StringBuilder sb = new StringBuilder(192);
        float timer = 1f;
        Color32 dotColor = UiTheme.TextDim;
        bool pulse;
        

        void Update()
        {
            timer += Time.unscaledDeltaTime;
            if (timer >= 0.25f) { timer = 0f; Refresh(); }
            Color c = dotColor;
            if (pulse) c.a = 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 2f * Mathf.PI));   // 1 Гц
            dot.color = c;
        }

        void Refresh()
        {
            var sim = runner.Sim;
            string state;
            // DEVIATION: §15.4 требует зелёный для «идёт», §15.12 акцентный; выбран зелёный.
            if (sim == null) { state = "загрузка"; dotColor = UiTheme.TextDim; pulse = false; }
            else if (runner.SecondsSinceExtinction < 2f) { state = "популяция вымерла"; dotColor = UiTheme.Error; pulse = false; }
            else if (runner.Paused) { state = "пауза"; dotColor = UiTheme.Warn; pulse = false; }
            else { state = "симуляция идёт"; dotColor = UiTheme.Good; pulse = true; }

            sb.Clear().Append(state);
            if (sim != null)
            {
                float fps = runner.Fps;
                sb.Append(Sep).Append("FPS <color=")
                  .Append(fps < 15f ? UiTheme.HexError : fps < 30f ? UiTheme.HexWarn : UiTheme.HexDim).Append('>');
                NumFmt.Group(sb, (long)fps).Append("</color>").Append(Sep);
                NumFmt.Group(sb, (long)runner.TicksPerSecond).Append(" тик/с").Append(Sep).Append("вымираний ");
                NumFmt.Group(sb, runner.Stats.Extinctions).Append(Sep).Append("деревьев ");
                NumFmt.Group(sb, runner.Stats.Trees).Append(" / Seed ");
                NumFmt.Group(sb, runner.Stats.Seeds);
                sb.Append(Sep);
                AppendWind(sb, sim.P.WindEnabled, runner.Stats.Wind);
            }
            text.SetText(sb);
        }

        const string ArrowL = "←", ArrowR = "→";

        /// «ветер +0,35 →»: знак, два знака после запятой, стрелка по знаку.
        static void AppendWind(StringBuilder b, bool enabled, double w)
        {
            if (!enabled) { b.Append("ветер выкл"); return; }
            int v = (int)Math.Round(w * 100.0, MidpointRounding.AwayFromZero);
            int a = v < 0 ? -v : v;
            b.Append("ветер ").Append(v < 0 ? '-' : '+').Append((char)('0' + a / 100)).Append(',')
             .Append((char)('0' + a / 10 % 10)).Append((char)('0' + a % 10)).Append(' ')
             .Append(v < 0 ? ArrowL : v > 0 ? ArrowR : "·");
        }
    }
}