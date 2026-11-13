using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.12: уведомление над статус-строкой. Обычное висит 3 секунды, ошибка в красной рамке и гаснет по клику.
    /// Скрипт стоит на всегда активном контейнере, панель (panel) его дочерний объект.
    [DefaultExecutionOrder(-100)]
    public sealed class Toaster : MonoBehaviour
    {
        [SerializeField] GameObject panel;
        [SerializeField] Image background;
        [SerializeField] TMP_Text label;
        [SerializeField] Button dismiss;
        [SerializeField] Image notificationImage;
        [SerializeField] Image errorImage;

        float hideAt = float.MaxValue;

        void Awake()
        {
            panel.SetActive(false);
            dismiss.onClick.AddListener(Hide);
        }

        public void Info(string message) { Show(message, false); }
        public void Error(string message) { Show(message, true); }

        void Show(string message, bool error)
        {
            label.SetText(message);
            label.color = error ? UiTheme.Error : UiTheme.Accent;
            background.color = error ? UiTheme.ErrorBg : UiTheme.Button;
            notificationImage.gameObject.SetActive(!error);
            errorImage.gameObject.SetActive(error);
            notificationImage.color = error ? UiTheme.Error : UiTheme.Accent;
            errorImage.color = error ? UiTheme.Error : UiTheme.Accent;
            panel.SetActive(true);
            hideAt = error ? float.MaxValue : Time.unscaledTime + 3f;
        }

        void Update() { if (Time.unscaledTime >= hideAt) Hide(); }

        void Hide() { panel.SetActive(false); hideAt = float.MaxValue; }
    }
}