using System;
using BeforeTheTide.Build;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.Prestige;
using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Core
{
    internal struct GameRuntimeSystems
    {
        public BeachGrid Grid;
        public Wallet Wallet;
        public FeverSystem Fever;
        public ClickHarvester Harvester;
        public BuildSystem Build;
        public RepairSystem Repair;
        public DamageSystem Damage;
        public ShellDrops Shells;
        public ActiveSkillSystem ActiveSkills;
        public SettlementSystem Settlement;
        public UpgradeShopSystem Shop;
    }

    internal struct GameCoordinators
    {
        public RunSetupService RunSetup;
        public ToolInputRouter InputRouter;
        public GameFeedbackCoordinator Feedback;
    }

    /// <summary>
    /// Handles startup initialization and dependency wiring for gameplay systems,
    /// scene views, audio, and coordinators.
    /// </summary>
    internal static class GameBootstrapper
    {
        public static void ConfigureAudio(GameManager gm)
        {
            if (gm.AudioManager == null) return;
            gm.AudioManager.SetCatalog(gm.VisualCatalog);
            gm.AudioManager.UnlockAndStartAmbience();
            gm.AudioManager.SetVolumes(gm.State.MusicVolume, gm.State.SfxVolume);
        }

        public static GameRuntimeSystems CreateAndInitializeSystems(GameManager gm)
        {
            var db = gm.Database;
            var state = gm.State;
            var run = gm.Run;

            var grid = new BeachGrid(db.Balance);
            var wallet = new Wallet();
            var fever = new FeverSystem();
            fever.Configure(db.Balance.FeverChargeMax, db.Balance.FeverDurationSec, db.Balance.FeverMultiplier);

            var harvester = new ClickHarvester(db, state, run, wallet, grid);
            var damage = new DamageSystem(db, grid);
            var repair = new RepairSystem(db, grid, wallet);
            var shells = new ShellDrops(db, state, grid, wallet);
            var activeSkills = new ActiveSkillSystem(db, state, grid, repair);
            damage.GetExternalDamageMultiplier = () => activeSkills.GetGlobalDamageMultiplier();

            gm.HelperSystem.Initialize(db, state, run, wallet, repair, () => fever.CurrentMultiplier);
            var build = new BuildSystem(db, state, run, grid, wallet, () => gm.HelperSystem.GetCount("grandma"));
            gm.AppealSystem.Initialize(db, state, run, grid, wallet, () => fever.CurrentMultiplier);
            var settlement = new SettlementSystem(db, state, run, grid, wallet, gm.AppealSystem, () => gm.HelperSystem.GetTotalCount());
            var shop = new UpgradeShopSystem(db, state);

            return new GameRuntimeSystems
            {
                Grid = grid,
                Wallet = wallet,
                Fever = fever,
                Harvester = harvester,
                Build = build,
                Repair = repair,
                Damage = damage,
                Shells = shells,
                ActiveSkills = activeSkills,
                Settlement = settlement,
                Shop = shop
            };
        }

        public static void InitializeSceneViews(GameManager gm)
        {
            gm.TerrainBuilder.Initialize(gm.Grid, gm.ToonSandMaterial);
            gm.CameraRig.Initialize(gm.Grid, gm.Database.Balance);
            gm.TideClock.Initialize(gm.Database);
            gm.TideClock.IsWaveActive = () => gm.WaveDirector != null && gm.WaveDirector.Phase != WavePhase.Idle;
            gm.WaveDirector.Initialize(gm.Database, gm.Grid, gm.TideClock, gm.Damage, gm.State);
            gm.WaveDirector.SetActiveSkills(gm.ActiveSkills);
            gm.ActiveSkills.OnTryBreakActiveWave = () => gm.WaveDirector.ApplyMidWaveBreaker();
            gm.WaterRenderer.SetWaveDirector(gm.WaveDirector);
            gm.WaterRenderer.Initialize(gm.Grid, gm.TideClock, gm.OceanTransform, gm.LandWaterFilter, gm.OceanWaterMaterial, gm.LandWaterMaterial);
            gm.StructureViews.SetCamera(gm.CameraRig.Camera);
            gm.StructureViews.Initialize(gm.Grid, gm.ToonSandMaterial, gm.StructuresRoot, gm.ShellDropsRoot, gm.PropsRoot, gm.VisualCatalog);
            gm.PlacementPreview.Initialize(gm.Grid);
            gm.AgentViews.Initialize(gm.Database, gm.Grid, gm.HelperSystem, gm.AppealSystem, gm.ToonSandMaterial, gm.AgentsRoot);
            if (gm.VfxManager != null) gm.VfxManager.Initialize(gm.VisualCatalog);
            if (gm.EnvironmentManager != null) gm.EnvironmentManager.Initialize(gm.VisualCatalog, gm.Grid, gm.EnvironmentRoot);
            gm.SkyController.Initialize(gm.SunLight, gm.CameraRig.Camera);
        }

        public static GameCoordinators CreateAndBindCoordinators(
            GameManager gm,
            Action<int, string, Color> emitFloatingText,
            Action<string> emitTip,
            Action emitToolChanged,
            Action<int> onCoreCastleCollapsed,
            Action onFinalFlattenComplete,
            Action<float, float> triggerTimeEffect,
            Action triggerSave,
            Action<string, string, BannerTone> emitBanner,
            Func<bool> isRunBlocked)
        {
            var runSetup = new RunSetupService(gm);
            var inputRouter = new ToolInputRouter(gm, emitFloatingText, emitToolChanged);
            var feedback = new GameFeedbackCoordinator(
                gm,
                emitFloatingText,
                emitTip,
                emitToolChanged,
                onCoreCastleCollapsed,
                onFinalFlattenComplete,
                triggerTimeEffect,
                triggerSave,
                emitBanner);

            gm.GridInput.Initialize(
                gm.Grid,
                gm.CameraRig.Camera,
                inputRouter.IsCurrentToolDraggable,
                inputRouter.IsCurrentToolRepeatable,
                isRunBlocked);

            inputRouter.BindInputEvents();
            feedback.BindAll();

            return new GameCoordinators
            {
                RunSetup = runSetup,
                InputRouter = inputRouter,
                Feedback = feedback
            };
        }
    }
}
