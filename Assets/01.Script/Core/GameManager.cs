using System;
using BeforeTheTide.Audio;
using BeforeTheTide.Data;
using BeforeTheTide.Defense;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.Services;
using BeforeTheTide.UI;
using BeforeTheTide.Visuals;
using BeforeTheTide.Water;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BeforeTheTide.Core
{
    /// <summary>Owns the scene references, builds the rules, and is the one door the UI changes state through.</summary>
    public class GameManager : MonoBehaviour
    {
        private const float MaxRuleStep = 0.05f;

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
        public WaterMeshRenderer WaterRenderer;
        public CastleDefenseView CastleView;
        public WorkerCrowdView Crowd;
        public CoastalEnvironmentManager EnvironmentManager;
        public VfxManager VfxManager;
        public SkyAndLightingController SkyController;
        public AudioManager AudioManager;
        public GameUiController HudController;
        public Transform OceanTransform;
        public MeshFilter LandWaterFilter;
        public Transform StructuresRoot;
        public Transform AgentsRoot;
        public Transform EnvironmentRoot;
        public Light SunLight;

        public GameDesignDatabase Database { get; private set; }
        public GameState State { get; private set; }
        public SandEconomy Economy { get; private set; }
        public TideDefense Defense { get; private set; }
        public BeachGrid Grid { get; private set; }
        public GameFeedback Feedback { get; private set; }
        public bool IsReady { get; private set; }
        public bool IsPaused => _time.IsPaused;
        public string SaveStatusText => _save.StatusText;

        /// <summary>Developer panel only: the balance bot plays the real game.</summary>
        public bool AutoPlay { get; set; }

        private readonly GameSaveCoordinator _save = new GameSaveCoordinator();
        private readonly GameTimeController _time = new GameTimeController();
        private readonly PressInput _input = new PressInput();
        private readonly PlaytestBot _bot = new PlaytestBot();
        private float _botPressIn;
        private float _botBuyIn;

        private async void Start()
        {
            SessionContext.EnsureInitialized(SupabaseConfig, DatabaseAsset);
            Database = SessionContext.Database ?? await SessionContext.DesignProvider.LoadAsync();
            State = new GameState();
            await _save.LoadInitialAsync(State);

            Economy = new SandEconomy(Database, State);
            Defense = new TideDefense(Database, State, Economy);
            Grid = new BeachGrid(Database.Balance, Database.GetTier(State.Stage));

            AudioManager.SetCatalog(VisualCatalog);
            AudioManager.SetVolumes(State.MusicVolume, State.SfxVolume);
            AudioManager.UnlockAndStartAmbience();
            VfxManager.Initialize(VisualCatalog);
            SkyController.Initialize(SunLight, CameraRig.GetComponent<Camera>());
            TerrainBuilder.Initialize(Grid, ToonSandMaterial);
            CameraRig.Initialize(Grid, Database.Balance);
            WaterRenderer.Initialize(Grid, Defense, Database.Balance, State, OceanTransform, LandWaterFilter, OceanWaterMaterial, LandWaterMaterial);
            CastleView.Initialize(Grid, Defense, Database.Balance, VisualCatalog, StructuresRoot);
            Crowd.Initialize(Database, State, Grid, ToonSandMaterial, AgentsRoot);
            EnvironmentManager.Initialize(VisualCatalog, Grid, EnvironmentRoot);

            Feedback = new GameFeedback(State, Grid, Defense, Economy, CameraRig, CastleView, WaterRenderer, VfxManager, AudioManager, _time);
            Defense.OnStageStarted += HandleStageStarted;
            Defense.OnStageCleared += HandleStageCleared;
            Economy.OnHired += (w, n) => Crowd.Sync();
            HudController.Initialize(this);

            SkyController.ApplyTide(Database.GetTide(State.Stage), true);
            _time.Reset();
            Defense.StartStage();
            IsReady = true;
            if (State.Stage == 1 && State.WallHeight <= 0.0) Feedback.Tip("모래사장을 눌러서 모래를 모아요!");
        }

        private void HandleStageStarted()
        {
            int tier = Database.GetTier(State.Stage);
            bool wider = tier > Grid.ActiveTier;
            if (tier != Grid.ActiveTier)
            {
                Grid.SetActiveTier(tier);
                EnvironmentManager.RefreshBoundaryMarkers();
                if (wider) CameraRig.PlayExpansionZoomOut(tier);
                else CameraRig.SnapToBeachTier(tier, false);
            }
            Crowd.Sync();
            SkyController.ApplyTide(Database.GetTide(State.Stage));
            Save();
        }

        private void HandleStageCleared(WaveResult r)
        {
            if (r.Stage >= Database.MaxStage)
            {
                State.EndingSeen = true;
                CameraRig.FocusEndingOverview();
            }
            Save();
        }

        public void ContinueToNextStage()
        {
            if (State.Stage >= Database.MaxStage) CameraRig.SnapToBeachTier(Grid.ActiveTier);
            Defense.ContinueToNextStage();
        }

        public void SetPaused(bool paused) => _time.SetPaused(paused);
        public void SetTimeSpeed(float speed) => _time.SetTimeSpeed(speed);

        /// <summary>A cleared stage is saved as the next one, so closing the game on the result screen loses nothing.</summary>
        public void Save()
        {
            var data = State.ToSaveData();
            if (Defense.Phase == TidePhase.Cleared) data.stage = GameBalanceFormulas.ClampStage(Database.Balance, data.stage + 1);
            SessionContext.InitialSaveData = data;
            _ = _save.SaveAsync(data);
        }

        public void LoadFrom(SaveData data)
        {
            State.LoadFromSaveData(data);
            RestartFromState();
        }

        public void ResetSaveCompletely()
        {
            _save.ResetSave(State);
            RestartFromState();
        }

        public void DebugJumpToStage(int stage)
        {
            State.Stage = GameBalanceFormulas.ClampStage(Database.Balance, stage);
            RestartFromState();
        }

        private void RestartFromState()
        {
            Economy.Recalculate();
            _time.SetPaused(false);
            Defense.StartStage();
        }

        public void ReturnToTitle()
        {
            Save();
            _time.ResetForSceneExit();
            SceneManager.LoadScene("TitleScene");
        }

        private void Update()
        {
            if (!IsReady) return;
            float unscaled = Time.unscaledDeltaTime;
            _time.Tick(unscaled);
            if (IsPaused) return;

            if (AutoPlay) TickBot(Time.deltaTime);
            float hold = 1f / (float)Database.Balance.HoldPressesPerSec;
            if (Defense.Phase != TidePhase.Cleared && _input.Poll(Economy.Has(UpgradeEffect.HoldDig), hold, unscaled, out var screen))
                PressAt(Grid.RaycastSand(CameraRig.Camera.ScreenPointToRay(screen)));

            // Fast-forward stays exact because the rules always advance in small steps
            for (float left = Time.deltaTime; left > 0f; left -= MaxRuleStep) Defense.Tick(Mathf.Min(left, MaxRuleStep));

            Feedback.Tick(Time.deltaTime);
            AudioManager.SetTideProgress((Defense.Wave - 1 + Defense.PhaseProgress) / Defense.TotalWaves);
            EnvironmentManager.SetSeaLevel(WaterRenderer.SeaY);
            if (_save.TickAutoSave(unscaled)) Save();
        }

        private void PressAt(Vector3 at)
        {
            Feedback.PlayPress(at, Economy.ClickSand * Economy.Boost);
            Defense.Press();
        }

        private void TickBot(float dt)
        {
            _botPressIn -= dt;
            _botBuyIn -= dt;
            if (Defense.Phase == TidePhase.Cleared)
            {
                if (State.Stage < Database.MaxStage && _botPressIn < -4f) ContinueToNextStage();
                return;
            }
            for (; _botPressIn <= 0f; _botPressIn += 1f / (float)_bot.ClicksPerSec)
            {
                PressAt(Grid.OnSand(Grid.CenterX + UnityEngine.Random.Range(-2f, 2f), Grid.CastleZ - 1.5f));
            }
            if (_botBuyIn > 0f) return;
            _botBuyIn = _bot.DecideEverySec;
            _bot.BuyBest(Database, State, Economy);
        }
    }
}
