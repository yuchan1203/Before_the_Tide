using System;
using System.Collections.Generic;
using BeforeTheTide.Audio;
using BeforeTheTide.Build;
using BeforeTheTide.Core;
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
        public SkyAndLightingController SkyController;
        public AudioManager AudioManager;
        public GameUiController HudController;
        public Transform OceanTransform;
        public MeshFilter LandWaterFilter;
        public Transform StructuresRoot;
        public Transform AgentsRoot;
        public Transform ShellDropsRoot;
        public Transform PropsRoot;
        public Light SunLight;

        public GameDesignDatabase Database { get; private set; }
        public GameState State { get; private set; }
        public RunState Run { get; private set; }
        public BeachGrid Grid { get; private set; }
        public Wallet Wallet { get; private set; }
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
            "dig", "water", "repair", "mound", "tower", "wall", "trench", "sandbag", "seawall", "flag"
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
            {
                SessionContext.Database = await SessionContext.DesignProvider.LoadAsync();
            }
            Database = SessionContext.Database;

            State = new GameState();
            Run = new RunState();

            SaveData loaded = SessionContext.InitialSaveData;
            if (loaded == null)
            {
                loaded = await SessionContext.Repository.LoadAsync(SessionContext.Auth.UserId, SessionContext.Auth.AccessToken);
            }
            State.LoadFromSaveData(loaded);

            if (AudioManager != null)
            {
                AudioManager.UnlockAndStartAmbience();
                AudioManager.SetVolumes(State.MusicVolume, State.SfxVolume);
            }

            Grid = new BeachGrid(Database.Balance);
            Wallet = new Wallet();
            Harvester = new ClickHarvester(Database, State, Run, Wallet, Grid);
            Damage = new DamageSystem(Database, Grid);
            Repair = new RepairSystem(Database, Grid, Wallet);
            Shells = new ShellDrops(Database, State, Grid, Wallet);

            HelperSystem.Initialize(Database, State, Run, Wallet, Repair);
            Build = new BuildSystem(Database, State, Run, Grid, Wallet, () => HelperSystem.GetCount("grandma"));
            AppealSystem.Initialize(Database, State, Run, Grid, Wallet);
            Settlement = new SettlementSystem(Database, State, Run, Grid, Wallet, AppealSystem);
            Shop = new UpgradeShopSystem(Database, State);

            TerrainBuilder.Initialize(Grid, ToonSandMaterial);
            CameraRig.Initialize(Grid, Database.Balance);
            TideClock.Initialize(Database);
            WaveDirector.Initialize(Database, Grid, TideClock, Damage, State);
            WaterRenderer.Initialize(Grid, TideClock, OceanTransform, LandWaterFilter, OceanWaterMaterial, LandWaterMaterial);
            StructureViews.Initialize(Grid, ToonSandMaterial, StructuresRoot, ShellDropsRoot, PropsRoot);
            PlacementPreview.Initialize(Grid);
            AgentViews.Initialize(Database, Grid, HelperSystem, AppealSystem, ToonSandMaterial, AgentsRoot);
            SkyController.Initialize(SunLight, CameraRig.Camera);

            GridInput.Initialize(
                Grid,
                CameraRig.Camera,
                IsCurrentToolDraggable,
                IsCurrentToolRepeatable,
                () => Run.IsPaused || Run.IsSettling || Run.IsInShop || Run.IsEndingShown);

            BindEvents();

            if (HudController != null)
            {
                HudController.Initialize(this);
            }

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

            Harvester.OnHarvested += (idx, kind, amt) =>
            {
                if (kind == ResourceKind.Sand)
                {
                    AudioManager?.PlayDig();
                    OnFloatingText?.Invoke(idx, $"+{NumberFormat.Format(amt)} 모래", new Color(0.95f, 0.85f, 0.55f));
                }
                else
                {
                    AudioManager?.PlayWater();
                    OnFloatingText?.Invoke(idx, $"+{NumberFormat.Format(amt)} 물", new Color(0.50f, 0.86f, 0.90f));
                }
            };

            Build.OnBuilt += (idx, id, lv) =>
            {
                var def = Database.GetBuilding(id);
                AudioManager?.PlayBuild();
                string label = id == "trench" ? "도랑 +8 모래" : $"{def?.DisplayName ?? id}!";
                OnFloatingText?.Invoke(idx, label, new Color(1f, 0.95f, 0.72f));
            };

            Build.OnFlagPlaced += idx =>
            {
                AudioManager?.PlayBuild();
                OnFloatingText?.Invoke(idx, "깃발 +20%!", new Color(1f, 0.84f, 0.28f));
            };

            Build.OnBuildRejected += (idx, reason) =>
            {
                OnFloatingText?.Invoke(idx, reason, new Color(0.95f, 0.42f, 0.36f));
            };

            Repair.OnRepaired += (idx, healed) =>
            {
                AudioManager?.PlayBuild();
                OnFloatingText?.Invoke(idx, $"수리 +{Mathf.RoundToInt(healed)}", new Color(0.45f, 0.95f, 0.55f));
            };

            Shells.OnShellPicked += (idx, amt, combo) =>
            {
                AudioManager?.PlayShell(combo);
                OnFloatingText?.Invoke(idx, $"+{amt} 조개", new Color(0.98f, 0.82f, 0.26f));
            };

            Damage.OnStructureCollapsed += (idx, oldId) =>
            {
                AudioManager?.PlayCollapse();
                OnFloatingText?.Invoke(idx, "무너짐!", new Color(0.95f, 0.38f, 0.30f));
            };

            WaveDirector.OnWaveSurgeStarted += spec =>
            {
                bool big = spec.IsBigWave || spec.IsHighTideWave || spec.IsGreatTide;
                AudioManager?.PlayWaveCrash(big);
                CameraRig.TriggerShake(big ? 0.22f : 0.08f, big ? 0.65f : 0.35f);
                if (spec.IsGreatTide)
                    OnTipRequested?.Invoke("대조수가 밀려와요! 본성을 꼭 지켜 주세요!");
                else if (spec.IsHighTideWave)
                    OnTipRequested?.Invoke("만조 큰 파도예요! 버티는 성만큼 바다유리를 받아요!");
                else if (spec.IsBigWave)
                    OnTipRequested?.Invoke("5번째 큰 파도예요! 방파제와 도랑이 빛을 발해요.");
            };

            WaveDirector.OnWaveImpactCompleted += (spec, isFinal) =>
            {
                Run.TutorialFirstWaveDone = true;
                int dropped = Shells.SpawnFromWave(WaveDirector.Solver, spec.Volume);
                if (dropped > 0 && !isFinal)
                    OnTipRequested?.Invoke($"파도가 조개 {dropped}개를 남겼어요. 반짝이는 조개를 클릭해 줍자!");
            };

            WaveDirector.OnFinalFlattenComplete += FinishRunAndSettle;

            Shop.OnUpgraded += (u, lv) =>
            {
                AudioManager?.PlayGlass();
                if (u.EffectType == UpgradeEffectType.BeachExpand)
                {
                    Grid.SetActiveTier(State.GetBeachTier());
                    CameraRig.SnapToBeachTier(State.GetBeachTier(), true);
                }
                _ = SaveGameAsync();
            };
        }

        public void StartRun()
        {
            Run.ResetForNewRun();
            int beachTier = State.GetBeachTier();
            Grid.ResetGrid(beachTier);
            WaveDirector.ResetState();
            Shells.ClearAll();

            // Place core castle starter mound at the exact same spot every run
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

            // Early start bonus from permanent upgrade
            int earlyLv = State.GetUpgradeLevel("early_start");
            double startSand = earlyLv > 0 ? 50.0 * Math.Pow(2.0, earlyLv) : 0.0;
            double startWater = earlyLv > 0 ? 15.0 * Math.Pow(2.0, earlyLv) : 0.0;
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
            TerrainBuilder.RebuildMesh(true);
            CameraRig.SnapToBeachTier(beachTier, false);

            Time.timeScale = TimeSpeed;
            OnNewRunStarted?.Invoke();
            OnToolChanged?.Invoke();

            if (State.TideNumber == 1)
                OnTipRequested?.Invoke("해변 아무 칸이나 클릭해서 모래를 퍼 볼까요?");
            else if (State.TideNumber == 12)
                OnTipRequested?.Invoke("마지막 12번째 대조수예요! 등대와 도시가 노을 속에 버텨요.");
            else
                OnTipRequested?.Invoke($"{State.TideNumber}번째 밀물 시작! {tideData.UnlockSummary}");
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

            // Shell pickups always get priority on click!
            if (Shells.TryPickShell(x, y)) return;

            string tool = Run.ActiveToolId;
            if (tool == "dig")
            {
                if (Grid.IsWaterSourceCell(x, y) && !Grid.Cells[Grid.Index(x, y)].IsStandingStructure)
                    Harvester.HarvestWater(x, y);
                else
                    Harvester.HarvestSand(x, y);
                return;
            }
            if (tool == "water")
            {
                if (!Harvester.HarvestWater(x, y))
                    OnFloatingText?.Invoke(Grid.Index(x, y), "물가(바다/웅덩이)를 클릭해요!", new Color(0.55f, 0.85f, 0.95f));
                return;
            }
            if (tool == "repair")
            {
                if (!Repair.TryManualRepair(x, y))
                    OnFloatingText?.Invoke(Grid.Index(x, y), "수리할 곳을 눌러요", new Color(0.95f, 0.82f, 0.55f));
                return;
            }

            // Otherwise try building; if cell is damaged and same/blocked, allow quick repair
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

            AudioManager?.PlayBuild();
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
            Grid.SetActiveTier(State.GetBeachTier());
            CameraRig.SnapToBeachTier(State.GetBeachTier(), true);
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

            AudioManager?.SetTideProgress(TideClock.NormalizedProgress);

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
