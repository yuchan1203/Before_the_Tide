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
        public bool IsEarlyCalled;
    }

    public class TideClock : MonoBehaviour
    {
        public float ElapsedSec { get; private set; }
        public float DurationSec { get; private set; } = 300f;
        public float RemainingSec => Mathf.Max(0f, DurationSec - ElapsedSec);
        public float NormalizedProgress => DurationSec > 0.01f ? Mathf.Clamp01(ElapsedSec / DurationSec) : 1f;
        public float SeaLevelCm { get; private set; } = -8f;
        public float NextWaveTimerSec { get; private set; } = 20f;
        public int WaveCount { get; private set; }
        public bool HighTideTriggered { get; private set; }
        public bool IsPaused { get; set; }
        public bool FocusPaused { get; private set; }
        public int CurrentTideNumber { get; private set; } = 1;

        public event Action<WaveSpec> OnWavePreviewStart;

        private GameDesignDatabase _db;
        private bool _previewSentForNextWave;

        public void Initialize(GameDesignDatabase db)
        {
            _db = db;
        }

        public void StartNewRun(int tideNumber, int longEbbLevel)
        {
            CurrentTideNumber = tideNumber;
            ElapsedSec = 0f;
            DurationSec = _db.CalculateRunDurationSec(tideNumber, longEbbLevel);
            SeaLevelCm = _db.Balance.LowTideCm;
            NextWaveTimerSec = _db.Balance.WaveIntervalSec;
            WaveCount = 0;
            HighTideTriggered = false;
            _previewSentForNextWave = false;
            IsPaused = false;
        }

        public WaveSpec PeekNextWaveSpec()
        {
            int nextIndex = WaveCount + 1;
            bool isFinal = RemainingSec <= _db.Balance.WaveIntervalSec + 0.5f;
            bool isGreat = isFinal && CurrentTideNumber >= 12;
            bool isHigh = isFinal && !isGreat;
            bool isBig = !isFinal && (nextIndex % _db.Balance.BigWaveEveryN == 0);
            float h = _db.CalculateWaveHeightCm(CurrentTideNumber, isBig, isHigh, isGreat);
            float v = _db.CalculateWaveVolume(CurrentTideNumber, NormalizedProgress, isBig, isHigh, isGreat);
            return new WaveSpec
            {
                WaveIndex = nextIndex,
                HeightCm = h,
                Volume = v,
                IsBigWave = isBig,
                IsHighTideWave = isHigh,
                IsGreatTide = isGreat
            };
        }

        public void TriggerWaveNow(bool earlyCalled = false)
        {
            if (HighTideTriggered) return;
            WaveCount++;
            bool isBig = (WaveCount % _db.Balance.BigWaveEveryN) == 0;
            var spec = new WaveSpec
            {
                WaveIndex = WaveCount,
                HeightCm = _db.CalculateWaveHeightCm(CurrentTideNumber, isBig, false, false),
                Volume = _db.CalculateWaveVolume(CurrentTideNumber, NormalizedProgress, isBig, false, false),
                IsBigWave = isBig,
                IsHighTideWave = false,
                IsGreatTide = false,
                IsEarlyCalled = earlyCalled
            };
            NextWaveTimerSec = _db.Balance.WaveIntervalSec;
            _previewSentForNextWave = false;
            OnWavePreviewStart?.Invoke(spec);
        }

        public void TriggerHighTideNow()
        {
            if (HighTideTriggered) return;
            ElapsedSec = DurationSec;
            SeaLevelCm = _db.Balance.HighTideCm;
            HighTideTriggered = true;
            WaveCount++;
            bool isGreat = CurrentTideNumber >= 12;
            var spec = new WaveSpec
            {
                WaveIndex = WaveCount,
                HeightCm = _db.CalculateWaveHeightCm(CurrentTideNumber, false, !isGreat, isGreat),
                Volume = _db.CalculateWaveVolume(CurrentTideNumber, 1f, false, !isGreat, isGreat),
                IsBigWave = false,
                IsHighTideWave = !isGreat,
                IsGreatTide = isGreat
            };
            OnWavePreviewStart?.Invoke(spec);
        }

        private void Update()
        {
            if (_db == null || IsPaused || FocusPaused || HighTideTriggered) return;

            float dt = Time.deltaTime;
            ElapsedSec = Mathf.Min(DurationSec, ElapsedSec + dt);

            float p = NormalizedProgress;
            float smooth = p * p * (3f - 2f * p);
            SeaLevelCm = Mathf.Lerp(_db.Balance.LowTideCm, _db.Balance.HighTideCm, smooth);

            if (ElapsedSec >= DurationSec)
            {
                TriggerHighTideNow();
                return;
            }

            NextWaveTimerSec -= dt;
            if (!_previewSentForNextWave && NextWaveTimerSec <= _db.Balance.WavePreviewSec)
            {
                _previewSentForNextWave = true;
                WaveCount++;
                bool isBig = (WaveCount % _db.Balance.BigWaveEveryN) == 0;
                var spec = new WaveSpec
                {
                    WaveIndex = WaveCount,
                    HeightCm = _db.CalculateWaveHeightCm(CurrentTideNumber, isBig, false, false),
                    Volume = _db.CalculateWaveVolume(CurrentTideNumber, NormalizedProgress, isBig, false, false),
                    IsBigWave = isBig,
                    IsHighTideWave = false,
                    IsGreatTide = false
                };
                OnWavePreviewStart?.Invoke(spec);
            }

            if (NextWaveTimerSec <= 0f)
            {
                NextWaveTimerSec += _db.Balance.WaveIntervalSec;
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
