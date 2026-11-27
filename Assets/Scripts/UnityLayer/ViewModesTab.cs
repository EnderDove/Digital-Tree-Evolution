using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// Вкладка «Режимы просмотра» (на странице PageViewModes). Кнопки режимов строятся из префаба: 12 кнопок только с иконками
    /// (название в тултипе, описание в шапке страницы). Одновременно включён один режим; вернуться к обычному виду
    /// можно кнопкой внизу, можно повторным нажатием. Обработчики подписываются из кода.
    public sealed class ViewModesTab : MonoBehaviour
    {
        [SerializeField] MapRenderer map;
        [SerializeField] RectTransform contentRoot;      // Content у ScrollRect (GridLayoutGroup)
        [SerializeField] Button buttonPrefab;            // префаб-ассет: Button + Image, дочерний Image «Icon»
        [SerializeField] Sprite[] icons = new Sprite[ViewModeInfo.Count - 1];   // порядок = enum ViewMode без Normal
        [SerializeField] Sprite normalIcon;              // иконка обычного вида (для шапки)
        [SerializeField] Image headerIcon;
        [SerializeField] TMP_Text headerTitle, headerDescription;
        [SerializeField] Button normalButton;            // «Обычный вид» внизу панели
        [SerializeField] Image normalButtonImage;

        Image[] bgs, ics;

        void Awake()
        {
            int n = ViewModeInfo.Count - 1;
            bgs = new Image[n]; ics = new Image[n];
            for (int i = 0; i < n; i++)
            {
                var mode = (ViewMode)(i + 1);
                Button b = Instantiate(buttonPrefab, contentRoot, false);
                b.name = "Mode_" + mode;
                bgs[i] = b.GetComponent<Image>();
                Transform ic = b.transform.Find("Icon");
                if (ic == null) { Debug.LogError("ModeButton: нет дочернего объекта «Icon»"); continue; }
                ics[i] = ic.GetComponent<Image>();
                if (i < icons.Length && icons[i] != null) ics[i].sprite = icons[i];
                ics[i].enabled = ics[i].sprite != null;
                b.onClick.AddListener(() => map.SetMode(map.Mode == mode ? ViewMode.Normal : mode));
                TooltipTrigger.Attach(b.gameObject, ViewModeInfo.Title(mode));
            }
            normalButton.onClick.AddListener(() => map.SetMode(ViewMode.Normal));
            TooltipTrigger.Attach(normalButton.gameObject, "Вернуться к обычному виду");
        }

        void OnEnable() { map.ModeChanged += Refresh; Refresh(); }
        void OnDisable() { map.ModeChanged -= Refresh; }

        void Refresh()
        {
            ViewMode m = map.Mode;
            Sprite icon = m == ViewMode.Normal ? normalIcon : ((int)m - 1 < icons.Length ? icons[(int)m - 1] : null);
            headerIcon.sprite = icon; headerIcon.enabled = icon != null;
            headerTitle.SetText(ViewModeInfo.Title(m));
            headerDescription.SetText(ViewModeInfo.Description(m, map.DeathWindow));
            for (int i = 0; i < bgs.Length; i++)
            {
                bool on = (int)m == i + 1;
                bgs[i].color = on ? UiTheme.Accent : UiTheme.Button;
                if (ics[i] != null) ics[i].color = on ? UiTheme.Panel : UiTheme.Text;
            }
            normalButtonImage.color = m == ViewMode.Normal ? UiTheme.Accent : UiTheme.Panel;
        }
    }
}