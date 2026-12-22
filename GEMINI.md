# Before the Tide (밀물 전에) — 에이전트 작업 규칙

> 엔진: Unity `6000.3.22f1` (URP, New Input System, WebGL2 타겟)
> 저장소 루트: `C:\Unity\Before_the_Tide`
> 현재 목표: 재미 개편([Docs/08_Fun_Rework_Plan.md](Docs/08_Fun_Rework_Plan.md)) — 작업 카드 `T01`~`T10` 순차 구현

## 1. 작업 시작 전 읽는 순서

매 작업마다 **아래 3개 + 해당 작업 카드 1개만** 읽고 시작한다. 문맥을 낭비하지 않는다.

1. 이 파일 (`GEMINI.md`)
2. [Docs/08_Fun_Rework_Plan.md](Docs/08_Fun_Rework_Plan.md) (설계 기준. `01`/`02` 문서와 충돌하면 **08이 우선**)
3. [Docs/rework/PROGRESS.md](Docs/rework/PROGRESS.md) (진행 상태 확인)
4. 지시받은 작업 카드 1개 (예: [Docs/rework/T01_StarterKit.md](Docs/rework/T01_StarterKit.md))

## 2. 절대 지키기 (코드·에셋 규칙)

- **`Assets/ThirdParty/` 원본 수정 금지.** 수정이 필요하면 프로젝트 폴더(`Assets/02.Prefab`, `Assets/04.Image` 등)로 복사해서 쓴다.
- **수치는 데이터에만 둔다.**
  - 전역 밸런스 값: `Assets/01.Script/Data/Models/DesignModels.cs`의 `BalanceData`
  - 건물·도구·일꾼·스킬 노드 정의: `Assets/01.Script/Editor/DesignDatabaseBuilder.cs`
  - 위 코드를 수정했으면 **반드시 데이터 에셋(`Assets/03.Data/`)을 다시 생성**한다 (아래 3절).
- **WebGL2 제약**: 스레드, `Task.Run`, 컴퓨트 셰이더 금지. `Update`/`LateUpdate`/`FloodSolver`/메시 재빌드 등 핫 루프에서 `new List`/`new[]`/LINQ 등 힙 할당 금지 (사전 할당 배열 재사용).
- **입력은 New Input System만 사용** (`Mouse.current`, `Keyboard.current`).
- **한국어 TMP 정적 폰트 제약** (`주아.asset` + `생존자.asset`):
  - UI 문자열에 **이모지 금지**.
  - **가운뎃점(`·`, U+00B7) 금지**.
  - 유니코드 화살표(`→`) 대신 ASCII `->` 사용. 구분자는 `|`, `-`, `/`, 공백 사용.
- **파일 인코딩**: UTF-8 (BOM 없음), 줄바꿈 `LF`.
- **무관한 기존 변경사항 건드리지 않기**: 작업 전 `git status`로 이미 수정된 파일(예: `StructureViewManager.cs` 등)을 확인하고 되돌리지 않는다.
- **카드 범위 지키기**: 지시받은 카드 1개만 구현한다. 리팩토링·새 에셋·다른 카드 선구현 금지.

## 3. Unity CLI / Pipeline 명령 (저장소 루트에서 실행)

에디터가 열려 있을 때 `unity` CLI로 컴파일·데이터 재생성·테스트를 실행한다. (`--project-path C:\Unity\Before_the_Tide`를 붙이거나 프로젝트 루트에서 실행.)

```powershell
# 0. 에디터 연결 확인
unity status --until-ready
unity command editor status

# 1. C# 재컴파일 후 완료 대기
unity command script recompile
unity command script recompile_status   # "completed" 또는 "up_to_date"까지 확인

# 2. 데이터 에셋만 다시 생성 (BalanceData / DesignDatabaseBuilder 수정 시 권장)
unity command script eval "BeforeTheTide.Editor.DesignDatabaseBuilder.Build(); UnityEditor.AssetDatabase.SaveAssets(); return \"OK\";"

# 2-대안. 씬과 프리팹까지 전체 재생성 (에디터 메뉴 BeforeTheTide/Rebuild All Assets & Scenes)
unity command script eval "return BeforeTheTide.Editor.ProjectBuilder.BuildAll();"

# 3. EditMode 테스트 전체 실행 (FloodSolverTests 등)
unity command test run --mode editor

# 4. 특정 테스트만 빠르게 실행
unity command test run --mode editor --filter FloodSolverTests.StarterKitUnlocksCoreActions

# 5. 콘솔 오류 확인 (groundTruth.consoleErrors == 0, compilationFailed == false)
unity command console status
unity command console get --level error
```

> 주의:
> - 재컴파일 직후 도메인 리로드 중 잠깐 연결 오류가 나는 것은 정상이다. `recompile_status`를 다시 확인한다.
> - `script recompile_status`에서 `failed=true`이면 이전 어셈블리로 테스트가 돌아가므로, **컴파일 오류부터 고친 뒤** 테스트를 실행한다.
> - `editor status`가 `blocked_by_dialog`이거나 타임아웃이면 에디터에 모달 창이 떠 있는 것이니 재시도하지 말고 사용자에게 닫아 달라고 알린다.
> - PowerShell 5.1 환경이므로 `&&` / `||` 대신 `;`를 쓴다.

## 4. 카드 1개 작업 절차

1. 지시받은 카드의 **"할 일"과 "하지 말 것"**을 확인하고 필요한 `.cs` 파일만 읽는다.
2. 카드 범위 안의 코드만 수정한다 (테스트 추가/수정 포함).
3. `BalanceData` 또는 `DesignDatabaseBuilder.cs`를 바꿨으면 `DesignDatabaseBuilder.Build()`로 `Assets/03.Data/`를 갱신한다.
4. `script recompile` -> `recompile_status` -> `test run --mode editor` -> `console status` 순서로 검증한다.
   - 기존 테스트 실패 시: 카드에 명시된 변경(예: T05의 체크포인트 테스트)이 아니면 회귀 버그다. 원인을 찾아 수정한다.
5. [Docs/rework/PROGRESS.md](Docs/rework/PROGRESS.md)에서 해당 카드 상태를 `[x] 완료`(또는 막혔으면 `[!] 막힘`)로 바꾸고 한 줄 메모를 남긴다.
6. 사용자에게 짧게 보고한다:
   - 변경한 파일 목록
   - 실행한 명령과 결과(테스트 통과 수, 콘솔 오류 수)
   - 카드의 "완료 기준" 중 직접 플레이로 확인해야 할 항목 체크 요청
   - **플레이 점검 A / B / C 직후에는 다음 카드로 혼자 넘어가지 말고 사용자 피드백을 기다린다.**

## 5. 커밋 규칙

- 사용자가 커밋을 요청했을 때만 커밋한다.
- 형식: 각 카드 하단에 적힌 메시지 (예: `[T01] 기본 키트와 시작 자원`).
- 커밋 전 `git status`로 무관한 파일이나 임시 파일이 섞이지 않았는지 확인한다.

## 6. 주요 폴더 지도

| 경로 | 역할 |
| --- | --- |
| `Assets/01.Script/Core/` | `GameManager`, `GameState`/`RunState`, `RunSetupService`, `ToolInputRouter`, `GameFeedbackCoordinator`, `GameSaveCoordinator`, `SaveData` |
| `Assets/01.Script/Data/Models/` | `DesignModels.cs` (`BalanceData`, `BuildingData` 등), `GameDesignDatabase.cs` |
| `Assets/01.Script/Build/` | `BuildSystem`, `RepairSystem` |
| `Assets/01.Script/Economy/` | `ClickHarvester`, `Wallet`, `HelperSystem`, `AppealSystem`, `ShellDrops`, `FeverSystem`, `ActiveSkillSystem` |
| `Assets/01.Script/Grid/` | `BeachGrid`, `Cell`, `GridInput`, `TerrainMeshBuilder`, `CameraRig` |
| `Assets/01.Script/Water/` | `TideClock`, `WaveDirector`, `FloodSolver`, `DamageSystem`, `WaterDrainageSystem`, `WaterMeshRenderer` |
| `Assets/01.Script/Prestige/` | `SettlementSystem`, `UpgradeShopSystem` (`PrestigeSystems.cs`) |
| `Assets/01.Script/UI/` | `GameUiController`, `GameModalsController`, `SkillTreeController`, `RightDrawerController`, `DebugPanelController`, `UiBuilderHelper` |
| `Assets/01.Script/Visuals/` | `StructureViewManager`, `AgentVisualManager`, `PlacementPreview`, `VfxManager`, `CoastalEnvironmentManager`, `SkyAndLightingController` |
| `Assets/01.Script/Audio/` | `AudioManager` |
| `Assets/01.Script/Editor/` | `ProjectBuilder`, `DesignDatabaseBuilder`, `SceneBuilder`, `AssetPrefabBaker` |
| `Assets/01.Script/Tests/Editor/` | `FloodSolverTests.cs` (EditMode 단위 테스트) |
| `Assets/03.Data/` | 자동 생성되는 ScriptableObject 에셋 (`BalanceConfig.asset`, `DesignDatabase.asset` 등) |
| `Docs/08_Fun_Rework_Plan.md` | 재미 개편 마스터 설계 (D1~D13, T01~T10) |
| `Docs/rework/` | `PROGRESS.md` + 작업 카드 `T01`~`T10` |
