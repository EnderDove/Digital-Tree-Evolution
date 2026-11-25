using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using DigitalTrees.Sim;
using Unity.Jobs;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Debug = UnityEngine.Debug;
using Random = UnityEngine.Random;

namespace DigitalTrees.View
{
    /// Владелец симуляции и конвейера кадра (A10).
    /// Кадр: 1) Complete предыдущей пачки; 2) точка синхронизации: события геномов → цвета, загрузка картинки, снимки (Stats, Inspect);
    /// 3) ColorizeJob и сразу за ним пачка тиков (TickJob); 4) остаток кадра идёт, пока джобы работают.
    /// Любая команда, меняющая мир, сначала завершает полёт (CompleteFlight), потом действует: «точка синхронизации по требованию».
    [DefaultExecutionOrder(-50)]
    public sealed unsafe class SimRunner : MonoBehaviour
    {
        [SerializeField] MapRenderer map;
        [SerializeField] Toaster toaster;
        /// Бюджет профильного (синхронного) пути, мс. В обычном режиме размер пачки подбирает контроллер.
        [SerializeField, Range(2f, 100f)] float frameBudgetMs = 12f;
        [SerializeField] int targetFps = 60;
        [SerializeField] bool runSelfTest = true;

        public SimParams Edit { get; private set; }
        public Simulation Sim { get; private set; }
        public readonly SimStats Stats = new SimStats();
        public readonly InspectSnapshot Insp = new InspectSnapshot();
        public bool Paused { get; private set; }
        public float Fps { get; private set; }
        public float TicksPerSecond { get; private set; }
        /// Тик на последней точке синхронизации (читать вместо Sim.Tick).
        public int Tick { get; private set; }
        /// Размер пачки тиков, выбранный контроллером (в режиме профиля не используется).
        public int BatchTicks { get { return batchN; } }
        /// Сглаженное ожидание Complete на кадр, мс (в режиме профиля 0).
        public float WaitMs { get; private set; }
        public float SecondsSinceExtinction { get { return Time.unscaledTime - lastExtinctionTime; } }
        public static string ParamsPath { get { return Path.Combine(Application.persistentDataPath, "params.json"); } }

        /// Профиль фаз (вкладка «Производительность»): тики идут сериализованной цепочкой на главном потоке (медленнее).
        public bool Profile
        {
            get { return profile; }
            set { profile = value; if (Sim != null) Sim.Profile = value; }
        }

        public event Action Restarted, ParamsChanged, StatsUpdated, InspectUpdated;

        bool profile, renderNow, shut;
        float meterTime, statsTimer, inspTimer, lastExtinctionTime = -100f;
        int meterFrames, frame;
        long meterTicks, lastExtinctions;

        JobHandle flight; bool hasFlight, flightColor;
        int flightTicks, lastBatchTicks, batchN = 1, stopTick;
        readonly List<int> evBuf = new List<int>(1024);

        int qx, qy, qSeed = -1, qGenome = -1; bool qActive;

        void Awake()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = targetFps;
            map.BeforeRelease = CompleteFlight;
            Application.quitting += Shutdown;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload += Shutdown;
            EditorApplication.playModeStateChanged += OnPlayMode;
#endif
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

#if UNITY_EDITOR
        void OnPlayMode(PlayModeStateChange s) { if (s == PlayModeStateChange.ExitingPlayMode) Shutdown(); }
#endif

        void OnDestroy()
        {
            Application.quitting -= Shutdown;
#if UNITY_EDITOR
            AssemblyReloadEvents.beforeAssemblyReload -= Shutdown;
            EditorApplication.playModeStateChanged -= OnPlayMode;
#endif
            Shutdown();
        }

        /// Завершает джобы и освобождает всю native-память. Идемпотентно.
        void Shutdown()
        {
            if (shut) return;
            shut = true;
            try { CompleteFlight(); } catch (Exception e) { Debug.LogException(e); }
            if (Sim != null) { var s = Sim; Sim = null; s.Dispose(); }
            if (map != null) map.Release();
        }

        void Start()
        {
            if (!runSelfTest) return;
            string report;
            bool ok = NativeSelfTest.Run(Mathf.PerlinNoise, out report);
            if (ok) Debug.Log(report);
            else { Debug.LogError(report); toaster.Error("NativeSelfTest: есть провалы, подробности в Console"); }
        }

        // ---------- кадр ----------

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            meterTime += dt; meterFrames++;
            if (meterTime >= 0.5f)
            {
                Fps = meterFrames / meterTime; TicksPerSecond = meterTicks / meterTime;
                meterTime = 0f; meterFrames = 0; meterTicks = 0;
            }
            if (Sim == null) return;

            bool had = hasFlight;
            long t0 = Stopwatch.GetTimestamp();
            CompleteFlight();
            float waitMs = had ? (float)((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency) : 0f;
            if (had) WaitMs += (waitMs - WaitMs) * 0.1f; else if (profile) WaitMs = 0f;

            SyncPoint(dt);
            Schedule(waitMs, had);
        }

        void CompleteFlight()
        {
            if (!hasFlight) return;
            flight.Complete(); hasFlight = false;
            Sim.EndAsync();
            meterTicks += flightTicks; lastBatchTicks = flightTicks; flightTicks = 0;
            if (flightColor) { map.OnColorizeComplete(); flightColor = false; }
        }

        void ProcessGenomeEvents()
        {
            evBuf.Clear(); int lost;
            int n = Sim.DrainGenomeEvents(evBuf, out lost);
            map.Colors.Process(evBuf, n);
            if (lost > 0) map.Colors.EnsureTrees(Sim);
        }

        /// Единственное место (кроме команд после CompleteFlight), где читается и меняется SimData.
        void SyncPoint(float dt)
        {
            var sim = Sim;
            ProcessGenomeEvents();
            map.UploadReady();
            map.PrepareFrame(sim);
            Tick = sim.Tick;

            long ext = sim.Extinctions;
            if (ext != lastExtinctions)
            {
                lastExtinctions = ext; lastExtinctionTime = Time.unscaledTime;
                toaster.Info("Вымирание — посев заново");
            }

            statsTimer += dt;
            if (statsTimer >= 0.25f)
            {
                statsTimer = 0f;
                Stats.Update(sim);
                if (StatsUpdated != null) StatsUpdated();
            }

            inspTimer += dt;
            if (qActive && inspTimer >= 0.25f) { inspTimer = 0f; FillInspect(); }

            if (stopTick > 0 && Tick >= stopTick) FinishHashTest();
        }

        void Schedule(float waitMs, bool hadFlight)
        {
            var sim = Sim; var ep = Edit;
            int cap = Math.Max(1, ep.TicksPerFrame);
            int n = 0;
            if (!Paused)
            {
                frame++;
                if (frame % Math.Max(1, ep.RenderEveryNFrames) == 0) renderNow = true;
                // контроллер пачки: ждали на Complete → пачка велика; не ждали → можно больше (до TicksPerFrame)
                if (hadFlight && lastBatchTicks > 0)
                {
                    if (waitMs > 0.6f) batchN = Math.Max(1, batchN - Math.Max(1, batchN / 4));
                    else if (waitMs < 0.2f) batchN += Math.Max(1, batchN / 4);
                }
                if (batchN > cap) batchN = cap;
                if (batchN < 1) batchN = 1;
                n = profile ? cap : batchN;
                if (stopTick > 0) n = Math.Min(n, Math.Max(0, stopTick - Tick));
            }

            if (n > 0 && profile)       // профиль: синхронный сериализованный путь (медленно)
            {
                long budget = (long)(frameBudgetMs * Stopwatch.Frequency / 1000.0);
                long t0 = Stopwatch.GetTimestamp();
                for (int i = 0; i < n; i++)
                {
                    sim.StepBatch(1); meterTicks++;
                    if (Stopwatch.GetTimestamp() - t0 >= budget) break;
                }
                n = 0;
            }

            bool render = renderNow || map.Dirty;
            JobHandle h = default(JobHandle); bool any = false;
            if (render) { h = map.ScheduleColorize(sim, h); flightColor = true; renderNow = false; any = true; }
            if (n > 0) { h = sim.ScheduleTicks(n, h); flightTicks = n; any = true; }
            if (any) { flight = h; hasFlight = true; sim.SetBusy(true); JobHandle.ScheduleBatchedJobs(); }
        }

        // ---------- управление ----------

        public void TogglePause() { Paused = !Paused; }
        public void SetPaused(bool paused) { Paused = paused; }
        public void RequestRender() { renderNow = true; }

        /// §15.3: ровно один тик, только на паузе.
        public void StepOnce()
        {
            if (!Paused || Sim == null) return;
            CompleteFlight();
            Sim.StepBatch(1);
            renderNow = true; inspTimer = 1f;
            Tick = Sim.Tick;
            Stats.Update(Sim);
            if (StatsUpdated != null) StatsUpdated();
        }

        /// TicksPerFrame и RenderEveryNFrames читаются из Edit, мир не трогается.
        public void SetTicksPerFrame(int v)
        {
            Edit.TicksPerFrame = Mathf.Clamp(v, 1, 10000);
            if (ParamsChanged != null) ParamsChanged();
        }

        public void ApplyLive()
        {
            CompleteFlight();
            Sim.ApplyLive(Edit);
            NotifyParamsChanged();
        }

        public void NotifyParamsChanged()
        {
            if (map != null) map.InvalidateBackgrounds();
            if (ParamsChanged != null) ParamsChanged();
        }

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

        public bool CreateSeed(int x, int y, int energy, Genome g)
        {
            CompleteFlight();
            bool ok = Sim.TryCreateSeed(x, y, energy, g);
            if (ok) { toaster.Info("Создан Seed"); renderNow = true; inspTimer = 1f; }
            else toaster.Error("Клетка занята: Seed не создан");
            return ok;
        }

        public void Reseed(Genome g, string name)
        {
            CompleteFlight();
            int n = Sim.Reseed(g);
            renderNow = true; inspTimer = 1f;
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

        // ---------- инспектор ----------

        public void SetInspect(int x, int y) { qx = x; qy = y; qSeed = -1; qGenome = -1; qActive = true; inspTimer = 0f; }
        public void ClearInspect() { qActive = false; qSeed = -1; }

        /// Немедленный снимок (клик): завершает пачку, обрабатывает события геномов, заполняет Insp, вызывает InspectUpdated.
        public void InspectNow()
        {
            if (!qActive || Sim == null) return;
            CompleteFlight();
            ProcessGenomeEvents();
            FillInspect();
        }

        void FillInspect()
        {
            Sim.Inspect(Insp, qx, qy, qSeed, qGenome);
            if (Insp.Kind == CellKind.Seed) { qSeed = Insp.Index; qGenome = Insp.GenomeId; } else qSeed = -1;
            qx = Insp.X; qy = Insp.Y;
            if (InspectUpdated != null) InspectUpdated();
        }

        // ---------- построение, автотесты ----------

        void Build()
        {
            CompleteFlight();
            var old = Sim;
            var s = new Simulation(Edit, Mathf.PerlinNoise);
            s.Mode = StepMode.Run; s.Profile = profile;
            Sim = s;
            map.Bind(s);
            if (old != null) old.Dispose();
            lastExtinctions = 0; frame = 0; renderNow = true; batchN = 1; Tick = 0;
            statsTimer = 1f; inspTimer = 1f;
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

        [ContextMenu("Pipeline hash test: 5000 ticks")] void HashTest5000() { StartHashTest(5000); }
        [ContextMenu("Pipeline hash test: 20000 ticks")] void HashTest20000() { StartHashTest(20000); }

        /// Рестарт тем же зерном; конвейер идёт до тика n точно (пачки обрезаются), пауза, FullHash сравнивается с SimRef после n тиков.
        /// Для быстрого прогона поставьте TicksPerFrame побольше. Во время теста не менять параметры и не создавать Seed.
        public void StartHashTest(int n)
        {
            Restart(false, false);
            Paused = false; stopTick = n;
            toaster.Info("Тест хеша: " + n + " тиков");
        }

        void FinishHashTest()
        {
            int n = stopTick; stopTick = 0; Paused = true;
            try
            {
                var T = Sim.T;
                var refSim = new Simulation(Sim.P.Clone(),
                    new DigitalTrees.Sim.Terrain(T.W, T.H, (short[])T.Height.Clone(), T.SensorMax), true);
                try
                {
                    refSim.Mode = StepMode.Direct;      // эталон: последовательное управляемое выполнение без джобов и Burst
                    for (int i = 0; i < n; i++) refSim.StepBatch(1);
                    var ca = new ulong[FullHash.Count]; var cb = new ulong[FullHash.Count];
                    FullHash.Compute(Sim, ca, null); FullHash.Compute(refSim, cb, null);
                    string bad = "";
                    for (int k = 0; k < ca.Length; k++) if (ca[k] != cb[k]) bad += (bad.Length > 0 ? ", " : "") + FullHash.Names[k];
                    string msg = "Тест хеша на тике " + Sim.Tick + " (ожидалось " + n + "): " +
                        (bad.Length == 0 ? "СОВПАДАЕТ с последовательным прогоном Direct" : "РАСХОЖДЕНИЕ в: " + bad);
                    if (bad.Length == 0 && Sim.Tick == n) { Debug.Log(msg); toaster.Info(msg); }
                    else { Debug.LogError(msg); toaster.Error(msg); }
                }
                finally { refSim.Dispose(); }
            }
            catch (Exception e) { Debug.LogException(e); toaster.Error("Тест хеша: " + e.Message); }
        }

        [ContextMenu("Restart x50 (проверка утечек)")]
        void Restart50()
        {
            Restart(false, false);
            long b1 = Mem.Bytes; int k1 = Mem.Blocks;
            for (int i = 0; i < 49; i++) Restart(false, false);
            Debug.Log("Restart ×50: native блоков " + k1 + " → " + Mem.Blocks + ", байт " + b1 + " → " + Mem.Bytes + " (должны совпасть)");
        }
    }
}