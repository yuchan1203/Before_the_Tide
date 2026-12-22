using UnityEngine;

namespace BeforeTheTide.Core
{
    /// <summary>The only place that writes Time.timeScale during play: speed, pause and hitstop.</summary>
    public class GameTimeController
    {
        private float _hitstopLeft;
        private float _hitstopScale;

        public float TimeSpeed { get; private set; } = 1f;
        public bool IsPaused { get; private set; }

        public void Reset()
        {
            _hitstopLeft = 0f;
            IsPaused = false;
            Apply();
        }

        public void ResetForSceneExit()
        {
            _hitstopLeft = 0f;
            Time.timeScale = 1f;
        }

        public void Hitstop(float durationSec, float scale)
        {
            if (IsPaused) return;
            _hitstopLeft = Mathf.Max(_hitstopLeft, durationSec);
            _hitstopScale = Mathf.Clamp(scale, 0.05f, 1f);
            Apply();
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            _hitstopLeft = 0f;
            Apply();
        }

        public void SetTimeSpeed(float speed)
        {
            TimeSpeed = Mathf.Clamp(speed, 1f, 20f);
            Apply();
        }

        public void Tick(float unscaledDeltaTime)
        {
            if (_hitstopLeft <= 0f) return;
            _hitstopLeft -= unscaledDeltaTime;
            Apply();
        }

        private void Apply() => Time.timeScale = IsPaused ? 0f : _hitstopLeft > 0f ? _hitstopScale : TimeSpeed;
    }
}
