using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using UnityEngine;

namespace BeforeTheTide.Water
{
    public enum WavePhase
    {
        Idle = 0,
        Preview = 1,
        Surge = 2
    }

    public class WaveDirector : MonoBehaviour
    {
        public WavePhase Phase { get; private set; } = WavePhase.Idle;
        public WaveSpec CurrentWave { get; private set; }
        public FloodSolver Solver { get; private set; }
        public float PreviewProgress01 { get; private set; }
        public float SurgeProgress01 { get; private set; }
        public int MaxFloodedRow { get; private set; }
        public bool IsFlattening => _flattening;

        public event Action<WaveSpec, bool> OnWaveImpactCompleted; // spec, isFinalWave
        public event Action<WaveSpec> OnWaveSurgeStarted;
        public event Action<WaveSpec> OnWaveBroken;
        public event Action OnFinalFlattenComplete;

        private GameDesignDatabase _db;
        private BeachGrid _grid;
        private TideClock _clock;
        private DamageSystem _damage;
        private GameState _state;
        private ActiveSkillSystem _activeSkills;

        private float _phaseTimer;
        private int _revealedCount;
        private bool _flattening;
        private float _flattenTimer;

        public void Initialize(
            GameDesignDatabase db,
            BeachGrid grid,
            TideClock clock,
            DamageSystem damage,
            GameState state)
        {
            _db = db;
            _grid = grid;
            _clock = clock;
            _damage = damage;
            _state = state;
            Solver = new FloodSolver(grid.CellCount);

            _clock.OnWavePreviewStart += BeginWavePreview;
        }

        public void SetActiveSkills(ActiveSkillSystem skills)
        {
            _activeSkills = skills;
        }

        private void OnDestroy()
        {
            if (_clock != null)
            {
                _clock.OnWavePreviewStart -= BeginWavePreview;
            }
        }

        public void ResetState()
        {
            Phase = WavePhase.Idle;
            _phaseTimer = 0f;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;
            MaxFloodedRow = 0;
            _revealedCount = 0;
            _flattening = false;
            _flattenTimer = 0f;
            _grid?.ClearWavePreview();
        }

        public void AbortCurrentWave()
        {
            Phase = WavePhase.Idle;
            _flattening = false;
            _flattenTimer = 0f;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;
            _grid?.ClearWavePreview();
        }

        public bool ApplyMidWaveBreaker()
        {
            if (Phase == WavePhase.Idle) return false;
            float cut = _db != null ? (1f - _db.Balance.WaveBreakerCutRatio) : 0.6f;
            var spec = CurrentWave;
            spec.HeightCm *= cut;
            spec.Volume *= cut;
            CurrentWave = spec;

            if (Phase == WavePhase.Preview && _grid != null && _clock != null)
            {
                SolveAndApplyPreview(spec);
            }
            OnWaveBroken?.Invoke(spec);
            return true;
        }

        public void BeginWavePreview(WaveSpec spec)
        {
            if (_activeSkills != null && _activeSkills.ConsumeWaveBreakerCharge())
            {
                float cut = 1f - _db.Balance.WaveBreakerCutRatio;
                spec.HeightCm *= cut;
                spec.Volume *= cut;
                OnWaveBroken?.Invoke(spec);
            }

            CurrentWave = spec;
            Phase = WavePhase.Preview;
            _phaseTimer = _db.Balance.WavePreviewSec;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;

            SolveAndApplyPreview(spec);
        }

        private void SolveAndApplyPreview(WaveSpec spec)
        {
            _grid.UpdateTideSubmersion(_clock.SeaLevelCm);
            Solver.Solve(_grid, _clock.SeaLevelCm, spec.HeightCm, spec.Volume, true);

            MaxFloodedRow = _grid.ActiveMinY;
            _grid.ClearWavePreview();
            int readSeaLv = _state.GetUpgradeLevel("read_sea");
            for (int i = 0; i < Solver.FloodedCount; i++)
            {
                int idx = Solver.FloodedOrder[i];
                int y = _grid.Cells[idx].Y;
                if (y > MaxFloodedRow) MaxFloodedRow = y;
                if (readSeaLv >= 1 || y <= _grid.ActiveMinY + 1)
                {
                    _grid.Cells[idx].PreviewFlooded = true;
                    if (Solver.IsEdge[idx])
                        _grid.Cells[idx].PreviewEdge = true;
                }
            }
            _grid.IsTerrainDirty = true;
        }

        private void Update()
        {
            if (_db == null || _grid == null || _clock == null || _clock.IsPaused || _clock.FocusPaused)
                return;

            float dt = Time.deltaTime;

            if (_flattening)
            {
                _flattenTimer -= dt;
                float t = Mathf.Clamp01(1f - _flattenTimer / 2.2f);
                for (int i = 0; i < _grid.CellCount; i++)
                {
                    ref Cell cell = ref _grid.Cells[i];
                    cell.Wetness = Mathf.Lerp(cell.Wetness, 1f, dt * 2.5f);
                    if (t > 0.55f)
                        cell.DisplayWaterDepthCm = Mathf.Lerp(cell.DisplayWaterDepthCm, 0f, dt * 3f);
                }
                _grid.IsTerrainDirty = true;
                if (_flattenTimer <= 0f)
                {
                    _flattening = false;
                    OnFinalFlattenComplete?.Invoke();
                }
                return;
            }

            if (Phase == WavePhase.Preview)
            {
                _phaseTimer -= dt;
                PreviewProgress01 = Mathf.Clamp01(1f - _phaseTimer / Mathf.Max(0.1f, _db.Balance.WavePreviewSec));
                if (_phaseTimer <= 0f)
                {
                    _grid.ClearWavePreview();
                    Phase = WavePhase.Surge;
                    _phaseTimer = 0f;
                    SurgeProgress01 = 0f;
                    _revealedCount = 0;
                    OnWaveSurgeStarted?.Invoke(CurrentWave);
                }
            }
            else if (Phase == WavePhase.Surge)
            {
                _phaseTimer += dt;
                float progress = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec));
                SurgeProgress01 = progress;
                int targetReveal = Mathf.RoundToInt(Solver.FloodedCount * progress);
                while (_revealedCount < targetReveal && _revealedCount < Solver.FloodedCount)
                {
                    int idx = Solver.FloodedOrder[_revealedCount++];
                    ref Cell cell = ref _grid.Cells[idx];
                    float d = Mathf.Max(1.5f, Solver.CellWaterDepthCm[idx]);
                    if (d > cell.DisplayWaterDepthCm) cell.DisplayWaterDepthCm = d;
                    cell.Wetness = 1f;
                }
                _grid.IsTerrainDirty = true;

                if (progress >= 1f)
                {
                    CommitWaveImpact();
                }
            }

            // Always drain standing water and dry sand
            TickDrainAndDry(dt);
            _damage.TickStandingWaterDamage(dt);
        }

        private void CommitWaveImpact()
        {
            Phase = WavePhase.Idle;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;

            for (int i = 0; i < Solver.FloodedCount; i++)
            {
                int idx = Solver.FloodedOrder[i];
                ref Cell cell = ref _grid.Cells[idx];
                float d = Solver.CellWaterDepthCm[idx];
                float retain = cell.IsTrenchOrDrain ? 1.0f : 0.45f;
                cell.WaterDepthCm = Mathf.Max(cell.WaterDepthCm, d * retain);
                cell.DisplayWaterDepthCm = Mathf.Max(cell.DisplayWaterDepthCm, d);
                cell.Wetness = 1f;
            }
            _grid.IsTerrainDirty = true;

            _damage.ApplyWaveImpact(Solver);
            _activeSkills?.ClearWaveBreakerAfterImpact();

            bool isFinal = CurrentWave.IsHighTideWave || CurrentWave.IsGreatTide;
            OnWaveImpactCompleted?.Invoke(CurrentWave, isFinal);

            if (isFinal && !_flattening && _grid.Cells[_grid.Index(_db.Balance.CoreCastleX, _db.Balance.CoreCastleY)].HasStructure)
            {
                _flattening = true;
                _flattenTimer = 2.2f;
            }
        }

        private void TickDrainAndDry(float dt)
        {
            _grid.UpdateTideSubmersion(_clock.SeaLevelCm);

            int fastDrainLv = _state != null ? _state.GetUpgradeLevel("fast_drain") : 0;
            float drainMult = 1f + 0.35f * fastDrainLv;
            float naturalSeep = _db.Balance.NaturalSeepageCmPerSec * (1f + 0.12f * fastDrainLv);
            float drainBonus = _db.Balance.DrainChannelBonusCmPerSec * drainMult;
            float dryRate = 1f / Mathf.Max(1f, _db.Balance.WetSandDrySec);
            bool anyWetChange = false;

            for (int i = 0; i < _grid.CellCount; i++)
            {
                ref Cell cell = ref _grid.Cells[i];

                if (cell.WaterDepthCm > 0f)
                {
                    float drainRate = naturalSeep;
                    if (cell.StructureId == "drain" && _grid.IsDrainConnectedToSea(cell.X, cell.Y))
                    {
                        drainRate += drainBonus;
                    }
                    else if (cell.IsTrenchOrDrain && HasConnectedSeaDrainNearby(cell.X, cell.Y))
                    {
                        drainRate += drainBonus * 0.7f;
                    }

                    cell.WaterDepthCm = Mathf.Max(0f, cell.WaterDepthCm - drainRate * dt);
                }

                // Smoothly relax display water down to actual water depth
                float targetDisplay = cell.IsSubmergedByTide
                    ? Mathf.Max(cell.WaterDepthCm, _clock.SeaLevelCm - cell.CellFloorCm)
                    : cell.WaterDepthCm;
                cell.DisplayWaterDepthCm = Mathf.MoveTowards(cell.DisplayWaterDepthCm, targetDisplay, (naturalSeep * 2.2f + 3f) * dt);

                if (cell.WaterDepthCm <= 0.1f && !cell.IsSubmergedByTide && cell.Y > 0 && cell.Wetness > 0f)
                {
                    float prev = cell.Wetness;
                    cell.Wetness = Mathf.Max(0f, cell.Wetness - dryRate * dt);
                    if (Mathf.Abs(prev - cell.Wetness) > 0.01f) anyWetChange = true;
                }
            }

            if (anyWetChange) _grid.IsTerrainDirty = true;
        }

        private bool HasConnectedSeaDrainNearby(int x, int y)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int nx = x + dx;
                    int ny = y + dy;
                    if (!_grid.InBounds(nx, ny)) continue;
                    ref Cell nc = ref _grid.Cells[_grid.Index(nx, ny)];
                    if (nc.StructureId == "drain" && _grid.IsDrainConnectedToSea(nx, ny))
                        return true;
                }
            }
            return false;
        }
    }
}
