using System.Globalization;
using System.Reflection;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.5: строка одного параметра (28 px). Статика (тексты, бейдж, диапазон) запекается в Editor (ParamsTabBaker);
    /// Bind только подписывает обработчики. Л применяется по Enter / потере фокуса (ApplyLive),
    /// П только записывается в Edit и подсвечивается полоской «применится при перезапуске».
    public sealed class ParamRow : MonoBehaviour
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string TipLive = "применяется на следующем тике",
            TipPending = "применится при перезапуске (с новым или с тем же зерном: выбор в диалоге)",
            TipRestart = "применяется при перезапуске";

        [SerializeField] TMP_Text nameLabel, badgeLabel;
        [SerializeField] Image badgeImage, inputBackground;
        [SerializeField] TMP_InputField input;
        [SerializeField] Toggle toggle;
        [SerializeField] GameObject pendingMark;     // янтарная полоска слева

        // Запекается в Editor (ParamsTabBaker), руками не править.
        [SerializeField, HideInInspector] string fieldName, section, range, tipBase;
        [SerializeField, HideInInspector] bool live, isBool, isInt;
        [SerializeField, HideInInspector] double min, max;

        public FieldInfo Field { get; private set; }
        public string Section { get { return section; } }
        public bool IsPending { get; private set; }

        SimRunner runner; Toaster toaster;
        TooltipTrigger[] tips;

        public void Bind(SimRunner r, Toaster t)
        {
            runner = r; toaster = t;
            Field = typeof(SimParams).GetField(fieldName);
            if (Field == null)
            {
                Debug.LogError("ParamRow: в SimParams нет поля «" + fieldName + "». Перезапеките вкладку: DigitalTrees → Params tab: bake");
                return;
            }
            if (isBool) toggle.onValueChanged.AddListener(OnToggle);
            else
            {
                input.onValueChanged.AddListener(OnTyping);
                input.onEndEdit.AddListener(OnEndEdit);
            }
            tips = new[]
            {
                TooltipTrigger.Attach(nameLabel.gameObject, ""),
                TooltipTrigger.Attach(isBool ? toggle.gameObject : input.gameObject, "")
            };
        }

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
                if (!long.TryParse(s, NumberStyles.AllowLeadingSign, Inv, out v) || v < min || v > max) return false;
                value = (int)v; return true;
            }
            double d;
            if (!double.TryParse(s, NumberStyles.Float, Inv, out d) || double.IsNaN(d) || d < min || d > max) return false;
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
            if (live) runner.ApplyLive(); else runner.NotifyParamsChanged();
        }

        /// Подтянуть значение из Edit и пересчитать «ожидает перезапуска» (Edit против снимка активной симуляции).
        public void Refresh()
        {
            if (Field == null) return;
            object cur = Field.GetValue(runner.Edit);
            if (isBool) toggle.SetIsOnWithoutNotify((bool)cur);
            else if (!input.isFocused) { input.SetTextWithoutNotify(Format(cur)); Mark(true); }

            bool pending = !live && runner.Sim != null && !cur.Equals(Field.GetValue(runner.Sim.P));
            IsPending = pending;
            pendingMark.SetActive(pending);

            string t = tipBase + (live ? TipLive : pending ? TipPending : TipRestart);
            for (int i = 0; i < tips.Length; i++) tips[i].Text = t;
        }

#if UNITY_EDITOR
        static string Num(double v) { return v.ToString("0.####", Inv); }

        public void Bake(FieldInfo f, ParamAttribute a)
        {
            fieldName = f.Name; section = a.Section; live = a.Live; min = a.Min; max = a.Max;
            isBool = f.FieldType == typeof(bool); isInt = f.FieldType == typeof(int);
            range = isBool ? "true / false"
                : a.Min <= int.MinValue && a.Max >= int.MaxValue ? "любое целое"
                : "от " + Num(a.Min) + " до " + Num(a.Max);
            tipBase = "диапазон: " + range + "; " + a.Description + "; ";

            nameLabel.text = f.Name;                  // .text, не SetText: нужно записать в сериализованное поле
            badgeLabel.text = a.Live ? "L" : "R";
            badgeLabel.color = UiTheme.Panel;
            badgeImage.color = a.Live ? UiTheme.Good : UiTheme.Warn;
            input.gameObject.SetActive(!isBool);
            toggle.gameObject.SetActive(isBool);
            input.contentType = TMP_InputField.ContentType.Standard;
            input.lineType = TMP_InputField.LineType.SingleLine;
            pendingMark.SetActive(false);
            gameObject.name = "Row_" + f.Name;
        }
#endif
    }
}