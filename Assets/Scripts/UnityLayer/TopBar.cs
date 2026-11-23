using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using DigitalTrees.SimNative;

namespace DigitalTrees.View
{
    /// §15.3: верхняя панель. Обработчики подписываются из кода (в инспекторе On Click не заполнять).
    public sealed class TopBar : MonoBehaviour
    {
        const float TickUiPeriod = 1f / 30f, FpsUiPeriod = 0.25f;

        [SerializeField] SimRunner runner;
         [SerializeField] RestartDialog restartDialog;
        [SerializeField] ExitDialog exitDialog;
        [SerializeField] Button restartNewButton, restartSameButton, stepButton, playButton, reseedButton;
        [SerializeField] LoadGenomeDialog loadGenomeDialog;
        [SerializeField] Button fullscreenButton, exitButton;
        [SerializeField] Image playImage;                       // Image кнопки Play: подсветка акцентом в режиме «идёт»
        [SerializeField] Image playImagePause;
        [SerializeField] Image playImagePlay;
        [SerializeField] TMP_Text tickText, fpsText;
        [SerializeField] Slider speedSlider;                    // логарифмическая шкала: значение = log10(TicksPerFrame), 0…4
        [SerializeField] TMP_InputField speedInput;

        readonly StringBuilder sb = new StringBuilder(32);
        float tickTimer, fpsTimer;
        long lastTick = -1;
        int lastPaused = -1;
        bool fromSlider;

        void Awake()
        {
            restartNewButton.onClick.AddListener(() => restartDialog.Open(true));
            restartSameButton.onClick.AddListener(() => restartDialog.Open(false));
            reseedButton.onClick.AddListener(() => loadGenomeDialog.Open(OnReseedPicked));
            stepButton.onClick.AddListener(runner.StepOnce);
            playButton.onClick.AddListener(runner.TogglePause);
            fullscreenButton.onClick.AddListener(() => WindowMode.Toggle());
            exitButton.onClick.AddListener(exitDialog.Open);

            speedSlider.minValue = 0f; speedSlider.maxValue = 4f; speedSlider.wholeNumbers = false;
            speedSlider.onValueChanged.AddListener(OnSlider);
            speedInput.contentType = TMP_InputField.ContentType.IntegerNumber;
            speedInput.onEndEdit.AddListener(OnInput);

            TooltipTrigger.Attach(restartNewButton.gameObject, "Перезапуск с новым зерном (Shift+R)");
            TooltipTrigger.Attach(restartSameButton.gameObject, "Перезапуск с тем же зерном (R)");
            TooltipTrigger.Attach(reseedButton.gameObject, "Засеять мир геномом из файла: случайные позиции, энергия InitialSeedEnergyMin…Max, Seed мутируют с вероятностью MutationChance");
            TooltipTrigger.Attach(stepButton.gameObject, "Один тик, только на паузе (. или N)");
            TooltipTrigger.Attach(playButton.gameObject, "Пауза / продолжить (Space)");
            TooltipTrigger.Attach(fullscreenButton.gameObject, WindowMode.Hint);
            TooltipTrigger.Attach(exitButton.gameObject, "Выход (Esc)");
            TooltipTrigger.Attach(speedSlider.gameObject, "Тиков за кадр (TicksPerFrame), 1–10 000; раздел 14.7");
            TooltipTrigger.Attach(speedInput.gameObject, "Тиков за кадр, точное значение; раздел 14.7");
        }

        void OnEnable() { runner.ParamsChanged += RefreshSpeed; }
        void OnDisable() { runner.ParamsChanged -= RefreshSpeed; }
        void Start() { RefreshSpeed(); }

        void OnSlider(float v)
        {
            fromSlider = true;
            runner.SetTicksPerFrame(Mathf.RoundToInt(Mathf.Pow(10f, v)));
            fromSlider = false;
        }

        void OnReseedPicked(Genome g, string name) { runner.Reseed(g, name); }

        void OnInput(string s)
        {
            int v;
            if (int.TryParse(s, out v)) runner.SetTicksPerFrame(v);
            else RefreshSpeed();                                  // невалидное значение не применяется
        }

        void RefreshSpeed()
        {
            int t = runner.Edit.TicksPerFrame;
            if (!fromSlider) speedSlider.SetValueWithoutNotify(Mathf.Log10(t));
            speedInput.SetTextWithoutNotify(t.ToString());
        }

        void Update()
        {
            var sim = runner.Sim;
            if (sim == null) return;
            float dt = Time.unscaledDeltaTime;

            tickTimer += dt;
            if (tickTimer >= TickUiPeriod)                        // не чаще 30 раз в секунду
            {
                tickTimer = 0f;
                long t = runner.Tick;
                if (t != lastTick)
                {
                    lastTick = t;
                    sb.Clear().Append("тик ");
                    NumFmt.Group(sb, t);
                    tickText.SetText(sb);
                }
            }

            fpsTimer += dt;
            if (fpsTimer >= FpsUiPeriod)
            {
                fpsTimer = 0f;
                float fps = runner.Fps;
                fpsText.SetText("FPS {0:0}", fps);
                fpsText.color = fps < 15f ? UiTheme.Error : fps < 30f ? UiTheme.Warn : UiTheme.TextDim;
            }

            int paused = runner.Paused ? 1 : 0;
            if (paused != lastPaused)
            {
                lastPaused = paused;
                if (paused == 1)
                {
                    playImagePause.gameObject.SetActive(true);
                    playImagePlay.gameObject.SetActive(false);
                }
                else
                {
                    playImagePause.gameObject.SetActive(false);
                    playImagePlay.gameObject.SetActive(true);
                }
                stepButton.interactable = paused == 1;            // недоступен, пока симуляция идёт
                playImage.color = paused == 1 ? UiTheme.Button : UiTheme.Accent;
            }
        }
    }
}