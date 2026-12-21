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
        public event Action OnNewRunStarted;
        public event Action OnToolChanged;

        private float _autoSaveTimer;
        private readonly string[] _hotkeyToolOrder =
        {
            "dig", "water", "repair", "mound", "tower", "wall", "sand_gate", "trench", "seawall", "pier"
        };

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

            HelperSystem.Initialize(Database, State, Run, Wallet, Repair, () => Fever.CurrentMultiplier);
            Build = new BuildSystem(Database, State, Run, Grid, Wallet, () => HelperSystem.GetCount("grandma"));
            AppealSystem.Initialize(Database, State, Run, Grid, Wallet, () => Fever.CurrentMultiplier);
            Settlement = new SettlementSystem(Database, State, Run, Grid, Wallet, AppealSystem);
            Shop = new UpgradeShopSystem(Database, State);

            TerrainBuilder.Initialize(Grid, ToonSandMaterial);
            CameraRig.Initialize(Grid, Database.Balance);
            TideClock.Initialize(Database);
            WaveDirector.Initialize(Database, Grid, TideClock, Damage, State);
            WaterRenderer.Initialize(Grid, TideClock, OceanTransform, LandWaterFilter, OceanWaterMaterial, LandWaterMaterial);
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
            GridInput.OnLineDragCommitted += HandleLineDrag;
            GridInput.OnRightClickCancel += () => SelectTool("dig");
            GridInput.OnHotkeyPressed += HandleHotkey;

            Fever.OnFeverStarted += () =>
            {
                AudioManager?.PlayConfirm();
                OnTipRequested?.Invoke("황금 썰물 피버 발동! 10초 동안 모든 생산·채집 x2!");
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(Database.Balance.CoreCastleX, Database.Balance.CoreCastleY), 24);
            };

            Harvester.OnHarvested += (idx, kind, amt) =>
            {
                float bonus = Fever.IsActive ? Fever.MultiplierWhenActive - 1f : 0f;
                if (bonus > 0f)
                {
                    if (kind == ResourceKind.Sand) Wallet.AddSand(amt * bonus, false);
                    else Wallet.AddWater(amt * bonus, false);
                }
                double shown = amt * (1f + bonus);
                Fever.AddCharge(5f);

                Vector3 wp = Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width);
                if (kind == ResourceKind.Sand)
                {
                    AudioManager?.PlayDig();
                    VfxManager?.PlaySandDig(wp);
                    OnFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 모래", new Color(0.98f, 0.85f, 0.45f));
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
                    string label = id == "trench" ? "도랑 +8 모래" : $"{def?.DisplayName ?? id}!";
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

            Shells.OnShellPicked += (idx, amt, combo) =>
            {
                AudioManager?.PlayShell(combo);
                Fever.AddCharge(8f);
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width), 10);
                OnFloatingText?.Invoke(idx, $"+{amt} 조개", new Color(0.98f, 0.82f, 0.26f));
            };

            Shells.OnBottlePicked += (idx, glass, bonusShells) =>
            {
                AudioManager?.PlayGlass();
                AudioManager?.PlayConfirm();
                Fever.AddCharge(18f);
                VfxManager?.PlaySparkle(Grid.CellToWorldTop(idx % Grid.Width, idx / Grid.Width), 20);
                OnFloatingText?.Invoke(idx, $"표류병! 유리 +{glass}", new Color(0.48f, 0.94f, 1.0f));
                OnTipRequested?.Invoke($"반짝이는 표류 유리병을 주웠어요! 영구 바다유리 +{glass}, 조개 +{bonusShells}!");
            };

            Damage.OnStructureCollapsed += (idx, oldId) =>
            {
                StructuresCollapsedThisWave++;
                AudioManager?.PlayCollapse();
                VfxManager?.PlayCollapseDust(Grid.CellToWorldCenter(idx % Grid.Width, idx / Grid.Width));
                OnFloatingText?.Invoke(idx, "무너짐!", new Color(0.95f, 0.38f, 0.30f));
            };

            WaveDirector.OnWaveSurgeStarted += spec =>
            {
                StructuresCollapsedThisWave = 0;
                bool big = spec.IsBigWave || spec.IsHighTideWave || spec.IsGreatTide;
                AudioManager?.PlayWaveCrash(big);
                CameraRig.TriggerShake(big ? 0.22f : 0.09f, big ? 0.65f : 0.35f);

                // Emit crisp white foam along leading flooded wave edge
                int step = Mathf.Max(1, WaveDirector.Solver.FloodedCount / 16);
                for (int i = 0; i < WaveDirector.Solver.FloodedCount; i += step)
                {
                    int idx = WaveDirector.Solver.FloodedOrder[i];
                    if (WaveDirector.Solver.IsEdge[idx])
                        VfxManager?.PlayWaveFoam(Grid.CellToWorldCenter(idx % Grid.Width, idx / Grid.Width));
                }

                if (spec.IsGreatTide)
                    OnTipRequested?.Invoke("대조수가 밀려와요! 등대와 방파제로 본성을 지켜 주세요!");
                else if (spec.IsHighTideWave)
                    OnTipRequested?.Invoke("만조 큰 파도예요! 살아남은 성만큼 바다유리를 받아요!");
                else if (spec.IsBigWave)
                    OnTipRequested?.Invoke("5번째 큰 파도예요! 방파제와 도랑이 활약해요.");
            };

            WaveDirector.OnWaveImpactCompleted += (spec, isFinal) =>
            {
                Run.TutorialFirstWaveDone = true;
                if (!isFinal)
                {
                    if (StructuresCollapsedThisWave == 0)
                    {
                        AppealSystem.DefenseStreak = Mathf.Min(10, AppealSystem.DefenseStreak + 1);
                        AppealSystem.MarkDirty();
                        OnTipRequested?.Invoke($"무피해 방어 {AppealSystem.DefenseStreak}연속! 조개 수입 +{AppealSystem.DefenseStreak * 10}%!");
                    }
                    else
                    {
                        AppealSystem.DefenseStreak = 0;
                        AppealSystem.MarkDirty();
                    }
                }

                float bonusMult = spec.IsEarlyCalled ? (1f + Database.Balance.EarlyWaveShellBonus) : 1f;
                int dropped = Shells.SpawnFromWave(WaveDirector.Solver, spec.Volume, bonusMult);
                if (dropped > 0 && !isFinal)
                {
                    string earlyTag = spec.IsEarlyCalled ? " (조기 호출 보너스 +50%!)" : "";
                    OnTipRequested?.Invoke($"파도가 조개 {dropped}개를 남겼어요{earlyTag}. 반짝이는 보상을 클릭해요!");
                }
            };

            WaveDirector.OnFinalFlattenComplete += FinishRunAndSettle;

            Shop.OnUpgraded += (u, lv) =>
            {
                AudioManager?.PlayGlass();
                if (u.EffectType == UpgradeEffectType.BeachExpand)
                {
                    Grid.SetActiveTier(State.GetBeachTier());
                    CameraRig.SnapToBeachTier(State.GetBeachTier(), true);
                    EnvironmentManager?.RefreshBoundaryMarkers();
                }
                _ = SaveGameAsync();
            };
        }

        public void StartRun()
        {
            Run.ResetForNewRun();
            Fever.Reset();
            AppealSystem.DefenseStreak = 0;

            int beachTier = State.GetBeachTier();
            Grid.ResetGrid(beachTier);
            WaveDirector.ResetState();
            Shells.ClearAll();

            // Place core castle starter mound at exact same spot every run
            int cx = Database.Balance.CoreCastleX;
            int cy = Database.Balance.CoreCastleY;
            int coreIdx = Grid.Index(cx, cy);
            var mound = Database.GetBuilding("mound");
            Grid.Cells[coreIdx].StructureId = "mound";
            Grid.Cells[coreIdx].StructureLevel = 1;
            Grid.Cells[coreIdx].StructureHeightCm = mound != null ? mound.HeightPerLevelCm : 10f;
            Grid.Cells[coreIdx].MaxHp = mound != null ? mound.HpPerLevel : 15f;
            Grid.Cells[coreIdx].Hp = Grid.Cells[coreIdx].MaxHp;
            Grid.Cells[coreIdx].IsCoreCastle = true;

            // Starter resources so players can build within 5 seconds!
            int earlyLv = State.GetUpgradeLevel("early_start");
            double startSand = Database.Balance.BaseStartSand + (earlyLv > 0 ? 50.0 * Math.Pow(2.0, earlyLv) : 0.0);
            double startWater = Database.Balance.BaseStartWater + (earlyLv > 0 ? 15.0 * Math.Pow(2.0, earlyLv) : 0.0);
            Wallet.ResetForRun(startSand, startWater, 0.0);

            HelperSystem.ResetForRun();
            AppealSystem.Recalculate();

            int longEbbLv = State.GetUpgradeLevel("long_ebb");
            TideClock.StartNewRun(State.TideNumber, longEbbLv);
            TideClock.IsPaused = false;

            var tideData = Database.GetTide(State.TideNumber);
            SkyController.ApplyTide(tideData, true);
            StructureViews.SetNightMode(tideData.IsNightFinale);
            StructureViews.SyncAll();
            StructureViews.PlaceStarterProps(cx, cy);
            AgentViews.SyncAgents();
            EnvironmentManager?.RefreshBoundaryMarkers();
            TerrainBuilder.RebuildMesh(true);
            CameraRig.SnapToBeachTier(beachTier, false);

            Time.timeScale = TimeSpeed;
            OnNewRunStarted?.Invoke();
            OnToolChanged?.Invoke();

            if (State.TideNumber == 1)
                OnTipRequested?.Invoke("해변을 클릭해 모래·물을 모으거나 바로 성벽과 성탑을 지어 보세요!");
            else if (State.TideNumber == 12)
                OnTipRequested?.Invoke("마지막 대조수! 등대와 성문·방파제로 해변 도시를 지켜요!");
            else
                OnTipRequested?.Invoke($"{State.TideNumber}번째 밀물 시작! {tideData.UnlockSummary}");
        }

        public void CallWaveEarly()
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return;
            if (WaveDirector.Phase != WavePhase.Idle || TideClock.HighTideTriggered) return;
            Fever.AddCharge(20f);
            AudioManager?.PlayConfirm();
            TideClock.TriggerWaveNow(true);
            OnTipRequested?.Invoke("파도를 미리 불렀어요! 조개 드롭 +50%, 피버 +20!");
        }

        private void FinishRunAndSettle()
        {
            Run.IsSettling = true;
            TideClock.IsPaused = true;
            LastSettlement = Settlement.ComputeAndGrant();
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
            Run.IsSettling = false;
            Run.IsInShop = true;
            TideClock.IsPaused = true;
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

        public bool IsCurrentToolDraggable()
        {
            var b = Database?.GetBuilding(Run.ActiveToolId);
            return b != null && b.IsDraggable;
        }

        public bool IsCurrentToolRepeatable()
        {
            return Run.ActiveToolId == "dig" || Run.ActiveToolId == "water";
        }

        private void HandleHotkey(int slot)
        {
            if (slot >= 1 && slot <= _hotkeyToolOrder.Length)
                SelectTool(_hotkeyToolOrder[slot - 1]);
        }

        private void HandleCellClicked(int x, int y)
        {
            if (Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown) return;

            // Shell / drift bottle pickups always have top priority
            if (Shells.TryPickShell(x, y)) return;

            string tool = Run.ActiveToolId;
            if (tool == "dig")
            {
                int idx = Grid.Index(x, y);
                ref Cell c = ref Grid.Cells[idx];
                // Smart Hand: repairs damaged structure first, collects water at shoreline, else digs sand!
                if (c.IsStandingStructure && c.Hp < c.MaxHp * 0.85f && Repair.TryManualRepair(x, y))
                    return;
                if (Grid.IsWaterSourceCell(x, y) && !c.IsStandingStructure)
                    Harvester.HarvestWater(x, y);
                else
                    Harvester.HarvestSand(x, y);
                return;
            }
            if (tool == "water")
            {
                if (!Harvester.HarvestWater(x, y))
                {
                    AudioManager?.PlayError();
                    OnFloatingText?.Invoke(Grid.Index(x, y), "물가(바다/웅덩이)를 클릭해요!", new Color(0.55f, 0.85f, 0.95f));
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
            State.SetUpgradeLevel("beach_expand", 3);
            State.SetUpgradeLevel("read_sea", 2);
            State.SetUpgradeLevel("unlock_flag", 1);
            State.SetUpgradeLevel("unlock_house", 1);
            State.SetUpgradeLevel("unlock_sandbag", 1);
            State.SetUpgradeLevel("unlock_seawall", 1);
            State.SetUpgradeLevel("unlock_drain", 1);
            State.SetUpgradeLevel("unlock_shell_decor", 1);
            State.SetUpgradeLevel("unlock_lighthouse", 1);
            State.SetUpgradeLevel("unlock_gate", 1);
            State.SetUpgradeLevel("unlock_pier", 1);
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

            if (!Run.IsPaused && !Run.IsSettling && !Run.IsInShop)
                Fever.Tick(Time.deltaTime);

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
