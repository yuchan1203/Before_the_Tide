using System;
using BeforeTheTide.Audio;
using BeforeTheTide.Data;
using BeforeTheTide.Defense;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.UI;
using BeforeTheTide.Visuals;
using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Core
{
    public enum BannerTone { Notice, Danger, Good }

    /// <summary>Connects rule events to sound, particles, shake and words. The rules never know about any of it.</summary>
    public class GameFeedback
    {
        private const float StreakSec = 0.6f;

        private readonly GameState _state;
        private readonly BeachGrid _grid;
        private readonly TideDefense _defense;
        private readonly CameraRig _camera;
        private readonly CastleDefenseView _castle;
        private readonly WaterMeshRenderer _water;
        private readonly VfxManager _vfx;
        private readonly AudioManager _audio;
        private readonly GameTimeController _time;

        private int _streak;
        private float _streakLeft;
        private float _foamIn;
        private bool _crashed;
        private bool _feverExplained;

        public event Action<Vector3, string, Color> OnFloatingText;
        public event Action<string> OnTip;
        public event Action<string, string, BannerTone> OnBanner;

        public GameFeedback(GameState state, BeachGrid grid, TideDefense defense, SandEconomy economy, CameraRig camera, CastleDefenseView castle, WaterMeshRenderer water, VfxManager vfx, AudioManager audio, GameTimeController time)
        {
            _state = state;
            _grid = grid;
            _defense = defense;
            _camera = camera;
            _castle = castle;
            _water = water;
            _vfx = vfx;
            _audio = audio;
            _time = time;

            defense.OnWarning += HandleWarning;
            defense.OnSurge += () => _crashed = false;
            defense.OnHeld += HandleHeld;
            defense.OnBreached += HandleBreached;
            defense.OnStageCleared += HandleCleared;
            defense.OnFeverStarted += HandleFever;
            economy.OnHired += HandleHired;
            economy.OnUpgraded += (u, level) => _audio.PlayGlass();
            economy.OnNotEnoughSand += _ => _audio.PlayError();
        }

        public void Tip(string text) => OnTip?.Invoke(text);

        public void PlayPress(Vector3 at, double sand)
        {
            _streak = _streakLeft > 0f ? _streak + 1 : 0;
            _streakLeft = StreakSec;
            if (_defense.Phase == TidePhase.Surge)
            {
                Vector3 p = _castle.RandomWallPoint();
                _vfx.PlayBuildPop(p + Vector3.up * _castle.WallHeight * 0.6f);
                _castle.Punch(0.10f);
                _audio.PlayBuild();
                return;
            }
            _vfx.PlaySandDig(at);
            _audio.PlayDig(_streak);
            OnFloatingText?.Invoke(at, "+" + NumberFormat.FormatSmall(sand), UiTheme.FloatSand);
        }

        public void Tick(float dt)
        {
            _streakLeft -= dt;
            if (_defense.Phase == TidePhase.Warning) _camera.SetAnticipation(_defense.PhaseProgress);
            if (_defense.Phase != TidePhase.Surge) return;

            if (!_crashed && _defense.PhaseProgress > 0.2f)
            {
                _crashed = true;
                bool big = _defense.IsFinalWave;
                _camera.SetAnticipation(0f);
                _camera.TriggerShake(big ? 0.34f : 0.2f, big ? 0.7f : 0.45f);
                _audio.PlayWaveCrash(big);
                _time.Hitstop(0.07f, 0.1f);
            }
            _foamIn -= dt;
            if (!_crashed || _foamIn > 0f) return;
            _foamIn = 0.14f;
            _vfx.PlayWaveFoam(_castle.RandomWallPoint() + new Vector3(0f, _water.WaveHeight * 0.5f, -0.5f));
        }

        private void HandleWarning()
        {
            bool big = _defense.IsFinalWave;
            _audio.PlayWaveWarning(big);
            OnBanner?.Invoke(big ? "큰 파도가 온다!" : "파도가 온다!", "파도의 힘 " + NumberFormat.Format(_defense.WavePower), BannerTone.Danger);
        }

        private void HandleHeld(WaveResult r)
        {
            _audio.PlayConfirm();
            _vfx.PlaySparkle(_castle.WallTop, 16);
            OnBanner?.Invoke(r.Braced ? "겨우 버텼다!" : "막았다!", "모래 +" + NumberFormat.Format(r.Reward), BannerTone.Good);
        }

        private void HandleBreached(WaveResult r)
        {
            _camera.SetAnticipation(0f);
            _camera.TriggerShake(0.42f, 0.8f);
            _time.Hitstop(0.12f, 0.08f);
            _audio.PlayCollapse();
            for (int i = 0; i < 6; i++) _vfx.PlayCollapseDust(_castle.RandomWallPoint());
            _castle.Knock();
            OnBanner?.Invoke("벽이 뚫렸다!", "일꾼은 그대로! 더 모아서 다시 막아요", BannerTone.Danger);
        }

        private void HandleCleared(WaveResult r)
        {
            _audio.PlayConfirm();
            _vfx.PlaySparkle(_castle.WallTop, 24);
            _vfx.PlaySparkle(_grid.CastlePos + Vector3.up, 24);
        }

        private void HandleFever()
        {
            _audio.PlayGlass();
            if (_feverExplained) return;
            _feverExplained = true;
            OnTip?.Invoke($"신나는 시간! {_defense.FeverSec:0}초 동안 모든 일이 x2");
        }

        private void HandleHired(WorkerData w, int count)
        {
            if (w.Tier >= 2) _audio.PlayHeavyBuild();
            else _audio.PlayBuild();
            if (_state.GetWorkerCount(w.Id) == count) OnTip?.Invoke($"{w.DisplayName} 도착!");
        }
    }
}
