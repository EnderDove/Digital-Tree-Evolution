using System;
using System.Collections.Generic;
using System.Reflection;
using DigitalTrees.Sim;
using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.5: вкладка «Параметры». Секции и строки строятся по [Param] из SimParams (порядок объявления полей).
    /// Висит на странице вкладки. contentRoot это Content у ScrollRect (VerticalLayoutGroup + ContentSizeFitter).
    public sealed class ParamsTab : MonoBehaviour
    {
        [SerializeField] SimRunner runner;
        [SerializeField] Toaster toaster;
        [SerializeField] ParamSection sectionPrefab;
        [SerializeField] ParamRow rowPrefab;
        [SerializeField] RectTransform contentRoot;
        [SerializeField] GameObject pendingBanner;       // «Есть изменённые поля П: применятся при перезапуске»
        [SerializeField] ConfirmButton resetAllButton;   // внизу вкладки, вне прокрутки

        readonly List<ParamRow> rows = new List<ParamRow>();

        void Awake()
        {
            Build();
            resetAllButton.Confirmed += ResetAll;
        }

        void OnEnable()
        {
            runner.ParamsChanged += RefreshAll;
            RefreshAll();
        }

        void OnDisable() { runner.ParamsChanged -= RefreshAll; }

        void Build()
        {
            var names = new List<string>();
            var sections = new List<ParamSection>();
            foreach (FieldInfo f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var a = (ParamAttribute)Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                if (a == null) continue;
                int si = names.IndexOf(a.Section);
                if (si < 0)
                {
                    var sec = Instantiate(sectionPrefab, contentRoot, false);
                    string secName = a.Section;
                    sec.Init(secName, () => ResetRows(secName));
                    names.Add(secName); sections.Add(sec); si = names.Count - 1;
                }
                var row = Instantiate(rowPrefab, sections[si].Content, false);
                row.Init(runner, toaster, f, a);
                rows.Add(row);
            }
            for (int i = 0; i < sections.Count; i++) sections[i].Finish();
        }

        void RefreshAll()
        {
            bool any = false;
            for (int i = 0; i < rows.Count; i++) { rows[i].Refresh(); any |= rows[i].IsPending; }
            pendingBanner.SetActive(any);
        }

        void ResetAll() { ResetRows(null); }

        /// section = null: вся вкладка. Л применяются сразу, П ждут перезапуска.
        void ResetRows(string section)
        {
            var d = new SimParams();
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (section != null && r.Section != section) continue;
                r.Field.SetValue(runner.Edit, r.Field.GetValue(d));
            }
            runner.ApplyLive();                              // копирует Л в активные параметры и зовёт ParamsChanged
            toaster.Info(section == null ? "Параметры сброшены к умолчанию" : "Секция сброшена: " + section);
        }
    }
}