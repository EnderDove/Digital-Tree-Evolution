using System;
using System.Diagnostics;
using System.IO;
using DigitalTrees.Sim;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;

namespace DigitalTrees.View
{
    /// Владелец симуляции: тики отделены от кадров (§14.7), перезапуск, параметры, статистика.
    /// Всё, что меняет мир, вызывается из главного потока между тиками.
    [DefaultExecutionOrder(-50)]
    public sealed class SimRunner : MonoBehaviour
    {
        [SerializeField] MapRenderer map;
        [SerializeField] Toaster toaster;
        /// Предохранитель: цикл тиков в кадре прерывается по времени (иначе 10 000 тиков/кадр вешают UI, §15.13).
        [SerializeField, Range(2f, 100f)] float frameBudgetMs = 12f;
        [SerializeField] int targetFps = 60;
        [SerializeField] bool runSelfTest = true;

        /// Редактируемая копия параметров (то, что видит вкладка «Параметры»).
        public SimParams Edit { get; private set; }
        public Simulation Sim { get; private set; }
        public readonly SimStats Stats = new SimStats();
        public bool Paused { get; private set; }
        public float Fps { get; private set; }
        public float TicksPerSecond { get; private set; }
        public float SecondsSinceExtinction { get { return Time.unscaledTime - lastExtinctionTime; } }
        public static string ParamsPath { get { return Path.Combine(Application.persistentDataPath, "params.json"); } }

        /// Профилирование фаз (§15.6): включает вкладка «Статистика», пока открыта.
        public bool Profile
        {
            get { return profile; }
            set { profile = value; if (Sim != null) Sim.Profile = value; }
        }

        public event Action Restarted, ParamsChanged, StatsUpdated;

        bool profile, renderNow;
        float meterTime, statsTimer, lastExtinctionTime = -100f;
        int meterFrames, meterTicks, frame;
        long lastExtinctions;

        void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFps;
            Edit = new SimParams();
            LoadParams();
            try { Build(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Edit = new SimParams();
                Build();
                toaster.Error("Параметры из params.json некорректны, сброшены к умолчанию");
            }
        }

        void Start()
        {
            if (!runSelfTest) return;
            string report;
            bool ok = SelfTest.Run(Mathf.PerlinNoise, out report);
            if (ok) Debug.Log(report);
            else { Debug.LogError(report); toaster.Error("SelfTest: есть провалы, подробности в Console"); }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            meterTime += dt; meterFrames++;
            if (meterTime >= 0.5f)
            {
                Fps = meterFrames / meterTime; TicksPerSecond = meterTicks / meterTime;
                meterTime = 0f; meterFrames = 0; meterTicks = 0;
            }

            var sim = Sim; var p = sim.P;
            if (!Paused)
            {
                long budget = (long)(frameBudgetMs * Stopwatch.Frequency / 1000.0);
                long t0 = Stopwatch.GetTimestamp();
                int n = Math.Max(1, p.TicksPerFrame);
                for (int i = 0; i < n; i++)
                {
                    sim.Step(); meterTicks++;
                    if (Stopwatch.GetTimestamp() - t0 >= budget) break;
                }
                frame++;
                if (frame % Math.Max(1, p.RenderEveryNFrames) == 0) renderNow = true;
            }

            if (sim.Extinctions != lastExtinctions)
            {
                lastExtinctions = sim.Extinctions; lastExtinctionTime = Time.unscaledTime;
                toaster.Info("Вымирание — посев заново");
            }

            statsTimer += dt;
            if (statsTimer >= 0.25f)
            {
                statsTimer = 0f;
                Stats.Update(sim);
                if (StatsUpdated != null) StatsUpdated();
            }

            if (renderNow || map.Dirty) { map.Render(sim); renderNow = false; }
        }

        // ---------- управление ----------

        public void TogglePause() { Paused = !Paused; }
        public void SetPaused(bool paused) { Paused = paused; }
        public void RequestRender() { renderNow = true; }

        /// §15.3: ровно один тик, только на паузе.
        public void StepOnce()
        {
            if (!Paused) return;
            Sim.Step();
            renderNow = true;
            Stats.Update(Sim);
            if (StatsUpdated != null) StatsUpdated();
        }

        public void SetTicksPerFrame(int v)
        {
            Edit.TicksPerFrame = Mathf.Clamp(v, 1, 10000);
            ApplyLive();
        }

        /// Скопировать поля Л из Edit в активные параметры (§13, §15.13): применится на следующем тике.
        public void ApplyLive()
        {
            Sim.ApplyLive(Edit);
            NotifyParamsChanged();
        }

        /// Правка поля П или внешнее изменение Edit: только обновить подписчиков.
        public void NotifyParamsChanged()
        {
            if (map != null) map.InvalidateBackgrounds();       // фоны режимов зависят от LightMax, LevelStep, воды
            if (ParamsChanged != null) ParamsChanged();
        }

        /// §15.3, §15.12. newSeed: перегенерировать TerrainSeed и RngSeed. saveParams: записать Edit в params.json.
        /// Камера не трогается (§15.1): MapCamera сбрасывает вид только при смене размера карты.
        public void Restart(bool newSeed, bool saveParams)
        {
            if (newSeed)
            {
                Edit.TerrainSeed = Random.Range(1, int.MaxValue);
                Edit.RngSeed = Random.Range(1, int.MaxValue);
            }
            if (saveParams) SaveParams();
            try { Build(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                toaster.Error("Перезапуск не удался: " + e.Message);
                return;
            }
            if (Restarted != null) Restarted();
            NotifyParamsChanged();
            toaster.Info(newSeed ? "Перезапуск с новым зерном" : "Перезапуск с тем же зерном");
        }

        /// §15.7: создать Seed (lifeLeft случайный, §11.1). false, если клетка занята: сообщение показывается.
        public bool CreateSeed(int x, int y, int energy, Genome g)
        {
            bool ok = Sim.TryCreateSeed(x, y, energy, g);
            if (ok) { toaster.Info("Создан Seed"); renderNow = true; }
            else toaster.Error("Клетка занята: Seed не создан");
            return ok;
        }

        /// §17.2: засев мира геномом из файла (Simulation.Reseed): случайные столбцы, энергия из InitialSeedEnergyMin…Max,
        /// мутация с вероятностью MutationChance, новый цвет у каждого Seed. Только между тиками.
        public void Reseed(Genome g, string name)
        {
            int n = Sim.Reseed(g);
            renderNow = true;
            if (n > 0) toaster.Info("Засев: " + n + " Seed, геном " + name);
            else toaster.Error("Засев: не нашлось свободных клеток");
        }

        public void SaveParams()
        {
            try
            {
                File.WriteAllText(ParamsPath, JsonUtility.ToJson(Edit, true));
                toaster.Info("Параметры сохранены");
            }
            catch (Exception e) { toaster.Error("Не удалось сохранить параметры: " + e.Message); }
        }

        // ---------- внутреннее ----------

        void Build()
        {
            var s = new Simulation(Edit, Mathf.PerlinNoise);   // §14.1: шум подставляет Unity-слой
            s.Profile = profile;
            Sim = s;
            map.Bind(s);
            lastExtinctions = 0; frame = 0; renderNow = true;
            Stats.Update(s);
        }

        void LoadParams()
        {
            try
            {
                string p = ParamsPath;
                if (File.Exists(p)) JsonUtility.FromJsonOverwrite(File.ReadAllText(p), Edit);
            }
            catch (Exception e)
            {
                Debug.LogWarning("params.json: " + e.Message);
                Edit = new SimParams();
            }
        }
    }
}