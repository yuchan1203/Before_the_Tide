# T09 클라이맥스 연출 (슬로모션, 아슬아슬, 완벽 방어)

- 단계: C · 선행: T08 · 규모: S · 결정: D13 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

큰 파도가 밀려오는 순간 시간이 잠깐 느려졌다 터지는 영화 같은 긴장감이 생긴다. 몇 cm 차이로 간신히 막았을 때는 **"아슬아슬!"** 보너스가, 아무것도 안 무너지고 막았을 때는 **"완벽 방어!"**가 터지며 쾌감을 준다.

## 현재 코드 (사실)

- `GameManager` ([GameManager.cs](../../Assets/01.Script/Core/GameManager.cs)):
  - `_hitstopTimer`가 `0.048f`초 동안 `Time.timeScale = 0.08f`로 멈췄다가 `TimeSpeed`로 복원한다 (lines 94, 345-351).
  - 정지/정산/상점 상태가 아닐 때만 `TimeSpeed`로 되돌린다.
- `GameFeedbackCoordinator` ([GameFeedbackCoordinator.cs](../../Assets/01.Script/Core/GameFeedbackCoordinator.cs)):
  - `HandleWaveSurgeStarted(WaveSpec spec)`: `big`일 때 `_triggerHitstop?.Invoke(0.048f);`, 카메라 흔들림, 소리, 파도 거품 VFX.
  - `HandleWaveImpactCompleted(WaveSpec spec, bool isFinal)`: `StructuresCollapsedThisWave == 0`이면 `DefenseStreak`을 1 올린다 (T04에서 `if (!isFinal)` 제거됨). 별도 연출/토스트는 없다.
- `WaterMeshRenderer` ([WaterMeshRenderer.cs](../../Assets/01.Script/Water/WaterMeshRenderer.cs)): Surge 진행 중 3D 파도벽(`WaveCrestWall`)을 `SurgeProgress01`로 움직인다.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs))에 필드 4개 추가:
   ```csharp
   public float SlowMoScale = 0.35f;
   public float SlowMoSec = 0.7f;
   public float NearMissCm = 3.0f;
   public int NearMissShellPerStage = 5;
   ```
2. **슬로모션** (`GameManager` + `GameFeedbackCoordinator`):
   - `GameManager`: 기존 `_hitstopTimer`와 `_hitstopScale`을 추가해 일반 히트스톱(`0.08f`)과 큰 파도 슬로모션(`SlowMoScale = 0.35f`, `SlowMoSec = 0.7f`)을 둘 다 처리한다.
     - `private float _hitstopScale = 0.08f;`
     - `TriggerTimeEffect(float durationSec, float scale)`:
       - 일시정지/정산/상점 중이면 무시.
       - `_hitstopTimer = Mathf.Max(_hitstopTimer, durationSec);`
       - `_hitstopScale = scale;`
       - `Time.timeScale = Mathf.Min(TimeSpeed, _hitstopScale);` (혹은 `TimeSpeed`가 1 이상이므로 `_hitstopScale` 그대로. 단, 디버그 ×10 배속 중에도 슬로모션이 체감된다.)
     - `Update()`에서 `_hitstopTimer -= Time.unscaledDeltaTime;` 적용 후 종료 시 `!Run.IsPaused && !Run.IsSettling && !Run.IsInShop`이면 `Time.timeScale = TimeSpeed;` 복원!
     - `SetPaused(true)`나 `StartRun()`, `ContinueExpeditionNextStage()`에서 `_hitstopTimer = 0f;` 초기화 확인!
   - `GameFeedbackCoordinator.HandleWaveSurgeStarted`:
     - 기존 `_triggerHitstop?.Invoke(0.048f)` 대신 큰 파도(`big`)면 `_triggerTimeEffect(bal.SlowMoSec, bal.SlowMoScale)` 호출!
     - 일반 파도도 가벼운 카메라 흔들림 + 파도 거품 유지.
3. **아슬아슬 판정 및 보너스** (`GameFeedbackCoordinator.HandleWaveImpactCompleted`):
   - 조건 (`!run.CoreCollapsedThisRun && solver.FloodedCount > 0`):
     - 다음 둘 중 하나면 `isNearMiss = true`:
       1. 서 있는 구조물 중 침수 칸과 맞닿거나 침수된 칸에서 `margin = cell.EffectiveHeightCm - solver.FinalLevelCm`가 `0f <= margin && margin <= bal.NearMissCm`인 구조물이 하나 이상 존재(단, 3cm 이내로 간신히 막은 구조물!).
       2. 본성(`IsCoreCastle`)이 생존했지만 `cell.Hp <= cell.MaxHp * 0.25f`.
     - `isNearMiss`일 때:
       - `int bonusShells = bal.NearMissShellPerStage * Mathf.Max(1, _gm.State.CurrentStage);`
       - `_gm.Wallet.AddShells(bonusShells, true);`
       - 본성(또는 해당 아슬아슬 칸) 위에 `_emitFloatingText?.Invoke(nearIdx, $"아슬아슬! +{bonusShells} 조개", new Color(1f, 0.88f, 0.25f));`
       - `_gm.VfxManager?.PlaySparkle(wp, 16);`
       - `_gm.AudioManager?.PlayConfirm();`
       - `if (_gm.State.IsFeverUnlocked) _gm.Fever.AddCharge(15f);`
4. **완벽 방어 연출**:
   - `StructuresCollapsedThisWave == 0 && solver.FloodedCount > 0 && !run.CoreCollapsedThisRun`일 때:
     - 본성 위에 `_emitFloatingText?.Invoke(coreIdx, $"완벽 방어! x{_gm.AppealSystem.DefenseStreak}", new Color(0.45f, 0.95f, 0.55f));` (아슬아슬과 동시에 터졌다면 한 줄에 합치거나 토스트에 병기해 글자가 겹치지 않게 한다!)
     - `if (_gm.State.IsFeverUnlocked) _gm.Fever.AddCharge(8f);`
5. 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md) 참고).
6. 테스트 추가 ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
   - 아슬아슬 판정 로직을 순수 정적 함수(`public static int FindNearMissCell(BeachGrid grid, FloodSolver solver, float nearMissCm)`)로 뽑으면 EditMode 테스트로 검증 가능:
     - 방파제 높이 22cm, 파도 수위 20cm, `nearMissCm = 3f` → 해당 칸 인덱스 반환.
     - 방파제 높이 30cm, 파도 수위 20cm → `-1` 반환.

## 하지 말 것

- `SetPaused(true)` 상태에서 슬로모션 타이머가 `Time.timeScale`을 다시 켜게 만들지 않는다.
- 아슬아슬과 완벽 방어 플로팅 텍스트가 같은 위치에서 겹치지 않게 한다 (`isNearMiss`이면 위쪽으로 살짝 오프셋하거나 토스트를 병행).
- 이모지/`·`를 쓰지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 큰 파도/만조/보스 파도 시작 시 0.7초 동안 슬로모션이 걸렸다가 원래 배속으로 돌아온다
- [ ] 슬로모션 중 일시정지(설정 창)를 열어도 시간이 멈춘 상태를 유지한다
- [ ] 3cm 이내로 막거나 본성 HP 25% 이하로 생존하면 `"아슬아슬!"` 보너스 조개와 반짝임이 뜬다
- [ ] 무붕괴 방어 시 `"완벽 방어!"`와 연속 방어 횟수가 뜬다

## 커밋

`[T09] 슬로모션과 아슬아슬 연출`
