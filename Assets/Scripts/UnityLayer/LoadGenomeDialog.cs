using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using DigitalTrees.Sim;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.10: диалог «Загрузить геном…». Список .json из SavedGenoms (по имени), поиск, предпросмотр таблицы 16×8.
    /// Список читается в Task (путь берётся на главном потоке), пока идёт чтение, виден статус «читаю SavedGenoms…».
    /// Содержимое файла разбирается при выборе: ошибка показывается красной строкой, файл не выбирается.
    /// Клавиатура: ↑/↓ меняют выбор, Enter выбирает первый найденный файл, следующий Enter подтверждает.
    public sealed class LoadGenomeDialog : DialogBase
    {
        sealed class Item { public Button B; public Image Bg; public TMP_Text L; }

        [SerializeField] Toaster toaster;
        [SerializeField] TMP_InputField searchInput;
        [SerializeField] ScrollRect listScroll;           // необязательно: прокрутка к выбранному при ↑/↓
        [SerializeField] RectTransform listContent;       // Content этого ScrollRect (VerticalLayoutGroup)
        [SerializeField] Button itemPrefab;               // префаб-ассет: Button + Image + дочерний TMP_Text
        [SerializeField] TMP_Text pathText, statusText, errorText;
        [SerializeField] GenomeTableView preview;
        [SerializeField] Button selectButton, cancelButton, openFolderButton;
        [SerializeField] Button deleteButton;             // кнопка с иконкой корзины, справа от «Выбрать»
        [SerializeField] GameObject confirmPanel;         // оверлей подтверждения внутри Window
        [SerializeField] TMP_Text confirmText;
        [SerializeField] Button confirmYesButton, confirmNoButton;

        readonly List<Item> pool = new List<Item>();
        readonly List<string> shown = new List<string>();
        List<string> all;
        Task<List<string>> task;
        Action<Genome, string> callback;
        string selected, failed;
        Genome selGenome;
        string deleting;                                  // файл, ожидающий подтверждения удаления

        protected override void Awake()
        {
            base.Awake();
            errorText.richText = false;
            errorText.color = UiTheme.Error;
            searchInput.onValueChanged.AddListener(s => RebuildList());
            selectButton.onClick.AddListener(Accept);
            cancelButton.onClick.AddListener(Close);
            openFolderButton.onClick.AddListener(GenomeIO.OpenFolder);
            TooltipTrigger.Attach(openFolderButton.gameObject, "Открыть папку SavedGenoms в проводнике");
            confirmText.richText = false;
            deleteButton.onClick.AddListener(AskDelete);
            confirmYesButton.onClick.AddListener(DoDelete);
            confirmNoButton.onClick.AddListener(CancelDelete);
            confirmPanel.SetActive(false);
            deleteButton.interactable = false;
            TooltipTrigger.Attach(deleteButton.gameObject, "Удалить выбранный геном (файл .json). Потребуется подтверждение");
        }

        /// onPicked(геном, имя файла) вызывается после «Выбрать».
        public void Open(Action<Genome, string> onPicked)
        {
            callback = onPicked;
            CancelDelete();
            ClearSelection();
            all = null; failed = null;
            searchInput.SetTextWithoutNotify("");
            errorText.SetText("");
            string dir = GenomeIO.Dir;                         // Application.persistentDataPath только на главном потоке
            pathText.SetText(dir);
            task = Task.Run(() => ReadNames(dir));
            Show();
            RebuildList();
            StartCoroutine(FocusNext());
        }

        static List<string> ReadNames(string dir)
        {
            var r = new List<string>();
            if (!Directory.Exists(dir)) return r;
            foreach (string p in Directory.GetFiles(dir, "*.json")) r.Add(Path.GetFileNameWithoutExtension(p));
            r.Sort(StringComparer.OrdinalIgnoreCase);
            return r;
        }

        IEnumerator FocusNext()
        {
            yield return null;
            if (IsOpen) searchInput.ActivateInputField();
        }

        protected override void OnClosed()
        {
            CancelDelete();
            callback = null; selGenome = null; selected = null;
            preview.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsOpen) return;
            if (task != null && task.IsCompleted)
            {
                var t = task; task = null;
                if (t.IsFaulted)
                {
                    all = new List<string>();
                    errorText.SetText("Не удалось прочитать SavedGenoms: " + t.Exception.GetBaseException().Message);
                }
                else all = t.Result;
                RebuildList();
            }
            if (deleting != null) return;                  // пока открыто подтверждение, список не двигаем
            if (Input.GetKeyDown(KeyCode.DownArrow)) Move(1);
            else if (Input.GetKeyDown(KeyCode.UpArrow)) Move(-1);
        }

        public override void Confirm()
        {
            if (deleting != null) { DoDelete(); return; }
            if (selGenome != null) Accept();
            else if (shown.Count > 0) Select(shown[0]);
        }

        public override void HandleEscape()
        {
            if (deleting != null) CancelDelete(); else Close();
        }

        // ---------- список ----------

        Item NewItem()
        {
            Button b = Instantiate(itemPrefab, listContent, false);
            var it = new Item { B = b, Bg = b.GetComponent<Image>(), L = b.GetComponentInChildren<TMP_Text>(true) };
            int slot = pool.Count;
            b.onClick.AddListener(() => Pick(slot));
            pool.Add(it);
            return it;
        }

        void RebuildList()
        {
            string q = searchInput.text.Trim();
            shown.Clear();
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                    if (q.Length == 0 || all[i].IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) shown.Add(all[i]);
            if (selected != null && !shown.Contains(selected)) ClearSelection();

            for (int i = 0; i < shown.Count; i++)
            {
                Item it = i < pool.Count ? pool[i] : NewItem();
                it.B.gameObject.SetActive(true);
                it.L.SetText(shown[i]);
            }
            for (int i = shown.Count; i < pool.Count; i++) pool[i].B.gameObject.SetActive(false);
            Paint();

            if (all == null) statusText.SetText("читаю SavedGenoms…");
            else if (all.Count == 0) statusText.SetText("в SavedGenoms пока нет файлов .json");
            else if (shown.Count == 0) statusText.SetText("ничего не найдено");
            else statusText.SetText("файлов: " + shown.Count + (shown.Count != all.Count ? " из " + all.Count : ""));
        }

        void Paint()
        {
            for (int i = 0; i < shown.Count; i++)
            {
                Item it = pool[i];
                bool sel = shown[i] == selected;
                it.Bg.color = sel ? UiTheme.Accent : UiTheme.Button;
                it.L.color = sel ? UiTheme.Panel : shown[i] == failed ? UiTheme.Error : UiTheme.Text;
            }
            deleteButton.interactable = Target != null;
        }

        // ---------- удаление ----------

        /// Что удаляет корзина: выбранный файл, а если выбора нет, то видимый файл с ошибкой разбора.
        string Target { get { return selected != null ? selected : (failed != null && shown.Contains(failed) ? failed : null); } }

        void AskDelete()
        {
            string n = Target;
            if (n == null) return;
            deleting = n;
            confirmText.SetText("Удалить файл «" + n + ".json»?\nЭто действие нельзя отменить.");
            confirmPanel.SetActive(true);
        }

        void CancelDelete()
        {
            deleting = null;
            confirmPanel.SetActive(false);
        }

        void DoDelete()
        {
            string n = deleting;
            CancelDelete();
            if (n == null) return;
            string err;
            if (!GenomeIO.Delete(n, out err)) { toaster.Error(err); return; }
            if (all != null) all.Remove(n);
            if (selected == n) ClearSelection();
            if (failed == n) { failed = null; errorText.SetText(""); }
            RebuildList();
            toaster.Info("Геном удалён: " + n);
        }

        // ---------- выбор ----------

        void Pick(int slot) { if (slot < shown.Count) Select(shown[slot]); }

        void Move(int d)
        {
            if (shown.Count == 0) return;
            int i = selected != null ? shown.IndexOf(selected) : failed != null ? shown.IndexOf(failed) : -1;
            i = Mathf.Clamp(i + d, 0, shown.Count - 1);
            Select(shown[i]);
            if (listScroll != null && shown.Count > 1) listScroll.verticalNormalizedPosition = 1f - (float)i / (shown.Count - 1);
        }

        void ClearSelection()
        {
            selected = null; selGenome = null;
            selectButton.interactable = false;
            preview.gameObject.SetActive(false);
        }

        /// Разбор файла: при ошибке файл не выбирается, красная строка под списком, элемент списка красный.
        void Select(string name)
        {
            Genome g; GenomeIO.GenomeFile meta; string err;
            if (GenomeIO.TryLoad(name, out g, out meta, out err))
            {
                selected = name; selGenome = g; failed = null;
                errorText.SetText("");
                preview.gameObject.SetActive(true);
                preview.Show(g, -1, false);
                selectButton.interactable = true;
            }
            else
            {
                failed = name;
                ClearSelection();
                errorText.SetText(name + ".json: " + err);
            }
            Paint();
        }

        void Accept()
        {
            if (selGenome == null) return;
            var cb = callback; Genome g = selGenome; string n = selected;
            Close();
            if (cb != null) cb(g, n);
            toaster.Info("Геном загружен: " + n);
        }
    }
}