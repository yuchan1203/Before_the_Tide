using System;
using BeforeTheTide.Data;
using UnityEngine;

namespace BeforeTheTide.Water
{
    public struct WaveSpec
    {
        public int WaveIndex;
        public float HeightCm;
        public float Volume;
        public bool IsBigWave;
        public bool IsHighTideWave;
        public bool IsGreatTide;
        public bool IsBossWave;
        public bool IsEarlyCalled;
    }

    public class TideClock : MonoBehaviour
    {
        public float ElapsedSec { get; private set; }
        public float DurationSec { get; private set; } = 42f;
        public float RemainingSec => Mathf.Max(0f, DurationSec - ElapsedSec);
        public float NormalizedProgress => DurationSec > 0.01f ? Mathf.Clamp01(ElapsedSec / DurationSec) : 1f;
        public float SeaLevelCm { get; private set; } = -8f;
        public float WaveIntervalSec { get; private set; } = 14f;
        public float NextWaveTimerSec { get; private set; } = 14f;
        public int WaveCount { get; private set; }
        public int TotalWaves { get; private set; } = 3;
        public bool HighTideTriggered { get; private set; }
        public bool IsPaused { get; set; }
        public bool FocusPaused { get; private set; }
        public int CurrentTideNumber { get; private set; } = 1;
        public int CurrentStage => CurrentTideNumber;

        public event Action<WaveSpec> OnWavePreviewStart;
        public Func<bool> IsWaveActive;

        private GameDesignDatabase _db;
        private bool _previewSentForNextWave;

        public void Initialize(GameDesignDatabase db)
        {
            _db = db;
        }

        public void StartNewRun(int stageNumber, int longEbbLevel)
        {
            CurrentTideNumber = Mathf.Clamp(stageNumber, 1, _db.MaxStage);
            TotalWaves = _db.GetTotalWavesForStage(CurrentTideNumber);
            WaveIntervalSec = _db.GetWaveIntervalSec(longEbbLevel);
            ElapsedSec = 0f;
            DurationSec = TotalWaves * WaveIntervalSec;
            SeaLevelCm = _db.Balance.LowTideCm;
            NextWaveTimerSec = WaveIntervalSec;
            WaveCount = 0;
            HighTideTriggered = false;
            _previewSentForNextWave = false;
            IsPaused = false;
        }

        public WaveSpec PeekNextWaveSpec()
        {
            int nextIndex = Mathf.Min(TotalWaves, WaveCount + 1);
            bool isFinal = nextIndex >= TotalWaves;
            bool isGreat = isFinal && CurrentTideNumber >= _db.MaxStage;
            bool isHigh = isFinal && !isGreat;
            bool isBoss = (CurrentTideNumber == _db.MaxStage || CurrentTideNumber == 5);
            bool isBig = !isFinal && nextIndex >= 2 && (nextIndex % 2 == 0 || isBoss);
            float prog = TotalWaves > 0 ? (float)nextIndex / TotalWaves : 1f;
            float h = _db.CalculateWaveHeightCm(CurrentTideNumber, isBig, isHigh, isGreat);
            float v = _db.CalculateWaveVolume(CurrentTideNumber, prog, isBig, isHigh, isGreat);
            return new WaveSpec
            {
                WaveIndex = nextIndex,
                HeightCm = h,
                Volume = v,
                IsBigWave = isBig,
                IsHighTideWave = isHigh,
                IsGreatTide = isGreat,
                IsBossWave = isBoss
            };
        }

        public void TriggerWaveNow(bool earlyCalled = false)
        {
            if (HighTideTriggered) return;
            WaveCount++;
            if (WaveCount >= TotalWaves)
            {
                FireFinalWave(earlyCalled);
                return;
            }

            bool isBoss = (CurrentTideNumber == _db.MaxStage || CurrentTideNumber == 5);
            bool isBig = WaveCount >= 2 && (WaveCount % 2 == 0 || isBoss);
            float prog = TotalWaves > 0 ? (float)WaveCount / TotalWaves : 1f;
            var spec = new WaveSpec
            {
                WaveIndex = WaveCount,
                HeightCm = _db.CalculateWaveHeightCm(CurrentTideNumber, isBig, false, false),
                Volume = _db.CalculateWaveVolume(CurrentTideNumber, prog, isBig, false, false),
                IsBigWave = isBig,
                IsHighTideWave = false,
                IsGreatTide = false,
                IsBossWave = isBoss,
                IsEarlyCalled = earlyCalled
            };
            ElapsedSec = Mathf.Min(DurationSec, WaveCount * WaveIntervalSec);
            NextWaveTimerSec = WaveIntervalSec;
            _previewSentForNextWave = false;
            OnWavePreviewStart?.Invoke(spec);
        }

        public void TriggerHighTideNow()
        {
            if (HighTideTriggered) return;
            WaveCount = TotalWaves;
            FireFinalWave(false);
        }

        private void FireFinalWave(bool earlyCalled)
        {
            ElapsedSec = DurationSec;
            SeaLevelCm = _db.Balance.HighTideCm;
            HighTideTriggered = true;
            bool isGreat = CurrentTideNumber >= _db.MaxStage;
            bool isBoss = (CurrentTideNumber == _db.MaxStage || CurrentTideNumber == 5);
            var spec = new WaveSpec
            {
                WaveIndex = WaveCount,
                HeightCm = _db.CalculateWaveHeightCm(CurrentTideNumber, false, !isGreat, isGreat),
                Volume = _db.CalculateWaveVolume(CurrentTideNumber, 1f, false, !isGreat, isGreat),
                IsBigWave = false,
                IsHighTideWave = !isGreat,
                IsGreatTide = isGreat,
                IsBossWave = isBoss,
                IsEarlyCalled = earlyCalled
            };
            OnWavePreviewStart?.Invoke(spec);
        }

        private void Update()
        {
            if (_db == null || IsPaused || FocusPaused || HighTideTriggered) return;
            if (IsWaveActive != null && IsWaveActive()) return;

            float dt = Time.deltaTime;
            ElapsedSec = Mathf.Min(DurationSec, ElapsedSec + dt);

            float p = NormalizedProgress;
            float smooth = p * p * (3f - 2f * p);
            SeaLevelCm = Mathf.Lerp(_db.Balance.LowTideCm, _db.Balance.HighTideCm, smooth);

            NextWaveTimerSec -= dt;
            if (!_previewSentForNextWave && NextWaveTimerSec <= _db.Balance.WavePreviewSec)
            {
                _previewSentForNextWave = true;
                WaveCount++;
                if (WaveCount >= TotalWaves)
                {
                    FireFinalWave(false);
                    return;
                }

                bool isBoss = (CurrentTideNumber == _db.MaxStage || CurrentTideNumber == 5);
                bool isBig = WaveCount >= 2 && (WaveCount % 2 == 0 || isBoss);
                float prog = TotalWaves > 0 ? (float)WaveCount / TotalWaves : 1f;
                var spec = new WaveSpec
                {
                    WaveIndex = WaveCount,
                    HeightCm = _db.CalculateWaveHeightCm(CurrentTideNumber, isBig, false, false),
                    Volume = _db.CalculateWaveVolume(CurrentTideNumber, prog, isBig, false, false),
                    IsBigWave = isBig,
                    IsHighTideWave = false,
                    IsGreatTide = false,
                    IsBossWave = isBoss
                };
                OnWavePreviewStart?.Invoke(spec);
            }

            if (NextWaveTimerSec <= 0f)
            {
                NextWaveTimerSec += WaveIntervalSec;
                _previewSentForNextWave = false;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
#if !UNITY_EDITOR
            FocusPaused = !hasFocus;
#else
            FocusPaused = false;
#endif
        }
    }
}
