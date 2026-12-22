using System;
using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Grid
{
    public class BeachGrid
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int CellCount;
        public readonly float SlopeCmPerRow;
        public readonly float CmToWorldY;
        public readonly Cell[] Cells;

        public int ActiveMinX { get; private set; }
        public int ActiveMaxX { get; private set; }
        public int ActiveMinY { get; private set; }
        public int ActiveMaxY { get; private set; }
        public int ActiveTier { get; private set; }

        public bool IsTerrainDirty { get; set; } = true;
        public event Action<int> OnCellChanged;

        // Pre-allocated BFS buffers (zero GC)
        private readonly int[] _bfsQueue;
        private readonly bool[] _bfsVisited;
        private static readonly int[] DirX = { 1, -1, 0, 0 };
        private static readonly int[] DirY = { 0, 0, 1, -1 };

        private readonly BalanceData _balance;

        public BeachGrid(BalanceData balance)
        {
            _balance = balance ?? new BalanceData();
            Width = _balance.GridWidth;
            Height = _balance.GridHeight;
            CellCount = Width * Height;
            SlopeCmPerRow = _balance.GroundSlopeCmPerRow;
            CmToWorldY = _balance.CmToWorldY;

            Cells = new Cell[CellCount];
            _bfsQueue = new int[CellCount];
            _bfsVisited = new bool[CellCount];

            ResetGrid(0);
        }

        public void ResetGrid(int beachTier)
        {
            SetActiveTier(beachTier);
            for (int y = 0; y < Height; y++)
            {
                float ground = SlopeCmPerRow * y;
                for (int x = 0; x < Width; x++)
                {
                    int idx = Index(x, y);
                    Cells[idx] = new Cell
                    {
                        X = x,
                        Y = y,
                        BaseGroundCm = ground,
                        StructureId = null,
                        StructureLevel = 0,
                        StructureHeightCm = 0f,
                        Hp = 0f,
                        MaxHp = 0f,
                        HasFlag = false,
                        HasRuins = false,
                        RuinsHeightCm = 0f,
                        WaterDepthCm = 0f,
                        DisplayWaterDepthCm = 0f,
                        Wetness = y == 0 ? 0.65f : 0f,
                        IsSubmergedByTide = false,
                        HasShellDrop = false,
                        ShellDropAmount = 0,
                        IsCoreCastle = false,
                        PreviewFlooded = false,
                        PreviewEdge = false,
                        PreviewWeakSpot = false
                    };
                }
            }
            IsTerrainDirty = true;
        }

        public void SetActiveTier(int tier)
        {
            int maxTier = Mathf.Max(0, _balance.BeachTierWidths.Length - 1);
            ActiveTier = Mathf.Clamp(tier, 0, maxTier);
            int w = _balance.BeachTierWidths[ActiveTier];
            int h = _balance.BeachTierHeights[ActiveTier];
            int centerX = _balance.CoreCastleX;
            ActiveMinX = Mathf.Clamp(centerX - w / 2, 0, Width - w);
            ActiveMaxX = ActiveMinX + w - 1;
            ActiveMinY = 0;
            ActiveMaxY = Mathf.Clamp(h - 1, 0, Height - 1);
            IsTerrainDirty = true;
        }

        public int Index(int x, int y) => y * Width + x;

        public bool InBounds(int x, int y) => x >= 0 && x < Width && y >= 0 && y < Height;

        public bool IsActiveCell(int x, int y) =>
            x >= ActiveMinX && x <= ActiveMaxX && y >= ActiveMinY && y <= ActiveMaxY;

        public Vector3 GetActiveCenterWorld()
        {
            float cx = (ActiveMinX + ActiveMaxX + 1) * 0.5f;
            float cz = (ActiveMinY + ActiveMaxY + 1) * 0.5f;
            float avgGround = (ActiveMinY + ActiveMaxY) * 0.5f * SlopeCmPerRow;
            return new Vector3(cx, avgGround * CmToWorldY, cz);
        }

        public Vector3 CellToWorldCenter(int x, int y)
        {
            int idx = Index(x, y);
            float elev = Cells[idx].CellFloorCm * CmToWorldY;
            return new Vector3(x + 0.5f, elev, y + 0.5f);
        }

        public Vector3 CellToWorldTop(int x, int y)
        {
            int idx = Index(x, y);
            float elev = Cells[idx].EffectiveHeightCm * CmToWorldY;
            return new Vector3(x + 0.5f, elev, y + 0.5f);
        }

        public bool WorldToCell(Vector3 worldPos, out int x, out int y)
        {
            x = Mathf.FloorToInt(worldPos.x);
            y = Mathf.FloorToInt(worldPos.z);
            return InBounds(x, y);
        }

        public bool IsWaterSourceCell(int x, int y)
        {
            if (!InBounds(x, y)) return false;
            if (y == 0) return true;
            ref Cell c = ref Cells[Index(x, y)];
            return c.IsSubmergedByTide || c.WaterDepthCm >= 1f;
        }

        public void NotifyCellChanged(int idx)
        {
            IsTerrainDirty = true;
            OnCellChanged?.Invoke(idx);
        }

        public void ClearWavePreview()
        {
            for (int i = 0; i < CellCount; i++)
            {
                if (Cells[i].PreviewFlooded || Cells[i].PreviewEdge || Cells[i].PreviewWeakSpot)
                {
                    Cells[i].PreviewFlooded = false;
                    Cells[i].PreviewEdge = false;
                    Cells[i].PreviewWeakSpot = false;
                    IsTerrainDirty = true;
                }
            }
        }

        public void UpdateTideSubmersion(float seaLevelCm)
        {
            int head = 0;
            int tail = 0;
            for (int i = 0; i < CellCount; i++)
            {
                Cells[i].IsSubmergedByTide = false;
                _bfsVisited[i] = false;
            }

            // Seed from y=0 shoreline
            for (int x = 0; x < Width; x++)
            {
                int idx = Index(x, 0);
                if (Cells[idx].EffectiveHeightCm <= seaLevelCm)
                {
                    Cells[idx].IsSubmergedByTide = true;
                    Cells[idx].Wetness = 1f;
                    _bfsVisited[idx] = true;
                    _bfsQueue[tail++] = idx;
                }
            }

            while (head < tail)
            {
                int cur = _bfsQueue[head++];
                int cx = cur % Width;
                int cy = cur / Width;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + DirX[d];
                    int ny = cy + DirY[d];
                    if (!InBounds(nx, ny)) continue;
                    int nIdx = Index(nx, ny);
                    if (_bfsVisited[nIdx]) continue;
                    _bfsVisited[nIdx] = true;
                    if (Cells[nIdx].EffectiveHeightCm <= seaLevelCm)
                    {
                        Cells[nIdx].IsSubmergedByTide = true;
                        Cells[nIdx].Wetness = 1f;
                        _bfsQueue[tail++] = nIdx;
                    }
                }
            }
        }

        public int GetDistanceToNearestWater(int x, int y)
        {
            int best = y; // Distance to y=0 sea edge at worst
            for (int i = 0; i < CellCount; i++)
            {
                ref Cell c = ref Cells[i];
                if (c.Y == 0 || c.IsSubmergedByTide || c.WaterDepthCm >= 1f)
                {
                    int d = Mathf.Abs(c.X - x) + Mathf.Abs(c.Y - y);
                    if (d < best) best = d;
                    if (best == 0) return 0;
                }
            }
            return best;
        }

        public bool IsDrainConnectedToSea(int startX, int startY)
        {
            if (!InBounds(startX, startY)) return false;
            Array.Clear(_bfsVisited, 0, CellCount);
            int head = 0;
            int tail = 0;
            int startIdx = Index(startX, startY);
            _bfsVisited[startIdx] = true;
            _bfsQueue[tail++] = startIdx;

            while (head < tail)
            {
                int cur = _bfsQueue[head++];
                int cx = cur % Width;
                int cy = cur / Width;
                if (cy == 0 || Cells[cur].IsSubmergedByTide) return true;

                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + DirX[d];
                    int ny = cy + DirY[d];
                    if (!InBounds(nx, ny)) continue;
                    int nIdx = Index(nx, ny);
                    if (_bfsVisited[nIdx]) continue;
                    ref Cell nc = ref Cells[nIdx];
                    if (ny == 0 || nc.IsSubmergedByTide) return true;
                    if (nc.IsTrenchOrDrain)
                    {
                        _bfsVisited[nIdx] = true;
                        _bfsQueue[tail++] = nIdx;
                    }
                }
            }
            return false;
        }
    }
}
