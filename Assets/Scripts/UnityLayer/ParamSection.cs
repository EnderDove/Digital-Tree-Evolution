using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.5: сворачиваемая секция параметров. Иерархия и тексты запекаются в Editor (ParamsTabBaker);
    /// в рантайме только состояние (PlayerPrefs) и подписки.
    public sealed class ParamSection : MonoBehaviour
    {
        [SerializeField] Button header;
        [SerializeField] TMP_Text title, chevron;
        [SerializeField] RectTransform content;
        [SerializeField] ConfirmButton resetButton;
        [SerializeField, HideInInspector] string sectionName;     // запекается

        public const bool DefaultCollapsed = false;
        string key;
        bool collapsed;

        public string Name { get { return sectionName; } }
        public RectTransform Content { get { return content; } }

        public void Init(Action onReset)
        {
            key = "dt.sec." + sectionName;
            collapsed = PlayerPrefs.GetInt(key, DefaultCollapsed ? 1 : 0) != 0;
            header.onClick.AddListener(Toggle);
            resetButton.Confirmed += onReset;
            Apply();
        }

        void Toggle()
        {
            collapsed = !collapsed;
            PlayerPrefs.SetInt(key, collapsed ? 1 : 0);
            Apply();
        }

        void Apply()
        {
            content.gameObject.SetActive(!collapsed);
            chevron.SetText(collapsed ? ">" : "v");
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

#if UNITY_EDITOR
        public void Bake(string name)
        {
            sectionName = name;
            title.text = name;               // .text, не SetText: нужно записать в сериализованное поле
            chevron.text = DefaultCollapsed ? ">" : "v";
            content.gameObject.SetActive(!DefaultCollapsed);
            gameObject.name = "Section_" + name;
        }

        /// После добавления всех строк: кнопка сброса становится последней.
        public void Finish() { resetButton.transform.SetAsLastSibling(); }
#endif
    }
}