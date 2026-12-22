# T02 퍼면 도랑, 클릭하면 수리 또는 증축

- 단계: A · 선행: T01 · 규모: M · 결정: D4, D5 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

기본 도구(`dig`) 하나로 대부분의 핵심 행동이 끝난다.
- 빈 모래를 여러 번 퍼면 땅이 실제로 파여 도랑이 된다(도구를 바꿀 필요가 줄어든다).
- 도랑 위에 성벽·성탑·모래주머니 같은 구조물을 지어 메울 수 있다.
- 내 구조물을 기본 도구로 클릭하면 다쳤을 때는 수리하고, 멀쩡할 때는 한 층 올린다(성탑·방파제, 또는 본성 더미를 성탑으로).

## 현재 코드 (사실)

- `ToolInputRouter.HandleCellClicked` ([ToolInputRouter.cs](../../Assets/01.Script/Core/ToolInputRouter.cs)):
  - `tool == "dig"`일 때 `c.IsStandingStructure && c.Hp < c.MaxHp * 0.85f`이면 `Repair.TryManualRepair(x, y)` 호출(매직 넘버 `0.85f`).
  - 물가(`IsWaterSourceCell`)이고 서 있는 구조물이 없으면 `Harvester.HarvestWater(x, y)`.
  - 그 외에는 `Harvester.HarvestSand(x, y)`.
- `ClickHarvester.HarvestSand(int x, int y)` ([ClickHarvester.cs](../../Assets/01.Script/Economy/ClickHarvester.cs)): 모래만 더하고 지형은 안 건드린다.
- `BuildSystem.CanPlace` / `TryBuild` ([BuildSystem.cs](../../Assets/01.Script/Build/BuildSystem.cs)):
  - 서 있는 구조물 배치 시 `if (cell.HasStructure)`로 막혀 있어 도랑(`cell.StructureId == "trench"`) 위에는 아무것도 지을 수 없다.
  - `TryBuild` 안의 `isNewStructure` 계산도 `!cell.HasStructure || ...` 기준이다.
  - `trench`의 `BaseMaxLevel = 2`, `DigSandReward = 8` ([DesignDatabaseBuilder.cs](../../Assets/01.Script/Editor/DesignDatabaseBuilder.cs)).
  - `ApplyTrenchDig`는 이미 `cell.StructureId = "trench"`, `StructureLevel + 1`, 음수 `StructureHeightCm`, 모래 환급까지 처리한다.
- `BeachGrid.IsWaterSourceCell` ([BeachGrid.cs](../../Assets/01.Script/Grid/BeachGrid.cs)): `y == 0 || c.IsSubmergedByTide || c.WaterDepthCm >= 1f`.
- `RepairSystem.TryManualRepair` ([RepairSystem.cs](../../Assets/01.Script/Build/RepairSystem.cs)): `cell.Hp >= cell.MaxHp - 0.1f`이면 false.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs))에 필드 2개 추가:
   ```csharp
   public int DigsPerTrenchLevel = 4;
   public float SmartRepairThreshold = 0.98f;
   ```
2. `ClickHarvester`([ClickHarvester.cs](../../Assets/01.Script/Economy/ClickHarvester.cs))에 칸별 퍼기 횟수 추적 추가 (할당 없는 `int[]` 사용):
   - 필드: `private readonly int[] _digCounts;` (생성자에서 `new int[grid.CellCount]`).
   - 메서드:
     - `public void ResetDigCounts()` (`Array.Clear(_digCounts, 0, _digCounts.Length);`).
     - `public void ClearDigCount(int idx)` (범위 확인 후 `_digCounts[idx] = 0`).
     - `public int GetDigCount(int idx)`.
     - `public int RecordDigAndCheckTrench(int x, int y, int digsRequired)`:
       - 범위 밖이거나 비활성 칸이면 0 반환.
       - 해당 칸이 서 있는 구조물/`drain`/`shell_decor`이거나 `IsWaterSourceCell(x, y)`이면 0 반환.
       - `_digCounts[idx]++` 후 현재 횟수 반환 (`digsRequired <= 0`이면 0).
3. `RunSetupService.PrepareAndStartNewRun()`에서 `_gm.Harvester.ResetDigCounts();` 호출.
4. `BuildSystem`([BuildSystem.cs](../../Assets/01.Script/Build/BuildSystem.cs)):
   - `CanPlace`: 일반/적층 서 있는 구조물 배치 분기에서 `if (cell.HasStructure)`를 `if (cell.HasStructure && cell.StructureId != "trench")`로 바꿔 도랑 위 메우기를 허용한다.
     - 단, `trench` / `drain` / `flag` / `shell_decor` 자신의 분기는 그대로 둔다.
   - `TryBuild`: `isNewStructure`에 `|| cell.StructureId == "trench"`를 추가한다.
   - 도랑을 구조물로 메울 때 `cell.WaterDepthCm = 0f; cell.DisplayWaterDepthCm = 0f;`로 고인 물을 비운다 (`ApplyStructureStats` 호출 전, `cell.StructureId`를 덮어쓰기 전에 기존 값이 `"trench"`였는지 확인).
   - `BuildSystem.TryBuild`가 성공하면 `OnBuilt`가 발생하므로, `ToolInputRouter`나 `GameFeedbackCoordinator`에서 `_gm.Harvester.ClearDigCount(idx)`를 호출해 카운트를 초기화한다. (혹은 `BuildSystem`의 `OnBuilt` 구독.)
5. `ToolInputRouter.HandleCellClicked`([ToolInputRouter.cs](../../Assets/01.Script/Core/ToolInputRouter.cs))의 `tool == "dig"` 분기를 다음 순서로 바꾼다:
   1. `c.IsStandingStructure`이고 `c.Hp < c.MaxHp * _gm.Database.Balance.SmartRepairThreshold`:
      - `_gm.Repair.TryManualRepair(x, y)` 성공 시 `return`.
      - 모래가 부족해 실패하면 아래 모래 퍼기로 넘어가(클릭이 헛돌지 않게) 모래를 캔다.
   2. `c.IsStandingStructure`이고 체력이 충분함:
      - `c.StructureId == "mound" && c.IsCoreCastle && _gm.Build.IsBuildingUnlocked(_gm.Database.GetBuilding("tower"))`이면 대상 `upgradeId = "tower"`.
      - 아니면 `var def = _gm.Database.GetBuilding(c.StructureId);`가 `def != null && def.IsStackable`이면 `upgradeId = c.StructureId`.
      - `upgradeId`가 있고 `_gm.Build.CanPlace(upgradeId, x, y, out var cost, out _)`이고 `_gm.Wallet.CanAfford(cost.Sand, cost.Water, cost.Shells)`이면 `_gm.Build.TryBuild(upgradeId, x, y, true)` 후 `return`.
      - 못 올리면(자원 부족·최대 층·비적층) `OnBuildRejected`를 띄우지 말고 조용히 `_gm.Harvester.HarvestSand(x, y)`로 넘어간다.
   3. `!c.IsStandingStructure && _gm.State.IsWaterUnlocked && _gm.Grid.IsWaterSourceCell(x, y)`이면 `_gm.Harvester.HarvestWater(x, y)` 후 `return`.
   4. 그 외 빈 칸 또는 도랑:
      - `_gm.Harvester.HarvestSand(x, y)` 호출.
      - 이어서 `int count = _gm.Harvester.RecordDigAndCheckTrench(x, y, bal.DigsPerTrenchLevel);`
      - `count >= bal.DigsPerTrenchLevel`이고 `_gm.Build.CanPlace("trench", x, y, out _, out _)`이면 `_gm.Harvester.ClearDigCount(idx); _gm.Build.TryBuild("trench", x, y, false);` (`allowToolBonus = false`로 해서 실수로 옆 칸까지 파이지 않게).
6. `GameFeedbackCoordinator.HandleBuilt`에서 도랑이 생성될 때 기존 플로팅 텍스트(`"도랑 +8"`)가 이미 뜨는지 확인한다. 그대로 두면 되고, 카운트가 1~3일 때는 플로팅 텍스트를 중복으로 띄우지 않는다.
7. 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md) 참고).
8. 테스트 추가 ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
   - `TrenchCanBeFilledByStandingStructure`: 도랑 칸에 `wall` 배치 `CanPlace == true`, `TryBuild` 성공 후 `StructureId == "wall"`, `WaterDepthCm == 0f`.
   - `RepeatedDiggingTurnsCellIntoTrench`: `RecordDigAndCheckTrench`를 3번 호출하면 `< 4`, 4번째에 `== 4`. 물가 칸(`y == 0`)이나 구조물 칸에서는 `0` 반환.

## 하지 말 것

- `GridInput`의 반복 타이머(`0.22f`, `0.16f`)를 바꾸지 않는다 (T10에서 필요하면 조정).
- 비적층 건물(`wall`, `sandbag`)을 `dig` 클릭으로 강제로 철거/교체하지 않는다.
- `OnBuildRejected` 빨간 경고를 `dig` 자동 증축 실패 때 띄우지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 빈 활성 칸을 마우스로 4번(또는 홀드 유지) 퍼면 도랑으로 파이고 모래 환급이 뜬다
- [ ] 도랑 위에 성벽을 드래그로 그으면 메워지며 성벽이 세워진다
- [ ] 손상된 구조물을 `dig` 도구로 클릭하면 수리되고, 모래가 없으면 모래가 캐진다
- [ ] 멀쩡한 성탑/방파제를 `dig` 도구로 클릭하면 자원이 있을 때 한 층 올라간다
- [ ] 물가(row 0)를 4번 퍼도 도랑이 되지 않는다

## 커밋

`[T02] 퍼면 도랑과 스마트 클릭`
