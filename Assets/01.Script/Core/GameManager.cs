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
        public string SaveStatusText { get; private set; } = "";
        public float TimeSpeed { get; private set; } = 1f;
        public int StructuresCollapsedThisWave { get; private set; }

        public event Action OnInitialized;
        public event Action<int, string, Color> OnFloatingText;
        public event Action<string> OnTipRequested;
        public event Action<SettlementSummary> OnShowSettlement;
        public event Action OnShowEnding;
        public event Action OnOpenSkillTree;
        public event Action OnNewRunStarted;
        public event Action OnToolChanged;

        private float _autoSaveTimer;
        private float _hitstopTimer;
        private int _lastStartedTier = -1;
        private readonly List<string> _visibleToolOrder = new List<string>(16);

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

            SaveData loaded = SessionContext.InitialSaveData;
            if (loaded == null)
                loaded = await SessionContext.Repository.LoadAsync(SessionContext.Auth.UserId, SessionContext.Auth.AccessToken);
            State.LoadFromSaveData(loaded);

            if (AudioManager != null)
            {
                AudioManager.SetCatalog(VisualCatalog);
                AudioManager.UnlockAndStartAmbience();
                AudioManager.SetVolumes(State.MusicVolume, State.SfxVolume);
            }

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
            Settlement = new SettlementSystem(Database, State, Run, Grid, Wallet, AppealSystem);
            Shop = new UpgradeShopSystem(Database, State);

            TerrainBuilder.Initialize(Grid, ToonSandMaterial);
            CameraRig.Initialize(Grid, Database.Balance);
            TideClock.Initialize(Database);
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

            GridInput.Initialize(
                Grid,
                CameraRig.Camera,
                IsCurrentToolDraggable,
                IsCurrentToolRepeatable,
                () => Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown);

            BindEvents();

            if (HudController != null)
                HudController.Initialize(this);

            StartRun();
            IsReady = true;
            OnInitialized?.Invoke();

            if (!string.IsNullOrEmpty(SessionContext.StatusNotice))
                OnTipRequested?.Invoke(SessionContext.StatusNotice);
        }

        private void BindEvents()
        {
            GridInput.OnCellClicked += HandleCellClicked;
            GridInput.OnCellHovered += HandleCellHovered;
            GridInput.OnLineDragCommitted += HandleLineDrag;
            GridInput.OnRightClickCancel += () => SelectTool("dig");
            GridInput.OnHotkeyPressed += HandleHotkey;
            GridInput.OnSkillHotkeyPressed += HandleSkillHotkey;

            Fever.OnFeverStarted += () =>
            {
                AudioManager?.PlayConfirm();
                OnTipRequested?.Invoke("황금 썰물 피버 발동! 10초 동안 모든 생산 x2!");
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(Database.Balance.CoreCastleX, Database.Balance.CoreCastleY), 24);
            };

            ActiveSkills.OnRapidTampActivated += healed =>
            {
                AudioManager?.PlayConfirm();
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(Database.Balance.CoreCastleX, Database.Balance.CoreCastleY), 20);
                OnTipRequested?.Invoke($"빠른 다지기! 구조물 {healed}개 회복 + 5초간 피해 50% 감소!");
            };

            ActiveSkills.OnWaveBreakerActivated += brokeNow =>
            {
                AudioManager?.PlayWater();
                CameraRig.TriggerShake(0.12f, 0.25f);
                OnTipRequested?.Invoke(brokeNow ? "파도 가르개! 현재 파도 위력 40% 약화!" : "파도 가르개 준비! 다음 파도 위력 40% 약화!");
            };

            WaveDirector.OnWaveBroken += spec =>
            {
                VfxManager?.PlayWaveFoam(new Vector3(Database.Balance.CoreCastleX + 0.5f, 0.4f, 0.5f));
            };

            Harvester.OnHarvested += (idx, kind, amt) =>
            {
                float bonus = (State.IsFeverUnlocked && Fever.IsActive) ? Fever.MultiplierWhenActive - 1f : 0f;
                if (bonus > 0f)
                {
                    if (kind == ResourceKind.Sand) Wallet.AddSand(amt * bonus, false);
                    else Wallet.AddWater(amt * bonus, false);
                }
                double shown = amt * (1f + bonus);
                if (State.IsFeverUnlocked) Fever.AddCharge(5f);

                Vector3 wp = Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width);
                if (kind == ResourceKind.Sand)
                {
                    AudioManager?.PlayDig();
                    VfxManager?.PlaySandDig(wp);
                    OnFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 모래", new Color(0.98f, 0.85f, 0.45f));
                    if (!Run.MoundRevealedThisRun && Wallet.Sand >= 5.0)
                    {
                        Run.MoundRevealedThisRun = true;
                        OnToolChanged?.Invoke();
                        OnTipRequested?.Invoke("모래 5개 달성! 하단 [모래 더미]로 본성 앞을 막아 보세요!");
                    }
                }
                else
                {
                    AudioManager?.PlayWater();
                    VfxManager?.PlayWaterSplash(wp);
                    OnFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 물", new Color(0.50f, 0.90f, 0.96f));
                }
            };

            Build.OnBuilt += (idx, id, lv) =>
            {
                var def = Database.GetBuilding(id);
                Vector3 wp = Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width);
                if (State.IsFeverUnlocked)
                    Fever.AddCharge(id == "tower" || id == "sand_gate" || id == "seawall" ? 10f : 6f);
                if (id == "tower" || id == "seawall" || id == "sand_gate" || id == "lighthouse")
                    AudioManager?.PlayHeavyBuild();
                else
                    AudioManager?.PlayBuild();
                VfxManager?.PlayBuildPop(wp);

                if (AppealSystem.HasCitadelSynergy(idx % Grid.Width, idx / Grid.Width))
                {
                    VfxManager?.PlaySparkle(wp, 10);
                    OnFloatingText?.Invoke(idx, $"{def?.DisplayName ?? id} 시너지!", new Color(1f, 0.88f, 0.25f));
                }
                else
                {
                    string label = id == "trench" ? $"도랑 +{Mathf.RoundToInt((float)(def.DigSandReward + State.GetUpgradeLevel("deep_trench") * 4))}" : $"{def?.DisplayName ?? id}!";
                    OnFloatingText?.Invoke(idx, label, new Color(1f, 0.96f, 0.72f));
                }
            };

            Build.OnFlagPlaced += idx =>
            {
                AudioManager?.PlayConfirm();
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width), 12);
                OnFloatingText?.Invoke(idx, "깃발 +20%!", new Color(1f, 0.84f, 0.28f));
            };

            Build.OnBuildRejected += (idx, reason) =>
            {
                AudioManager?.PlayError();
                OnFloatingText?.Invoke(idx, reason, new Color(0.95f, 0.42f, 0.36f));
            };

            Repair.OnRepaired += (idx, healed) =>
            {
                AudioManager?.PlayBuild();
                VfxManager?.PlayBuildPop(Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width));
                OnFloatingText?.Invoke(idx, $"수리 +{Mathf.RoundToInt(healed)}", new Color(0.45f, 0.95f, 0.55f));
            };

            Shells.OnBeforePickup += idx =>
            {
                Vector3 target = Grid.CellToWorldTop(Database.Balance.CoreCastleX, Database.Balance.CoreCastleY) + new Vector3(0f, 1.8f, 0f);
                StructureViews?.LaunchPickupVisual(idx, target);
            };

            Shells.OnShellPicked += (idx, amt, combo) =>
            {
                AudioManager?.PlayShell(combo);
                if (State.IsFeverUnlocked) Fever.AddCharge(8f);
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width), 10);
                OnFloatingText?.Invoke(idx, $"+{amt} 조개", new Color(0.98f, 0.82f, 0.26f));
            };

            Shells.OnBottlePicked += (idx, glass, bonusShells) =>
            {
                AudioManager?.PlayGlass();
                AudioManager?.PlayConfirm();
                if (State.IsFeverUnlocked) Fever.AddCharge(18f);
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width), 20);
                OnFloatingText?.Invoke(idx, $"표류병! 유리 +{glass}", new Color(0.48f, 0.94f, 1.0f));
                OnTipRequested?.Invoke($"표류 유리병! 바다유리 +{glass}, 조개 +{bonusShells}!");
            };

            Damage.OnStructureDamaged += (idx, amt) =>
            {
                StructureViews?.PlayHitRecoil(idx);
            };

            Damage.OnStructureCollapsed += (idx, oldId) =>
            {
                StructuresCollapsedThisWave++;
                AudioManager?.PlayCollapse();
                VfxManager?.PlayCollapseDust(Grid.CellToWorldCenter(idx % Grid.Width, idx / Grid.Width));
                OnFloatingText?.Invoke(idx, "무너짐!", new Color(0.95f, 0.38f, 0.30f));
            };

            Damage.OnCoreCastleCollapsed += HandleCoreCastleCollapsed;

            WaveDirector.OnWaveSurgeStarted += spec =>
            {
                StructuresCollapsedThisWave = 0;
                bool big = spec.IsBigWave || spec.IsHighTideWave || spec.IsGreatTide || spec.IsBossWave;
                AudioManager?.PlayWaveCrash(big);
                CameraRig.TriggerShake(big ? 0.24f : 0.10f, big ? 0.55f : 0.30f);
                if (big && !Run.IsPaused && !Run.IsSettling && !Run.IsInShop)
                    _hitstopTimer = 0.048f;

                int step = Mathf.Max(1, WaveDirector.Solver.FloodedCount / 18);
                for (int i = 0; i < WaveDirector.Solver.FloodedCount; i += step)
                {
                    int idx = WaveDirector.Solver.FloodedOrder[i];
                    if (WaveDirector.Solver.IsEdge[idx])
                        VfxManager?.PlayWaveFoam(Grid.CellToWorldCenter(idx % Grid.Width, idx / Grid.Width));
                }

                if (spec.IsGreatTide)
                    OnTipRequested?.Invoke("최후의 대조수! 본성을 지켜 내세요!");
                else if (spec.IsBossWave && spec.IsHighTideWave)
                    OnTipRequested?.Invoke("보스 만조 파도가 밀려옵니다!");
                else if (spec.IsHighTideWave)
                    OnTipRequested?.Invoke("마지막 만조 파도예요!");
            };

            WaveDirector.OnWaveImpactCompleted += (spec, isFinal) =>
            {
                Run.TutorialFirstWaveDone = true;
                if (Run.CoreCollapsedThisRun) return;
                Run.WavesClearedThisRun = Mathf.Min(TideClock.TotalWaves, Run.WavesClearedThisRun + 1);

                if (!isFinal)
                {
                    if (StructuresCollapsedThisWave == 0)
                    {
                        AppealSystem.DefenseStreak = Mathf.Min(10, AppealSystem.DefenseStreak + 1);
                        AppealSystem.MarkDirty();
                    }
                    else
                    {
                        AppealSystem.DefenseStreak = 0;
                        AppealSystem.MarkDirty();
                    }
                }

                if (State.AreShellsUnlocked)
                {
                    float bonusMult = spec.IsEarlyCalled ? (1f + Database.Balance.EarlyWaveShellBonus) : 1f;
                    int dropped = Shells.SpawnFromWave(WaveDirector.Solver, spec.Volume, bonusMult);
                    if (dropped > 0 && !isFinal)
                    {
                        string earlyTag = spec.IsEarlyCalled ? " (조기 +50%)" : "";
                        OnTipRequested?.Invoke($"조개 {dropped}개 도착{earlyTag}!");
                    }
                }
            };

            WaveDirector.OnFinalFlattenComplete += () => FinishRunAndSettle(true);

            Shop.OnUpgraded += (u, lv) =>
            {
                AudioManager?.PlayGlass();
                OnToolChanged?.Invoke();
                _ = SaveGameAsync();
            };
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
            Run.ResetForNewRun();
            Fever.Reset();
            ActiveSkills.ResetForRun();
            AppealSystem.DefenseStreak = 0;
            _hitstopTimer = 0f;

            int beachTier = State.GetBeachTier();
            bool expandedNow = (_lastStartedTier >= 0 && beachTier > _lastStartedTier);
            _lastStartedTier = beachTier;

            Grid.ResetGrid(beachTier);
            WaveDirector.ResetState();
            Shells.ClearAll();

            // Place core castle starter mound at exact same spot every run
            int cx = Database.Balance.CoreCastleX;
            int cy = Database.Balance.CoreCastleY;
            int coreIdx = Grid.Index(cx, cy);
            var mound = Database.GetBuilding("mound");
            float coreHp = Database.Balance.CoreCastleBaseHp * Mathf.Pow(1.30f, State.GetUpgradeLevel("core_shield")) * Build.GetDurabilityMultiplier();
            Grid.Cells[coreIdx].StructureId = "mound";
            Grid.Cells[coreIdx].StructureLevel = 1;
            Grid.Cells[coreIdx].StructureHeightCm = mound != null ? mound.HeightPerLevelCm : 12f;
            Grid.Cells[coreIdx].MaxHp = coreHp;
            Grid.Cells[coreIdx].Hp = coreHp;
            Grid.Cells[coreIdx].IsCoreCastle = true;

            int earlyLv = State.GetUpgradeLevel("early_start");
            double startSand = Database.Balance.BaseStartSand + (earlyLv > 0 ? 25.0 * Math.Pow(1.85, earlyLv) : 0.0);
            double startWater = State.IsWaterUnlocked ? (earlyLv > 0 ? 10.0 * Math.Pow(1.85, earlyLv) : 4.0) : 0.0;
            Wallet.ResetForRun(startSand, startWater, 0.0);
            Run.MoundRevealedThisRun = startSand >= 5.0 || State.HasCompletedFirstRun;

            HelperSystem.ResetForRun();
            AppealSystem.Recalculate();

            int longEbbLv = State.GetUpgradeLevel("long_ebb");
            TideClock.StartNewRun(State.CurrentStage, longEbbLv);
            TideClock.IsPaused = false;

            var tideData = Database.GetTide(State.CurrentStage);
            SkyController.ApplyTide(tideData, true);
            StructureViews.SetNightMode(tideData.IsNightFinale);
            StructureViews.SyncAll();
            StructureViews.PlaceStarterProps(cx, cy);
            AgentViews.SyncAgents();
            EnvironmentManager?.RefreshBoundaryMarkers();
            TerrainBuilder.RebuildMesh(true);
            if (expandedNow) CameraRig.PlayExpansionZoomOut(beachTier);
            else CameraRig.SnapToBeachTier(beachTier, false);

            Time.timeScale = TimeSpeed;
            OnNewRunStarted?.Invoke();
            OnToolChanged?.Invoke();

            if (State.CurrentStage == 1 && !State.HasCompletedFirstRun)
                OnTipRequested?.Invoke("해변을 클릭해 모래를 모아 보세요!");
            else if (expandedNow)
                OnTipRequested?.Invoke($"새 해변 개방! {State.GetBeachTierLabel()}에 도착했어요!");
            else if (State.CurrentStage % 10 == 0)
                OnTipRequested?.Invoke($"스테이지 {State.CurrentStage} 보스 만조! 끝까지 버텨 내세요!");
            else
                OnTipRequested?.Invoke($"스테이지 {State.CurrentStage} 시작 - {State.GetBeachTierLabel()}");
        }

        public void SelectStageAndStart(int stage)
        {
            State.CurrentStage = Mathf.Clamp(stage, 1, State.HighestUnlockedStage);
            Run.IsInShop = false;
            Run.IsSettling = false;
            Run.IsEndingShown = false;
            _ = SaveGameAsync();
            StartRun();
        }

        public void OpenSkillTree()
        {
            Run.IsSettling = false;
            Run.IsInShop = true;
            TideClock.IsPaused = true;
            OnOpenSkillTree?.Invoke();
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
            LastSettlement = Settlement.ComputeAndGrant(victory, Run.WavesClearedThisRun, TideClock.TotalWaves);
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

        public void OpenGlassShopFromSettlement()
        {
            OpenSkillTree();
        }

        public void StartNextTideFromShop()
        {
            Run.IsInShop = false;
            Run.IsEndingShown = false;
            _ = SaveGameAsync();
            StartRun();
        }

        public void SelectTool(string toolId)
        {
            if (string.IsNullOrEmpty(toolId)) toolId = "dig";
            Run.ActiveToolId = toolId;
            AudioManager?.PlayUiClick();
            OnToolChanged?.Invoke();
        }

        public IReadOnlyList<string> GetVisibleToolOrder()
        {
            _visibleToolOrder.Clear();
            _visibleToolOrder.Add("dig");
            if (Run.MoundRevealedThisRun || State.HasCompletedFirstRun)
                _visibleToolOrder.Add("mound");
            if (State.IsWaterUnlocked)
            {
                _visibleToolOrder.Add("water");
                _visibleToolOrder.Add("repair");
            }
            foreach (var bDef in Database.Buildings)
            {
                if (bDef == null || bDef.Id == "mound") continue;
                if (Build.IsBuildingUnlocked(bDef))
                    _visibleToolOrder.Add(bDef.Id);
            }
            return _visibleToolOrder;
        }

        public bool IsCurrentToolDraggable()
        {
            if (!State.CanUseDragBuild) return false;
            var b = Database?.GetBuilding(Run.ActiveToolId);
            return b != null && b.IsDraggable;
        }

        public bool IsCurrentToolRepeatable()
        {
            if (!State.CanUseHoldDig) return false;
            return Run.ActiveToolId == "dig" || Run.ActiveToolId == "water";
        }

        private void HandleHotkey(int slot)
        {
            var order = GetVisibleToolOrder();
            int idx = slot - 1;
            if (idx >= 0 && idx < order.Count)
                SelectTool(order[idx]);
        }

        private void HandleSkillHotkey(int slot)
        {
            if (slot == 1) TryUseRapidTamp();
            else if (slot == 2) TryUseWaveBreaker();
        }

        private void HandleCellHovered(int x, int y)
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return;
            if (State.CanUseSweepPickup && State.AreShellsUnlocked)
            {
                Shells.TrySweepAround(x, y, 1);
            }
        }

        private void HandleCellClicked(int x, int y)
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return;

            if (State.AreShellsUnlocked && Shells.TryPickShell(x, y)) return;

            string tool = Run.ActiveToolId;
            if (tool == "dig")
            {
                int idx = Grid.Index(x, y);
                ref Cell c = ref Grid.Cells[idx];
                if (c.IsStandingStructure && c.Hp < c.MaxHp * 0.85f && Repair.TryManualRepair(x, y))
                    return;
                if (State.IsWaterUnlocked && Grid.IsWaterSourceCell(x, y) && !c.IsStandingStructure)
                    Harvester.HarvestWater(x, y);
                else
                    Harvester.HarvestSand(x, y);
                return;
            }
            if (tool == "water")
            {
                if (!State.IsWaterUnlocked) return;
                if (!Harvester.HarvestWater(x, y))
                {
                    AudioManager?.PlayError();
                    OnFloatingText?.Invoke(Grid.Index(x, y), "물가를 클릭해요!", new Color(0.55f, 0.85f, 0.95f));
                }
                return;
            }
            if (tool == "repair")
            {
                if (!Repair.TryManualRepair(x, y))
                    OnFloatingText?.Invoke(Grid.Index(x, y), "수리할 곳을 눌러요", new Color(0.95f, 0.82f, 0.55f));
                return;
            }

            if (!Build.TryBuild(tool, x, y, true))
            {
                int idx = Grid.Index(x, y);
                if (Repair.CanRepairCell(idx)) Repair.TryManualRepair(x, y);
            }
        }

        private void HandleLineDrag(List<Vector2Int> cells)
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return;
            Build.BuildLine(Run.ActiveToolId, cells);
        }

        public bool TryBuyEquipmentTool(string toolId)
        {
            var tool = Database.GetTool(toolId);
            if (tool == null) return false;
            if (tool.Kind == ToolKind.Sand)
            {
                var cur = Database.GetTool(Run.EquippedSandToolId);
                if (cur != null && cur.TierIndex >= tool.TierIndex) return false;
            }
            else
            {
                var cur = Database.GetTool(Run.EquippedWaterToolId);
                if (cur != null && cur.TierIndex >= tool.TierIndex) return false;
            }

            if (!Wallet.TrySpend(0, 0, tool.ShellCost)) return false;
            if (tool.Kind == ToolKind.Sand) Run.EquippedSandToolId = tool.Id;
            else Run.EquippedWaterToolId = tool.Id;

            AudioManager?.PlayConfirm();
            OnToolChanged?.Invoke();
            return true;
        }

        public void SetPaused(bool paused)
        {
            Run.IsPaused = paused;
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
            foreach (var u in Database.Upgrades)
            {
                if (u != null && !string.IsNullOrEmpty(u.Id))
                    State.SetUpgradeLevel(u.Id, Mathf.Max(1, u.MaxLevel));
            }
            State.HighestUnlockedStage = 50;
            State.HasCompletedFirstRun = true;
            State.NotifyChanged();
            Run.MoundRevealedThisRun = true;
            Grid.SetActiveTier(State.GetBeachTier());
            CameraRig.SnapToBeachTier(State.GetBeachTier(), true);
            EnvironmentManager?.RefreshBoundaryMarkers();
            TerrainBuilder.RebuildMesh(true);
            OnToolChanged?.Invoke();
        }

        public async Awaitable SaveGameAsync()
        {
            if (SessionContext.Repository == null || SessionContext.Auth == null || State == null) return;
            var res = await SessionContext.Repository.SaveAsync(SessionContext.Auth.UserId, SessionContext.Auth.AccessToken, State.ToSaveData());
            SaveStatusText = res.StatusMessage;
        }

        public void ReturnToTitle()
        {
            Time.timeScale = 1f;
            _ = SaveGameAsync();
            SceneManager.LoadScene("TitleScene");
        }

        public void ResetSaveCompletely()
        {
            SessionContext.Repository?.ClearLocal();
            State.ResetAll();
            StartRun();
        }

        private void Update()
        {
            if (!IsReady) return;

            if (_hitstopTimer > 0f)
            {
                _hitstopTimer -= Time.unscaledDeltaTime;
                Time.timeScale = 0.08f;
                if (_hitstopTimer <= 0f && !Run.IsPaused && !Run.IsSettling && !Run.IsInShop)
                    Time.timeScale = TimeSpeed;
            }

            if (!Run.IsPaused && !Run.IsSettling && !Run.IsInShop)
            {
                if (State.IsFeverUnlocked) Fever.Tick(Time.deltaTime);
                ActiveSkills?.Tick(Time.deltaTime);
            }

            AudioManager?.SetTideProgress(TideClock.NormalizedProgress);
            EnvironmentManager?.SetSeaLevel(TideClock.SeaLevelCm);

            if (PlacementPreview != null && GridInput != null)
            {
                if (!Run.IsPaused && !Run.IsSettling && !Run.IsInShop && GridInput.PreviewCells.Count > 0)
                {
                    bool valid = true;
                    string t = Run.ActiveToolId;
                    if (t != "dig" && t != "water" && t != "repair")
                    {
                        var p0 = GridInput.PreviewCells[0];
                        valid = Build.CanPlace(t, p0.x, p0.y, out _, out _);
                    }
                    else if (t == "water")
                    {
                        var p0 = GridInput.PreviewCells[0];
                        valid = Grid.IsWaterSourceCell(p0.x, p0.y);
                    }
                    PlacementPreview.Show(GridInput.PreviewCells, valid);
                }
                else
                {
                    PlacementPreview.HideAll();
                }
            }

            _autoSaveTimer += Time.unscaledDeltaTime;
            if (_autoSaveTimer >= 60f)
            {
                _autoSaveTimer = 0f;
                _ = SaveGameAsync();
            }
        }
    }
}
