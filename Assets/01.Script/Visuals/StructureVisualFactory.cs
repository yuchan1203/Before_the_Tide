using BeforeTheTide.Data;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Visuals
{
    /// <summary>
    /// Instantiates and configures 3D structure visuals from the VisualAssetCatalogSO
    /// (with procedural fallback), including wall auto-tiling and material overrides.
    /// </summary>
    public class StructureVisualFactory
    {
        private readonly BeachGrid _grid;
        private readonly Material _sandMat;
        private readonly VisualAssetCatalogSO _catalog;

        public StructureVisualFactory(BeachGrid grid, Material sandMat, VisualAssetCatalogSO catalog)
        {
            _grid = grid;
            _sandMat = sandMat;
            _catalog = catalog;
        }

        public GameObject Build(ref Cell cell, bool isRuinsOnly, bool damagedLook, bool isNight)
        {
            if (_catalog == null)
                return ProceduralMeshFactory.BuildStructureVisual(cell.StructureId, cell.StructureLevel, cell.HasFlag, cell.IsCoreCastle, isNight, _sandMat);

            if (isRuinsOnly)
            {
                return _catalog.RuinsPrefab != null
                    ? Object.Instantiate(_catalog.RuinsPrefab)
                    : ProceduralMeshFactory.BuildStructureVisual("mound", 1, false, false, false, _sandMat);
            }

            Material sandOverride = damagedLook ? _catalog.SculptedSandDamagedMat : null;

            switch (cell.StructureId)
            {
                case "mound":
                    return BuildSingle(cell.IsCoreCastle ? _catalog.CoreMoundPrefab : _catalog.MoundPrefab, sandOverride);
                case "tower":
                    return BuildTower(ref cell, sandOverride);
                case "wall":
                    return BuildWall(cell.X, cell.Y, sandOverride);
                case "sand_gate":
                    return BuildSingle(_catalog.GatePrefab, sandOverride);
                case "seawall":
                    return BuildSeawall(cell.StructureLevel, sandOverride);
                case "pier":
                    return Object.Instantiate(_catalog.PierPrefab);
                case "sandbag":
                    return BuildSingle(_catalog.SandbagPrefab, sandOverride);
                case "house":
                    return Object.Instantiate(_catalog.BeachCampPrefab);
                case "drain":
                    return Object.Instantiate(_catalog.DrainPrefab);
                case "shell_decor":
                    return Object.Instantiate(_catalog.TreasureDecorPrefab);
                case "lighthouse":
                    return Object.Instantiate(_catalog.LighthousePrefab);
                default:
                    return ProceduralMeshFactory.BuildStructureVisual(cell.StructureId, cell.StructureLevel, cell.HasFlag, cell.IsCoreCastle, isNight, _sandMat);
            }
        }

        public string ComputeWallNeighborsKey(int x, int y)
        {
            bool n = IsWallLink(x, y + 1);
            bool s = IsWallLink(x, y - 1);
            bool e = IsWallLink(x + 1, y);
            bool w = IsWallLink(x - 1, y);
            return $"{(n ? 1 : 0)}{(e ? 1 : 0)}{(s ? 1 : 0)}{(w ? 1 : 0)}";
        }

        private GameObject BuildSingle(GameObject prefab, Material sandOverride)
        {
            var go = Object.Instantiate(prefab);
            if (sandOverride != null) ApplyOverrideMat(go, sandOverride);
            return go;
        }

        private GameObject BuildTower(ref Cell cell, Material sandOverride)
        {
            var root = new GameObject($"Tower_Lv{cell.StructureLevel}");
            int floors = Mathf.Max(1, cell.StructureLevel);
            float y = 0f;

            for (int f = 0; f < floors; f++)
            {
                GameObject partPrefab = f == 0 ? _catalog.TowerBasePrefab
                                      : (f == floors - 1 && floors >= 2) ? _catalog.TowerMidWindowPrefab
                                      : _catalog.TowerMidPrefab;
                var part = Object.Instantiate(partPrefab, root.transform);
                part.transform.localPosition = new Vector3(0f, y, 0f);
                float sc = Mathf.Lerp(1.0f, 0.90f, f / 6f);
                part.transform.localScale = Vector3.one * sc;
                ApplyTowerMaterial(part, sandOverride, cell.IsCoreCastle);
                y += (f == 0 ? 0.56f : 0.48f) * sc;
            }

            var top = Object.Instantiate(_catalog.TowerTopPrefab, root.transform);
            top.transform.localPosition = new Vector3(0f, y, 0f);
            float topSc = Mathf.Lerp(1.0f, 0.90f, (floors - 1) / 6f);
            top.transform.localScale = Vector3.one * topSc;
            ApplyTowerMaterial(top, sandOverride, cell.IsCoreCastle);
            y += 0.24f * topSc;

            if (floors >= 3 && _catalog.TowerRoofPrefab != null)
            {
                var roof = Object.Instantiate(_catalog.TowerRoofPrefab, root.transform);
                roof.transform.localPosition = new Vector3(0f, y, 0f);
                roof.transform.localScale = Vector3.one * 0.90f;
                y += 0.42f;
            }

            if ((cell.HasFlag || cell.IsCoreCastle) && _catalog.FlagPrefab != null)
            {
                var flag = Object.Instantiate(_catalog.FlagPrefab, root.transform);
                flag.transform.localPosition = new Vector3(0f, y, 0f);
                flag.transform.localScale = Vector3.one * 0.80f;
            }
            return root;
        }

        private void ApplyTowerMaterial(GameObject part, Material sandOverride, bool isCoreCastle)
        {
            if (sandOverride != null) ApplyOverrideMat(part, sandOverride);
            else if (isCoreCastle) ApplyOverrideMat(part, _catalog.SculptedSandGoldMat);
        }

        private GameObject BuildWall(int x, int y, Material sandOverride)
        {
            GetWallShape(x, y, out bool useCorner, out float yaw);
            var go = Object.Instantiate(useCorner ? _catalog.WallCornerPrefab : _catalog.WallStraightPrefab);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (sandOverride != null) ApplyOverrideMat(go, sandOverride);
            return go;
        }

        private GameObject BuildSeawall(int level, Material sandOverride)
        {
            var root = new GameObject($"Seawall_Lv{level}");
            int tiers = Mathf.Max(1, level);
            float y = 0f;
            for (int i = 0; i < tiers; i++)
            {
                var part = Object.Instantiate(i == 0 ? _catalog.SeawallBasePrefab : _catalog.SeawallTopPrefab, root.transform);
                part.transform.localPosition = new Vector3(0f, y, 0f);
                if (sandOverride != null) ApplyOverrideMat(part, sandOverride);
                y += i == 0 ? 0.62f : 0.48f;
            }
            return root;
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
    }
}
