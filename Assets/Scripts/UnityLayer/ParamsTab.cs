using System;
using System.Collections.Generic;
using System.Reflection;
using DigitalTrees.SimNative;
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

        sealed class SectionData
        {
            public string Name; public ParamSection View;
            public readonly List<FieldInfo> Fields = new List<FieldInfo>();
            public readonly List<ParamAttribute> Attrs = new List<ParamAttribute>();
        }
        readonly List<ParamRow> rows = new List<ParamRow>();
        readonly List<SectionData> sections = new List<SectionData>();
        readonly List<FieldInfo> fields = new List<FieldInfo>();
        readonly List<ParamAttribute> attrs = new List<ParamAttribute>();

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
            foreach (FieldInfo f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                var a = (ParamAttribute)Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                if (a == null) continue;
                fields.Add(f); attrs.Add(a);
                SectionData sd = null;
                for (int i = 0; i < sections.Count; i++) if (sections[i].Name == a.Section) { sd = sections[i]; break; }
                if (sd == null) { sd = new SectionData { Name = a.Section }; sections.Add(sd); }
                sd.Fields.Add(f); sd.Attrs.Add(a);
            }
            for (int i = 0; i < sections.Count; i++)          // вторым проходом: Init может сразу достроить раскрытую секцию
            {
                var sd = sections[i]; string secName = sd.Name;
                sd.View = Instantiate(sectionPrefab, contentRoot, false);
                sd.View.Init(secName, () => ResetRows(secName), () => BuildRows(sd));
            }
        }

        void BuildRows(SectionData sd)
        {
            for (int i = 0; i < sd.Fields.Count; i++)
            {
                var row = Instantiate(rowPrefab, sd.View.Content, false);
                row.Init(runner, toaster, sd.Fields[i], sd.Attrs[i]);
                rows.Add(row);
            }
            sd.View.Finish();
        }

        void RefreshAll()
        {
            for (int i = 0; i < rows.Count; i++) rows[i].Refresh();
            bool any = false;
            if (runner.Sim != null)
                for (int i = 0; i < fields.Count && !any; i++)
                    if (!attrs[i].Live && !fields[i].GetValue(runner.Edit).Equals(fields[i].GetValue(runner.Sim.P))) any = true;
            pendingBanner.SetActive(any);
        }

        void ResetAll() { }

        /// section = null: вся вкладка. Л применяются сразу, П ждут перезапуска.
        void ResetRows(string section)
        {
            var d = new SimParams();
            for (int i = 0; i < fields.Count; i++)
            {
                if (section != null && attrs[i].Section != section) continue;
                fields[i].SetValue(runner.Edit, fields[i].GetValue(d));
            }
            runner.ApplyLive();
        }
    }
}