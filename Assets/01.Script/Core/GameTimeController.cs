using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Core
{
    /// <summary>
    /// Manages time speed, pause state synchronization, and temporary hitstop/slow-mo effects.
    /// </summary>
    public class GameTimeController
    {
        private float _hitstopTimer;
        private float _hitstopScale = 0.08f;

        public float TimeSpeed { get; private set; } = 1f;

        public void ResetForRun()
        {
            _hitstopTimer = 0f;
            Time.timeScale = TimeSpeed;
        }

        public void ResetForSceneExit()
        {
            _hitstopTimer = 0f;
            Time.timeScale = 1f;
        }

        public void TriggerTimeEffect(float durationSec, float scale, RunState run)
        {
            if (run == null || run.IsPaused || run.IsSettling || run.IsInShop) return;
            _hitstopTimer = Mathf.Max(_hitstopTimer, durationSec);
            _hitstopScale = Mathf.Clamp(scale, 0.05f, 1f);
            Time.timeScale = _hitstopScale;
        }

        public void SetPaused(bool paused, RunState run, TideClock tideClock)
        {
            run.IsPaused = paused;
            if (paused) _hitstopTimer = 0f;
            if (tideClock != null)
                tideClock.IsPaused = paused || run.IsSettling || run.IsInShop;
            Time.timeScale = paused ? 0f : TimeSpeed;
        }

        public void SetTimeSpeed(float speed, RunState run)
        {
            TimeSpeed = Mathf.Clamp(speed, 1f, 20f);
            if (run == null || !run.IsPaused)
                Time.timeScale = TimeSpeed;
        }

        public void Tick(float unscaledDeltaTime, RunState run)
        {
            if (_hitstopTimer <= 0f || run == null || run.IsPaused || run.IsSettling || run.IsInShop)
                return;

            _hitstopTimer -= unscaledDeltaTime;
            Time.timeScale = _hitstopScale;
            if (_hitstopTimer <= 0f)
                Time.timeScale = TimeSpeed;
        }
    }
}
