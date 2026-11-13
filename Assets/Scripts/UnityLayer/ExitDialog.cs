using UnityEngine;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace DigitalTrees.View
{
    /// Диалог выхода (§15.11). Enter (Hotkeys → Confirm) выходит. Esc здесь НЕ читается:
    /// его целиком обрабатывает Hotkeys (закрыть диалог / инспектор / открыть этот диалог), иначе Esc сработал бы дважды.
    public sealed class ExitDialog : DialogBase
    {
        [SerializeField] Button quitButton, cancelButton;

        protected override void Awake()
        {
            base.Awake();
            quitButton.onClick.AddListener(Quit);
            cancelButton.onClick.AddListener(Close);
            TooltipTrigger.Attach(quitButton.gameObject, "Закрыть приложение (Enter)");
            TooltipTrigger.Attach(cancelButton.gameObject, "Вернуться к симуляции (Esc)");
        }

        public void Open() { Show(); }

        public override void Confirm() { if (IsOpen) Quit(); }

        static void Quit()
        {
#if UNITY_EDITOR
            EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}