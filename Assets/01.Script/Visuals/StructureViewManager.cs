using System.Collections.Generic;
using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    public class StructureViewManager : MonoBehaviour
    {
        private class ViewEntry
        {
            public GameObject Root;
            public string Signature;
            public float SpawnTime = -1f;     // seconds into the drop; negative values are the line-build delay
            public bool Spawning;
            public bool AnnounceLanding;
            public float HitRecoilTimer;
            public Quaternion BaseRotation;
            public StructureHpBarView HpBar;
            public Transform LighthouseBeam;
            public bool IsDamagedMat;
            public string StructureId;
            public int Level;
        }

        private sealed class FallingView
        {
            public Transform Root;
            public Vector3 From;
            public Quaternion FromRotation;
            public float Time;
            public float Lean;
        }

        private const float DropSec = 0.13f;
        private const float SettleSec = 0.24f;
        private const float DropHeight = 0.62f;
        private const float LineStaggerSec = 0.045f;
        private const float RecoilSec = 0.26f;
        private const float CollapseSec = 0.42f;

        /// <summary>A structure the player just built touched the sand (cell index).</summary>
        public event System.Action<int> OnLanded;

        private readonly List<FallingView> _falling = new List<FallingView>(16);
        private int _spawnFrame = -1;
        private int _spawnOrder;

        private BeachGrid _grid;
        private Material _sandMat;
        private VisualAssetCatalogSO _catalog;
        private Transform _root;
        private Transform _propsRoot;
        private Camera _cam;
        private bool _isNight;

        private StructureVisualFactory _visualFactory;
        private ShellPickupViewController _shellPickups;
        private readonly Dictionary<int, ViewEntry> _views = new Dictionary<int, ViewEntry>();
        private MaterialPropertyBlock _hpMpb;
        private GameObject _starterProps;

        private void Awake()
        {
            _hpMpb = new MaterialPropertyBlock();
        }

        public void SetCamera(Camera cam)
        {
            _cam = cam;
        }

        public void Initialize(BeachGrid grid, Material sandMat, Transform structuresRoot, Transform shellsRoot, Transform propsRoot, VisualAssetCatalogSO catalog = null)
        {
            _grid = grid;
            _sandMat = sandMat;
            _catalog = catalog;
            _root = structuresRoot;
            _propsRoot = propsRoot;

            _visualFactory = new StructureVisualFactory(_grid, _sandMat, _catalog);
            _shellPickups = new ShellPickupViewController(_grid, _sandMat, _catalog, shellsRoot != null ? shellsRoot : _root);

            _grid.OnCellChanged += SyncCell;
            SyncAll();
        }

        private void OnDestroy()
        {
            if (_grid != null) _grid.OnCellChanged -= SyncCell;
        }

        public void SetNightMode(bool isNight)
        {
            if (_isNight == isNight) return;
            _isNight = isNight;
            SyncAll();
        }

        public void PlaceStarterProps(int coreX, int coreY)
        {
            if (_propsRoot == null) return;
            if (_starterProps != null) Destroy(_starterProps);

            if (_catalog != null && _catalog.BucketPropPrefab != null && _catalog.ShovelPropPrefab != null)
            {
                _starterProps = new GameObject("BeachStarterProps");
                var bucket = Instantiate(_catalog.BucketPropPrefab, _starterProps.transform);
                bucket.transform.localPosition = new Vector3(-0.78f, 0f, -0.35f);
                bucket.transform.localRotation = Quaternion.Euler(0f, 22f, 0f);

                var shovel = Instantiate(_catalog.ShovelPropPrefab, _starterProps.transform);
                shovel.transform.localPosition = new Vector3(0.82f, 0.04f, -0.22f);
                shovel.transform.localRotation = Quaternion.Euler(18f, -24f, -20f);
            }
            else
            {
                _starterProps = ProceduralMeshFactory.BuildBeachProps(_sandMat);
            }

            _starterProps.transform.SetParent(_propsRoot, false);
            _starterProps.transform.position = _grid.CellToWorldCenter(coreX, coreY);
        }

        public void SyncAll()
        {
            if (_grid == null) return;
            foreach (var kv in _views)
                if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _views.Clear();
            foreach (var f in _falling)
                if (f.Root != null) Destroy(f.Root.gameObject);
            _falling.Clear();

            _shellPickups?.ClearAll();

            for (int i = 0; i < _grid.CellCount; i++)
                SyncCell(i);
        }

        public void PlayHitRecoil(int idx)
        {
            // Let the current sway finish: restarting it on every damage tick reads as jitter
            if (_views.TryGetValue(idx, out var entry) && !entry.Spawning && entry.HitRecoilTimer <= 0f)
                entry.HitRecoilTimer = RecoilSec;
        }

        /// <summary>Ask for OnLanded once this cell's drop finishes. False when nothing is dropping there.</summary>
        public bool TryAnnounceLanding(int idx)
        {
            if (!_views.TryGetValue(idx, out var entry) || !entry.Spawning) return false;
            entry.AnnounceLanding = true;
            return true;
        }

        public void LaunchPickupVisual(int idx, Vector3 targetWorldPos)
        {
            _shellPickups?.LaunchPickupVisual(idx, targetWorldPos);
        }

        public void SyncCell(int idx)
        {
            if (_grid == null || _root == null) return;
            ref Cell cell = ref _grid.Cells[idx];

            _shellPickups?.SyncCell(idx, ref cell);

            // Trench uses terrain depression rather than standing mesh
            bool isRuinsOnly = !cell.HasStructure && cell.HasRuins;
            bool needsMesh = (cell.HasStructure && cell.StructureId != "trench") || isRuinsOnly;
            if (!needsMesh)
            {
                RemoveView(idx);
                return;
            }

            string wallMask = (cell.StructureId == "wall" || cell.StructureId == "seawall")
                ? _visualFactory.ComputeWallNeighborsKey(cell.X, cell.Y)
                : "";
            bool damagedLook = cell.IsStandingStructure && cell.MaxHp > 0f && (cell.Hp / cell.MaxHp) <= 0.5f;
            string sig = isRuinsOnly
                ? "ruins"
                : $"{cell.StructureId}_{cell.StructureLevel}_{cell.HasFlag}_{cell.IsCoreCastle}_{_isNight}_{wallMask}_{damagedLook}";

            if (_views.TryGetValue(idx, out var existing))
            {
                if (existing.Signature == sig)
                {
                    existing.HpBar?.UpdateBar(ref cell, Time.unscaledDeltaTime);
                    return;
                }
                bool sameBuilding = existing.StructureId == cell.StructureId && !isRuinsOnly;
                bool sameLevel = sameBuilding && existing.Level == cell.StructureLevel;
                if (isRuinsOnly && existing.StructureId != "ruins")
                    BeginCollapse(idx, existing);
                else
                    RemoveView(idx);

                var rebuilt = BuildView(idx, ref cell, isRuinsOnly, sig, damagedLook);
                if (sameLevel)
                {
                    // Only the look changed (a neighbour joined, damage showed): carry on where it was
                    rebuilt.Spawning = existing.Spawning;
                    rebuilt.SpawnTime = existing.SpawnTime;
                    rebuilt.AnnounceLanding = existing.AnnounceLanding;
                    rebuilt.HitRecoilTimer = existing.HitRecoilTimer;
                }
                else if (sameBuilding)
                {
                    rebuilt.SpawnTime = DropSec * 0.6f;   // a new floor thumps down; the tower does not fall again
                }
                ApplyPose(rebuilt, idx);
                return;
            }

            BuildView(idx, ref cell, isRuinsOnly, sig, damagedLook);
        }

        private ViewEntry BuildView(int idx, ref Cell cell, bool isRuinsOnly, string sig, bool damagedLook)
        {
            GameObject go = _visualFactory.Build(ref cell, isRuinsOnly, damagedLook, _isNight);

            go.transform.SetParent(_root, false);
            go.transform.position = BasePosition(ref cell);

            var entry = new ViewEntry
            {
                Root = go,
                Signature = sig,
                Spawning = !isRuinsOnly,
                SpawnTime = isRuinsOnly ? 0f : -NextLineDelay(),
                BaseRotation = go.transform.localRotation,
                IsDamagedMat = damagedLook,
                StructureId = isRuinsOnly ? "ruins" : cell.StructureId,
                Level = cell.StructureLevel
            };

            if (cell.StructureId == "lighthouse")
            {
                var bp = go.transform.Find("BeamPivot");
                if (bp != null) entry.LighthouseBeam = bp;
            }

            entry.HpBar = StructureHpBarView.Create(entry.Root.transform, ref cell, _grid.CmToWorldY, _sandMat, _hpMpb);
            entry.HpBar?.UpdateBar(ref cell, Time.unscaledDeltaTime);
            _views[idx] = entry;
            ApplyPose(entry, idx);
            return entry;
        }

        private Vector3 BasePosition(ref Cell cell)
        {
            float baseY = cell.BaseGroundCm * _grid.CmToWorldY;
            if (cell.StructureId == "drain" || cell.StructureId == "pier")
                baseY = Mathf.Max(baseY - 0.10f, cell.CellFloorCm * _grid.CmToWorldY + 0.05f);
            return new Vector3(cell.X + 0.5f, baseY, cell.Y + 0.5f);
        }

        /// <summary>Structures placed in one frame (a dragged line) drop one after another.</summary>
        private float NextLineDelay()
        {
            if (_spawnFrame != Time.frameCount)
            {
                _spawnFrame = Time.frameCount;
                _spawnOrder = 0;
            }
            return Mathf.Min(_spawnOrder++, 12) * LineStaggerSec;
        }

        private void BeginCollapse(int idx, ViewEntry entry)
        {
            _views.Remove(idx);
            if (entry.Root == null) return;
            var bar = entry.Root.transform.Find("HpBar");
            if (bar != null) bar.gameObject.SetActive(false);
            _falling.Add(new FallingView
            {
                Root = entry.Root.transform,
                From = entry.Root.transform.position,
                FromRotation = entry.Root.transform.localRotation,
                Lean = 16f + (idx % 3) * 5f
            });
        }

        private void TickFalling(float dt)
        {
            for (int i = _falling.Count - 1; i >= 0; i--)
            {
                var f = _falling[i];
                f.Time += dt;
                float p = Mathf.Clamp01(f.Time / CollapseSec);
                if (p >= 1f || f.Root == null)
                {
                    if (f.Root != null) Destroy(f.Root.gameObject);
                    _falling.RemoveAt(i);
                    continue;
                }
                float q = p * p;
                f.Root.position = f.From + new Vector3(0f, -0.35f * q, 0.18f * q);
                f.Root.localRotation = Quaternion.Euler(f.Lean * q, 0f, 0f) * f.FromRotation;
                f.Root.localScale = new Vector3(1f + 0.22f * q, 1f - 0.85f * q, 1f + 0.22f * q);
            }
        }

        private void RemoveView(int idx)
        {
            if (_views.TryGetValue(idx, out var removed))
            {
                if (removed.Root != null) Destroy(removed.Root);
                _views.Remove(idx);
            }
        }

        private void Update()
        {
            if (_grid == null) return;
            if (_cam == null) _cam = Camera.main;
            float dt = Time.unscaledDeltaTime;

            foreach (var kv in _views)
            {
                var entry = kv.Value;
                if (entry.Root == null) continue;

                UpdateEntryAnimation(entry, kv.Key, dt);

                if (entry.LighthouseBeam != null)
                    entry.LighthouseBeam.Rotate(0f, 52f * dt, 0f, Space.Self);

                entry.HpBar?.FaceCamera(_cam);

                if (kv.Key >= 0 && kv.Key < _grid.CellCount)
                    entry.HpBar?.UpdateBar(ref _grid.Cells[kv.Key], dt);
            }

            TickFalling(dt);
            _shellPickups?.Tick(dt);
        }

        private void UpdateEntryAnimation(ViewEntry entry, int cellIdx, float dt)
        {
            if (entry.Spawning)
            {
                float before = entry.SpawnTime;
                entry.SpawnTime += dt;
                if (before < DropSec && entry.SpawnTime >= DropSec && entry.AnnounceLanding)
                {
                    entry.AnnounceLanding = false;
                    OnLanded?.Invoke(cellIdx);
                }
                if (entry.SpawnTime >= DropSec + SettleSec) entry.Spawning = false;
                ApplyPose(entry, cellIdx);
            }
            else if (entry.HitRecoilTimer > 0f)
            {
                entry.HitRecoilTimer = Mathf.Max(0f, entry.HitRecoilTimer - dt);
                ApplyPose(entry, cellIdx);
            }
        }

        private void ApplyPose(ViewEntry entry, int cellIdx)
        {
            var t = entry.Root.transform;
            Vector3 pos = BasePosition(ref _grid.Cells[cellIdx]);
            Quaternion rot = entry.BaseRotation;
            float tall = 1f;

            if (entry.Spawning)
            {
                if (entry.SpawnTime < 0f)
                {
                    t.localScale = Vector3.zero;
                    return;
                }
                if (entry.SpawnTime < DropSec)
                {
                    float p = entry.SpawnTime / DropSec;
                    pos.y += (1f - p * p) * DropHeight;
                    tall = 1.14f;
                }
                else
                {
                    float p = Mathf.Clamp01((entry.SpawnTime - DropSec) / SettleSec);
                    tall = 1f - 0.30f * Mathf.Exp(-4.5f * p) * Mathf.Cos(p * Mathf.PI * 2.4f) * (1f - p);
                }
            }
            else if (entry.HitRecoilTimer > 0f)
            {
                // Pushed away from the sea (+z), then springs back
                float p = 1f - entry.HitRecoilTimer / RecoilSec;
                float push = Mathf.Sin(p * Mathf.PI) * (1f - p * 0.4f);
                pos.z += push * 0.07f;
                rot = Quaternion.Euler(push * 8f, 0f, 0f) * rot;
                tall = 1f - push * 0.07f;
            }

            float wide = 1f / Mathf.Sqrt(tall);
            t.position = pos;
            t.localRotation = rot;
            t.localScale = new Vector3(wide, tall, wide);
        }
    }
}
