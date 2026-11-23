using System.Globalization;
using System.Reflection;
using DigitalTrees.SimNative;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.5: строка одного параметра (28 px): название, поле ввода (или Toggle для bool), бейдж Л/П.
    /// Инициализируется из ParamsTab по рефлексии. Л применяется по Enter / потере фокуса (ApplyLive),
    /// П только записывается в Edit и подсвечивается полоской «применится при перезапуске».
    public sealed class ParamRow : MonoBehaviour
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        [SerializeField] TMP_Text nameLabel, badgeLabel;
        [SerializeField] Image badgeImage, inputBackground;
        [SerializeField] TMP_InputField input;
        [SerializeField] Toggle toggle;
        [SerializeField] GameObject pendingMark;     // янтарная полоска слева

        public FieldInfo Field { get; private set; }
        public string Section { get; private set; }
        public bool IsPending { get; private set; }

        SimRunner runner; Toaster toaster; ParamAttribute attr;
        TooltipTrigger[] tips;
        string range;
        bool isBool, isInt;

        public void Init(SimRunner r, Toaster t, FieldInfo f, ParamAttribute a)
        {
            runner = r; toaster = t; Field = f; attr = a; Section = a.Section;
            isBool = f.FieldType == typeof(bool); isInt = f.FieldType == typeof(int);

            nameLabel.SetText(f.Name);
            badgeLabel.SetText(a.Live ? "L" : "R");
            badgeLabel.color = UiTheme.Panel;
            badgeImage.color = a.Live ? UiTheme.Good : UiTheme.Warn;

            input.gameObject.SetActive(!isBool);
            toggle.gameObject.SetActive(isBool);
            if (isBool) toggle.onValueChanged.AddListener(OnToggle);
            else
            {
                input.contentType = TMP_InputField.ContentType.Standard;
                input.lineType = TMP_InputField.LineType.SingleLine;
                input.onValueChanged.AddListener(OnTyping);
                input.onEndEdit.AddListener(OnEndEdit);
            }

            range = isBool ? "true / false"
                : a.Min <= int.MinValue && a.Max >= int.MaxValue ? "любое целое"
                : "от " + Num(a.Min) + " до " + Num(a.Max);
            tips = new[]
            {
                TooltipTrigger.Attach(nameLabel.gameObject, ""),
                TooltipTrigger.Attach(isBool ? toggle.gameObject : input.gameObject, "")
            };
            Refresh();
        }

        static string Num(double v) { return v.ToString("0.####", Inv); }

        string Format(object v)
        {
            if (isBool) return ((bool)v) ? "true" : "false";
            return isInt ? ((int)v).ToString(Inv) : ((double)v).ToString("0.####", Inv);
        }

        /// Разбор с проверкой диапазона; запятая принимается как десятичный разделитель.
        bool TryParse(string s, out object value)
        {
            value = null;
            s = s.Trim().Replace(',', '.');
            if (isInt)
            {
                long v;
                if (!long.TryParse(s, NumberStyles.AllowLeadingSign, Inv, out v) || v < attr.Min || v > attr.Max) return false;
                value = (int)v; return true;
            }
            double d;
            if (!double.TryParse(s, NumberStyles.Float, Inv, out d) || double.IsNaN(d) || d < attr.Min || d > attr.Max) return false;
            value = d; return true;
        }

        void Mark(bool ok)
        {
            inputBackground.color = ok ? UiTheme.Button : UiTheme.ErrorBg;
            input.textComponent.color = ok ? UiTheme.Text : UiTheme.Error;
        }

        void OnTyping(string s) { object o; Mark(TryParse(s, out o)); }

        void OnEndEdit(string s)
        {
            object v;
            if (!TryParse(s, out v))
            {
                toaster.Error(Field.Name + ": допустимо " + range);
                input.SetTextWithoutNotify(Format(Field.GetValue(runner.Edit)));
                Mark(true);
                return;
            }
            Commit(v);
            input.SetTextWithoutNotify(Format(v));
            Mark(true);
        }

        void OnToggle(bool v) { Commit(v); }

        void Commit(object v)
        {
            Field.SetValue(runner.Edit, v);
            if (attr.Live) runner.ApplyLive(); else runner.NotifyParamsChanged();
        }

        /// Подтянуть значение из Edit и пересчитать «ожидает перезапуска» (Edit против снимка активной симуляции).
        public void Refresh()
        {
            object cur = Field.GetValue(runner.Edit);
            if (isBool) toggle.SetIsOnWithoutNotify((bool)cur);
            else if (!input.isFocused) { input.SetTextWithoutNotify(Format(cur)); Mark(true); }

            bool pending = !attr.Live && runner.Sim != null && !cur.Equals(Field.GetValue(runner.Sim.P));
            IsPending = pending;
            pendingMark.SetActive(pending);

            string t = "диапазон: " + range + "; " + attr.Description + "; "
                + (attr.Live ? "применяется на следующем тике"
                  : pending ? "применится при перезапуске (с новым или с тем же зерном: выбор в диалоге)"
                  : "применяется при перезапуске");
            for (int i = 0; i < tips.Length; i++) tips[i].Text = t;
        }
    }
}