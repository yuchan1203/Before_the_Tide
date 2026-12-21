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
            public GameObject HpBarRoot;
            public Transform HpBarFill;
            public Transform HpBarGhost;
            public MeshRenderer HpBarFillRend;
            public float GhostRatio = 1f;
            public bool IsCoreCastle;
            public Transform LighthouseBeam;
            public bool IsDamagedMat;
            public string StructureId;
            public int Level;
        }

        private class FlyingPickup
        {
            public GameObject Go;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float Timer;
            public float Duration;
        }

        private BeachGrid _grid;
        private Material _sandMat;
        private VisualAssetCatalogSO _catalog;
        private Transform _root;
        private Transform _shellsRoot;
        private Transform _propsRoot;
        private Camera _cam;
        private bool _isNight;

        private readonly Dictionary<int, ViewEntry> _views = new Dictionary<int, ViewEntry>();
        private readonly Dictionary<int, GameObject> _shellViews = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, bool> _shellIsBottle = new Dictionary<int, bool>();
        private readonly List<FlyingPickup> _flyingPickups = new List<FlyingPickup>(16);
        private GameObject _starterProps;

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

            foreach (var kv in _shellViews)
                if (kv.Value != null) Destroy(kv.Value);
            _shellViews.Clear();
            _shellIsBottle.Clear();

            for (int i = 0; i < _flyingPickups.Count; i++)
                if (_flyingPickups[i].Go != null) Destroy(_flyingPickups[i].Go);
            _flyingPickups.Clear();

            for (int i = 0; i < _grid.CellCount; i++)
                SyncCell(i);
        }

        public void PlayHitRecoil(int idx)
        {
            if (_views.TryGetValue(idx, out var entry) && entry.SpawnAnimTimer <= 0f)
            {
                entry.HitRecoilTimer = 0.22f;
            }
        }

        public void LaunchPickupVisual(int idx, Vector3 targetWorldPos)
        {
            if (!_shellViews.TryGetValue(idx, out var sObj) || sObj == null) return;
            _shellViews.Remove(idx);
            _shellIsBottle.Remove(idx);
            _flyingPickups.Add(new FlyingPickup
            {
                Go = sObj,
                StartPos = sObj.transform.position,
                EndPos = targetWorldPos,
                Timer = 0f,
                Duration = 0.26f
            });
        }

        public void SyncCell(int idx)
        {
            if (_grid == null || _root == null) return;
            ref Cell cell = ref _grid.Cells[idx];

            SyncShellPickup(idx, ref cell);

            // Trench uses terrain depression rather than standing mesh
            bool isRuinsOnly = !cell.HasStructure && cell.HasRuins;
            bool needsMesh = (cell.HasStructure && cell.StructureId != "trench") || isRuinsOnly;
            if (!needsMesh)
            {
                RemoveView(idx);
                return;
            }

            string wallMask = (cell.StructureId == "wall" || cell.StructureId == "seawall") ? ComputeWallNeighborsKey(cell.X, cell.Y) : "";
            bool damagedLook = cell.IsStandingStructure && cell.MaxHp > 0f && (cell.Hp / cell.MaxHp) <= 0.5f;
            string sig = isRuinsOnly
                ? "ruins"
                : $"{cell.StructureId}_{cell.StructureLevel}_{cell.HasFlag}_{cell.IsCoreCastle}_{_isNight}_{wallMask}_{damagedLook}";

            if (_views.TryGetValue(idx, out var existing))
            {
                if (existing.Signature == sig)
                {
                    UpdateHpBar(existing, ref cell);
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

        private void SyncShellPickup(int idx, ref Cell cell)
        {
            if (cell.HasShellDrop)
            {
                bool needRecreate = !_shellViews.ContainsKey(idx)
                    || (_shellIsBottle.TryGetValue(idx, out bool oldBottle) && oldBottle != cell.IsDriftBottle);
                if (needRecreate)
                {
                    if (_shellViews.TryGetValue(idx, out var old)) { if (old != null) Destroy(old); _shellViews.Remove(idx); }
                    GameObject sObj;
                    if (cell.IsDriftBottle && _catalog != null && _catalog.DriftBottlePrefab != null)
                        sObj = Instantiate(_catalog.DriftBottlePrefab);
                    else if (_catalog != null && _catalog.ShellPickupPrefab != null)
                        sObj = Instantiate(_catalog.ShellPickupPrefab);
                    else
                        sObj = ProceduralMeshFactory.BuildShellPickup(_sandMat);

                    sObj.transform.SetParent(_shellsRoot != null ? _shellsRoot : _root, false);
                    sObj.transform.position = _grid.CellToWorldCenter(cell.X, cell.Y) + new Vector3(0f, 0.14f, 0f);
                    _shellViews[idx] = sObj;
                    _shellIsBottle[idx] = cell.IsDriftBottle;
                }
            }
            else if (_shellViews.TryGetValue(idx, out var oldShell))
            {
                if (oldShell != null) Destroy(oldShell);
                _shellViews.Remove(idx);
                _shellIsBottle.Remove(idx);
            }
        }

        private ViewEntry BuildView(int idx, ref Cell cell, bool isRuinsOnly, string sig, bool damagedLook)
        {
            GameObject go = _catalog != null
                ? BuildFromCatalog(ref cell, isRuinsOnly, damagedLook)
                : ProceduralMeshFactory.BuildStructureVisual(cell.StructureId, cell.StructureLevel, cell.HasFlag, cell.IsCoreCastle, _isNight, _sandMat);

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

            CreateHpBar(entry, ref cell);
            UpdateHpBar(entry, ref cell);
            _views[idx] = entry;
            return entry;
        }

        private GameObject BuildFromCatalog(ref Cell cell, bool isRuinsOnly, bool damagedLook)
        {
            if (isRuinsOnly)
            {
                return _catalog.RuinsPrefab != null
                    ? Instantiate(_catalog.RuinsPrefab)
                    : ProceduralMeshFactory.BuildStructureVisual("mound", 1, false, false, false, _sandMat);
            }

            Material sandOverride = damagedLook ? _catalog.SculptedSandDamagedMat : null;

            switch (cell.StructureId)
            {
                case "mound":
                {
                    var prefab = cell.IsCoreCastle ? _catalog.CoreMoundPrefab : _catalog.MoundPrefab;
                    var go = Instantiate(prefab);
                    if (sandOverride != null) ApplyOverrideMat(go, sandOverride);
                    return go;
                }
                case "tower":
                {
                    var root = new GameObject($"Tower_Lv{cell.StructureLevel}");
                    int floors = Mathf.Max(1, cell.StructureLevel);
                    float y = 0f;
                    for (int f = 0; f < floors; f++)
                    {
                        GameObject partPrefab = f == 0 ? _catalog.TowerBasePrefab
                                              : (f == floors - 1 && floors >= 2) ? _catalog.TowerMidWindowPrefab
                                              : _catalog.TowerMidPrefab;
                        var part = Instantiate(partPrefab, root.transform);
                        part.transform.localPosition = new Vector3(0f, y, 0f);
                        float sc = Mathf.Lerp(1.0f, 0.90f, f / 6f);
                        part.transform.localScale = Vector3.one * sc;
                        if (sandOverride != null) ApplyOverrideMat(part, sandOverride);
                        else if (cell.IsCoreCastle) ApplyOverrideMat(part, _catalog.SculptedSandGoldMat);
                        y += (f == 0 ? 0.56f : 0.48f) * sc;
                    }
                    var top = Instantiate(_catalog.TowerTopPrefab, root.transform);
                    top.transform.localPosition = new Vector3(0f, y, 0f);
                    float topSc = Mathf.Lerp(1.0f, 0.90f, (floors - 1) / 6f);
                    top.transform.localScale = Vector3.one * topSc;
                    if (sandOverride != null) ApplyOverrideMat(top, sandOverride);
                    else if (cell.IsCoreCastle) ApplyOverrideMat(top, _catalog.SculptedSandGoldMat);
                    y += 0.24f * topSc;

                    if (floors >= 3 && _catalog.TowerRoofPrefab != null)
                    {
                        var roof = Instantiate(_catalog.TowerRoofPrefab, root.transform);
                        roof.transform.localPosition = new Vector3(0f, y, 0f);
                        roof.transform.localScale = Vector3.one * 0.90f;
                        y += 0.42f;
                    }
                    if ((cell.HasFlag || cell.IsCoreCastle) && _catalog.FlagPrefab != null)
                    {
                        var flag = Instantiate(_catalog.FlagPrefab, root.transform);
                        flag.transform.localPosition = new Vector3(0f, y, 0f);
                        flag.transform.localScale = Vector3.one * 0.80f;
                    }
                    return root;
                }
                case "wall":
                {
                    GetWallShape(cell.X, cell.Y, out bool useCorner, out float yaw);
                    var go = Instantiate(useCorner ? _catalog.WallCornerPrefab : _catalog.WallStraightPrefab);
                    go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    if (sandOverride != null) ApplyOverrideMat(go, sandOverride);
                    return go;
                }
                case "sand_gate":
                {
                    var go = Instantiate(_catalog.GatePrefab);
                    if (sandOverride != null) ApplyOverrideMat(go, sandOverride);
                    return go;
                }
                case "seawall":
                {
                    var root = new GameObject($"Seawall_Lv{cell.StructureLevel}");
                    int tiers = Mathf.Max(1, cell.StructureLevel);
                    float y = 0f;
                    for (int i = 0; i < tiers; i++)
                    {
                        var part = Instantiate(i == 0 ? _catalog.SeawallBasePrefab : _catalog.SeawallTopPrefab, root.transform);
                        part.transform.localPosition = new Vector3(0f, y, 0f);
                        if (sandOverride != null) ApplyOverrideMat(part, sandOverride);
                        y += i == 0 ? 0.62f : 0.48f;
                    }
                    return root;
                }
                case "pier":
                {
                    return Instantiate(_catalog.PierPrefab);
                }
                case "sandbag":
                {
                    var go = Instantiate(_catalog.SandbagPrefab);
                    if (sandOverride != null) ApplyOverrideMat(go, sandOverride);
                    return go;
                }
                case "house":
                {
                    return Instantiate(_catalog.BeachCampPrefab);
                }
                case "drain":
                {
                    return Instantiate(_catalog.DrainPrefab);
                }
                case "shell_decor":
                {
                    return Instantiate(_catalog.TreasureDecorPrefab);
                }
                case "lighthouse":
                {
                    return Instantiate(_catalog.LighthousePrefab);
                }
                default:
                    return ProceduralMeshFactory.BuildStructureVisual(cell.StructureId, cell.StructureLevel, cell.HasFlag, cell.IsCoreCastle, _isNight, _sandMat);
            }
        }

        private string ComputeWallNeighborsKey(int x, int y)
        {
            bool n = IsWallLink(x, y + 1);
            bool s = IsWallLink(x, y - 1);
            bool e = IsWallLink(x + 1, y);
            bool w = IsWallLink(x - 1, y);
            return $"{(n ? 1 : 0)}{(e ? 1 : 0)}{(s ? 1 : 0)}{(w ? 1 : 0)}";
        }

        private void GetWallShape(int x, int y, out bool useCorner, out float yaw)
        {
            bool n = IsWallLink(x, y + 1);
            bool s = IsWallLink(x, y - 1);
            bool e = IsWallLink(x + 1, y);
            bool w = IsWallLink(x - 1, y);

            if ((n && e) && !s && !w) { useCorner = true; yaw = 0f; return; }
            if ((e && s) && !n && !w) { useCorner = true; yaw = 90f; return; }
            if ((s && w) && !n && !e) { useCorner = true; yaw = 180f; return; }
            if ((w && n) && !s && !e) { useCorner = true; yaw = 270f; return; }

            useCorner = false;
            yaw = ((n || s) && !(e || w)) ? 90f : 0f;
        }

        private bool IsWallLink(int x, int y)
        {
            if (!_grid.InBounds(x, y)) return false;
            string id = _grid.Cells[_grid.Index(x, y)].StructureId;
            return id == "wall" || id == "tower" || id == "sand_gate" || id == "seawall";
        }

        private static void ApplyOverrideMat(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            var rends = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i].gameObject.name.Contains("Flag")) continue;
                var arr = new Material[rends[i].sharedMaterials.Length];
                for (int m = 0; m < arr.Length; m++) arr[m] = mat;
                rends[i].sharedMaterials = arr;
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

        private void CreateHpBar(ViewEntry entry, ref Cell cell)
        {
            if (!cell.IsStandingStructure) return;
            bool isCore = cell.IsCoreCastle;
            entry.IsCoreCastle = isCore;
            float w = isCore ? 1.24f : 0.76f;
            float hBar = isCore ? 0.14f : 0.08f;
            float innerW = w - 0.08f;
            float innerH = hBar - 0.04f;

            var bar = new GameObject("HpBar");
            bar.transform.SetParent(entry.Root.transform, false);
            float h = Mathf.Max(isCore ? 1.12f : 0.75f, cell.StructureHeightCm * _grid.CmToWorldY + (isCore ? 0.92f : 0.65f));
            bar.transform.localPosition = new Vector3(0f, h, 0f);

            ProceduralMeshFactory.CreatePart("Bg", PrimitiveType.Cube, bar.transform, Vector3.zero, new Vector3(w, hBar, 0.04f), new Color(0.10f, 0.14f, 0.20f), _sandMat);
            var ghost = ProceduralMeshFactory.CreatePart("Ghost", PrimitiveType.Cube, bar.transform, new Vector3(0f, 0f, -0.02f), new Vector3(innerW, innerH, 0.025f), new Color(0.98f, 0.98f, 0.96f), _sandMat);
            var fill = ProceduralMeshFactory.CreatePart("Fill", PrimitiveType.Cube, bar.transform, new Vector3(0f, 0f, -0.032f), new Vector3(innerW, innerH, 0.025f), new Color(0.32f, 0.85f, 0.42f), _sandMat);
            bar.SetActive(isCore);

            entry.HpBarRoot = bar;
            entry.HpBarGhost = ghost.transform;
            entry.HpBarFill = fill.transform;
            entry.HpBarFillRend = fill.GetComponent<MeshRenderer>();
            entry.GhostRatio = cell.MaxHp > 0f ? Mathf.Clamp01(cell.Hp / cell.MaxHp) : 1f;
        }

        private void UpdateHpBar(ViewEntry entry, ref Cell cell)
        {
            if (entry.HpBarRoot == null || entry.HpBarFill == null) return;
            bool show = cell.IsStandingStructure && cell.MaxHp > 0f && (entry.IsCoreCastle || cell.Hp < cell.MaxHp * 0.99f);
            entry.HpBarRoot.SetActive(show);
            if (show)
            {
                float w = entry.IsCoreCastle ? 1.16f : 0.68f;
                float h = entry.IsCoreCastle ? 0.10f : 0.045f;
                float ratio = Mathf.Clamp01(cell.Hp / cell.MaxHp);
                entry.GhostRatio = Mathf.MoveTowards(entry.GhostRatio, ratio, Time.unscaledDeltaTime * 0.55f);

                entry.HpBarFill.localScale = new Vector3(w * ratio, h, 0.025f);
                entry.HpBarFill.localPosition = new Vector3(-w * 0.5f * (1f - ratio), 0f, -0.032f);

                if (entry.HpBarGhost != null)
                {
                    entry.HpBarGhost.localScale = new Vector3(w * entry.GhostRatio, h, 0.025f);
                    entry.HpBarGhost.localPosition = new Vector3(-w * 0.5f * (1f - entry.GhostRatio), 0f, -0.02f);
                }

                if (entry.HpBarFillRend != null)
                {
                    Color col = ratio > 0.55f ? new Color(0.28f, 0.84f, 0.42f)
                              : ratio > 0.28f ? new Color(0.96f, 0.72f, 0.22f)
                              : new Color(0.92f, 0.28f, 0.24f);
                    var mpb = new MaterialPropertyBlock();
                    entry.HpBarFillRend.GetPropertyBlock(mpb);
                    mpb.SetColor("_BaseColor", col);
                    entry.HpBarFillRend.SetPropertyBlock(mpb);
                }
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
                if (entry.SpawnAnimTimer > 0f)
                {
                    entry.SpawnAnimTimer = Mathf.Max(0f, entry.SpawnAnimTimer - dt);
                    float p = 1f - entry.SpawnAnimTimer / 0.24f;
                    float squash = 1f + Mathf.Sin(p * Mathf.PI) * 0.24f;
                    float lift = (1f - p) * (1f - p) * 0.48f;
                    entry.Root.transform.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
                    ref Cell c = ref _grid.Cells[kv.Key];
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
                    ref Cell c = ref _grid.Cells[kv.Key];
                    float jiggle = Mathf.Sin(p * Mathf.PI * 5f) * (1f - p) * 0.08f;
                    entry.Root.transform.position = new Vector3(c.X + 0.5f + jiggle, c.BaseGroundCm * _grid.CmToWorldY, c.Y + 0.5f);
                    if (entry.HitRecoilTimer <= 0f)
                    {
                        entry.Root.transform.localScale = Vector3.one;
                        entry.Root.transform.position = new Vector3(c.X + 0.5f, c.BaseGroundCm * _grid.CmToWorldY, c.Y + 0.5f);
                    }
                }
                if (entry.LighthouseBeam != null)
                {
                    entry.LighthouseBeam.Rotate(0f, 52f * dt, 0f, Space.Self);
                }
                if (entry.HpBarRoot != null && entry.HpBarRoot.activeSelf && _cam != null)
                {
                    entry.HpBarRoot.transform.rotation = _cam.transform.rotation;
                }
                if (kv.Key >= 0 && kv.Key < _grid.CellCount)
                {
                    UpdateHpBar(entry, ref _grid.Cells[kv.Key]);
                }
            }

            float bob = Mathf.Sin(Time.time * 3.6f) * 0.08f;
            float rot = Time.time * 65f;
            foreach (var kv in _shellViews)
            {
                var s = kv.Value;
                if (s == null) continue;
                ref Cell c = ref _grid.Cells[kv.Key];
                bool isBottle = _shellIsBottle.TryGetValue(kv.Key, out bool b) && b;
                s.transform.position = _grid.CellToWorldCenter(c.X, c.Y) + new Vector3(0f, (isBottle ? 0.22f : 0.14f) + bob, 0f);
                s.transform.rotation = Quaternion.Euler(isBottle ? 18f : 0f, rot, 0f);
            }

            for (int i = _flyingPickups.Count - 1; i >= 0; i--)
            {
                var fp = _flyingPickups[i];
                if (fp.Go == null) { _flyingPickups.RemoveAt(i); continue; }
                fp.Timer += dt;
                float t = Mathf.Clamp01(fp.Timer / fp.Duration);
                Vector3 p = Vector3.Lerp(fp.StartPos, fp.EndPos, t);
                p.y += Mathf.Sin(t * Mathf.PI) * 1.35f;
                fp.Go.transform.position = p;
                fp.Go.transform.Rotate(0f, 720f * dt, 0f, Space.World);
                fp.Go.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.15f, t * t);
                if (t >= 1f)
                {
                    Destroy(fp.Go);
                    _flyingPickups.RemoveAt(i);
                }
            }
        }
    }
}
