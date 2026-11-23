using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using DigitalTrees.SimNative;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.3, §15.12: диалог перезапуска. Две кнопки («с тем же зерном» / «с новым зерном»), флажок «сохранить параметры».
    /// DEVIATION: предвыбран вариант той кнопки или клавиши, которой диалог открыт (R / Shift+R / кнопки верхней панели).
    /// Enter подтверждает предвыбранный вариант.
    public sealed class RestartDialog : DialogBase
    {
        const string KeySave = "dt.restart.save";
        static readonly FieldInfo[] PFields = BuildPFields();

        [SerializeField] SimRunner runner;
        [SerializeField] Button sameButton, newButton, cancelButton;
        [SerializeField] Image sameImage, newImage;          // Image этих кнопок (подсветка предвыбора)
        [SerializeField] TMP_Text sameLabel, newLabel, infoText;
        [SerializeField] Toggle saveParamsToggle;

        readonly StringBuilder sb = new StringBuilder(320);
        bool selNew;

        static FieldInfo[] BuildPFields()
        {
            var l = new List<FieldInfo>();
            foreach (FieldInfo f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var a = (ParamAttribute)Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                if (a != null && !a.Live) l.Add(f);
            }
            return l.ToArray();
        }

        protected override void Awake()
        {
            base.Awake();
            sameButton.onClick.AddListener(() => Do(false));
            newButton.onClick.AddListener(() => Do(true));
            cancelButton.onClick.AddListener(Close);
            saveParamsToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt(KeySave, 0) != 0);
            saveParamsToggle.onValueChanged.AddListener(v => PlayerPrefs.SetInt(KeySave, v ? 1 : 0));
            TooltipTrigger.Attach(sameButton.gameObject, "Повторить прогон один в один (R)");
            TooltipTrigger.Attach(newButton.gameObject, "Новые TerrainSeed и RngSeed (Shift+R)");
            TooltipTrigger.Attach(saveParamsToggle.gameObject, "Записать параметры в params.json (читается при старте)");
        }

        /// newSeed: какой вариант предвыбран.
        public void Open(bool newSeed)
        {
            selNew = newSeed;
            Paint();
            BuildInfo();
            Show();
        }

        public override void Confirm() { Do(selNew); }

        void Do(bool newSeed)
        {
            bool save = saveParamsToggle.isOn;
            Close();
            runner.Restart(newSeed, save);
        }

        void Paint()
        {
            sameImage.color = selNew ? UiTheme.Button : UiTheme.Accent;
            sameLabel.color = selNew ? UiTheme.Text : UiTheme.Panel;
            newImage.color = selNew ? UiTheme.Accent : UiTheme.Button;
            newLabel.color = selNew ? UiTheme.Panel : UiTheme.Text;
        }

        /// Какие поля П изменены (Edit против активных параметров) и применятся при перезапуске.
        void BuildInfo()
        {
            sb.Clear();
            sb.Append("С тем же зерном: прогон повторится один в один при том же RngSeed.\n");
            sb.Append("С новым зерном: TerrainSeed и RngSeed генерируются заново.\n");
            int n = 0;
            var active = runner.Sim.P; var edit = runner.Edit;
            for (int i = 0; i < PFields.Length; i++)
            {
                FieldInfo f = PFields[i];
                if (f.GetValue(edit).Equals(f.GetValue(active))) continue;
                sb.Append(n == 0 ? "Применятся изменённые поля П: " : ", ").Append(f.Name);
                n++;
            }
            if (n == 0) sb.Append("Изменённых полей П нет.");
            infoText.SetText(sb);
        }
    }
}