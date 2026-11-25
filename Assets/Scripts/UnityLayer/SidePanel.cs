using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §23.2: правая панель. Слева вертикальная полоса вкладок 48 px (остаётся при сворачивании),
    /// справа страницы вкладок (контент). Ширина панели меняется через LayoutElement: 380 / 48.
    /// Активная вкладка и состояние сворачивания запоминаются в PlayerPrefs.
    /// Клик по уже активной вкладке сворачивает панель; при сворачивании подсветка вкладок сбрасывается.
    public sealed class SidePanel : MonoBehaviour
    {
        const string KeyTab = "dt.tab", KeyCollapsed = "dt.collapsed";
        static readonly string[] TabTips = { "Параметры (1)", "Статистика (2)", "Инспектор (3)", "Режимы просмотра (4)", "Производительность (5)"};

        [SerializeField] LayoutElement panelLayout;
        [SerializeField] GameObject content;             // контейнер страниц; скрывается при сворачивании
        [SerializeField] GameObject[] pages;             // страницы: Параметры, Статистика, Инспектор, Режимы просмотра, Производительность
        [SerializeField] Button[] tabButtons;            // кнопки полосы вкладок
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
                tabButtons[i].onClick.AddListener(() => OnTabClicked(k));
                TooltipTrigger.Attach(tabButtons[i].gameObject, TabTips[i]);
            }
            chevronButton.onClick.AddListener(Toggle);
            TooltipTrigger.Attach(chevronButton.gameObject, "Свернуть / развернуть панель (Tab)");
            Apply();
        }

        /// Клик по вкладке: активная при развёрнутой панели сворачивает её, иначе вкладка выбирается (свёрнутая панель разворачивается).
        void OnTabClicked(int k)
        {
            if (!Collapsed && Current == k) Toggle();
            else ShowTab(k);
        }

        /// Показать вкладку (0 Параметры, 1 Статистика, 2 Инспектор, 3 Режимы просмотра); свёрнутая панель разворачивается.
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
                bool on = !Collapsed && i == Current;           // свёрнутая панель: ни одна вкладка не подсвечена
                tabImages[i].color = on ? UiTheme.Accent : UiTheme.Button;
                if (i < tabImagesIcons.Length) tabImagesIcons[i].color = on ? UiTheme.Panel : UiTheme.Text;
            }
            chevronRight.gameObject.SetActive(!Collapsed);
            chevronLeft.gameObject.SetActive(Collapsed);
        }
    }
}