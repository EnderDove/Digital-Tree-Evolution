using System;
using System.Globalization;
using System.Reflection;
using DigitalTrees.Sim;
using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.5: вкладка «Параметры». Секции и строки запекаются в сцену Editor-скриптом ParamsTabBaker
    /// (меню DigitalTrees → Params tab: bake, порядок: по объявлению полей [Param] в SimParams).
    /// Висит на странице вкладки. contentRoot это Content у ScrollRect (VerticalLayoutGroup + ContentSizeFitter);
    /// бейкер удаляет ВСЕ его дочерние объекты и создаёт заново.
    public sealed class ParamsTab : MonoBehaviour
    {
        [SerializeField] SimRunner runner;
        [SerializeField] Toaster toaster;
        [SerializeField] ParamSection sectionPrefab;     // только для бейкера
        [SerializeField] ParamRow rowPrefab;             // только для бейкера
        [SerializeField] RectTransform contentRoot;
        [SerializeField] GameObject pendingBanner;       // «Есть изменённые поля П: применятся при перезапуске»
        [SerializeField] ConfirmButton resetAllButton;   // внизу вкладки, вне прокрутки

        // Заполняет ParamsTabBaker, руками не править.
        [SerializeField, HideInInspector] ParamSection[] sections;
        [SerializeField, HideInInspector] ParamRow[] rows;
        [SerializeField, HideInInspector] int signature;

        void Awake()
        {
            if (sections == null || rows == null)
            {
                Debug.LogError("ParamsTab: вкладка не запечена. Меню DigitalTrees → Params tab: bake, затем сохранить сцену.");
                sections = new ParamSection[0]; rows = new ParamRow[0];
            }
#if UNITY_EDITOR
            else if (signature != Signature())
                Debug.LogError("ParamsTab: [Param]-поля SimParams изменились после запекания. Меню DigitalTrees → Params tab: bake, затем сохранить сцену.");
#endif
            for (int i = 0; i < sections.Length; i++)
            {
                string secName = sections[i].Name;
                sections[i].Init(() => ResetRows(secName));
            }
            for (int i = 0; i < rows.Length; i++) rows[i].Bind(runner, toaster);
            resetAllButton.Confirmed += ResetAll;
        }

        void OnEnable()
        {
            runner.ParamsChanged += RefreshAll;
            RefreshAll();
        }

        void OnDisable() { runner.ParamsChanged -= RefreshAll; }

        void RefreshAll()
        {
            bool any = false;
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i].Refresh();
                if (rows[i].IsPending) any = true;
            }
            pendingBanner.SetActive(any);
        }

        void ResetAll() { ResetRows(null); }

        /// section = null: вся вкладка. Л применяются сразу, П ждут перезапуска.
        void ResetRows(string section)
        {
            var d = new SimParams();
            for (int i = 0; i < rows.Length; i++)
            {
                ParamRow r = rows[i];
                if (r.Field == null || (section != null && r.Section != section)) continue;
                r.Field.SetValue(runner.Edit, r.Field.GetValue(d));
            }
            runner.ApplyLive();
        }

#if UNITY_EDITOR
        /// Хеш всех [Param]-полей (имя, тип, секция, Live, диапазон, описание). Запекается и сверяется в Play.
        public static int Signature()
        {
            unchecked
            {
                int h = (int)2166136261u;
                foreach (FieldInfo f in typeof(SimParams).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    var a = (ParamAttribute)Attribute.GetCustomAttribute(f, typeof(ParamAttribute));
                    if (a == null) continue;
                    string s = f.Name + "|" + f.FieldType.Name + "|" + a.Section + "|" + a.Live + "|"
                        + a.Min.ToString("R", CultureInfo.InvariantCulture) + "|" + a.Max.ToString("R", CultureInfo.InvariantCulture)
                        + "|" + a.Description + ";";
                    for (int i = 0; i < s.Length; i++) h = (h ^ s[i]) * 16777619;
                }
                return h;
            }
        }
#endif
    }
}