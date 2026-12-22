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
        public float TimeSpeed => _timeController.TimeSpeed;
        public int StructuresCollapsedThisWave => _feedback != null ? _feedback.StructuresCollapsedThisWave : 0;

        public event Action OnInitialized;
        public event Action<int, string, Color> OnFloatingText;
        public event Action<string> OnTipRequested;
        public event Action<string, string, BannerTone> OnBanner;
        public event Action<SettlementSummary> OnShowSettlement;
        public event Action OnShowEnding;
        public event Action OnOpenSkillTree;
        public event Action OnNewRunStarted;
        public event Action OnToolChanged;

        private readonly GameSaveCoordinator _saveCoordinator = new GameSaveCoordinator();
        private readonly GameTimeController _timeController = new GameTimeController();
        private RunSetupService _runSetup;
        private GameFeedbackCoordinator _feedback;
        private ToolInputRouter _inputRouter;

        private bool IsRunBlocked => Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown;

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

            GameBootstrapper.ConfigureAudio(this);
            ApplyRuntimeSystems(GameBootstrapper.CreateAndInitializeSystems(this));
            GameBootstrapper.InitializeSceneViews(this);
            ApplyCoordinators(GameBootstrapper.CreateAndBindCoordinators(
                this,
                (idx, text, col) => OnFloatingText?.Invoke(idx, text, col),
                tip => OnTipRequested?.Invoke(tip),
                () => OnToolChanged?.Invoke(),
                HandleCoreCastleCollapsed,
                () => FinishRunAndSettle(true),
                TriggerTimeEffect,
                () => _ = SaveGameAsync(),
                (title, sub, tone) => OnBanner?.Invoke(title, sub, tone),
                () => IsRunBlocked));

            if (HudController != null)
                HudController.Initialize(this);

            StartRun();
            IsReady = true;
            OnInitialized?.Invoke();
        }

        private void ApplyRuntimeSystems(GameRuntimeSystems systems)
        {
            Grid = systems.Grid;
            Wallet = systems.Wallet;
            Fever = systems.Fever;
            Harvester = systems.Harvester;
            Build = systems.Build;
            Repair = systems.Repair;
            Damage = systems.Damage;
            Shells = systems.Shells;
            ActiveSkills = systems.ActiveSkills;
            Settlement = systems.Settlement;
            Shop = systems.Shop;
        }

        private void ApplyCoordinators(GameCoordinators coordinators)
        {
            _runSetup = coordinators.RunSetup;
            _inputRouter = coordinators.InputRouter;
            _feedback = coordinators.Feedback;
        }

        private void HandleCoreCastleCollapsed(int idx)
        {
            if (Run.CoreCollapsedThisRun || Run.IsSettling) return;
            Run.CoreCollapsedThisRun = true;
            WaveDirector.AbortCurrentWave();
            CameraRig.SetAnticipation(0f);
            CameraRig.TriggerShake(0.32f, 0.7f);
            VfxManager?.PlayCollapseDust(Grid.CellToWorldCenter(idx % Grid.Width, idx / Grid.Width));
            FinishRunAndSettle(false);
        }

        public void StartRun()
        {
            CompleteRunStart(_runSetup.PrepareAndStartNewRun());
        }

        public void ContinueExpeditionNextStage()
        {
            CompleteRunStart(_runSetup.ContinueToNextStage());
        }

        private void CompleteRunStart(string startTip)
        {
            _timeController.ResetForRun();
            CameraRig.SetAnticipation(0f);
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

        public void OpenSkillTree() => ReturnToSkillTree();

        public void ReturnToSkillTree() => TransitionToScene("SkillTreeScene");

        public void ReturnToTitle() => TransitionToScene("TitleScene");

        private void TransitionToScene(string sceneName)
        {
            _timeController.ResetForSceneExit();
            SessionContext.InitialSaveData = State.ToSaveData();
            _ = SaveGameAsync();
            SceneManager.LoadScene(sceneName);
        }

        public void CallWaveEarly()
        {
            if (!State.IsCallWaveUnlocked || IsRunBlocked) return;
            if (WaveDirector.Phase != WavePhase.Idle || TideClock.HighTideTriggered) return;
            if (State.IsFeverUnlocked) Fever.AddCharge(20f);
            AudioManager?.PlayConfirm();
            TideClock.TriggerWaveNow(true);
            OnTipRequested?.Invoke("파도를 미리 불렀어요! 보상 +50%!");
        }

        public bool TryUseRapidTamp()
        {
            if (IsRunBlocked) return false;
            return ActiveSkills != null && ActiveSkills.TryUseRapidTamp();
        }

        public bool TryUseWaveBreaker()
        {
            if (IsRunBlocked) return false;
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

        public void TriggerTimeEffect(float durationSec, float scale) => _timeController.TriggerTimeEffect(durationSec, scale, Run);
        public void SetPaused(bool paused) => _timeController.SetPaused(paused, Run, TideClock);
        public void SetTimeSpeed(float speed) => _timeController.SetTimeSpeed(speed, Run);

        public void DebugUnlockAllForTest()
        {
            _runSetup?.UnlockAllForTest();
            OnToolChanged?.Invoke();
        }

        public Awaitable SaveGameAsync() => _saveCoordinator.SaveAsync(State);

        public void ResetSaveCompletely()
        {
            _saveCoordinator.ResetSave(State);
            State.EnsureStarterUpgrades(Database.Balance.StarterUpgradeIds);
            StartRun();
        }

        private void Update()
        {
            if (!IsReady) return;

            _timeController.Tick(Time.unscaledDeltaTime, Run);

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
