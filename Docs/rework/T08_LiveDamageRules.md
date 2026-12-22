# T08 실시간 피해와 파도 중 행동 규칙

- 단계: C · 선행: T07 · 규모: M · 결정: D12 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

파도가 차오르는 4.5초 동안 구조물이 실시간으로 깎이기 때문에, 약한 칸을 연타해 수리하거나 **파도가 닿기 전** 마른 칸에 급하게 모래주머니를 놓아 막을 수 있다. 반대로 이미 물에 잠긴 칸에는 지을 수 없어 "어디를 먼저 막을까" 긴장감이 생긴다.

## 현재 코드 (사실)

- `DamageSystem.ApplyWaveImpact(FloodSolver solver)` ([DamageSystem.cs](../../Assets/01.Script/Water/DamageSystem.cs)):
  - 피해를 한 번에 다 적용한다.
  - `if (bDef != null && bDef.IsOneWaveTemporary && cell.HasStructure && (isFlooded || damage > 0f)) CollapseCell(i);`로 `sandbag`(모래주머니)를 즉시 무너뜨린다. 실시간으로 바꾸면 **첫 틱에 모래주머니가 사라지는 버그**가 난다!
- `WaveDirector.CommitWaveImpact` ([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)):
  - 끝날 때 `_damage.ApplyWaveImpact(Solver);`를 1회 호출한다.
  - `Update()`에서 `_damage.TickStandingWaterDamage(dt);`를 매 프레임 호출한다.
- `BuildSystem.CanPlace` ([BuildSystem.cs](../../Assets/01.Script/Build/BuildSystem.cs)):
  - 물에 잠긴 칸인지 검사하지 않는다.
- `BalanceData.StarterUpgradeIds` (T01에서 추가): `unlock_sandbag`은 T08에서 넣기로 보류해 둠.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs)) 수정 및 추가:
   - `StarterUpgradeIds`에 `"unlock_sandbag"` 추가 (`core_shield`의 자식이므로 선행 조건 충족!).
   - 신규 필드:
     ```csharp
     public float LiveDamageScale = 1.5f;
     public float BuildBlockWaterDepthCm = 1.0f;
     ```
2. `DamageSystem`([DamageSystem.cs](../../Assets/01.Script/Water/DamageSystem.cs)):
   - 기존 `public void ApplyWaveImpact(FloodSolver solver)`는 **호환을 위해 그대로 남긴다** (내부에서 새 메서드를 `scale: 1f, revealedMask: null, collapseTemporary: true`로 호출).
   - 신규 오버로드 추가:
     ```csharp
     public void ApplyWaveImpactScaled(
         FloodSolver solver,
         float scale,
         bool[] revealedMask,
         bool collapseTemporary)
     ```
     - `scale <= 0f`이고 `!collapseTemporary`이면 즉시 return.
     - `isFlooded`는 `solver.IsFlooded[i] && (revealedMask == null || revealedMask[i])`로 판정한다! (아직 물이 안 닿은 칸은 피해 0!)
     - 인접 침수(`touchesFlood`) 판정에서도 이웃 칸 `nIdx`의 `solver.IsFlooded[nIdx] && (revealedMask == null || revealedMask[nIdx])`만 본다!
     - `damage > 0f`이면 `ApplyDamageToCell(i, damage * reduction * scale);`
     - `if (collapseTemporary && bDef != null && bDef.IsOneWaveTemporary && cell.HasStructure && (isFlooded || damage > 0f)) CollapseCell(i);`
     - `CollapseTemporarySandbags(FloodSolver solver)`로 분리해도 깔끔하다 (`CommitWaveImpact`에서 마지막에 한 번만 호출!).
   - `ApplyDamageToCell`에서 `OnStructureDamaged`가 매 프레임 너무 잦아 `PlayHitRecoil`이 시끄러울 수 있으니, `DamageSystem`은 그대로 두고 `WaveDirector`에서 피해를 **고정 간격(예: 0.25s)**으로 끊어 주면 타격감도 좋고 성능도 좋다!
3. `WaveDirector`([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)):
   - 필드: `private float _liveDamageTimer;` (기본 `0.25f` 간격).
   - `ResetState()`, `AbortCurrentWave()`, `Preview -> Surge` 전환 시 `_liveDamageTimer = 0.25f;`.
   - `Phase == WavePhase.Surge`에서:
     - `_liveDamageTimer -= dt;`
     - `_liveDamageTimer <= 0f`이면:
       - `float stepSec = 0.25f;` (또는 실제 누적 경과 시간 `_liveDamageAccum` 사용해 프레임 레이트 독립!)
       - `float fraction = (stepSec / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec)) * _db.Balance.LiveDamageScale;`
       - `_damage.ApplyWaveImpactScaled(Solver, fraction, _revealedMask, false);`
       - (`collapseTemporary: false`이므로 모래주머니는 Surge 동안 버틴다!)
   - `CommitWaveImpact()`:
     - 기존 `_damage.ApplyWaveImpact(Solver);` 호출을 **제거**한다 (안 빼면 실시간 피해 + 전체 피해가 중복 적용된다!).
     - 대신 1회성 모래주머니만 정리: `_damage.CollapseTemporaryStructures(Solver, _revealedMask);` (또는 `ApplyWaveImpactScaled(Solver, 0f, _revealedMask, true)`).
     - `CommitWaveImpact` 직전에 `Solver.Solve`가 1회성 정리 전에 유효한지 확인(이미 Surge 중 갱신됨). 본성이 무너지면 `DamageSystem`이 즉시 `OnCoreCastleCollapsed`를 발생시키며 `HandleCoreCastleCollapsed`가 `AbortCurrentWave()`를 호출하므로 중복 정산되지 않는다.
   - `Update()`에서 `Phase == WavePhase.Surge`일 때 `_damage.TickStandingWaterDamage(dt)`도 건너뛰어 피해 이중 계산을 피한다.
4. `BuildSystem.CanPlace`([BuildSystem.cs](../../Assets/01.Script/Build/BuildSystem.cs)):
   - `drain`과 `flag`, `shell_decor`를 제외한 서 있는 구조물 배치 시 물 깊이 검사 추가:
     ```csharp
     float blockDepth = _db.Balance.BuildBlockWaterDepthCm;
     if (!def.IsDrain && def.Id != "trench" && !def.IsFlagAttachment && !def.IsShellDecor)
     {
         if (cell.WaterDepthCm >= blockDepth || cell.DisplayWaterDepthCm >= blockDepth)
         {
             reason = "물에 잠긴 칸이에요";
             return false;
         }
     }
     ```
   - `trench`도 물에 잠겨 있으면 못 파게 할지: 일단 파도 중 마른 칸에 도랑 파기는 허용하고, `DisplayWaterDepthCm >= blockDepth`이면 못 파는 것이 자연스럽다 (`if (cell.DisplayWaterDepthCm >= blockDepth) { reason = "물에 잠겼어요"; return false; }`).
5. **실시간 수리 허용 확인**: `RepairSystem.TryManualRepair`는 물에 잠긴 칸에서도 작동하게 **그대로 둔다** (파도 중 맞고 있는 벽을 연타해서 살리는 것이 핵심 손맛!).
6. `T08`에서 `StarterUpgradeIds`를 바꿨으므로 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md) 참고).
7. 테스트 추가 ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
   - `ScaledDamageRespectsRevealedMaskAndKeepsSandbag`: `revealedMask`가 false인 칸은 피해 0, true인 칸은 정확히 `scale` 비율 피해만 들어가고 `collapseTemporary == false`일 때 `sandbag`이 남는다. `collapseTemporary == true`로 호출하면 사라진다.
   - `WaterDepthBlocksBuildingButAllowsDrain`: `DisplayWaterDepthCm = 5f`인 칸에 `wall`은 `CanPlace == false`, `drain`은 `CanPlace == true` (해금 상태 기준).

## 하지 말 것

- `CommitWaveImpact`에서 `ApplyWaveImpact(Solver)`를 남겨 두지 않는다 (피해가 2.5배로 터진다!).
- Surge 첫 프레임에 모래주머니를 철거하지 않는다.
- 기존 `DamageSystem.ApplyWaveImpact(FloodSolver)` 시그니처를 삭제하지 않는다.
- 수리를 물 깊이로 막지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 새 게임 첫 판부터 하단 독에 `모래주머니`가 보인다
- [ ] 파도가 차오르는 동안 HP 바가 여러 번에 걸쳐 줄어들고, 아직 물이 안 닿은 뒤쪽 칸은 피해가 없다
- [ ] 파도 도중 다치는 벽을 클릭해 수리하면 버틸 수 있다
- [ ] 물에 잠긴 칸에는 성벽/모래주머니가 안 지어지고 `"물에 잠긴 칸이에요"`가 뜬다
- [ ] 모래주머니가 파도 4.5초 동안 실제로 물을 막고, 파도가 끝날 때 정리된다

## 커밋

`[T08] 실시간 피해와 파도 중 규칙`
