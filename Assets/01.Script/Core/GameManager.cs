using System;
using System.Collections.Generic;
using BeforeTheTide.Audio;
using BeforeTheTide.Build;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.Prestige;
using BeforeTheTide.Services;
using BeforeTheTide.UI;
using BeforeTheTide.Visuals;
using BeforeTheTide.Water;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeforeTheTide.Core
{
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Data & Config")]
        public DesignDatabaseSO DatabaseAsset;
        public VisualAssetCatalogSO VisualCatalog;
        public SupabaseConfigSO SupabaseConfig;
        public TMP_FontAsset DefaultFont;

        [Header("Materials")]
        public Material ToonSandMaterial;
        public Material OceanWaterMaterial;
        public Material LandWaterMaterial;

        [Header("Scene References")]
        public TerrainMeshBuilder TerrainBuilder;
        public CameraRig CameraRig;
        public GridInput GridInput;
        public TideClock TideClock;
        public WaveDirector WaveDirector;
        public WaterMeshRenderer WaterRenderer;
        public AppealSystem AppealSystem;
        public HelperSystem HelperSystem;
        public StructureViewManager StructureViews;
        public PlacementPreview PlacementPreview;
        public AgentVisualManager AgentViews;
        public CoastalEnvironmentManager EnvironmentManager;
        public VfxManager VfxManager;
        public SkyAndLightingController SkyController;
        public AudioManager AudioManager;
        public GameUiController HudController;
        public Transform OceanTransform;
        public MeshFilter LandWaterFilter;
        public Transform StructuresRoot;
        public Transform AgentsRoot;
        public Transform ShellDropsRoot;
        public Transform PropsRoot;
        public Transform EnvironmentRoot;
        public Light SunLight;

        public GameDesignDatabase Database { get; private set; }
        public GameState State { get; private set; }
        public RunState Run { get; private set; }
        public BeachGrid Grid { get; private set; }
        public Wallet Wallet { get; private set; }
        public FeverSystem Fever { get; private set; }
        public ClickHarvester Harvester { get; private set; }
        public BuildSystem Build { get; private set; }
        public RepairSystem Repair { get; private set; }
        public DamageSystem Damage { get; private set; }
        public ShellDrops Shells { get; private set; }
        public ActiveSkillSystem ActiveSkills { get; private set; }
        public SettlementSystem Settlement { get; private set; }
        public UpgradeShopSystem Shop { get; private set; }

        public bool IsReady { get; private set; }
        public SettlementSummary LastSettlement { get; private set; }
        public string SaveStatusText => _saveCoordinator.StatusText;
        public float TimeSpeed { get; private set; } = 1f;
        public int StructuresCollapsedThisWave => _feedback != null ? _feedback.StructuresCollapsedThisWave : 0;

        public event Action OnInitialized;
        public event Action<int, string, Color> OnFloatingText;
        public event Action<string> OnTipRequested;
        public event Action<SettlementSummary> OnShowSettlement;
        public event Action OnShowEnding;
        public event Action OnOpenSkillTree;
        public event Action OnNewRunStarted;
        public event Action OnToolChanged;

        private readonly GameSaveCoordinator _saveCoordinator = new GameSaveCoordinator();
        private RunSetupService _runSetup;
        private GameFeedbackCoordinator _feedback;
        private ToolInputRouter _inputRouter;
        private float _hitstopTimer;
        private float _hitstopScale = 0.08f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private async void Start()
        {
            SessionContext.EnsureInitialized(SupabaseConfig, DatabaseAsset);

            if (SessionContext.Database == null)
                SessionContext.Database = await SessionContext.DesignProvider.LoadAsync();
            Database = SessionContext.Database;

            State = new GameState();
            Run = new RunState();

            await _saveCoordinator.LoadInitialAsync(State);
            State.EnsureStarterUpgrades(Database.Balance.StarterUpgradeIds);

            if (AudioManager != null)
            {
                AudioManager.SetCatalog(VisualCatalog);
                AudioManager.UnlockAndStartAmbience();
                AudioManager.SetVolumes(State.MusicVolume, State.SfxVolume);
            }

            InitializeSystems();
            InitializeSceneViews();
            _runSetup = new RunSetupService(this);

            _inputRouter = new ToolInputRouter(
                this,
                (idx, text, col) => OnFloatingText?.Invoke(idx, text, col),
                () => OnToolChanged?.Invoke());

            _feedback = new GameFeedbackCoordinator(
                this,
                (idx, text, col) => OnFloatingText?.Invoke(idx, text, col),
                tip => OnTipRequested?.Invoke(tip),
                () => OnToolChanged?.Invoke(),
                HandleCoreCastleCollapsed,
                () => FinishRunAndSettle(true),
                TriggerTimeEffect,
                () => _ = SaveGameAsync());

            GridInput.Initialize(
                Grid,
                CameraRig.Camera,
                IsCurrentToolDraggable,
                IsCurrentToolRepeatable,
                () => Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown);

            _inputRouter.BindInputEvents();
            _feedback.BindAll();

            if (HudController != null)
                HudController.Initialize(this);

            StartRun();
            IsReady = true;
            OnInitialized?.Invoke();

            if (!string.IsNullOrEmpty(SessionContext.StatusNotice))
                OnTipRequested?.Invoke(SessionContext.StatusNotice);
        }

        private void InitializeSystems()
        {
            Grid = new BeachGrid(Database.Balance);
            Wallet = new Wallet();
            Fever = new FeverSystem();
            Fever.Configure(Database.Balance.FeverChargeMax, Database.Balance.FeverDurationSec, Database.Balance.FeverMultiplier);

            Harvester = new ClickHarvester(Database, State, Run, Wallet, Grid);
            Damage = new DamageSystem(Database, Grid);
            Repair = new RepairSystem(Database, Grid, Wallet);
            Shells = new ShellDrops(Database, State, Grid, Wallet);
            ActiveSkills = new ActiveSkillSystem(Database, State, Grid, Repair);
            Damage.GetExternalDamageMultiplier = () => ActiveSkills.GetGlobalDamageMultiplier();

            HelperSystem.Initialize(Database, State, Run, Wallet, Repair, () => Fever.CurrentMultiplier);
            Build = new BuildSystem(Database, State, Run, Grid, Wallet, () => HelperSystem.GetCount("grandma"));
            AppealSystem.Initialize(Database, State, Run, Grid, Wallet, () => Fever.CurrentMultiplier);
            Settlement = new SettlementSystem(Database, State, Run, Grid, Wallet, AppealSystem, () => HelperSystem.GetTotalCount());
            Shop = new UpgradeShopSystem(Database, State);
        }

        private void InitializeSceneViews()
        {
            TerrainBuilder.Initialize(Grid, ToonSandMaterial);
            CameraRig.Initialize(Grid, Database.Balance);
            TideClock.Initialize(Database);
            TideClock.IsWaveActive = () => WaveDirector != null && WaveDirector.Phase != WavePhase.Idle;
            WaveDirector.Initialize(Database, Grid, TideClock, Damage, State);
            WaveDirector.SetActiveSkills(ActiveSkills);
            ActiveSkills.OnTryBreakActiveWave = () => WaveDirector.ApplyMidWaveBreaker();
            WaterRenderer.SetWaveDirector(WaveDirector);
            WaterRenderer.Initialize(Grid, TideClock, OceanTransform, LandWaterFilter, OceanWaterMaterial, LandWaterMaterial);
            StructureViews.SetCamera(CameraRig.Camera);
            StructureViews.Initialize(Grid, ToonSandMaterial, StructuresRoot, ShellDropsRoot, PropsRoot, VisualCatalog);
            PlacementPreview.Initialize(Grid);
            AgentViews.Initialize(Database, Grid, HelperSystem, AppealSystem, ToonSandMaterial, AgentsRoot);
            if (VfxManager != null) VfxManager.Initialize(VisualCatalog);
            if (EnvironmentManager != null) EnvironmentManager.Initialize(VisualCatalog, Grid, EnvironmentRoot);
            SkyController.Initialize(SunLight, CameraRig.Camera);
        }

        private void HandleCoreCastleCollapsed(int idx)
        {
            if (Run.CoreCollapsedThisRun || Run.IsSettling) return;
            Run.CoreCollapsedThisRun = true;
            WaveDirector.AbortCurrentWave();
            CameraRig.TriggerShake(0.32f, 0.7f);
            VfxManager?.PlayCollapseDust(Grid.CellToWorldCenter(idx % Grid.Width, idx / Grid.Width));
            FinishRunAndSettle(false);
        }

        public void StartRun()
        {
            _hitstopTimer = 0f;
            string startTip = _runSetup.PrepareAndStartNewRun();
            Time.timeScale = TimeSpeed;

            OnNewRunStarted?.Invoke();
            OnToolChanged?.Invoke();

            if (!string.IsNullOrEmpty(startTip))
                OnTipRequested?.Invoke(startTip);
        }

        public void ContinueExpeditionNextStage()
        {
            _hitstopTimer = 0f;
            string startTip = _runSetup.ContinueToNextStage();
            Time.timeScale = TimeSpeed;

            OnNewRunStarted?.Invoke();
            OnToolChanged?.Invoke();

            if (!string.IsNullOrEmpty(startTip))
                OnTipRequested?.Invoke(startTip);
        }

        public void SelectStageAndStart(int stage)
        {
            int target = Mathf.Clamp(stage, 1, State.HighestUnlockedStage);
            State.CurrentStage = target;
            Run.IsInShop = false;
            Run.IsSettling = false;
            Run.IsEndingShown = false;
            Run.PendingContinueExpedition = false;
            Run.PendingRestartExpedition = false;
            _ = SaveGameAsync();
            StartRun();
        }

        public void OpenSkillTree()
        {
            ReturnToSkillTree();
        }

        public void ReturnToSkillTree()
        {
            Time.timeScale = 1f;
            SessionContext.InitialSaveData = State.ToSaveData();
            _ = SaveGameAsync();
            SceneManager.LoadScene("SkillTreeScene");
        }

        public void CallWaveEarly()
        {
            if (!State.IsCallWaveUnlocked) return;
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return;
            if (WaveDirector.Phase != WavePhase.Idle || TideClock.HighTideTriggered) return;
            if (State.IsFeverUnlocked) Fever.AddCharge(20f);
            AudioManager?.PlayConfirm();
            TideClock.TriggerWaveNow(true);
            OnTipRequested?.Invoke("파도를 미리 불렀어요! 보상 +50%!");
        }

        public bool TryUseRapidTamp()
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return false;
            return ActiveSkills != null && ActiveSkills.TryUseRapidTamp();
        }

        public bool TryUseWaveBreaker()
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return false;
            return ActiveSkills != null && ActiveSkills.TryUseWaveBreaker();
        }

        private void FinishRunAndSettle(bool victory)
        {
            if (Run.IsSettling) return;
            Run.IsSettling = true;
            TideClock.IsPaused = true;
            LastSettlement = Settlement.ComputeAndGrant(victory, Run.WavesClearedThisRun, TideClock.TotalWaves, TideClock.ElapsedSec);
            Run.PendingContinueExpedition = false;
            Run.PendingRestartExpedition = !LastSettlement.IsGreatTideEnding;
            _ = SaveGameAsync();

            if (LastSettlement.IsGreatTideEnding)
            {
                Run.IsEndingShown = true;
                CameraRig.FocusEndingOverview();
                StructureViews.SetNightMode(true);
                OnShowEnding?.Invoke();
            }
            else
            {
                OnShowSettlement?.Invoke(LastSettlement);
            }
        }

        public void OpenGlassShopFromSettlement() => OpenSkillTree();

        public void StartNextTideFromShop()
        {
            Run.IsInShop = false;
            Run.IsEndingShown = false;
            Run.PendingContinueExpedition = false;
            Run.PendingRestartExpedition = false;
            _ = SaveGameAsync();
            StartRun();
        }

        public void SelectTool(string toolId) => _inputRouter?.SelectTool(toolId);
        public IReadOnlyList<string> GetVisibleToolOrder() => _inputRouter != null ? _inputRouter.GetVisibleToolOrder() : Array.Empty<string>();
        public bool IsCurrentToolDraggable() => _inputRouter != null && _inputRouter.IsCurrentToolDraggable();
        public bool IsCurrentToolRepeatable() => _inputRouter != null && _inputRouter.IsCurrentToolRepeatable();
        public bool TryBuyEquipmentTool(string toolId) => _inputRouter != null && _inputRouter.TryBuyEquipmentTool(toolId);

        public void TriggerTimeEffect(float durationSec, float scale)
        {
            if (Run == null || Run.IsPaused || Run.IsSettling || Run.IsInShop) return;
            _hitstopTimer = Mathf.Max(_hitstopTimer, durationSec);
            _hitstopScale = Mathf.Clamp(scale, 0.05f, 1f);
            Time.timeScale = _hitstopScale;
        }

        public void SetPaused(bool paused)
        {
            Run.IsPaused = paused;
            if (paused) _hitstopTimer = 0f;
            TideClock.IsPaused = paused || Run.IsSettling || Run.IsInShop;
            Time.timeScale = paused ? 0f : TimeSpeed;
        }

        public void SetTimeSpeed(float speed)
        {
            TimeSpeed = Mathf.Clamp(speed, 1f, 20f);
            if (!Run.IsPaused) Time.timeScale = TimeSpeed;
        }

        public void DebugUnlockAllForTest()
        {
            _runSetup?.UnlockAllForTest();
            OnToolChanged?.Invoke();
        }

        public Awaitable SaveGameAsync() => _saveCoordinator.SaveAsync(State);

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            SessionContext.InitialSaveData = State.ToSaveData();
            _ = SaveGameAsync();
            SceneManager.LoadScene("TitleScene");
        }

        public void ResetSaveCompletely()
        {
            _saveCoordinator.ResetSave(State);
            State.EnsureStarterUpgrades(Database.Balance.StarterUpgradeIds);
            StartRun();
        }

        private void Update()
        {
            if (!IsReady) return;

            if (_hitstopTimer > 0f && !Run.IsPaused && !Run.IsSettling && !Run.IsInShop)
            {
                _hitstopTimer -= Time.unscaledDeltaTime;
                Time.timeScale = _hitstopScale;
                if (_hitstopTimer <= 0f)
                    Time.timeScale = TimeSpeed;
            }

            if (!Run.IsPaused && !Run.IsSettling && !Run.IsInShop)
            {
                if (State.IsFeverUnlocked) Fever.Tick(Time.deltaTime);
                ActiveSkills?.Tick(Time.deltaTime);
            }

            AudioManager?.SetTideProgress(TideClock.NormalizedProgress);
            EnvironmentManager?.SetSeaLevel(TideClock.SeaLevelCm);
            _inputRouter?.UpdatePlacementPreview();

            _saveCoordinator.TickAutoSave(Time.unscaledDeltaTime, State);
        }
    }
}
