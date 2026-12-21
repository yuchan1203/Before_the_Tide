using System.Collections.Generic;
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
            public GameObject HpBarRoot;
            public Transform HpBarFill;
        }

        private BeachGrid _grid;
        private Material _sandMat;
        private Transform _root;
        private Transform _shellsRoot;
        private Transform _propsRoot;
        private bool _isNight;

        private readonly Dictionary<int, ViewEntry> _views = new Dictionary<int, ViewEntry>();
        private readonly Dictionary<int, GameObject> _shellViews = new Dictionary<int, GameObject>();
        private GameObject _starterProps;

        public void Initialize(BeachGrid grid, Material sandMat, Transform structuresRoot, Transform shellsRoot, Transform propsRoot)
        {
            _grid = grid;
            _sandMat = sandMat;
            _root = structuresRoot;
            _shellsRoot = shellsRoot;
            _propsRoot = propsRoot;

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
            _starterProps = ProceduralMeshFactory.BuildBeachProps(_sandMat);
            _starterProps.transform.SetParent(_propsRoot, false);
            _starterProps.transform.position = _grid.CellToWorldCenter(coreX, coreY);
        }

        public void SyncAll()
        {
            if (_grid == null) return;
            foreach (var kv in _views)
                if (kv.Value.Root != null) Destroy(kv.Value.Root);
            _views.Clear();

            foreach (var kv in _shellViews)
                if (kv.Value != null) Destroy(kv.Value);
            _shellViews.Clear();

            for (int i = 0; i < _grid.CellCount; i++)
            {
                SyncCell(i);
            }
        }

        public void SyncCell(int idx)
        {
            if (_grid == null || _root == null) return;
            ref Cell cell = ref _grid.Cells[idx];

            // Sync shell drop pickup
            if (cell.HasShellDrop)
            {
                if (!_shellViews.ContainsKey(idx))
                {
                    var sObj = ProceduralMeshFactory.BuildShellPickup(_sandMat);
                    sObj.transform.SetParent(_shellsRoot != null ? _shellsRoot : _root, false);
                    sObj.transform.position = _grid.CellToWorldCenter(cell.X, cell.Y) + new Vector3(0f, 0.08f, 0f);
                    _shellViews[idx] = sObj;
                }
            }
            else if (_shellViews.TryGetValue(idx, out var oldShell))
            {
                if (oldShell != null) Destroy(oldShell);
                _shellViews.Remove(idx);
            }

            // Trench uses terrain depression rather than standing mesh
            bool needsMesh = cell.HasStructure && cell.StructureId != "trench";
            if (!needsMesh)
            {
                if (_views.TryGetValue(idx, out var removed))
                {
                    if (removed.Root != null) Destroy(removed.Root);
                    _views.Remove(idx);
                }
                return;
            }

            string sig = $"{cell.StructureId}_{cell.StructureLevel}_{cell.HasFlag}_{cell.IsCoreCastle}_{_isNight}";
            if (_views.TryGetValue(idx, out var existing))
            {
                if (existing.Signature == sig)
                {
                    UpdateHpBar(existing, ref cell);
                    return;
                }
                if (existing.Root != null) Destroy(existing.Root);
                _views.Remove(idx);
            }

            var go = ProceduralMeshFactory.BuildStructureVisual(cell.StructureId, cell.StructureLevel, cell.HasFlag, cell.IsCoreCastle, _isNight, _sandMat);
            go.transform.SetParent(_root, false);
            Vector3 worldPos = new Vector3(cell.X + 0.5f, cell.BaseGroundCm * _grid.CmToWorldY, cell.Y + 0.5f);
            go.transform.position = worldPos;

            var entry = new ViewEntry
            {
                Root = go,
                Signature = sig,
                SpawnAnimTimer = 0.24f
            };
            CreateHpBar(entry, ref cell);
            UpdateHpBar(entry, ref cell);
            _views[idx] = entry;
        }

        private void CreateHpBar(ViewEntry entry, ref Cell cell)
        {
            if (!cell.IsStandingStructure) return;
            var bar = new GameObject("HpBar");
            bar.transform.SetParent(entry.Root.transform, false);
            float h = Mathf.Max(0.45f, cell.StructureHeightCm * _grid.CmToWorldY + 0.35f);
            bar.transform.localPosition = new Vector3(0f, h, 0f);

            ProceduralMeshFactory.CreatePart("Bg", PrimitiveType.Cube, bar.transform, Vector3.zero, new Vector3(0.76f, 0.08f, 0.04f), new Color(0.1f, 0.12f, 0.15f), _sandMat);
            var fill = ProceduralMeshFactory.CreatePart("Fill", PrimitiveType.Cube, bar.transform, new Vector3(0f, 0f, -0.025f), new Vector3(0.70f, 0.05f, 0.03f), new Color(0.32f, 0.85f, 0.42f), _sandMat);
            bar.SetActive(false);

            entry.HpBarRoot = bar;
            entry.HpBarFill = fill.transform;
        }

        private void UpdateHpBar(ViewEntry entry, ref Cell cell)
        {
            if (entry.HpBarRoot == null || entry.HpBarFill == null) return;
            bool show = cell.IsStandingStructure && cell.MaxHp > 0f && cell.Hp < cell.MaxHp * 0.99f;
            entry.HpBarRoot.SetActive(show);
            if (show)
            {
                float ratio = Mathf.Clamp01(cell.Hp / cell.MaxHp);
                entry.HpBarFill.localScale = new Vector3(0.70f * ratio, 0.05f, 0.03f);
                entry.HpBarFill.localPosition = new Vector3(-0.35f * (1f - ratio), 0f, -0.025f);
            }
        }

        private void Update()
        {
            if (_grid == null) return;
            float dt = Time.unscaledDeltaTime;

            // Animate squash-and-stretch pop-ins and refresh damaged HP bars
            foreach (var kv in _views)
            {
                var entry = kv.Value;
                if (entry.Root == null) continue;
                if (entry.SpawnAnimTimer > 0f)
                {
                    entry.SpawnAnimTimer = Mathf.Max(0f, entry.SpawnAnimTimer - dt);
                    float p = 1f - entry.SpawnAnimTimer / 0.24f;
                    float squash = 1f + Mathf.Sin(p * Mathf.PI) * 0.22f;
                    float lift = (1f - p) * (1f - p) * 0.45f;
                    entry.Root.transform.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
                    ref Cell c = ref _grid.Cells[kv.Key];
                    entry.Root.transform.position = new Vector3(c.X + 0.5f, c.BaseGroundCm * _grid.CmToWorldY + lift, c.Y + 0.5f);
                    if (entry.SpawnAnimTimer <= 0f)
                    {
                        entry.Root.transform.localScale = Vector3.one;
                        entry.Root.transform.position = new Vector3(c.X + 0.5f, c.BaseGroundCm * _grid.CmToWorldY, c.Y + 0.5f);
                    }
                }

                if (kv.Key >= 0 && kv.Key < _grid.CellCount)
                {
                    UpdateHpBar(entry, ref _grid.Cells[kv.Key]);
                }
            }

            // Gentle floating bob for shell pickups
            float bob = Mathf.Sin(Time.time * 3.5f) * 0.06f;
            float rot = Time.time * 55f;
            foreach (var kv in _shellViews)
            {
                var s = kv.Value;
                if (s == null) continue;
                ref Cell c = ref _grid.Cells[kv.Key];
                s.transform.position = _grid.CellToWorldCenter(c.X, c.Y) + new Vector3(0f, 0.12f + bob, 0f);
                s.transform.rotation = Quaternion.Euler(0f, rot, 0f);
            }
        }
    }
}
