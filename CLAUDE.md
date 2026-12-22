# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

「밀물 전에(Before the Tide)」: 파도에 버티는 모래성을 쌓는 인크리멘탈 + 물길 디펜스 게임. Unity 6000.3.22f1, URP, 대상은 Windows와 WebGL2. 프로젝트 코드는 `Assets/01.Script/`에만 있다.

## 명령

에디터가 열려 있을 때(`unity status`로 확인). Unity CLI가 `com.unity.pipeline`으로 실행 중인 에디터에 붙는다.

```powershell
unity recompile .                                              # 컴파일 + 오류 출력
unity command test run --mode editor                           # EditMode 테스트 전체
unity command test run --mode editor --filter TrenchAbsorbs    # 테스트 하나 (이름 부분 일치)
unity command console get --level error                        # 콘솔 오류
unity command editor invoke_menu --path "BeforeTheTide/Rebuild All Assets & Scenes"
```

에디터가 닫혀 있으면 `unity test . --mode EditMode --filter <이름>`으로 배치 실행한다. 결과 파일 `test-results.xml`은 `.gitignore`에 없으므로 커밋하지 않는다.

테스트는 EditMode뿐이고 모두 `Tests/Editor/FloodSolverTests.cs`에 있다(이름과 달리 물 계산 외에 정산, 강화, 스킬도 다룬다). 저장소에 Build Profile과 빌드 스크립트는 아직 없다. 웹 빌드 권장 설정은 `Docs/07_WebGL_Deploy_And_Schedule.md`에 있다.

## 에셋과 씬은 코드가 생성한다

메뉴 `Rebuild All Assets & Scenes`(`ProjectBuilder.BuildAll`)는 다음을 코드 값으로 **덮어쓴다**. 에셋이나 씬을 에디터에서 직접 고치면 다음 재생성 때 사라진다.

| 결과물 | 고칠 곳 |
| --- | --- |
| `03.Data/BalanceConfig.asset` | `Data/Models/DesignModels.cs`의 `BalanceData` 필드 기본값 |
| `03.Data/`의 Buildings, Tools, Helpers, Upgrades, Tides, 팁 | `Editor/DesignDatabaseBuilder.cs` (Upgrades와 Tides는 폴더를 비우고 다시 만든다) |
| 머티리얼, 프리팹, `VisualAssetCatalog.asset` | `Editor/AssetPrefabBaker.cs` |
| 세 씬의 오브젝트와 참조 연결 | `Editor/SceneBuilder.cs` |

- `GameManager`에 씬 참조 필드를 추가하면 `SceneBuilder.BuildGameScene`에서도 연결해야 한다.
- 수치를 바꾸면 코드 기본값과 `.asset`이 함께 맞아야 한다. 게임은 `.asset`을 읽고, 테스트는 `new BalanceData()`를 쓴다.
- UI 아이콘은 `Tools/generate_*.py`(SVG를 Edge 헤드리스로 PNG 렌더링)로 `04.Image/Icons`에 만든 뒤 메뉴 `Import & Bind UI Icons`로 카탈로그에 묶는다. `BuildAll`에는 포함되지 않는다.

## 구조

**씬 흐름**: `TitleScene` → `SkillTreeScene` ↔ `GameScene`. 씬 사이의 상태는 static `SessionContext`(서비스, `Database`, `InitialSaveData`)로 넘긴다. 씬을 떠나기 전에 `SessionContext.InitialSaveData`를 갱신하지 않으면 진행이 되돌아간다.

**조립**: `GameManager`가 모든 참조를 쥐고, `GameBootstrapper`가 시스템을 만들고 연결한다. 시스템 대부분은 생성자로 의존성을 받는 순수 C# 클래스이고, 씬에 있는 것(`TideClock`, `WaveDirector`, 뷰 등)만 `Initialize(...)`를 받는 MonoBehaviour다. 코드에서 `GameManager.Instance`로 접근하지 않고 주입한다. `GameManager`에서 분리된 역할:
- `RunSetupService`: 판 시작과 초기화
- `ToolInputRouter`: 도구 선택, `GridInput` 이벤트를 건설·채집·수리로 분배
- `GameFeedbackCoordinator`: 시스템 이벤트를 소리·VFX·흔들림·팁으로 연결 (연출은 시스템 안에 넣지 않는다)
- `RunRewardEvaluator`, `GameSaveCoordinator`, `GameTimeController`(판 중의 `Time.timeScale`은 여기서만 바꾼다)

**상태 구분**: `GameState`는 저장되는 영구 진행(스테이지, 바다유리, 강화 레벨), `RunState`는 한 판의 상태다. 기능 해금은 별도 플래그 없이 강화 ID로 판정한다(`GameState.HasAction("unlock_...")`). 새 세이브의 기본 해금은 `BalanceData.StarterUpgradeIds`다.

**데이터**: ScriptableObject는 저장 형식일 뿐이다. `DesignDatabaseSO.ToRuntimeData()`로 만든 `GameDesignDatabase`를 게임 코드가 읽는다. 공식은 `GameBalanceFormulas`에 순수 함수로 둔다.

**격자**: `BeachGrid.Cells`는 40×24 구조체 배열이고 해변 단계에 따라 활성 구역만 넓어진다. `y = 0`이 물가다. 칸을 고칠 때는 `ref Cell`로 직접 쓰고 반드시 `NotifyCellChanged(idx)`를 부른다. 구조물 뷰, 감탄 계산, 파도 재계산이 모두 이 이벤트에 의존한다. 물 깊이나 젖음처럼 겉모습만 바뀌면 `IsTerrainDirty = true`만 켠다.

**파도**: `TideClock`이 예고를 시작하면 `WaveDirector`가 `Preview → Surge → Idle`로 진행한다. `FloodSolver`(우선순위 큐 홍수 채우기)는 `Cell.EffectiveHeightCm`만 보고, 파도는 높이(방파제) 또는 양(도랑)으로 막힌다. 차오르는 동안 칸이 바뀌면 다시 풀어 새 벽을 반영하고 피해도 나눠 넣는다. 결과를 격자에 반영하는 일은 `WaveFloodApplier`, 피해는 `DamageSystem`이 맡는다.

**건물 추가**: 수치와 해금 노드(`DesignDatabaseBuilder`) 외에 `StructureViewManager`, `StructureVisualFactory`, `SkillTreeNodeView` 등이 건물 ID 문자열로 분기하므로 ID를 검색해 함께 고친다.

**UI**: 프리팹 없이 `UiBuilderHelper`로 런타임에 uGUI를 만든다(기준 해상도 1280×720). UI는 이벤트를 구독해 표시하고, 상태 변경은 `GameManager`나 시스템 메서드를 거친다. 색·글자 크기·시간은 `UiTheme`, 모양은 `UiShapes`, 움직임은 `UiMotion`에서만 가져온다. 글꼴(`주아`)은 정적 아틀라스라 이모지나 `·` 같은 글자는 표시되지 않는다.

**저장**: 로컬 `PlayerPrefs`(`save_v1`) JSON과 Base64 내보내기. Supabase 구현체(`Services/SupabaseServices.cs`)는 있지만 `SupabaseConfig.asset`에서 꺼져 있다.

## 제약

- 웹 대응: 스레드, `Task.Run`, 컴퓨트 셰이더를 쓰지 않는다. 비동기는 `Awaitable`. 매 프레임 할당 금지(버퍼는 미리 할당), 칸마다 GameObject를 만들지 않는다.
- WebGL은 Mobile 품질(Forward 렌더러), Windows는 PC 품질(Forward+ 렌더러)을 쓴다. 웹에서 Forward+는 멈춤 보고가 있어 쓰지 않는다. 깊이·불투명 텍스처에 의존하는 효과도 금지.
- 입력은 New Input System(`Mouse.current`, `Keyboard.current`)만 쓴다.
- `Assets/ThirdParty/` 원본은 수정하지 않는다. 필요한 것만 `02.Prefab`, `04.Image` 등으로 복사해 쓴다. 라이선스 때문에 저장소는 비공개로 유지한다.
- 밸런스 수치는 코드에 직접 쓰지 않고 데이터(`BalanceData`, 정의 에셋)에 둔다.
- 화면 문구는 한국어다.

## 문서

화면, UI, 연출을 만들거나 고칠 때는 먼저 `Docs/09_Design_And_Feel_Rules.md`를 읽고 따른다(04보다 우선).

`Docs/README.md`가 목차다. 충돌하면 `08_Fun_Rework_Plan.md`가 01·02보다 우선하고, 작업 카드와 진행 상황은 `Docs/rework/`에 있다. 다만 다음은 문서와 현재 코드가 다르다. 관련 작업을 할 때는 어느 쪽이 맞는지 사용자에게 확인한다.

- 스테이지는 50개가 아니라 10개(`BalanceData.MaxStage`), 2스테이지마다 해변이 한 단계 넓어진다. `GameState`에는 10과 이 간격이 상수로도 박혀 있어 `MaxStage`를 바꾸면 함께 고쳐야 한다.
- 이겨도 다음 스테이지는 빈 해변에서 시작한다. 해변을 유지하는 `ContinueExpeditionNextStage`는 구현돼 있지만 호출하는 곳이 없다.
- 지면 체크포인트로 돌아가지 않고 같은 스테이지를 다시 한다. `CheckpointInterval`은 쓰이지 않는다.
