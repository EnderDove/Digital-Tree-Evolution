using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.2: правая панель. Слева вертикальная полоса вкладок 48 px (остаётся при сворачивании),
    /// справа страницы вкладок (контент). Ширина панели меняется через LayoutElement: 380 / 48.
    /// Активная вкладка и состояние сворачивания запоминаются в PlayerPrefs.
    public sealed class SidePanel : MonoBehaviour
    {
        const string KeyTab = "dt.tab", KeyCollapsed = "dt.collapsed";
        static readonly string[] TabTips = { "Параметры (1)", "Статистика (2)", "Инспектор (3)" };

        [SerializeField] LayoutElement panelLayout;
        [SerializeField] GameObject content;             // контейнер страниц; скрывается при сворачивании
        [SerializeField] GameObject[] pages;             // 3 страницы: Параметры, Статистика, Инспектор
        [SerializeField] Button[] tabButtons;            // 3 кнопки полосы вкладок
        [SerializeField] Image[] tabImages;              // Image этих кнопок (подсветка активной)
        [SerializeField] Image[] tabImagesIcons;           // Image иконок кнопок
        [SerializeField] Button chevronButton;
        [SerializeField] Image chevronRight;
        [SerializeField] Image chevronLeft;
        [SerializeField] float expandedWidth = 380f, collapsedWidth = 48f;

        public int Current { get; private set; }
        public bool Collapsed { get; private set; }
        public event Action<int> TabChanged;

        void Awake()
        {
            Current = Mathf.Clamp(PlayerPrefs.GetInt(KeyTab, 0), 0, pages.Length - 1);
            Collapsed = PlayerPrefs.GetInt(KeyCollapsed, 0) != 0;
            for (int i = 0; i < tabButtons.Length; i++)
            {
                int k = i;
                tabButtons[i].onClick.AddListener(() => ShowTab(k));
                TooltipTrigger.Attach(tabButtons[i].gameObject, TabTips[i]);
            }
            chevronButton.onClick.AddListener(Toggle);
            TooltipTrigger.Attach(chevronButton.gameObject, "Свернуть / развернуть панель (Tab)");
            Apply();
        }

        /// Показать вкладку (0 Параметры, 1 Статистика, 2 Инспектор); свёрнутая панель разворачивается.
        public void ShowTab(int index)
        {
            if (index < 0 || index >= pages.Length) return;
            Current = index; Collapsed = false;
            PlayerPrefs.SetInt(KeyTab, Current); PlayerPrefs.SetInt(KeyCollapsed, 0);
            Apply();
            if (TabChanged != null) TabChanged(Current);
        }

        public void Toggle()
        {
            Collapsed = !Collapsed;
            PlayerPrefs.SetInt(KeyCollapsed, Collapsed ? 1 : 0);
            Apply();
        }

        void Apply()
        {
            float w = Collapsed ? collapsedWidth : expandedWidth;
            panelLayout.preferredWidth = w; panelLayout.minWidth = w;
            content.SetActive(!Collapsed);
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == Current);
            for (int i = 0; i < tabImages.Length; i++)
            {
                bool on = i == Current;
                tabImages[i].color = on ? UiTheme.Accent : UiTheme.Button;
                if (i < tabImagesIcons.Length) tabImagesIcons[i].color = on ? UiTheme.Panel : UiTheme.Text;
            }
            chevronRight.gameObject.SetActive(!Collapsed);
            chevronLeft.gameObject.SetActive(Collapsed);
        }
    }
}