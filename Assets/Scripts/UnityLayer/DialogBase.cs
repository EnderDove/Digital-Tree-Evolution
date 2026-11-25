using UnityEngine;

namespace DigitalTrees.View
{
    /// §15.10, §15.12: база для диалогов. Скрипт стоит на ВСЕГДА активном контейнере,
    /// window это его дочерний объект, который включается и выключается.
    /// Диалоги не блокируют симуляцию. Открыт максимум один: Show() закрывает предыдущий.
    public abstract class DialogBase : MonoBehaviour
    {
        static DialogBase current;

        [SerializeField] protected GameObject window;

        public static DialogBase Current { get { return current; } }
        public bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { current = null; }

        protected virtual void Awake()
        {
            // Перетаскивание за Title: компонент добавляется сам (имя дочернего объекта окна должно быть ровно «Title»).
            Transform title = window.transform.Find("Title");
            if (title == null) Debug.LogWarning(name + ": у Window нет дочернего объекта «Title», окно не перетаскивается");
            else if (title.GetComponent<DialogDragHandle>() == null) title.gameObject.AddComponent<DialogDragHandle>();
            window.SetActive(false);
        }

        /// Вызывается после закрытия: освободить ссылки на данные.
        protected virtual void OnClosed() { }

        /// Enter в открытом диалоге (§15.11): основное действие диалога.
        public virtual void Confirm() { }

        public virtual void HandleEscape() { Close(); }

        void OnDisable() { if (IsOpen) Close(); }

        protected void Show()
        {
            if (current != null && current != this) current.Close();
            current = this;
            IsOpen = true;
            window.SetActive(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (current == this) current = null;
            if (window != null) window.SetActive(false);
            OnClosed();
        }

        /// Esc: закрыть открытый диалог. false, если диалогов нет.
        public static bool CloseCurrent()
        {
            if (current == null) return false;
            current.Close();
            return true;
        }
    }
}