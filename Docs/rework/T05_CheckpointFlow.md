# T05 패배, 체크포인트, 정산과 스킬 트리 흐름

- 단계: B · 선행: T04 · 규모: M · 결정: D8, D9, D10 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

- 스테이지를 이기면 항상 다음 스테이지(`stage + 1`)로 간다. 정산창에서 "다음 스테이지"를 누르거나 스킬 트리를 들렀다 "계속"을 눌러도 **성이 유지된 채** 다음 스테이지가 시작된다.
- 본성이 무너지면 원정이 끝나고, 바다유리를 받은 뒤 **체크포인트**(1, 6, 11, 16, ...)에서 빈 해변으로 새로 시작한다.
- 게임을 껐다 다시 켜도 현재 스테이지의 체크포인트에서 새 원정으로 깔끔하게 시작한다 (빈 해변으로 14스테이지에 떨어져 바로 터지는 일이 없다).

## 현재 코드 (사실)

- `SettlementSystem.ComputeAndGrant` ([PrestigeSystems.cs](../../Assets/01.Script/Prestige/PrestigeSystems.cs)):
  - 승리 시 `else if (stage == _state.HighestUnlockedStage && _state.HighestUnlockedStage < 50)`일 때만 `CurrentStage`가 올라간다. 낮은 스테이지를 다시 깨면 앞으로 가지 않는다.
  - 패배 시 `CurrentStage`를 그대로 둔다.
- `GameManager` ([GameManager.cs](../../Assets/01.Script/Core/GameManager.cs)):
  - `Start()`는 무조건 `StartRun()`을 호출한다.
  - `StartNextTideFromShop()`는 무조건 `StartRun()`을 호출한다.
  - `SelectStageAndStart(int stage)`도 무조건 `StartRun()`을 호출한다.
- `SkillTreeController.Close(bool startRun = false)` ([SkillTreeController.cs](../../Assets/01.Script/UI/SkillTreeController.cs)):
  - `Close(false)`("계속" 버튼)는 `IsInShop = false; TideClock.IsPaused = ...`만 한다. **정산창 → 스킬 트리 열기 → "계속"**으로 빠져나오면 `HighTideTriggered == true`인 끝난 스테이지에 갇혀 버리는 버그가 있다!
  - `"출격!"` 버튼(`DeployBtn`)은 `_gm.SelectStageAndStart(_previewStage)`를 호출한다.
- `GameModalsController.OpenSettlement` ([GameModalsController.cs](../../Assets/01.Script/UI/GameModalsController.cs)):
  - 패배 문구: `"스킬 트리에서 강해지고 다시 도전해요!"`, 버튼 `"다시 도전"`.
  - 버튼 콜백이 `_gm.StartNextTideFromShop()`을 호출한다.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs))에 필드 추가:
   ```csharp
   public int CheckpointInterval = 5;
   ```
2. `GameDesignDatabase`([GameDesignDatabase.cs](../../Assets/01.Script/Data/Models/GameDesignDatabase.cs))에 체크포인트 헬퍼 추가:
   ```csharp
   public int GetCheckpointStage(int stage)
   {
       int s = Mathf.Clamp(stage, 1, 50);
       int interval = Mathf.Max(1, Balance.CheckpointInterval);
       return ((s - 1) / interval) * interval + 1;
   }
   ```
   (예: 1~5 → 1, 6~10 → 6, 11~15 → 11, 46~50 → 46.)
3. `RunState`([GameState.cs](../../Assets/01.Script/Core/GameState.cs))에 전환 의도 필드 2개 추가:
   ```csharp
   public bool PendingContinueExpedition { get; set; }
   public bool PendingRestartExpedition { get; set; }
   ```
   - `ResetForNewRun()`과 `ResetForNextStage()`에서 둘 다 `false`로 초기화한다.
4. `SettlementSystem.ComputeAndGrant`([PrestigeSystems.cs](../../Assets/01.Script/Prestige/PrestigeSystems.cs)):
   - 승리(`victory && !isEnding`):
     - `int nextStage = Mathf.Min(50, stage + 1);`
     - `_state.CurrentStage = nextStage;`
     - `if (nextStage > _state.HighestUnlockedStage) _state.HighestUnlockedStage = nextStage;`
     - `newTier = _db.GetBeachTierForStage(_state.CurrentStage);`
     - `mapExpanded = (newTier > prevTier);`
   - 패배(`!victory`):
     - `_state.CurrentStage = _db.GetCheckpointStage(stage);`
     - (해금된 `_state.HighestUnlockedStage`는 낮추지 않는다!)
   - `SettlementSummary`에 필드 2개 추가:
     - `public int CheckpointStage;` (패배 시 이동할 체크포인트 번호)
     - `public bool IsExpeditionReset;` (`!victory`)
5. `GameManager`([GameManager.cs](../../Assets/01.Script/Core/GameManager.cs)):
   - `Start()`에서 `StartRun()` 호출 전:
     - `State.CurrentStage = Database.GetCheckpointStage(State.CurrentStage);` (D10: 접속 시 체크포인트에서 새 원정 시작.)
   - `FinishRunAndSettle(bool victory)`:
     - `Run.PendingContinueExpedition = victory && !LastSettlement.IsGreatTideEnding;`
     - `Run.PendingRestartExpedition = !victory;`
   - `StartNextTideFromShop()`:
     ```csharp
     bool shouldContinue = Run.PendingContinueExpedition;
     Run.IsInShop = false;
     Run.IsEndingShown = false;
     Run.PendingContinueExpedition = false;
     Run.PendingRestartExpedition = false;
     _ = SaveGameAsync();
     if (shouldContinue) ContinueExpeditionNextStage();
     else StartRun();
     ```
   - `SelectStageAndStart(int stage)`:
     - `_gm.Run.PendingContinueExpedition && stage == _gm.State.CurrentStage`이면 `ContinueExpeditionNextStage()` 호출 (방금 깬 직후 스킬 트리에서 같은 다음 스테이지로 출격하면 성 유지!).
     - 그 외에는 기존처럼 `StartRun()` (다른 스테이지를 직접 골랐으면 새 원정).
   - `OpenSkillTree()`: `Run.IsSettling = false; Run.IsInShop = true;` (Pending 플래그는 유지!).
6. `SkillTreeController`([SkillTreeController.cs](../../Assets/01.Script/UI/SkillTreeController.cs)):
   - `Close(bool startRun = false)`:
     - 만약 `!startRun`이고 `(_gm.Run.PendingContinueExpedition || _gm.Run.PendingRestartExpedition)`이면, 끝난 스테이지로 되돌아가지 말고 `_gm.StartNextTideFromShop();` 호출!
     - 둘 다 `false`이면(스테이지 도중 우상단 버튼으로 열었을 때) 기존처럼 `IsInShop = false; TideClock.IsPaused = ...;`로 재개.
   - `DeployBtn`("출격!") 콜백: 기존 `_gm.SelectStageAndStart(_previewStage)` 그대로 호출 (위 5번 덕분에 같은 다음 스테이지면 이어서 진행!).
   - `BuildHeader`의 `"계속"` 버튼 라벨을 정산 후 진입 시 `"다음으로"` 또는 `"출격"`으로 바꿔주면 더 직관적이다 (선택).
   - `Open(...)`: `PendingRestartExpedition`이면 `_previewStage`는 이미 체크포인트로 바뀐 `_gm.State.CurrentStage`가 된다.
7. `GameModalsController.OpenSettlement`([GameModalsController.cs](../../Assets/01.Script/UI/GameModalsController.cs)):
   - 승리: `_settlementNextLabel.text = s.IsGreatTideEnding ? "다시 보기" : "다음 스테이지";`
   - 패배:
     - 문구: `$"스테이지 {s.StageNumber} | 버틴 파도: {s.WavesCleared} / {s.TotalWaves}\n체크포인트 {s.CheckpointStage}에서 새 원정을 시작해요"`
     - 버튼: `$"S{s.CheckpointStage} 재도전"`
   - 이모지/`·` 금지!
8. **기존 테스트 수정 주의** ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
   - `CoreCastleCollapseFiresDefeatEventAndRepeatsStage`: 기존에는 스테이지 3 패배 시 `CurrentStage == 3`을 단정한다!
   - D8에 따라 스테이지 3 패배 시 `CurrentStage == 1`(체크포인트)이 된다.
   - 테스트 이름을 `CoreCastleCollapseFiresDefeatEventAndResetsToCheckpoint`로 고치거나 단정을 `Assert.AreEqual(1, state.CurrentStage);`로 수정하고, 승리 검증은 스테이지 3 → `CurrentStage == 4`, `HighestUnlockedStage == 4` (추가로 스테이지 2 재클리어 → `CurrentStage == 3`, `HighestUnlockedStage == 4` 검증!).
   - 신규 테스트 `CheckpointStageFollowsInterval`: `1→1, 5→1, 6→6, 10→6, 11→11, 50→46`.

## 하지 말 것

- 패배 시 `HighestUnlockedStage`를 줄이지 않는다 (스킬 트리의 `MinTide` 조건이 잠겨 버린다).
- 원정 도중 스킬 트리를 열었다 닫았는데 스테이지가 리셋되게 만들지 않는다.
- `Ending` 화면(스테이지 50 승리)을 깨지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 스테이지 1 승리 → "다음 스테이지" → 스테이지 2로 성 유지하며 이동
- [ ] 스테이지 2 승리 → "스킬 트리 열기" → 강화 구매 → "계속" → 끝난 스테이지 2에 갇히지 않고 성 유지하며 스테이지 3 시작
- [ ] 스테이지 3에서 본성 붕괴 → 정산창에 "체크포인트 1" 안내 → "S1 재도전" → 빈 해변으로 스테이지 1 시작
- [ ] 디버그(F1)로 스테이지 8 이동 후 본성 붕괴 → 체크포인트 6으로 이동 (`HighestUnlockedStage`는 유지)
- [ ] 스테이지 1을 다시 선택해 클리어하면 스테이지 2로 전진한다

## 커밋

`[T05] 체크포인트와 정산 흐름`
