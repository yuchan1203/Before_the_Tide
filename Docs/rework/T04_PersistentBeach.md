# T04 승리 시 해변 유지 (원정 모드)

- 단계: B · 선행: T01 (T02, T03 완료 후 권장) · 규모: L · 결정: D6, D7 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

스테이지를 이기면 해변의 성, 모은 모래·물·조개, 고용한 일꾼, 산 장비(삽/양동이), 연속 방어 기록이 **그대로 다음 스테이지로 이어진다**. 다음 스테이지 시작 때 서 있는 구조물은 고인 물이 빠지며 최대 내구도의 30%만큼 회복된다. 매 판 지워지던 허무함이 사라진다.

## 현재 코드 (사실)

- `RunSetupService.PrepareAndStartNewRun()` ([RunSetupService.cs](../../Assets/01.Script/Core/RunSetupService.cs)):
  - 매번 `_gm.Run.ResetForNewRun()`, `_gm.Grid.ResetGrid(beachTier)`, `PlaceCoreCastle`, `_gm.Wallet.ResetForRun(startSand, startWater, 0.0)`, `_gm.HelperSystem.ResetForRun()`, `_gm.AppealSystem.DefenseStreak = 0`을 전부 초기화한다.
- `BeachGrid.SetActiveTier(int tier)` ([BeachGrid.cs](../../Assets/01.Script/Grid/BeachGrid.cs)): `Cells[]`를 **지우지 않고** `ActiveMinX/MaxX/MinY/MaxY/ActiveTier`만 바꾼다! (`GridWidth = 40`, `GridHeight = 24`는 처음부터 다 할당됨.)
- `Wallet` ([Wallet.cs](../../Assets/01.Script/Economy/Wallet.cs)): `Sand`, `Water`, `Shells`, `TotalShellsEarnedInRun`을 가진다. 현재 스테이지별 조개 총량을 초기화하는 메서드는 아직 없다.
- `StructureViewManager.PlaceStarterProps(int coreX, int coreY)` ([StructureViewManager.cs](../../Assets/01.Script/Visuals/StructureViewManager.cs)): 기존 `_starterProps`를 먼저 `Destroy`하므로 중복 생성은 없다. 다만 `ContinueToNextStage()`에서는 굳이 다시 호출할 필요가 없다.
- `GameState.RunState` ([GameState.cs](../../Assets/01.Script/Core/GameState.cs)): `MaxTowerFloorThisRun`, `TotalBuiltCount`, `CollapsedCount`, `WavesClearedThisRun`, `CoreCollapsedThisRun`, `EquippedSandToolId`, `EquippedWaterToolId` 등이 섞여 있다.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs))에 필드 추가:
   ```csharp
   public float EbbHealRatio = 0.30f;
   ```
2. `Wallet`([Wallet.cs](../../Assets/01.Script/Economy/Wallet.cs))에 스테이지용 메서드 추가:
   ```csharp
   public void ResetStageShellCounter()
   {
       TotalShellsEarnedInRun = 0.0;
       NotifyChanged();
   }
   ```
   (잔액 `Sand`, `Water`, `Shells`는 그대로 둔다. 정산 점수만 해당 스테이지에서 번 조개 기준으로 계산해 과도한 눈덩이 점수를 막는다.)
3. `RunState`([GameState.cs](../../Assets/01.Script/Core/GameState.cs))에 스테이지 전용 리셋 추가:
   ```csharp
   public void ResetForNextStage()
   {
       WavesClearedThisRun = 0;
       CollapsedCount = 0;
       CoreCollapsedThisRun = false;
       IsPaused = false;
       IsSettling = false;
       IsInShop = false;
       IsEndingShown = false;
   }
   ```
   - `ActiveToolId`, `EquippedSandToolId`, `EquippedWaterToolId`, `MaxTowerFloorThisRun`, `TotalBuiltCount`, `MoundRevealedThisRun`은 유지한다!
4. `RunSetupService`([RunSetupService.cs](../../Assets/01.Script/Core/RunSetupService.cs))를 두 경로로 나눈다:
   - 기존 `PrepareAndStartNewRun()`: **새 원정 시작** (빈 해변, 시작 자원, 일꾼/도구/연속 방어 리셋). 기존과 동일하게 동작하고 `PlaceStarterProps(cx, cy)`를 1번 호출하며, T02가 끝났으면 `Harvester.ResetDigCounts()`도 호출한다.
   - 신규 `public string ContinueToNextStage()`:
     1. `_gm.Run.ResetForNextStage();`
     2. `_gm.Fever.Reset();` (혹은 유지? 일단 리셋하지 않으면 피버가 정산창에서 시간 끌릴 수 있으므로 리셋 권장. 쿨타임만 `_gm.ActiveSkills.ResetCooldowns();` 호출.)
     3. `int beachTier = _gm.State.GetBeachTier();`
        `bool expandedNow = _lastStartedTier >= 0 && beachTier > _lastStartedTier;`
        `_lastStartedTier = beachTier;`
     4. `_gm.Grid.SetActiveTier(beachTier);` (해변 구조물 유지!)
     5. `_gm.WaveDirector.ResetState();`
     6. `_gm.Shells.ClearAll();`
     7. 고인 물 비우기 + 30% 회복:
        - `float healRatio = _gm.Database.Balance.EbbHealRatio;`
        - `int healedCount = 0;`
        - 모든 칸 순회:
          - `cell.WaterDepthCm = 0f; cell.DisplayWaterDepthCm = 0f; cell.PreviewFlooded = false; cell.PreviewEdge = false; cell.PreviewWeakSpot = false;`
          - 만약 `cell.IsStandingStructure`:
            - `cell.IsCoreCastle`이면 스킬 트리에서 새로 산 `core_shield`/`wet_sand_secret` 반영: `float newMax = ComputeCoreCastleMaxHp(); if (newMax > cell.MaxHp) { cell.Hp += newMax - cell.MaxHp; cell.MaxHp = newMax; }`
            - 일반 구조물도 `newMax = def.HpPerLevel * cell.StructureLevel * _gm.Build.GetDurabilityMultiplier();`로 최대치 증가분 반영(줄어드는 일은 없도록 `if (newMax > cell.MaxHp)` 조건).
            - `float heal = cell.MaxHp * healRatio;`
            - `if (cell.Hp < cell.MaxHp - 0.1f) { cell.Hp = Mathf.Min(cell.MaxHp, cell.Hp + heal); healedCount++; }`
            - `_gm.Grid.NotifyCellChanged(i);`
        - 본성이 혹시 없다면(예외 방어): `PlaceCoreCastle(out _, out _);`
     8. `_gm.Wallet.ResetStageShellCounter();`
     9. `_gm.HelperSystem.UpdateRates();` (일꾼 유지, `ResetForRun()` 호출 금지!)
     10. `_gm.AppealSystem.Recalculate();` (`DefenseStreak` 유지!)
     11. `_gm.TideClock.StartNewRun(_gm.State.CurrentStage, _gm.State.GetUpgradeLevel("long_ebb"));`
         `_gm.TideClock.IsPaused = false;`
     12. 하늘/조명/뷰 동기화: `ApplyTide`, `SetNightMode`(내부에서 `SyncAll()` 호출), `AgentViews.SyncAgents()`, `EnvironmentManager?.RefreshBoundaryMarkers()`, `TerrainBuilder.RebuildMesh(true)`. (`PlaceStarterProps`는 새 원정에서만 호출해도 충분하다.)
     13. 카메라: `if (expandedNow) _gm.CameraRig.PlayExpansionZoomOut(beachTier); else _gm.CameraRig.SnapToBeachTier(beachTier, false);`
     14. `_gm.Grid.IsTerrainDirty = true;`
     15. 반환 문구: `expandedNow`이면 새 해변 개방 메시지, `healedCount > 0`이면 `$"썰물 회복! 구조물 {healedCount}개 수리(+{Mathf.RoundToInt(healRatio * 100f)}%)"`, 그 외 `ResolveStartTip(false)`.
5. `GameManager`([GameManager.cs](../../Assets/01.Script/Core/GameManager.cs))에 메서드 추가:
   ```csharp
   public void ContinueExpeditionNextStage()
   {
       _hitstopTimer = 0f;
       string startTip = _runSetup.ContinueToNextStage();
       Time.timeScale = TimeSpeed;

       OnNewRunStarted?.Invoke();
       OnToolChanged?.Invoke();

       if (!string.IsNullOrEmpty(startTip))
           OnTipRequested?.Invoke(startTip);
   }
   ```
   - `GameManager.StartNextTideFromShop()`는 아직 T05에서 흐름과 연결되므로, 이 카드에서는 `ContinueExpeditionNextStage()`가 존재하고 `DebugPanelController`에 임시 버튼(또는 T05와 함께 바로 연결)으로 검증 가능하게 한다. (권장: T04·T05를 연속으로 진행하고 **플레이 점검 B**에서 함께 확인!)
6. `GameFeedbackCoordinator.HandleWaveImpactCompleted`: `isFinal`일 때도 `DefenseStreak`을 갱신할지 결정. 현재 `if (!isFinal)` 조건이라 마지막 파도를 무붕괴로 막아도 연속 기록이 안 오른다. `if (!isFinal)` 조건을 제거해 마지막 파도 방어 성공도 연속 방어에 반영한다.
7. `GameUiController.OnNewRunStarted()` 및 `RightDrawerController`:
   - `ContinueExpeditionNextStage()`가 `OnNewRunStarted`를 발생시켜도 `RightDrawerController`나 `GameUiController`가 일꾼/장비 상태를 지우지 않는지 확인한다 (현재 UI는 모델을 읽어서 그리기만 하므로 유지되어야 함).
8. `WaveDirector.CommitWaveImpact`: 마지막 파도 종료 후 `_flattening`이 돌아가는 동안(`2.2f`), 구조물을 지우지 않고 `Wetness`와 `DisplayWaterDepthCm`만 바꾼다. 그대로 두면 "썰물 연출"이 된다 (T06에서 다듬음).
9. 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md) 참고).
10. 테스트 추가 ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
    - `EbbHealRecoversStandingStructuresAndClearsWater`: `BeachGrid`에 손상된 구조물(`Hp = 20, MaxHp = 100`)과 고인 물(`WaterDepthCm = 15`)을 두고 회복 로직 호출 → `Hp == 50`, `WaterDepthCm == 0f`. (`RunSetupService`의 회복 로직을 `public static int ApplyEbbRecovery(BeachGrid grid, GameDesignDatabase db, float healRatio, float durabilityMult)`처럼 분리하면 순수 EditMode 테스트 가능!)

## 하지 말 것

- `BeachGrid.ResetGrid`를 `ContinueToNextStage`에서 호출하지 않는다 (구조물·도랑·폐허가 다 지워진다).
- `HelperSystem.ResetForRun()`을 `ContinueToNextStage`에서 호출하지 않는다 (일꾼이 다 사라진다).
- 원정 중 해변을 `SaveData`에 저장하지 않는다 (D10, 이번 개편 범위 밖).

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] `ContinueExpeditionNextStage()` 실행 시: 기존 성벽/성탑/도랑, 모래/물/조개 잔액, 일꾼 수, 장비, `DefenseStreak`이 유지된다
- [ ] 스테이지 10 → 11(해변 티어 0 → 1) 확장 시 기존 8×8 성이 지워지지 않고 주변이 넓어진다
- [ ] 고인 물이 비워지고, 다친 구조물이 30% 회복된다
- [ ] 스킬 트리에서 `core_shield` 또는 `wet_sand_secret` 구매 후 다음 스테이지로 가면 서 있는 구조물 최대 내구도가 늘어난다

## 커밋

`[T04] 승리 시 해변 유지 원정`
