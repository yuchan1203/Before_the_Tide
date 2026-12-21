using System;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    public class FloodSolver
    {
        public int FloodedCount { get; private set; }
        public float FinalLevelCm { get; private set; }
        public bool StoppedByVolume { get; private set; }
        public bool StoppedByHeight { get; private set; }

        public int[] FloodedOrder => _floodedOrder;
        public float[] CellWaterDepthCm => _cellWaterDepth;
        public bool[] IsFlooded => _isFlooded;
        public bool[] IsEdge => _isEdge;

        // Pre-allocated min-heap & scratch buffers (zero GC)
        private readonly int _capacity;
        private readonly int[] _heapCell;
        private readonly float[] _heapKey;
        private int _heapSize;

        private readonly bool[] _inHeapOrDone;
        private readonly bool[] _isFlooded;
        private readonly bool[] _isEdge;
        private readonly int[] _floodedOrder;
        private readonly float[] _cellWaterDepth;

        private static readonly int[] DirX = { 1, -1, 0, 0 };
        private static readonly int[] DirY = { 0, 0, 1, -1 };

        public FloodSolver(int maxCells = 960)
        {
            _capacity = maxCells;
            _heapCell = new int[maxCells];
            _heapKey = new float[maxCells];
            _inHeapOrDone = new bool[maxCells];
            _isFlooded = new bool[maxCells];
            _isEdge = new bool[maxCells];
            _floodedOrder = new int[maxCells];
            _cellWaterDepth = new float[maxCells];
        }

        public void Solve(BeachGrid grid, float seaLevelCm, float waveHeightCm, float waveVolume, bool restrictToActive = true)
        {
            if (grid == null) return;
            int total = grid.CellCount;
            if (total > _capacity)
                throw new ArgumentException($"Grid size {total} exceeds FloodSolver capacity {_capacity}");

            _heapSize = 0;
            FloodedCount = 0;
            FinalLevelCm = seaLevelCm;
            StoppedByVolume = false;
            StoppedByHeight = false;

            Array.Clear(_inHeapOrDone, 0, total);
            Array.Clear(_isFlooded, 0, total);
            Array.Clear(_isEdge, 0, total);
            Array.Clear(_cellWaterDepth, 0, total);

            if (waveVolume <= 0f || waveHeightCm < 0f)
            {
                return;
            }

            float maxLevelCm = seaLevelCm + waveHeightCm;
            int minX = restrictToActive ? grid.ActiveMinX : 0;
            int maxX = restrictToActive ? grid.ActiveMaxX : grid.Width - 1;
            int minY = restrictToActive ? grid.ActiveMinY : 0;
            int maxY = restrictToActive ? grid.ActiveMaxY : grid.Height - 1;

            // Seed shoreline and cells adjacent to tide-submerged cells
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    int idx = grid.Index(x, y);
                    bool touchesSea = (y == minY) || grid.Cells[idx].IsSubmergedByTide;
                    if (!touchesSea)
                    {
                        for (int d = 0; d < 4; d++)
                        {
                            int nx = x + DirX[d];
                            int ny = y + DirY[d];
                            if (grid.InBounds(nx, ny) && grid.Cells[grid.Index(nx, ny)].IsSubmergedByTide)
                            {
                                touchesSea = true;
                                break;
                            }
                        }
                    }

                    if (touchesSea && !_inHeapOrDone[idx])
                    {
                        PushHeap(idx, grid.Cells[idx].EffectiveHeightCm);
                        _inHeapOrDone[idx] = true;
                    }
                }
            }

            float level = seaLevelCm;
            int n = 0;
            float sumE = 0f;
            float remainingVol = waveVolume;

            while (_heapSize > 0)
            {
                PopHeap(out int c, out float e);

                if (e > maxLevelCm)
                {
                    StoppedByHeight = true;
                    break;
                }

                // If adding this cell raises water level, verify volume is sufficient
                if (e > level && n > 0)
                {
                    float needed = n * e - sumE;
                    if (needed > remainingVol)
                    {
                        level = (remainingVol + sumE) / n;
                        StoppedByVolume = true;
                        break;
                    }
                }

                // If this is a deep basin cell (e.g., trench) below current level, check if volume can fill it
                if (e < level)
                {
                    float fillCost = level - e;
                    if (fillCost > remainingVol && n > 0)
                    {
                        // Partially fills this trench and absorbs remaining volume; does not spill past it!
                        _floodedOrder[n++] = c;
                        _isFlooded[c] = true;
                        _cellWaterDepth[c] = Mathf.Max(0f, remainingVol);
                        remainingVol = 0f;
                        StoppedByVolume = true;
                        break;
                    }
                    // Absorbs water to catch up to current flood level
                    sumE += e;
                    _floodedOrder[n++] = c;
                    _isFlooded[c] = true;
                    PushNeighbors(grid, c, minX, maxX, minY, maxY);
                    continue;
                }

                // Normal advance
                float nextLevel = Mathf.Max(level, e);
                float nextNeeded = (n + 1) * nextLevel - (sumE + e);
                if (nextNeeded > remainingVol)
                {
                    // Even lifting to nextLevel exceeds volume
                    if (n > 0)
                    {
                        level = (remainingVol + sumE) / n;
                    }
                    StoppedByVolume = true;
                    break;
                }

                level = nextLevel;
                sumE += e;
                _floodedOrder[n++] = c;
                _isFlooded[c] = true;

                PushNeighbors(grid, c, minX, maxX, minY, maxY);
            }

            if (!StoppedByVolume && n > 0)
            {
                float maxPossible = (remainingVol + sumE) / n;
                level = Mathf.Clamp(maxPossible, level, maxLevelCm);
            }

            FloodedCount = n;
            FinalLevelCm = level;

            // Compute water depth and edge flags for every flooded cell
            for (int i = 0; i < n; i++)
            {
                int idx = _floodedOrder[i];
                if (_cellWaterDepth[idx] <= 0f)
                {
                    float e = grid.Cells[idx].EffectiveHeightCm;
                    float depth = Mathf.Max(0f, FinalLevelCm - e);
                    _cellWaterDepth[idx] = depth;
                }

                int cx = idx % grid.Width;
                int cy = idx / grid.Width;
                bool edge = false;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + DirX[d];
                    int ny = cy + DirY[d];
                    if (nx < minX || nx > maxX || ny < minY || ny > maxY) continue;
                    int nIdx = grid.Index(nx, ny);
                    if (!_isFlooded[nIdx])
                    {
                        edge = true;
                        break;
                    }
                }
                _isEdge[idx] = edge;
            }
        }

        private void PushNeighbors(BeachGrid grid, int cellIdx, int minX, int maxX, int minY, int maxY)
        {
            int cx = cellIdx % grid.Width;
            int cy = cellIdx / grid.Width;
            for (int d = 0; d < 4; d++)
            {
                int nx = cx + DirX[d];
                int ny = cy + DirY[d];
                if (nx < minX || nx > maxX || ny < minY || ny > maxY) continue;
                int nIdx = grid.Index(nx, ny);
                if (_inHeapOrDone[nIdx]) continue;
                _inHeapOrDone[nIdx] = true;
                PushHeap(nIdx, grid.Cells[nIdx].EffectiveHeightCm);
            }
        }

        private void PushHeap(int cellIdx, float key)
        {
            int i = _heapSize++;
            _heapCell[i] = cellIdx;
            _heapKey[i] = key;
            while (i > 0)
            {
                int p = (i - 1) >> 1;
                if (_heapKey[p] <= _heapKey[i]) break;
                SwapHeap(i, p);
                i = p;
            }
        }

        private void PopHeap(out int cellIdx, out float key)
        {
            cellIdx = _heapCell[0];
            key = _heapKey[0];
            _heapSize--;
            if (_heapSize > 0)
            {
                _heapCell[0] = _heapCell[_heapSize];
                _heapKey[0] = _heapKey[_heapSize];
                int i = 0;
                while (true)
                {
                    int l = (i << 1) + 1;
                    int r = l + 1;
                    int smallest = i;
                    if (l < _heapSize && _heapKey[l] < _heapKey[smallest]) smallest = l;
                    if (r < _heapSize && _heapKey[r] < _heapKey[smallest]) smallest = r;
                    if (smallest == i) break;
                    SwapHeap(i, smallest);
                    i = smallest;
                }
            }
        }

        private void SwapHeap(int a, int b)
        {
            int tc = _heapCell[a];
            _heapCell[a] = _heapCell[b];
            _heapCell[b] = tc;

            float tk = _heapKey[a];
            _heapKey[a] = _heapKey[b];
            _heapKey[b] = tk;
        }
    }
}
