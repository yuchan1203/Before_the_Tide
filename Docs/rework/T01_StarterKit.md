# T01 기본 키트와 시작 자원

- 단계: A · 선행: 없음 · 규모: S · 결정: D1, D2 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

새로 시작한 첫 판부터 물 긷기, 성벽, 도랑, 홀드 퍼기, 드래그 건설을 쓸 수 있다. 시작할 때 모래 20, 물 6이 있다.

## 현재 코드 (사실)

- 해금은 업그레이드 레벨로 판정한다: `GameState.HasAction(id)` → `GetUpgradeLevel(id) > 0` ([GameState.cs](../../Assets/01.Script/Core/GameState.cs)).
  - `IsWaterUnlocked` = `unlock_water_wall`, `CanUseHoldDig` = `unlock_hold_dig`, `CanUseDragBuild` = `unlock_drag_build`.
  - 건물 해금: `BuildSystem.IsBuildingUnlocked` → `BuildingData.UnlockUpgradeId` 레벨. 성벽 = `unlock_water_wall`, 도랑 = `unlock_trench`.
- 스킬 트리 선행 관계 ([DesignDatabaseBuilder.cs](../../Assets/01.Script/Editor/DesignDatabaseBuilder.cs) `BuildUpgrades`):
  - `unlock_water_wall` ← `core_seed`
  - `strong_hands` ← `core_seed`, `unlock_hold_dig`·`unlock_drag_build` ← `strong_hands`
  - `core_shield` ← `core_seed`, `unlock_trench`·`unlock_sandbag` ← `core_shield`
- 시작 자원: `RunSetupService.ComputeStartingSand()`는 `Balance.BaseStartSand`(현재 0)를 쓴다. `ComputeStartingWater()`는 매직 넘버 `4.0`을 쓴다 ([RunSetupService.cs](../../Assets/01.Script/Core/RunSetupService.cs)).
- 세이브 로드: `GameManager.Start()`에서 `_saveCoordinator.LoadInitialAsync(State)`. 초기화: `GameManager.ResetSaveCompletely()` → `GameState.ResetAll()`.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs))에 필드를 추가하고 기본값을 바꾼다.
   ```csharp
   // Starter kit: upgrades granted at level >= 1 on every new/loaded save.
   // Parents must be included so the skill tree never shows an owned node under an unowned parent.
   public string[] StarterUpgradeIds = new[]
   {
       "core_seed", "unlock_water_wall",
       "strong_hands", "unlock_hold_dig", "unlock_drag_build",
       "core_shield", "unlock_trench"
   };
   ```
   - `BaseStartSand`를 `20.0`으로, `BaseStartWater`를 `6.0`으로 바꾼다.
2. `GameState`에 메서드를 추가한다.
   ```csharp
   public void EnsureStarterUpgrades(string[] ids)
   ```
   - `ids`가 null이면 아무것도 하지 않는다.
   - 각 id의 레벨이 0이면 1로 올린다. 하나라도 바뀌었을 때만 `NotifyChanged()`를 1번 호출한다. (`SetUpgradeLevel`은 매번 알림을 보내므로 내부 딕셔너리를 직접 고친다.)
   - 이미 1 이상인 레벨은 건드리지 않는다.
3. 호출 위치(2곳):
   - `GameManager.Start()`: `await _saveCoordinator.LoadInitialAsync(State);` 바로 다음 줄에 `State.EnsureStarterUpgrades(Database.Balance.StarterUpgradeIds);`
   - `GameManager.ResetSaveCompletely()`: `_saveCoordinator.ResetSave(State);` 다음, `StartRun();` 전에 같은 호출.
4. `RunSetupService.ComputeStartingWater()`의 `4.0`을 `_gm.Database.Balance.BaseStartWater`로 바꾼다. (`early_start` 보너스 계산은 그대로 두되 기본값에 더한다: `BaseStartWater + (earlyLv > 0 ? 10.0 * Math.Pow(1.85, earlyLv) : 0.0)`)
5. 첫 판 안내 문구 `RunSetupService.ResolveStartTip()`의 `"해변을 클릭해 모래를 모아 보세요!"`를 `"모래를 퍼고, 바다 앞에 성벽을 쭉 그어 보세요!"`로 바꾼다.
6. 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md)의 "데이터 다시 생성" 참고). `BalanceConfig.asset`은 `new BalanceData()`로 덮어쓰이므로 새 기본값이 반영된다.
7. 테스트 추가: [FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)에 `StarterKitUnlocksCoreActions`
   - `new GameState()` → `EnsureStarterUpgrades(new BalanceData().StarterUpgradeIds)`
   - 참: `IsWaterUnlocked`, `CanUseHoldDig`, `CanUseDragBuild`, `GetUpgradeLevel("unlock_trench") == 1`
   - 거짓: `CanUseSweepPickup`, `IsRapidTampUnlocked`, `AreHelpersUnlocked`
   - 한 번 더 호출해도 레벨이 2가 되지 않는다.
   - 기존 `Q4ControlsAreLockedUntilSkillTreeUnlocked`는 키트 없이 만든 `GameState`를 검사하므로 **그대로 통과해야 한다**. 고치지 않는다.

## 하지 말 것

- 스킬 트리 노드를 지우거나 위치(`TreeX/TreeY`)를 바꾸지 않는다.
- `GameState.ResetAll()` 안에서 키트를 지급하지 않는다. (`GameState`는 `BalanceData`를 모른다. 호출은 GameManager에서만.)
- `unlock_sandbag`은 여기서 넣지 않는다 (T08에서 넣음).

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 설정 > "처음부터 다시하기" 후 스테이지 1: 하단 독에 퍼기·더미·물·수리·성벽·도랑이 보인다
- [ ] 모래 20, 물 6으로 시작한다
- [ ] 마우스를 누르고 있으면 연속으로 퍼진다. 성벽을 드래그로 그을 수 있다
- [ ] 스킬 트리를 열면 키트 노드가 "완료"(금색)이고, 그 자식 노드(예: 성탑, 일꾼 부르기, 긴 썰물)가 구매 가능 또는 잠김으로 보인다. 떠 있는(부모 없는) 완료 노드가 없다

## 커밋

`[T01] 기본 키트와 시작 자원`
