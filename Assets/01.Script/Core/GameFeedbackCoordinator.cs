using System;
using BeforeTheTide.Economy;
using BeforeTheTide.Grid;
using BeforeTheTide.UI;
using BeforeTheTide.Water;
using UnityEngine;

namespace BeforeTheTide.Core
{
    public enum BannerTone { Notice, Danger, Good }

    /// <summary>
    /// Connects gameplay system events to audio, VFX, camera shake, hitstop,
    /// floating texts, and tips.
    /// </summary>
    public class GameFeedbackCoordinator
    {
        private const float DigStreakGapSec = 0.6f;
        private const float LackTextGapSec = 0.35f;
        private const float HitFeedbackMinDamage = 0.5f;   // standing water ticks far below this every frame
        private const float HitSplashGapSec = 0.07f;
        private const float CollapseTextGapSec = 0.4f;

        private readonly GameManager _gm;
        private readonly RunRewardEvaluator _rewards;
        private readonly Action<int, string, Color> _emitFloatingText;
        private readonly Action<string> _emitTip;
        private readonly Action _emitToolChanged;
        private readonly Action<int> _onCoreCastleCollapsed;
        private readonly Action _onFinalFlattenComplete;
        private readonly Action<float, float> _triggerTimeEffect;
        private readonly Action _triggerSave;
        private readonly Action<string, string, BannerTone> _emitBanner;

        private int _digStreak;
        private float _lastDigAt = -10f;
        private float _lastLackAt = -10f;
        private float _lastSplashAt = -10f;
        private float _lastCollapseTextAt = -10f;

        public int StructuresCollapsedThisWave => _rewards.StructuresCollapsedThisWave;

        public GameFeedbackCoordinator(
            GameManager gm,
            Action<int, string, Color> emitFloatingText,
            Action<string> emitTip,
            Action emitToolChanged,
            Action<int> onCoreCastleCollapsed,
            Action onFinalFlattenComplete,
            Action<float, float> triggerTimeEffect,
            Action triggerSave,
            Action<string, string, BannerTone> emitBanner)
        {
            _gm = gm;
            _rewards = new RunRewardEvaluator(gm);
            _emitFloatingText = emitFloatingText;
            _emitTip = emitTip;
            _emitToolChanged = emitToolChanged;
            _onCoreCastleCollapsed = onCoreCastleCollapsed;
            _onFinalFlattenComplete = onFinalFlattenComplete;
            _triggerTimeEffect = triggerTimeEffect;
            _triggerSave = triggerSave;
            _emitBanner = emitBanner;
        }

        public static int FindNearMissCell(BeachGrid grid, FloodSolver solver, float nearMissCm)
            => RunRewardEvaluator.FindNearMissCell(grid, solver, nearMissCm);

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
                _gm.CameraRig.TriggerShake(0.08f, 0.22f);
                _emitTip?.Invoke(brokeNow ? "파도 가르개! 현재 파도 위력 40% 약화!" : "파도 가르개 준비! 다음 파도 위력 40% 약화!");
            };
        }

        private void BindHarvestAndBuild()
        {
            _gm.Harvester.OnHarvested += HandleHarvested;
            _gm.Build.OnBuilt += HandleBuilt;
            _gm.Wallet.OnInsufficient += HandleInsufficient;
            if (_gm.StructureViews != null) _gm.StructureViews.OnLanded += HandleLanded;

            _gm.Build.OnFlagPlaced += idx =>
            {
                _gm.AudioManager?.PlayConfirm();
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 12);
                _emitFloatingText?.Invoke(idx, "깃발 +20%!", UiTheme.FloatReward);
            };

            _gm.Build.OnBuildRejected += (idx, reason) =>
            {
                _gm.AudioManager?.PlayError();
                _emitFloatingText?.Invoke(idx, reason, UiTheme.FloatDanger);
            };

            _gm.Repair.OnRepaired += (idx, healed) =>
            {
                _gm.AudioManager?.PlayBuild();
                _gm.VfxManager?.PlayBuildPop(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
                _emitFloatingText?.Invoke(idx, $"수리 +{Mathf.RoundToInt(healed)}", UiTheme.FloatGood);
            };
        }

        private void HandleHarvested(int idx, ResourceKind kind, double amt)
        {
            _rewards.ApplyHarvestBonusAndProgress(kind, amt, out double shown, out bool moundNewlyRevealed);

            Vector3 wp = _gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width);
            if (kind == ResourceKind.Sand)
            {
                _digStreak = Time.unscaledTime - _lastDigAt < DigStreakGapSec ? _digStreak + 1 : 0;
                _lastDigAt = Time.unscaledTime;
                _gm.AudioManager?.PlayDig(_digStreak);
                _gm.VfxManager?.PlaySandDig(wp);
                _emitFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 모래", UiTheme.FloatSand);
                if (moundNewlyRevealed)
                {
                    _emitToolChanged?.Invoke();
                    _emitTip?.Invoke("모래 5개 달성! 하단 [모래 더미]로 본성 앞을 막아 보세요!");
                }
            }
            else
            {
                _gm.AudioManager?.PlayWater();
                _gm.VfxManager?.PlayWaterSplash(wp);
                _emitFloatingText?.Invoke(idx, $"+{NumberFormat.Format(shown)} 물", UiTheme.FloatWater);
            }
        }

        private void HandleBuilt(int idx, string id, int lv)
        {
            var def = _gm.Database.GetBuilding(id);
            _rewards.ApplyBuildEffects(idx, id, def, out int trenchSandReward);

            Vector3 wp = _gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width);
            // Sound and dust belong to the moment it touches the sand, not to the click
            if (_gm.StructureViews == null || !_gm.StructureViews.TryAnnounceLanding(idx))
                PlayLanding(idx, id);

            if (_gm.AppealSystem.HasCitadelSynergy(idx % _gm.Grid.Width, idx / _gm.Grid.Width))
            {
                _gm.VfxManager?.PlaySparkle(wp, 10);
                _emitFloatingText?.Invoke(idx, $"{def?.DisplayName ?? id} 시너지!", UiTheme.FloatReward);
            }
            else
            {
                string label = id == "trench"
                    ? $"도랑 +{trenchSandReward}"
                    : $"{def?.DisplayName ?? id}!";
                _emitFloatingText?.Invoke(idx, label, UiTheme.Paper);
            }
        }

        private void HandleLanded(int idx) => PlayLanding(idx, _gm.Grid.Cells[idx].StructureId);

        private void PlayLanding(int idx, string id)
        {
            if (id == "tower" || id == "seawall" || id == "sand_gate" || id == "lighthouse")
            {
                _gm.AudioManager?.PlayHeavyBuild();
                _gm.CameraRig.TriggerShake(0.05f, 0.12f);
            }
            else
            {
                _gm.AudioManager?.PlayBuild();
            }
            _gm.VfxManager?.PlayBuildPop(_gm.Grid.CellToWorldCenter(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
        }

        /// <summary>The HUD shakes the missing resource; here the spot under the cursor says it too.</summary>
        private void HandleInsufficient(ResourceKind kind)
        {
            if (Time.unscaledTime - _lastLackAt < LackTextGapSec) return;
            _lastLackAt = Time.unscaledTime;
            _gm.AudioManager?.PlayError();

            var cells = _gm.GridInput != null ? _gm.GridInput.PreviewCells : null;
            if (cells == null || cells.Count == 0) return;
            var c = cells[cells.Count - 1];
            if (!_gm.Grid.InBounds(c.x, c.y)) return;
            string text = kind == ResourceKind.Sand ? "모래가 모자라요" : kind == ResourceKind.Water ? "물이 모자라요" : "조개가 모자라요";
            _emitFloatingText?.Invoke(_gm.Grid.Index(c.x, c.y), text, UiTheme.FloatDanger);
        }

        private void HandleDamaged(int idx, float amount)
        {
            if (amount < HitFeedbackMinDamage) return;
            _gm.StructureViews?.PlayHitRecoil(idx);
            _gm.AudioManager?.PlayWaveHit();
            if (Time.unscaledTime - _lastSplashAt < HitSplashGapSec) return;
            _lastSplashAt = Time.unscaledTime;
            _gm.VfxManager?.PlayWaterSplash(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width) + new Vector3(0f, -0.2f, -0.5f));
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
                _rewards.ApplyShellPickupEffects();
                _gm.AudioManager?.PlayShell(combo);
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 10);
                _emitFloatingText?.Invoke(idx, $"+{amt} 조개", UiTheme.FloatReward);
            };

            _gm.Shells.OnBottlePicked += (idx, glass, bonusShells) =>
            {
                _rewards.ApplyBottlePickupEffects();
                _gm.AudioManager?.PlayGlass();
                _gm.AudioManager?.PlayConfirm();
                _gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(idx % _gm.Grid.Width, idx / _gm.Grid.Width), 20);
                _emitFloatingText?.Invoke(idx, $"표류병! 유리 +{glass}", UiTheme.FloatWater);
                _emitTip?.Invoke($"표류 유리병! 바다유리 +{glass}, 조개 +{bonusShells}!");
            };

            _gm.Damage.OnStructureDamaged += HandleDamaged;

            _gm.Damage.OnStructureCollapsed += (idx, oldId) =>
            {
                _rewards.RecordStructureCollapsed();
                _gm.AudioManager?.PlayCollapse();
                _gm.CameraRig.TriggerShake(0.12f, 0.25f);
                _gm.VfxManager?.PlayCollapseDust(_gm.Grid.CellToWorldCenter(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
                if (Time.unscaledTime - _lastCollapseTextAt < CollapseTextGapSec) return;   // one word per falling row
                _lastCollapseTextAt = Time.unscaledTime;
                _emitFloatingText?.Invoke(idx, "무너짐!", UiTheme.FloatDanger);
            };

            _gm.Damage.OnCoreCastleCollapsed += _onCoreCastleCollapsed;
        }

        private void BindWaveAndShopEvents()
        {
            _gm.TideClock.OnWavePreviewStart += HandleWaveAnnounced;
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

        private static bool IsBig(WaveSpec spec) => spec.IsBigWave || spec.IsHighTideWave || spec.IsGreatTide || spec.IsBossWave;

        private void HandleWaveAnnounced(WaveSpec spec)
        {
            bool big = IsBig(spec);
            _gm.AudioManager?.PlayWaveWarning(big);
            _gm.CameraRig.SetAnticipation(big ? 1f : 0.6f);

            string title = spec.IsGreatTide ? "대조수가 온다!"
                : spec.IsHighTideWave && spec.IsBossWave ? "보스 만조가 온다!"
                : spec.IsHighTideWave ? "마지막 만조가 온다!"
                : spec.IsBossWave ? "보스 파도가 온다!"
                : spec.IsBigWave ? "큰 파도가 온다!"
                : "파도가 온다!";
            _emitBanner?.Invoke(title, $"높이 {Mathf.RoundToInt(spec.HeightCm)}cm", big ? BannerTone.Danger : BannerTone.Notice);
        }

        private void HandleWaveSurgeStarted(WaveSpec spec)
        {
            _rewards.ResetWaveCollapseCount();
            bool big = IsBig(spec);
            _gm.CameraRig.SetAnticipation(0f);
            _gm.AudioManager?.PlayWaveCrash(big);
            _gm.CameraRig.TriggerShake(big ? 0.24f : 0.10f, big ? 0.55f : 0.30f);
            if (big && !_gm.Run.IsPaused && !_gm.Run.IsSettling && !_gm.Run.IsInShop)
            {
                var bal = _gm.Database.Balance;
                _triggerTimeEffect?.Invoke(bal.SlowMoSec, bal.SlowMoScale);
            }

            var solver = _gm.WaveDirector.Solver;
            int step = Mathf.Max(1, solver.FloodedCount / 18);
            for (int i = 0; i < solver.FloodedCount; i += step)
            {
                int idx = solver.FloodedOrder[i];
                if (solver.IsEdge[idx])
                    _gm.VfxManager?.PlayWaveFoam(_gm.Grid.CellToWorldCenter(idx % _gm.Grid.Width, idx / _gm.Grid.Width));
            }
        }

        private void HandleWaveImpactCompleted(WaveSpec spec, bool isFinal)
        {
            var outcome = _rewards.ApplyWaveImpactRewards(spec, isFinal);
            if (outcome.Skipped) return;

            bool held = outcome.CollapsedCount == 0;
            if (held) _gm.AudioManager?.PlayGlass();
            _emitBanner?.Invoke(held ? "막아냈다!" : "버텼다!", BuildWaveSummary(spec, isFinal, outcome), held ? BannerTone.Good : BannerTone.Notice);
            EmitClimaxFeedback(outcome);
        }

        private string BuildWaveSummary(WaveSpec spec, bool isFinal, WaveImpactRewardResult outcome)
        {
            var wd = _gm.WaveDirector;
            int h = Mathf.RoundToInt(spec.HeightCm);
            int collapsed = outcome.CollapsedCount;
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

            if (!isFinal)
                msg = $"{msg} | 보급 +{outcome.SandBonus:0}모래 +{outcome.WaterBonus:0}물";

            if (outcome.ShellsDropped > 0 && !isFinal)
            {
                string earlyTag = spec.IsEarlyCalled ? " 조기+50%" : "";
                msg = $"{msg} | 조개 {outcome.ShellsDropped}개{earlyTag}";
            }

            return msg;
        }

        private void EmitClimaxFeedback(WaveImpactRewardResult outcome)
        {
            if (!outcome.HasClimaxResult) return;

            if (outcome.IsNearMiss)
            {
                string label = outcome.IsPerfect
                    ? $"아슬아슬 완벽 방어! +{outcome.NearMissBonusShells} 조개"
                    : $"아슬아슬! +{outcome.NearMissBonusShells} 조개";
                _emitFloatingText?.Invoke(outcome.ClimaxCellIdx, label, UiTheme.FloatReward);
                _gm.VfxManager?.PlaySparkle(
                    _gm.Grid.CellToWorldTop(outcome.ClimaxCellIdx % _gm.Grid.Width, outcome.ClimaxCellIdx / _gm.Grid.Width),
                    16);
                _gm.AudioManager?.PlayConfirm();
            }
            else if (outcome.IsPerfect)
            {
                _emitFloatingText?.Invoke(outcome.ClimaxCellIdx, $"완벽 방어! x{outcome.DefenseStreak}", UiTheme.FloatGood);
            }
        }
    }
}
