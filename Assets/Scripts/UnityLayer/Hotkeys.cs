using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace DigitalTrees.View
{
    /// §15.11: горячие клавиши (старый Input, KeyCode). Пока фокус в поле ввода, срабатывают только Esc, Tab, Enter и F11.
    /// Фокус запоминается в конце предыдущего кадра: TMP_InputField снимает его по Enter и Esc раньше нашего Update.
    /// В Start отключаются навигационные события EventSystem: иначе Space и Enter «нажимали» бы последнюю кликнутую кнопку.
    public sealed class Hotkeys : MonoBehaviour
    {
        [SerializeField] SimRunner runner;
        [SerializeField] SidePanel sidePanel;
        [SerializeField] MapCamera mapCamera;
        [SerializeField] InspectorTab inspector;
        [SerializeField] RestartDialog restartDialog;
        [SerializeField] HelpDialog helpDialog;
        [SerializeField] ExitDialog exitDialog;

        GameObject typing;       // объект сфокусированного поля ввода на конец прошлого кадра или null

        void Start()
        {
            if (EventSystem.current != null) EventSystem.current.sendNavigationEvents = false;
        }

        void LateUpdate()
        {
            var es = EventSystem.current;
            GameObject sel = es != null ? es.currentSelectedGameObject : null;
            TMP_InputField f = sel != null ? sel.GetComponent<TMP_InputField>() : null;
            typing = f != null && f.isFocused ? sel : null;
        }

        void Update()
        {
            DialogBase dlg = DialogBase.Current;
            bool inDialog = typing != null && dlg != null && typing.transform.IsChildOf(dlg.transform);

            // Esc: диалог → инспектор → диалог выхода (одна цепочка else-if: за кадр срабатывает ровно одно действие).
            // Esc в поле вне диалога только отменяет ввод (это делает TMP); открыть выход можно следующим Esc.
            if (Input.GetKeyDown(KeyCode.Escape) && (typing == null || inDialog))
            {
                if (DialogBase.CloseCurrent()) { }
                else if (inspector.IsOpen) inspector.Close();
                else exitDialog.Open();
            }
            if (Input.GetKeyDown(KeyCode.Tab)) sidePanel.Toggle();
            if (Input.GetKeyDown(KeyCode.F11)) WindowMode.Toggle();      // исключение из §15.11: работает и при вводе в поле
            bool enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
            // dlg взят до Esc: диалог, только что открытый или закрытый этим кадром, Enter не получит (IsOpen).
            if (enter && dlg != null && dlg.IsOpen && (typing == null || inDialog)) dlg.Confirm();

            if (typing != null) return;                         // §15.11: при вводе остальное не срабатывает

            if (Input.GetKeyDown(KeyCode.Space)) runner.TogglePause();
            if (Input.GetKeyDown(KeyCode.Period) || Input.GetKeyDown(KeyCode.KeypadPeriod) || Input.GetKeyDown(KeyCode.N))
                runner.StepOnce();                              // только на паузе: проверка внутри StepOnce

            if (Input.GetKeyDown(KeyCode.R))
            {
                bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                restartDialog.Open(shift);                      // R: с тем же зерном, Shift+R: с новым
            }

            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) sidePanel.ShowTab(0);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) sidePanel.ShowTab(1);
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) sidePanel.ShowTab(2);
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) sidePanel.ShowTab(3);
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) sidePanel.ShowTab(4);

            if (Input.GetKeyDown(KeyCode.KeypadPlus) || Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.Equals))
                mapCamera.ZoomStep(1);
            if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus)) mapCamera.ZoomStep(-1);
            if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0)) mapCamera.Fit();

            if (Input.GetKeyDown(KeyCode.S)) inspector.SaveCurrent();   // без выбранного генома покажет уведомление об ошибке

            if (Input.GetKeyDown(KeyCode.F1)) helpDialog.Toggle();
            else if (Input.anyKeyDown && Input.inputString.IndexOf('?') >= 0) helpDialog.Toggle();   // строка читается только в кадр нажатия
        }
    }
}