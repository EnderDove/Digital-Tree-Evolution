using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.5: сворачиваемая секция параметров. Состояние запоминается в PlayerPrefs.
    /// Префаб: корень (VerticalLayoutGroup) → Header (Button + title + chevron) и Body (content, VerticalLayoutGroup);
    /// кнопка сброса секции (ConfirmButton) лежит внутри Body и переносится вниз после добавления строк.
    public sealed class ParamSection : MonoBehaviour
    {
        [SerializeField] Button header;
        [SerializeField] TMP_Text title, chevron;
        [SerializeField] RectTransform content;
        [SerializeField] ConfirmButton resetButton;

        string key;
        bool collapsed;
        Action onFirstExpand;
        bool expandedOnce;

        public RectTransform Content { get { return content; } }

        public void Init(string sectionName, Action onReset, Action onFirstExpand)
        {
            key = "dt.sec." + sectionName;
            title.SetText(sectionName);
            this.onFirstExpand = onFirstExpand;
            collapsed = PlayerPrefs.GetInt(key, 1) != 0;     // по умолчанию свёрнута
            header.onClick.AddListener(Toggle);
            resetButton.Confirmed += onReset;
            Apply();
        }

        /// После добавления всех строк: кнопка сброса становится последней.
        public void Finish() { resetButton.transform.SetAsLastSibling(); }

        void Toggle()
        {
            collapsed = !collapsed;
            PlayerPrefs.SetInt(key, collapsed ? 1 : 0);
            Apply();
        }

        void Apply()
        {
            content.gameObject.SetActive(!collapsed);
            if (!collapsed && !expandedOnce)
            {
                expandedOnce = true;
                if (onFirstExpand != null) onFirstExpand();   // ParamsTab достраивает строки
            }
            chevron.SetText(collapsed ? ">" : "v");
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }
    }
}