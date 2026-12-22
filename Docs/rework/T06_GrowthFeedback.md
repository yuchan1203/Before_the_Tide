# T06 성장 요약과 썰물 전환 연출

- 단계: B · 선행: T05 · 규모: S · 결정: 선택지 3 마감 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

스테이지를 넘길 때마다 "내 성이 확실히 커졌다"는 걸 숫자와 연출로 실감한다. 정산창에 구조물·일꾼·구경꾼의 변화량이 뜨고, 다음 스테이지가 시작되면 썰물이 빠지며 살아남은 구조물이 반짝이며 회복한다.

## 현재 코드 (사실)

- `SettlementSummary` ([PrestigeSystems.cs](../../Assets/01.Script/Prestige/PrestigeSystems.cs)): `SurvivingCount`, `TotalBuiltCount`, `SeaGlassEarned` 등은 있으나 스테이지 **시작 시점 대비 변화량**은 없다.
- `AppealSystem` ([AppealSystem.cs](../../Assets/01.Script/Economy/AppealSystem.cs)): `SurvivingStructureCount`, `SpectatorCount` 보유.
- `HelperSystem` ([HelperSystem.cs](../../Assets/01.Script/Economy/HelperSystem.cs)): 개별 `GetCount(id)`만 있으며 전체 일꾼 합계 메서드는 없다.
- `RunState` ([GameState.cs](../../Assets/01.Script/Core/GameState.cs)): 시작 시점 스냅샷 필드가 아직 없다.
- `WaveDirector` ([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)): 마지막 파도 직후 `_flattening`이 `2.2f`초 동안 돌아간다 (`Wetness -> 1f`, `DisplayWaterDepthCm -> 0f`). 구조물은 그대로 둔다.
- `GameModalsController.OpenSettlement` ([GameModalsController.cs](../../Assets/01.Script/UI/GameModalsController.cs)): 승리 정산 텍스트는 `막아낸 파도`, `생존 구조물`, `맵 확장` 3줄.

## 할 일

1. `HelperSystem`([HelperSystem.cs](../../Assets/01.Script/Economy/HelperSystem.cs))에 합계 메서드 추가:
   ```csharp
   public int GetTotalCount()
   {
       int total = 0;
       foreach (var kv in _counts) total += kv.Value;
       return total;
   }
   ```
2. `RunState`([GameState.cs](../../Assets/01.Script/Core/GameState.cs))에 스테이지 시작 스냅샷 필드 3개 추가:
   ```csharp
   public int StageStartStructures { get; set; }
   public int StageStartHelpers { get; set; }
   public int StageStartSpectators { get; set; }
   ```
   - `RunSetupService.PrepareAndStartNewRun()`과 `ContinueToNextStage()`의 맨 끝(`AppealSystem.Recalculate()` 이후)에서 세 값을 기록한다:
     - `StageStartStructures = _gm.AppealSystem.SurvivingStructureCount;`
     - `StageStartHelpers = _gm.HelperSystem.GetTotalCount();`
     - `StageStartSpectators = _gm.AppealSystem.SpectatorCount;`
3. `SettlementSummary`([PrestigeSystems.cs](../../Assets/01.Script/Prestige/PrestigeSystems.cs))에 필드 추가:
   - `public int StartStructures;`
   - `public int StartHelpers;`
   - `public int EndHelpers;`
   - `public int StartSpectators;`
   - `public int EndSpectators;`
   - `SettlementSystem.ComputeAndGrant`: 생성자에 `HelperSystem`을 추가하거나 `Func<int> getTotalHelpers` 콜백을 추가(권장: 기본값 `= null` 옵셔널 파라미터로 두면 기존 EditMode 테스트 `CoreCastleCollapse...` 호출부가 깨지지 않는다!).
   - `GameManager.InitializeSystems()`에서 `new SettlementSystem(..., () => HelperSystem.GetTotalCount())` 전달.
4. `GameModalsController.OpenSettlement`([GameModalsController.cs](../../Assets/01.Script/UI/GameModalsController.cs)):
   - 승리 시 변화량 줄을 추가한다 (양수면 `+N`, 0이면 변화 표시 생략 또는 `(유지)`):
     ```csharp
     static string Delta(int start, int end)
     {
         int d = end - start;
         string sign = d > 0 ? $" (+{d})" : (d < 0 ? $" ({d})" : "");
         return $"{start} -> {end}{sign}";
     }
     ```
     - 예:
       ```
       막아낸 파도: 3 / 3
       구조물: 1 -> 5 (+4) | 일꾼: 0 -> 2 (+2) | 구경꾼: 2 -> 9 (+7)
       ```
     - `->` (ASCII 화살표) 사용! 특수 화살표 유니코드/이모지/`·`가 `주아.asset`에 없을 수 있으니 피한다.
5. **썰물 회복 연출**: `RunSetupService.ContinueToNextStage()`에서 회복된 칸(`cell.Hp`가 실제로 오른 칸)에 대해:
   - 최대 10칸까지만 `_gm.VfxManager?.PlaySparkle(_gm.Grid.CellToWorldTop(cell.X, cell.Y), 6);` (성능과 과도한 이펙트 방지).
   - `healedCount > 0`이면 `_gm.AudioManager?.PlayWater();` 1회.
   - 썰물 전환 `_flattening` 시간(`WaveDirector.cs`의 `2.2f`)이 지루하게 길면 `1.4f`로 단축한다 (`_flattenTimer = 1.4f` 및 `t` 분모 `1.4f` 일치시킬 것!).
6. 정산창에 "성장의 느낌"을 해치지 않는 선에서 레이아웃이 넘치지 않는지 확인한다 (`Card` 높이 `-195..195` 안에 줄바꿈 4줄이 들어가는지 확인하고 필요하면 `-215..215` 정도로 소폭 확장).

## 하지 말 것

- `SettlementSystem` 생성자의 기존 6개 인자 시그니처를 깨지 않는다 (`Func<int> getTotalHelpers = null`로 추가).
- 정산 텍스트에 `·`, 이모지, 유니코드 화살표(`→`)를 쓰지 않는다 (폰트 글리프 누락 방지, ASCII `->` 사용).

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 승리 정산창에 구조물·일꾼·구경꾼의 `시작 -> 종료 (+증가)` 수치가 잘리지 않고 표시된다
- [ ] 다음 스테이지로 이어질 때 다쳤던 구조물이 반짝이며 회복되고 썰물 토스트가 뜬다
- [ ] 마지막 파도 뒤 정산창까지 기다리는 시간이 1.4초 이내로 경쾌하다

## 커밋

`[T06] 성장 요약과 썰물 연출`
