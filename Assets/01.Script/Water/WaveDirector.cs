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
        public int PreviewWeakSpotIndex { get; private set; } = -1;
        public float LastFrontDefenseCm { get; private set; }
        public bool LastWaveStoppedByVolume { get; private set; }
        public bool LastWaveStoppedByHeight { get; private set; }
        public int LastOvertoppedCount { get; private set; }
        public bool IsFlattening => _flattening;
        public bool[] RevealedMask => _revealedMask;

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
        private WaterDrainageSystem _drainage;

        private float _phaseTimer;
        private bool _flattening;
        private float _flattenTimer;
        private bool _previewDirty;
        private float _previewRefreshTimer;
        private bool[] _revealedMask;
        private bool _surgeGridDirty;
        private float _surgeResolveTimer;
        private float _liveDamageTimer;
        private float _liveDamageAccum;

        private static readonly int[] AdjX = { 1, -1, 0, 0 };
        private static readonly int[] AdjY = { 0, 0, 1, -1 };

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
            _revealedMask = new bool[grid.CellCount];
            _drainage = new WaterDrainageSystem(db, grid, clock, state);

            _clock.OnWavePreviewStart += BeginWavePreview;
            _grid.OnCellChanged += HandleGridChanged;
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
            if (_grid != null)
            {
                _grid.OnCellChanged -= HandleGridChanged;
            }
        }

        private void HandleGridChanged(int idx)
        {
            if (Phase == WavePhase.Preview)
                _previewDirty = true;
            else if (Phase == WavePhase.Surge)
                _surgeGridDirty = true;
        }

        public void ResetState()
        {
            Phase = WavePhase.Idle;
            _phaseTimer = 0f;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;
            MaxFloodedRow = 0;
            PreviewWeakSpotIndex = -1;
            LastFrontDefenseCm = 0f;
            LastWaveStoppedByVolume = false;
            LastWaveStoppedByHeight = false;
            LastOvertoppedCount = 0;
            _previewDirty = false;
            _previewRefreshTimer = 0f;
            _surgeGridDirty = false;
            _surgeResolveTimer = 0f;
            _liveDamageTimer = 0.25f;
            _liveDamageAccum = 0f;
            if (_revealedMask != null) Array.Clear(_revealedMask, 0, _revealedMask.Length);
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
            PreviewWeakSpotIndex = -1;
            _previewDirty = false;
            _previewRefreshTimer = 0f;
            _surgeGridDirty = false;
            _surgeResolveTimer = 0f;
            _liveDamageTimer = 0.25f;
            _liveDamageAccum = 0f;
            if (_revealedMask != null) Array.Clear(_revealedMask, 0, _revealedMask.Length);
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
            else if (Phase == WavePhase.Surge)
            {
                _surgeGridDirty = true;
                _surgeResolveTimer = 0f;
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
            _previewDirty = false;
            _previewRefreshTimer = 0.15f;

            SolveAndApplyPreview(spec);
        }

        public static int FindWeakSpotCell(BeachGrid grid, FloodSolver solver)
        {
            if (grid == null || solver == null) return -1;
            int bestIdx = -1;
            float bestEff = float.MaxValue;
            int bestY = int.MaxValue;
            for (int i = 0; i < solver.FloodedCount; i++)
            {
                int idx = solver.FloodedOrder[i];
                ref Cell c = ref grid.Cells[idx];
                if (!c.IsStandingStructure) continue;
                float eff = c.EffectiveHeightCm;
                if (solver.FinalLevelCm <= eff) continue;
                if (eff < bestEff - 0.001f || (Mathf.Abs(eff - bestEff) <= 0.001f && c.Y < bestY))
                {
                    bestEff = eff;
                    bestY = c.Y;
                    bestIdx = idx;
                }
            }
            return bestIdx;
        }

        private void SolveAndApplyPreview(WaveSpec spec)
        {
            _grid.UpdateTideSubmersion(_clock.SeaLevelCm);
            Solver.Solve(_grid, _clock.SeaLevelCm, spec.HeightCm, spec.Volume, true);

            MaxFloodedRow = _grid.ActiveMinY;
            _grid.ClearWavePreview();
            for (int i = 0; i < Solver.FloodedCount; i++)
            {
                int idx = Solver.FloodedOrder[i];
                int y = _grid.Cells[idx].Y;
                if (y > MaxFloodedRow) MaxFloodedRow = y;
                _grid.Cells[idx].PreviewFlooded = true;
                if (Solver.IsEdge[idx])
                    _grid.Cells[idx].PreviewEdge = true;
            }
            PreviewWeakSpotIndex = FindWeakSpotCell(_grid, Solver);
            if (PreviewWeakSpotIndex >= 0)
                _grid.Cells[PreviewWeakSpotIndex].PreviewWeakSpot = true;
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
                float t = Mathf.Clamp01(1f - _flattenTimer / 1.4f);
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
                _previewRefreshTimer -= dt;
                if (_previewDirty && _previewRefreshTimer <= 0f)
                {
                    _previewDirty = false;
                    _previewRefreshTimer = 0.15f;
                    SolveAndApplyPreview(CurrentWave);
                }

                _phaseTimer -= dt;
                PreviewProgress01 = Mathf.Clamp01(1f - _phaseTimer / Mathf.Max(0.1f, _db.Balance.WavePreviewSec));
                if (_phaseTimer <= 0f)
                {
                    _previewDirty = false;
                    PreviewWeakSpotIndex = -1;
                    _grid.ClearWavePreview();
                    Phase = WavePhase.Surge;
                    _phaseTimer = 0f;
                    SurgeProgress01 = 0f;
                    _surgeGridDirty = false;
                    _surgeResolveTimer = _db.Balance.LiveResolveIntervalSec;
                    _liveDamageTimer = 0.25f;
                    _liveDamageAccum = 0f;
                    if (_revealedMask != null) Array.Clear(_revealedMask, 0, _revealedMask.Length);
                    RevealSurgeUpTo(_db.Balance.LiveSurgeStartRatio);
                    OnWaveSurgeStarted?.Invoke(CurrentWave);
                }
            }
            else if (Phase == WavePhase.Surge)
            {
                _phaseTimer += dt;
                float progress = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec));
                SurgeProgress01 = progress;

                _surgeResolveTimer -= dt;
                if (_surgeGridDirty && _surgeResolveTimer <= 0f)
                {
                    _surgeGridDirty = false;
                    _surgeResolveTimer = _db.Balance.LiveResolveIntervalSec;
                    Solver.Solve(_grid, _clock.SeaLevelCm, CurrentWave.HeightCm, CurrentWave.Volume, true);
                    MaxFloodedRow = _grid.ActiveMinY;
                    for (int i = 0; i < Solver.FloodedCount; i++)
                    {
                        int y = _grid.Cells[Solver.FloodedOrder[i]].Y;
                        if (y > MaxFloodedRow) MaxFloodedRow = y;
                    }
                }

                float revealRatio = Mathf.Lerp(_db.Balance.LiveSurgeStartRatio, 1f, progress);
                RevealSurgeUpTo(revealRatio);

                _liveDamageAccum += dt;
                _liveDamageTimer -= dt;
                if (_liveDamageTimer <= 0f)
                {
                    float stepSec = _liveDamageAccum;
                    _liveDamageAccum = 0f;
                    _liveDamageTimer = 0.25f;
                    float fraction = (stepSec / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec)) * _db.Balance.LiveDamageScale;
                    _damage.ApplyWaveImpactScaled(Solver, fraction, _revealedMask, false);
                    if (Phase != WavePhase.Surge) return;
                }

                if (progress >= 1f)
                {
                    CommitWaveImpact();
                }
            }

            // Drain standing water and apply standing-water erosion only outside live surge
            if (Phase != WavePhase.Surge)
            {
                _drainage?.Tick(dt);
                _damage.TickStandingWaterDamage(dt);
            }
        }

        private void RevealSurgeUpTo(float revealRatio)
        {
            int targetReveal = Mathf.RoundToInt(Solver.FloodedCount * Mathf.Clamp01(revealRatio));
            for (int k = 0; k < targetReveal && k < Solver.FloodedCount; k++)
            {
                int idx = Solver.FloodedOrder[k];
                if (_revealedMask != null) _revealedMask[idx] = true;
                ref Cell cell = ref _grid.Cells[idx];
                float d = Mathf.Max(1.5f, Solver.CellWaterDepthCm[idx]);
                if (d > cell.DisplayWaterDepthCm) cell.DisplayWaterDepthCm = d;
                cell.Wetness = 1f;
            }
            _grid.IsTerrainDirty = true;
        }

        private void CommitWaveImpact()
        {
            Phase = WavePhase.Idle;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;
            _surgeGridDirty = false;
            _surgeResolveTimer = 0f;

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

            float remFraction = _liveDamageAccum > 0.001f
                ? (_liveDamageAccum / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec)) * _db.Balance.LiveDamageScale
                : 0f;
            _liveDamageAccum = 0f;

            RecordWaveImpactSummary();
            _damage.ApplyWaveImpactScaled(Solver, remFraction, _revealedMask, true);
            if (_revealedMask != null) Array.Clear(_revealedMask, 0, _revealedMask.Length);
            _activeSkills?.ClearWaveBreakerAfterImpact();

            bool isFinal = CurrentWave.IsHighTideWave || CurrentWave.IsGreatTide;
            OnWaveImpactCompleted?.Invoke(CurrentWave, isFinal);

            if (isFinal && !_flattening && _grid.Cells[_grid.Index(_db.Balance.CoreCastleX, _db.Balance.CoreCastleY)].HasStructure)
            {
                _flattening = true;
                _flattenTimer = 1.4f;
            }
        }

        private void RecordWaveImpactSummary()
        {
            LastWaveStoppedByVolume = Solver.StoppedByVolume;
            LastWaveStoppedByHeight = Solver.StoppedByHeight;
            LastOvertoppedCount = 0;

            float minDefense = float.MaxValue;
            for (int i = 0; i < Solver.FloodedCount; i++)
            {
                int idx = Solver.FloodedOrder[i];
                ref Cell c = ref _grid.Cells[idx];
                if (c.IsStandingStructure)
                {
                    float eff = c.EffectiveHeightCm;
                    if (Solver.FinalLevelCm > eff)
                        LastOvertoppedCount++;
                    if (eff < minDefense)
                        minDefense = eff;
                }
                if (Solver.IsEdge[idx])
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int nx = c.X + AdjX[d];
                        int ny = c.Y + AdjY[d];
                        if (!_grid.InBounds(nx, ny)) continue;
                        int nIdx = _grid.Index(nx, ny);
                        if (Solver.IsFlooded[nIdx]) continue;
                        ref Cell nc = ref _grid.Cells[nIdx];
                        if (!nc.IsStandingStructure) continue;
                        float eff = nc.EffectiveHeightCm;
                        if (eff < minDefense)
                            minDefense = eff;
                    }
                }
            }

            LastFrontDefenseCm = minDefense < float.MaxValue ? minDefense : 0f;
        }
    }
}
