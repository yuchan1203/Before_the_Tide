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
            public float SpawnAnimTimer;
            public float HitRecoilTimer;
            public StructureHpBarView HpBar;
            public Transform LighthouseBeam;
            public bool IsDamagedMat;
            public string StructureId;
            public int Level;
        }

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

            _shellPickups?.ClearAll();

            for (int i = 0; i < _grid.CellCount; i++)
                SyncCell(i);
        }

        public void PlayHitRecoil(int idx)
        {
            if (_views.TryGetValue(idx, out var entry) && entry.SpawnAnimTimer <= 0f)
                entry.HitRecoilTimer = 0.22f;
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
                bool keepAnim = existing.StructureId == cell.StructureId && existing.Level == cell.StructureLevel && !isRuinsOnly;
                RemoveView(idx);

                var rebuilt = BuildView(idx, ref cell, isRuinsOnly, sig, damagedLook);
                if (keepAnim) rebuilt.SpawnAnimTimer = 0f;
                return;
            }

            BuildView(idx, ref cell, isRuinsOnly, sig, damagedLook);
        }

        private ViewEntry BuildView(int idx, ref Cell cell, bool isRuinsOnly, string sig, bool damagedLook)
        {
            GameObject go = _visualFactory.Build(ref cell, isRuinsOnly, damagedLook, _isNight);

            go.transform.SetParent(_root, false);
            float baseY = cell.BaseGroundCm * _grid.CmToWorldY;
            if (cell.StructureId == "drain" || cell.StructureId == "pier")
                baseY = Mathf.Max(baseY - 0.10f, cell.CellFloorCm * _grid.CmToWorldY + 0.05f);
            go.transform.position = new Vector3(cell.X + 0.5f, baseY, cell.Y + 0.5f);

            var entry = new ViewEntry
            {
                Root = go,
                Signature = sig,
                SpawnAnimTimer = isRuinsOnly ? 0f : 0.24f,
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
            return entry;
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

            _shellPickups?.Tick(dt);
        }

        private void UpdateEntryAnimation(ViewEntry entry, int cellIdx, float dt)
        {
            if (entry.SpawnAnimTimer > 0f)
            {
                entry.SpawnAnimTimer = Mathf.Max(0f, entry.SpawnAnimTimer - dt);
                float p = 1f - entry.SpawnAnimTimer / 0.24f;
                float squash = 1f + Mathf.Sin(p * Mathf.PI) * 0.24f;
                float lift = (1f - p) * (1f - p) * 0.48f;
                entry.Root.transform.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
                ref Cell c = ref _grid.Cells[cellIdx];
                entry.Root.transform.position = new Vector3(c.X + 0.5f, c.BaseGroundCm * _grid.CmToWorldY + lift, c.Y + 0.5f);
                if (entry.SpawnAnimTimer <= 0f)
                {
                    entry.Root.transform.localScale = Vector3.one;
                    entry.Root.transform.position = new Vector3(c.X + 0.5f, c.BaseGroundCm * _grid.CmToWorldY, c.Y + 0.5f);
                }
            }
            else if (entry.HitRecoilTimer > 0f)
            {
                entry.HitRecoilTimer = Mathf.Max(0f, entry.HitRecoilTimer - dt);
                float p = 1f - entry.HitRecoilTimer / 0.22f;
                float squashY = 1f - Mathf.Sin(p * Mathf.PI) * 0.20f;
                float stretchXZ = 1f / Mathf.Sqrt(Mathf.Max(0.4f, squashY));
                entry.Root.transform.localScale = new Vector3(stretchXZ, squashY, stretchXZ);
                ref Cell c = ref _grid.Cells[cellIdx];
                float jiggle = Mathf.Sin(p * Mathf.PI * 5f) * (1f - p) * 0.08f;
                entry.Root.transform.position = new Vector3(c.X + 0.5f + jiggle, c.BaseGroundCm * _grid.CmToWorldY, c.Y + 0.5f);
                if (entry.HitRecoilTimer <= 0f)
                {
                    entry.Root.transform.localScale = Vector3.one;
                    entry.Root.transform.position = new Vector3(c.X + 0.5f, c.BaseGroundCm * _grid.CmToWorldY, c.Y + 0.5f);
                }
            }
        }
    }
}
