using System;
using BeforeTheTide.Core;
using BeforeTheTide.Data;
using BeforeTheTide.Economy;

namespace BeforeTheTide.Defense
{
    public enum TidePhase
    {
        Calm,      // dig, hire, build
        Warning,   // the sea draws back
        Surge,     // wall against wave; tapping braces the wall
        Breach,    // the wave ran through; the stage starts over
        Cleared    // waiting for the player to move on
    }

    public readonly struct WaveResult
    {
        public readonly int Stage;
        public readonly int Wave;
        public readonly double WavePower;
        public readonly double WallPower;
        public readonly double Reward;
        public readonly bool Braced;   // the wall alone would have fallen

        public WaveResult(int stage, int wave, double wavePower, double wallPower, double reward, bool braced)
        {
            Stage = stage;
            Wave = wave;
            WavePower = wavePower;
            WallPower = wallPower;
            Reward = reward;
            Braced = braced;
        }
    }

    /// <summary>
    /// The whole game loop as plain C#: workers fill sand and wall, waves test wall height x hardness.
    /// Views only read it; Tick is the single place time passes.
    /// </summary>
    public class TideDefense
    {
        private readonly GameDesignDatabase _db;
        private readonly GameState _state;
        private readonly SandEconomy _economy;

        private float _timer;
        private float _phaseSec;
        private bool _calledEarly;
        private double _lowestMargin;

        public TidePhase Phase { get; private set; }
        public int Wave { get; private set; } = 1;
        public int TotalWaves => GameBalanceFormulas.GetTotalWaves(_db.Balance, _state.Stage);
        public bool IsFinalWave => Wave >= TotalWaves;
        public float PhaseProgress => _phaseSec > 0f ? Math.Min(1f, _timer / _phaseSec) : 1f;
        public float PhaseSecLeft => Math.Max(0f, _phaseSec - _timer);

        public double WavePower => GameBalanceFormulas.GetWavePower(_db.Balance, _state.Stage, Wave);
        public double FinalWavePower => GameBalanceFormulas.GetWavePower(_db.Balance, _state.Stage, TotalWaves);
        public double WallPower => _state.WallHeight * _economy.Hardness;
        public double Brace { get; private set; }
        public double BraceMax => _db.Balance.BraceMax + _economy.Sum(UpgradeEffect.BraceMax);
        public double BracedWallPower => WallPower * (1.0 + Brace);

        /// <summary>How much of the wave is leaning on the wall right now.</summary>
        public double Pressure => Phase == TidePhase.Surge ? WavePower * PressureCurve(PhaseProgress) : 0.0;

        public double FeverCharge { get; private set; }
        public float FeverLeft { get; private set; }
        public float FeverSec => _db.Balance.FeverSec + (float)_economy.Sum(UpgradeEffect.FeverLength);
        public bool IsFever => FeverLeft > 0f;

        public event Action<double> OnDug;
        public event Action OnBraced;
        public event Action OnWarning;
        public event Action OnSurge;
        public event Action<WaveResult> OnHeld;
        public event Action<WaveResult> OnBreached;
        public event Action<WaveResult> OnStageCleared;
        public event Action OnStageStarted;
        public event Action OnFeverStarted;

        public TideDefense(GameDesignDatabase db, GameState state, SandEconomy economy)
        {
            _db = db;
            _state = state;
            _economy = economy;
        }

        public void StartStage()
        {
            _state.Stage = GameBalanceFormulas.ClampStage(_db.Balance, _state.Stage);
            Wave = 1;
            _economy.Boost = 1.0;
            FeverLeft = 0f;
            FeverCharge = 0.0;
            EnterCalm();
            OnStageStarted?.Invoke();
        }

        /// <summary>One press of the player: digs while it is calm, holds the wall up during a surge.</summary>
        public void Press()
        {
            if (Phase == TidePhase.Cleared) return;
            if (Phase == TidePhase.Surge)
            {
                double tap = _db.Balance.BracePerTap * (1.0 + _economy.Sum(UpgradeEffect.BraceTap));
                Brace = Math.Min(BraceMax, Brace + tap);
                OnBraced?.Invoke();
            }

            double sand = _economy.ClickSand * _economy.Boost;
            _economy.Earn(sand);
            OnDug?.Invoke(sand);

            if (IsFever || !_economy.Has(UpgradeEffect.Fever)) return;
            FeverCharge += _db.Balance.FeverPerClick;
            if (FeverCharge < 100.0) return;
            FeverCharge = 0.0;
            FeverLeft = FeverSec;
            _economy.Boost = _db.Balance.FeverMult;
            OnFeverStarted?.Invoke();
        }

        public bool CanCallWave => Phase == TidePhase.Calm && _economy.Has(UpgradeEffect.CallWave);

        public bool CallWave()
        {
            if (!CanCallWave) return false;
            _calledEarly = PhaseSecLeft > 1f;
            Enter(TidePhase.Warning, _db.Balance.WarningSec);
            OnWarning?.Invoke();
            return true;
        }

        public void ContinueToNextStage()
        {
            if (Phase != TidePhase.Cleared) return;
            _state.Stage = GameBalanceFormulas.ClampStage(_db.Balance, _state.Stage + 1);
            StartStage();
        }

        public void Tick(float dt)
        {
            if (Phase == TidePhase.Cleared || dt <= 0f) return;

            if (IsFever)
            {
                FeverLeft -= dt;
                if (FeverLeft <= 0f)
                {
                    FeverLeft = 0f;
                    _economy.Boost = 1.0;
                }
            }

            _economy.Earn(_economy.GatherPerSec * dt);
            if (Phase != TidePhase.Breach) _state.WallHeight += _economy.BuildPerSec * dt;

            _timer += dt;
            if (Phase == TidePhase.Surge) TickSurge(dt);
            else if (_timer >= _phaseSec) AdvancePhase();
        }

        private void AdvancePhase()
        {
            switch (Phase)
            {
                case TidePhase.Calm:
                    Enter(TidePhase.Warning, _db.Balance.WarningSec);
                    OnWarning?.Invoke();
                    break;
                case TidePhase.Warning:
                    Brace = 0.0;
                    _lowestMargin = double.MaxValue;
                    Enter(TidePhase.Surge, _db.Balance.SurgeSec);
                    OnSurge?.Invoke();
                    break;
                case TidePhase.Breach:
                    EnterCalm();
                    break;
            }
        }

        private void TickSurge(float dt)
        {
            var b = _db.Balance;
            Brace = Math.Max(0.0, Brace - b.BraceDecayPerSec * dt);

            double pressure = Pressure;
            _lowestMargin = Math.Min(_lowestMargin, WallPower - pressure);
            if (BracedWallPower < pressure)
            {
                Breach();
                return;
            }

            if (_timer >= _phaseSec) Hold();
        }

        /// <summary>Climbs to full strength at 70% of the surge, then stays there.</summary>
        private static double PressureCurve(double p)
        {
            double x = Math.Min(1.0, p / 0.7);
            return x * x * (3.0 - 2.0 * x);
        }

        private double GetReward()
        {
            var b = _db.Balance;
            double reward = GameBalanceFormulas.GetWaveRewardBase(b, _state.Stage) + _economy.GatherPerSec * b.WaveRewardSec;
            reward *= _economy.Product(UpgradeEffect.WaveReward);
            return _calledEarly ? reward * (1.0 + b.EarlyCallBonus) : reward;
        }

        private void Hold()
        {
            bool last = IsFinalWave;
            double reward = GetReward() * (last ? _db.Balance.StageClearRewardMult : 1.0);
            _economy.Earn(reward);
            var result = new WaveResult(_state.Stage, Wave, WavePower, WallPower, reward, _lowestMargin < 0.0);
            Erode();
            Brace = 0.0;
            if (last)
            {
                Enter(TidePhase.Cleared, 0f);
                OnStageCleared?.Invoke(result);
                return;
            }
            Wave++;
            EnterCalm();
            OnHeld?.Invoke(result);
        }

        /// <summary>The wall pays only after it held, so the numbers on screen always tell the outcome.</summary>
        private void Erode()
        {
            var b = _db.Balance;
            double lean = Math.Min(b.MaxErosionPressure, WavePower / Math.Max(1e-6, WallPower));
            double erosion = b.ErosionPerSurge * (1.0 - Math.Min(0.9, _economy.Sum(UpgradeEffect.ErosionCut)));
            _state.WallHeight *= 1.0 - erosion * lean;
        }

        private void Breach()
        {
            var b = _db.Balance;
            double reward = GetReward() * b.BreachRewardMult;
            _economy.Earn(reward);
            var result = new WaveResult(_state.Stage, Wave, WavePower, WallPower, reward, false);
            _state.WallHeight *= Math.Min(0.95, b.WallKeptOnBreach + _economy.Sum(UpgradeEffect.KeepWall));
            Brace = 0.0;
            Wave = 1;
            Enter(TidePhase.Breach, b.BreachSec);
            OnBreached?.Invoke(result);
        }

        private void EnterCalm()
        {
            _calledEarly = false;
            bool veryFirst = _state.Stage == 1 && Wave == 1 && _state.WallHeight <= 0.0;
            Enter(TidePhase.Calm, veryFirst ? _db.Balance.FirstCalmSec : _db.Balance.CalmSec + (float)_economy.Sum(UpgradeEffect.LongEbb));
        }

        private void Enter(TidePhase phase, float seconds)
        {
            Phase = phase;
            _phaseSec = seconds;
            _timer = 0f;
        }
    }
}
