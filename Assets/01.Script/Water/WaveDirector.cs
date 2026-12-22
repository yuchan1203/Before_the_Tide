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
        private const float PreviewRefreshIntervalSec = 0.15f;
        private const float LiveDamageTickIntervalSec = 0.25f;
        private const float FinalFlattenDurationSec = 1.4f;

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
        private WaveFloodApplier _floodApplier;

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
            _floodApplier = new WaveFloodApplier(grid, Solver);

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
                _clock.OnWavePreviewStart -= BeginWavePreview;
            if (_grid != null)
                _grid.OnCellChanged -= HandleGridChanged;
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
            _phaseTimer = 0f;
            MaxFloodedRow = 0;
            LastFrontDefenseCm = 0f;
            LastWaveStoppedByVolume = false;
            LastWaveStoppedByHeight = false;
            LastOvertoppedCount = 0;
            ResetTransientPhaseState();
        }

        public void AbortCurrentWave()
        {
            ResetTransientPhaseState();
        }

        private void ResetTransientPhaseState()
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
            _liveDamageTimer = LiveDamageTickIntervalSec;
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
            _previewRefreshTimer = PreviewRefreshIntervalSec;

            SolveAndApplyPreview(spec);
        }

        public static int FindWeakSpotCell(BeachGrid grid, FloodSolver solver)
            => WaveFloodApplier.FindWeakSpotCell(grid, solver);

        private void SolveAndApplyPreview(WaveSpec spec)
        {
            _floodApplier.ApplyPreview(_clock.SeaLevelCm, spec, out int maxFloodedRow, out int weakSpotIndex);
            MaxFloodedRow = maxFloodedRow;
            PreviewWeakSpotIndex = weakSpotIndex;
        }

        private void Update()
        {
            if (_db == null || _grid == null || _clock == null || _clock.IsPaused || _clock.FocusPaused)
                return;

            float dt = Time.deltaTime;

            if (_flattening)
            {
                TickFlatten(dt);
                return;
            }

            if (Phase == WavePhase.Preview)
            {
                TickPreview(dt);
            }
            else if (Phase == WavePhase.Surge)
            {
                if (!TickSurge(dt)) return;
            }

            // Drain standing water and apply standing-water erosion only outside live surge
            if (Phase != WavePhase.Surge)
            {
                _drainage?.Tick(dt);
                _damage.TickStandingWaterDamage(dt);
            }
        }

        private void TickFlatten(float dt)
        {
            _flattenTimer -= dt;
            float t = Mathf.Clamp01(1f - _flattenTimer / FinalFlattenDurationSec);
            _floodApplier.ApplyFlattenStep(dt, t);
            if (_flattenTimer <= 0f)
            {
                _flattening = false;
                OnFinalFlattenComplete?.Invoke();
            }
        }

        private void TickPreview(float dt)
        {
            _previewRefreshTimer -= dt;
            if (_previewDirty && _previewRefreshTimer <= 0f)
            {
                _previewDirty = false;
                _previewRefreshTimer = PreviewRefreshIntervalSec;
                SolveAndApplyPreview(CurrentWave);
            }

            _phaseTimer -= dt;
            PreviewProgress01 = Mathf.Clamp01(1f - _phaseTimer / Mathf.Max(0.1f, _db.Balance.WavePreviewSec));
            if (_phaseTimer <= 0f)
                BeginSurge();
        }

        private void BeginSurge()
        {
            _previewDirty = false;
            PreviewWeakSpotIndex = -1;
            _grid.ClearWavePreview();
            Phase = WavePhase.Surge;
            _phaseTimer = 0f;
            SurgeProgress01 = 0f;
            _surgeGridDirty = false;
            _surgeResolveTimer = _db.Balance.LiveResolveIntervalSec;
            _liveDamageTimer = LiveDamageTickIntervalSec;
            _liveDamageAccum = 0f;
            if (_revealedMask != null) Array.Clear(_revealedMask, 0, _revealedMask.Length);
            RevealSurgeUpTo(_db.Balance.LiveSurgeStartRatio);
            OnWaveSurgeStarted?.Invoke(CurrentWave);
        }

        private bool TickSurge(float dt)
        {
            _phaseTimer += dt;
            float progress = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec));
            SurgeProgress01 = progress;

            _surgeResolveTimer -= dt;
            if (_surgeGridDirty && _surgeResolveTimer <= 0f)
                RefreshSurgeSolution();

            float revealRatio = Mathf.Lerp(_db.Balance.LiveSurgeStartRatio, 1f, progress);
            RevealSurgeUpTo(revealRatio);

            _liveDamageAccum += dt;
            _liveDamageTimer -= dt;
            if (_liveDamageTimer <= 0f)
            {
                ApplyLiveSurgeDamageStep();
                if (Phase != WavePhase.Surge) return false;
            }

            if (progress >= 1f)
                CommitWaveImpact();
            return true;
        }

        private void RefreshSurgeSolution()
        {
            _surgeGridDirty = false;
            _surgeResolveTimer = _db.Balance.LiveResolveIntervalSec;
            MaxFloodedRow = _floodApplier.ResolveLiveSurge(_clock.SeaLevelCm, CurrentWave);
        }

        private void ApplyLiveSurgeDamageStep()
        {
            float stepSec = _liveDamageAccum;
            _liveDamageAccum = 0f;
            _liveDamageTimer = LiveDamageTickIntervalSec;
            float fraction = (stepSec / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec)) * _db.Balance.LiveDamageScale;
            _damage.ApplyWaveImpactScaled(Solver, fraction, _revealedMask, false);
        }

        private void RevealSurgeUpTo(float revealRatio)
        {
            _floodApplier.RevealSurgeUpTo(_revealedMask, revealRatio);
        }

        private void CommitWaveImpact()
        {
            Phase = WavePhase.Idle;
            PreviewProgress01 = 0f;
            SurgeProgress01 = 0f;
            _surgeGridDirty = false;
            _surgeResolveTimer = 0f;

            _floodApplier.CommitFloodWater();

            float remFraction = _liveDamageAccum > 0.001f
                ? (_liveDamageAccum / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec)) * _db.Balance.LiveDamageScale
                : 0f;
            _liveDamageAccum = 0f;

            ApplyDefenseSummary(_floodApplier.EvaluateDefenseSummary());
            _damage.ApplyWaveImpactScaled(Solver, remFraction, _revealedMask, true);
            if (_revealedMask != null) Array.Clear(_revealedMask, 0, _revealedMask.Length);
            _activeSkills?.ClearWaveBreakerAfterImpact();

            bool isFinal = CurrentWave.IsHighTideWave || CurrentWave.IsGreatTide;
            OnWaveImpactCompleted?.Invoke(CurrentWave, isFinal);

            if (isFinal && !_flattening && _grid.Cells[_grid.Index(_db.Balance.CoreCastleX, _db.Balance.CoreCastleY)].HasStructure)
            {
                _flattening = true;
                _flattenTimer = FinalFlattenDurationSec;
            }
        }

        private void ApplyDefenseSummary(WaveDefenseSummary summary)
        {
            LastFrontDefenseCm = summary.FrontDefenseCm;
            LastWaveStoppedByVolume = summary.StoppedByVolume;
            LastWaveStoppedByHeight = summary.StoppedByHeight;
            LastOvertoppedCount = summary.OvertoppedCount;
        }
    }
}
