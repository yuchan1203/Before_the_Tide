using System;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Core
{
    /// <summary>
    /// Connects gameplay system events to audio, VFX, camera shake, hitstop,
    /// floating texts, tips, and wave-completion bookkeeping.
    /// </summary>
    public class GameFeedbackCoordinator
    {
        private readonly GameManager _gm;
        private readonly Action<int, string, Color> _emitFloatingText;
        private readonly Action<string> _emitTip;
        private readonly Action _emitToolChanged;
        private readonly Action<int> _onCoreCastleCollapsed;
        private readonly Action _onFinalFlattenComplete;
        private readonly Action<float> _triggerHitstop;
        private readonly Action _triggerSave;

        public int StructuresCollapsedThisWave { get; private set; }

        public GameFeedbackCoordinator(
            GameManager gm,
            Action<int, string, Color> emitFloatingText,
            Action<string> emitTip,
            Action emitToolChanged,
            Action<int> onCoreCastleCollapsed,
            Action onFinalFlattenComplete,
            Action<float> triggerHitstop,
            Action triggerSave)
        {
            _gm = gm;
            _emitFloatingText = emitFloatingText;
            _emitTip = emitTip;
            _emitToolChanged = emitToolChanged;
            _onCoreCastleCollapsed = onCoreCastleCollapsed;
            _onFinalFlattenComplete = onFinalFlattenComplete;
            _triggerHitstop = triggerHitstop;
            _triggerSave = triggerSave;
        }

        public void BindAll()
        {
            BindFeverAndSkills();
            BindHarvestAndBuild();
            BindShellsAndDamage();
            BindWaveAndShopEvents();
        }

        private void BindFeverAndSkills()
        {
            _gm.Fever.OnFeverStarted += () =>
            {
                _gm.AudioManager?.PlayConfirm();
                _emitTip?.Invoke("황금 썰물 피버 발동! 10초 동안 모든 생산 x2!");
                var bal = _gm.Database.Balance;
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(bal.CoreCastleX, bal.CoreCastleY), 24);
            };

            _gm.ActiveSkills.OnRapidTampActivated += healed =>
            {
                _gm.AudioManager?.PlayConfirm();
                var bal = _gm.Database.Balance;
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(bal.CoreCastleX, bal.CoreCastleY), 20);
                _emitTip?.Invoke($"빠른 다지기! 구조물 {healed}개 회복 + 5초간 피해 50% 감소!");
            };

            _gm.ActiveSkills.OnWaveBreakerActivated += brokeNow =>
            {
                _gm.AudioManager?.PlayWater();
                _gm.CameraRig.TriggerShake(0.12f, 0.25f);
                _emitTip?.Invoke(brokeNow ? "파도 가르개! 현재 파도 위력 40% 약화!" : "파도 가르개 준비! 다음 파도 위력 40% 약화!");
            };
        }

        private void BindHarvestAndBuild()
        {
            _gm.Harvester.OnHarvested += HandleHarvested;
            _gm.Build.OnBuilt += HandleBuilt;

            _gm.Build.OnFlagPlaced += idx =>
            {
                _gm.AudioManager?.PlayConfirm();
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 12);
                _emitFloatingText?.Invoke(idx, "깃발 +20%!", new Color(1f, 0.84f, 0.28f));
            };

            _gm.Build.OnBuildRejected += (idx, reason) =>
            {
                _gm.AudioManager?.PlayError();
                _emitFloatingText?.Invoke(idx, reason, new Color(0.95f, 0.42f, 0.36f));
            };

            _gm.Repair.OnRepaired += (idx, healed) =>
            {
                _gm.AudioManager?.PlayBuild();
                _gm.VfxManager?.PlayBuildPop(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
                _emitFloatingText?.Invoke(idx, $"수리 +{Mathf.RoundToInt(healed)}", new Color(0.45f, 0.95f, 0.55f));
            };
        }

        private void HandleHarvested(int idx, ResourceKind kind, double amt)
        {
            var state = _gm.State;
            var fever = _gm.Fever;
            var wallet = _gm.Wallet;
            var run = _gm.Run;

            float bonus = (state.IsFeverUnlocked && fever.IsActive) ? fever.MultiplierWhenActive - 1f : 0f;
            if (bonus > 0f)
            {
                if (kind == ResourceKind.Sand) wallet.AddSand(amt * bonus, false);
                else wallet.AddWater(amt * bonus, false);
            }
            double shown = amt * (1f + bonus);
            if (state.IsFeverUnlocked) fever.AddCharge(5f);

            Vector3 wp = _gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width);
            if (kind == ResourceKind.Sand)
            {
                _gm.AudioManager?.PlayDig();
                _gm.VfxManager?.PlaySandDig(wp);
                _emitFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 모래", new Color(0.98f, 0.85f, 0.45f));
                if (!run.MoundRevealedThisRun && wallet.Sand >= 5.0)
                {
                    run.MoundRevealedThisRun = true;
                    _emitToolChanged?.Invoke();
                    _emitTip?.Invoke("모래 5개 달성! 하단 [모래 더미]로 본성 앞을 막아 보세요!");
                }
            }
            else
            {
                _gm.AudioManager?.PlayWater();
                _gm.VfxManager?.PlayWaterSplash(wp);
                _emitFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 물", new Color(0.50f, 0.90f, 0.96f));
            }
        }

        private void HandleBuilt(int idx, string id, int lv)
        {
            _gm.Harvester?.ClearDigCount(idx);
            var def = _gm.Database.GetBuilding(id);
            Vector3 wp = _gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width);
            if (_gm.State.IsFeverUnlocked)
                _gm.Fever.AddCharge(id == "tower" || id == "sand_gate" || id == "seawall" ? 10f : 6f);
            if (id == "tower" || id == "seawall" || id == "sand_gate" || id == "lighthouse")
                _gm.AudioManager?.PlayHeavyBuild();
            else
                _gm.AudioManager?.PlayBuild();
            _gm.VfxManager?.PlayBuildPop(wp);

            if (_gm.AppealSystem.HasCitadelSynergy(idx % _gm.Grid.Width, idx / _gm.Grid.Width))
            {
                _gm.VfxManager?.PlaySparkle(wp, 10);
                _emitFloatingText?.Invoke(idx, $"{def?.DisplayName ?? id} 시너지!", new Color(1f, 0.88f, 0.25f));
            }
            else
            {
                string label = id == "trench"
                    ? $"도랑 +{Mathf.RoundToInt((float)(def.DigSandReward + _gm.State.GetUpgradeLevel("deep_trench") * 4))}"
                    : $"{def?.DisplayName ?? id}!";
                _emitFloatingText?.Invoke(idx, label, new Color(1f, 0.96f, 0.72f));
            }
        }

        private void BindShellsAndDamage()
        {
            _gm.Shells.OnBeforePickup += idx =>
            {
                var bal = _gm.Database.Balance;
                Vector3 target = _gm.Grid.CellToWorldTop(bal.CoreCastleX, bal.CoreCastleY) + new Vector3(0f, 1.8f, 0f);
                _gm.StructureViews?.LaunchPickupVisual(idx, target);
            };

            _gm.Shells.OnShellPicked += (idx, amt, combo) =>
            {
                _gm.AudioManager?.PlayShell(combo);
                if (_gm.State.IsFeverUnlocked) _gm.Fever.AddCharge(8f);
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 10);
                _emitFloatingText?.Invoke(idx, $"+{amt} 조개", new Color(0.98f, 0.82f, 0.26f));
            };

            _gm.Shells.OnBottlePicked += (idx, glass, bonusShells) =>
            {
                _gm.AudioManager?.PlayGlass();
                _gm.AudioManager?.PlayConfirm();
                if (_gm.State.IsFeverUnlocked) _gm.Fever.AddCharge(18f);
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 20);
                _emitFloatingText?.Invoke(idx, $"표류병! 유리 +{glass}", new Color(0.48f, 0.94f, 1.0f));
                _emitTip?.Invoke($"표류 유리병! 바다유리 +{glass}, 조개 +{bonusShells}!");
            };

            _gm.Damage.OnStructureDamaged += (idx, amt) => _gm.StructureViews?.PlayHitRecoil(idx);

            _gm.Damage.OnStructureCollapsed += (idx, oldId) =>
            {
                StructuresCollapsedThisWave++;
                _gm.AudioManager?.PlayCollapse();
                _gm.VfxManager?.PlayCollapseDust(_gm.Grid.CellToWorldCenter(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
                _emitFloatingText?.Invoke(idx, "무너짐!", new Color(0.95f, 0.38f, 0.30f));
            };

            _gm.Damage.OnCoreCastleCollapsed += _onCoreCastleCollapsed;
        }

        private void BindWaveAndShopEvents()
        {
            _gm.WaveDirector.OnWaveBroken += spec =>
            {
                _gm.VfxManager?.PlayWaveFoam(new Vector3(_gm.Database.Balance.CoreCastleX + 0.5f, 0.4f, 0.5f));
            };

            _gm.WaveDirector.OnWaveSurgeStarted += HandleWaveSurgeStarted;
            _gm.WaveDirector.OnWaveImpactCompleted += HandleWaveImpactCompleted;
            _gm.WaveDirector.OnFinalFlattenComplete += _onFinalFlattenComplete;

            _gm.Shop.OnUpgraded += (u, lv) =>
            {
                _gm.AudioManager?.PlayGlass();
                _emitToolChanged?.Invoke();
                _triggerSave?.Invoke();
            };
        }

        private void HandleWaveSurgeStarted(WaveSpec spec)
        {
            StructuresCollapsedThisWave = 0;
            bool big = spec.IsBigWave || spec.IsHighTideWave || spec.IsGreatTide || spec.IsBossWave;
            _gm.AudioManager?.PlayWaveCrash(big);
            _gm.CameraRig.TriggerShake(big ? 0.24f : 0.10f, big ? 0.55f : 0.30f);
            if (big && !_gm.Run.IsPaused && !_gm.Run.IsSettling && !_gm.Run.IsInShop)
                _triggerHitstop?.Invoke(0.048f);

            var solver = _gm.WaveDirector.Solver;
            int step = Mathf.Max(1, solver.FloodedCount / 18);
            for (int i = 0; i < solver.FloodedCount; i += step)
            {
                int idx = solver.FloodedOrder[i];
                if (solver.IsEdge[idx])
                    _gm.VfxManager?.PlayWaveFoam(_gm.Grid.CellToWorldCenter(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
            }

            if (spec.IsGreatTide)
                _emitTip?.Invoke("최후의 대조수! 본성을 지켜 내세요!");
            else if (spec.IsBossWave && spec.IsHighTideWave)
                _emitTip?.Invoke("보스 만조 파도가 밀려옵니다!");
            else if (spec.IsHighTideWave)
                _emitTip?.Invoke("마지막 만조 파도예요!");
        }

        private void HandleWaveImpactCompleted(WaveSpec spec, bool isFinal)
        {
            var run = _gm.Run;
            run.TutorialFirstWaveDone = true;
            if (run.CoreCollapsedThisRun) return;
            run.WavesClearedThisRun = Mathf.Min(_gm.TideClock.TotalWaves, run.WavesClearedThisRun + 1);

            if (!isFinal)
            {
                _gm.AppealSystem.DefenseStreak = StructuresCollapsedThisWave == 0
                    ? Mathf.Min(10, _gm.AppealSystem.DefenseStreak + 1)
                    : 0;
                _gm.AppealSystem.MarkDirty();
            }

            var wd = _gm.WaveDirector;
            int h = Mathf.RoundToInt(spec.HeightCm);
            int collapsed = StructuresCollapsedThisWave;
            string msg;
            if (collapsed == 0)
            {
                if (wd.LastWaveStoppedByHeight)
                    msg = $"파도 {h}cm 방어! 벽 높이로 막았어요";
                else if (wd.LastWaveStoppedByVolume)
                    msg = $"파도 {h}cm 방어! 도랑이 물을 받았어요";
                else
                    msg = $"파도 {h}cm 방어 성공!";
            }
            else if (wd.LastOvertoppedCount > 0 && wd.LastFrontDefenseCm > 0f)
            {
                int defH = Mathf.RoundToInt(wd.LastFrontDefenseCm);
                msg = $"파도 {h}cm > 방어 {defH}cm | 넘쳐서 {collapsed}개 붕괴";
            }
            else
            {
                msg = $"파도 {h}cm 침식 | {collapsed}개 붕괴 (수리 필요)";
            }

            if (_gm.State.AreShellsUnlocked)
            {
                float bonusMult = spec.IsEarlyCalled ? (1f + _gm.Database.Balance.EarlyWaveShellBonus) : 1f;
                int dropped = _gm.Shells.SpawnFromWave(wd.Solver, spec.Volume, bonusMult);
                if (dropped > 0 && !isFinal)
                {
                    string earlyTag = spec.IsEarlyCalled ? " 조기+50%" : "";
                    msg = $"{msg} | 조개 {dropped}개{earlyTag}";
                }
            }
            _emitTip?.Invoke(msg);
        }
    }
}
