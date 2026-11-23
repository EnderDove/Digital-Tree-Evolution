using System.Collections;
using DigitalTrees.SimNative;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DigitalTrees.View
{
    /// §15.10: диалог «Сохранить геном в SavedGenoms…». Поле имени, предпросмотр файла, кнопки «Сохранить» и «Отмена».
    /// Занятое имя не перезаписывается: диалог показывает итоговое имя с суффиксом -2, -3.
    public sealed class SaveGenomeDialog : DialogBase
    {
        [SerializeField] Toaster toaster;
        [SerializeField] TMP_InputField nameInput;
        [SerializeField] Image nameBg;
        [SerializeField] TMP_Text pathText, statusText, previewText;
        [SerializeField] Button saveButton, cancelButton, openFolderButton;

        Genome genome;
        GenomeIO.Source source;

        protected override void Awake()
        {
            base.Awake();
            previewText.richText = false;                     // JSON показывается как есть
            nameInput.characterLimit = GenomeIO.MaxName;
            nameInput.onValueChanged.AddListener(s => Validate());
            saveButton.onClick.AddListener(Save);
            cancelButton.onClick.AddListener(Close);
            openFolderButton.onClick.AddListener(GenomeIO.OpenFolder);
            TooltipTrigger.Attach(openFolderButton.gameObject, "Открыть папку SavedGenoms в проводнике");
        }

        public void Open(Genome g, GenomeIO.Source src)
        {
            genome = g; source = src;
            string def = src != null && src.treeId >= 0 ? "tree-" + src.treeId : "genome";
            nameInput.SetTextWithoutNotify(def);
            Show();
            Validate();
            StartCoroutine(FocusNext());
        }

        public override void Confirm() { if (saveButton.interactable) Save(); }

        protected override void OnClosed() { genome = null; source = null; }

        /// Фокус в следующем кадре: клавиша S, открывшая диалог, не попадёт в поле.
        IEnumerator FocusNext()
        {
            yield return null;
            if (IsOpen) nameInput.ActivateInputField();
        }

        void Status(string s, Color32 c) { statusText.color = c; statusText.SetText(s); }

        void Validate()
        {
            if (genome == null) return;
            string n = nameInput.text;
            bool ok = GenomeIO.ValidName(n);
            nameBg.color = ok ? UiTheme.Button : UiTheme.ErrorBg;
            saveButton.interactable = ok;
            if (!ok)
            {
                Status("Имя: латиница, цифры, - и _, от 1 до 64 символов", UiTheme.Error);
                pathText.SetText(GenomeIO.Dir);
                previewText.SetText(GenomeIO.ToJson("?", genome, source));
                return;
            }
            string final = GenomeIO.UniqueName(n);
            if (final != n) Status("Имя занято: файл будет записан как " + final + ".json", UiTheme.Warn);
            else Status("Имя свободно", UiTheme.TextDim);
            pathText.SetText(GenomeIO.PathOf(final));
            previewText.SetText(GenomeIO.ToJson(final, genome, source));
        }

        void Save()
        {
            if (genome == null) return;
            string saved, err;
            if (!GenomeIO.Save(nameInput.text, genome, source, out saved, out err))
            {
                Status(err, UiTheme.Error);
                toaster.Error(err);
                return;
            }
            Close();
            toaster.Info("Геном сохранён: " + saved + ".json");
        }
    }
}