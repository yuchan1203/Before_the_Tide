# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

「밀물 전에(Before the Tide)」: 사촌동생의 모래성을 파도에서 지키는 인크리멘탈 게임. 모래로 일꾼을 늘려 벽의 힘(높이 x 단단함)으로 파도의 힘과 겨룬다. Unity 6000.3.22f1, URP, 대상은 Windows와 WebGL2. 프로젝트 코드는 `Assets/01.Script/`에만 있다.

## 명령

에디터가 열려 있을 때(`unity status`로 확인). Unity CLI가 `com.unity.pipeline`으로 실행 중인 에디터에 붙는다.

```powershell
unity recompile .                                              # 컴파일 + 오류 출력
unity command test run --mode editor                           # EditMode 테스트 전체
unity command test run --mode editor --filter TappingSaves     # 테스트 하나 (이름 부분 일치)
unity command console get --level error                        # 콘솔 오류
unity command editor invoke_menu --path "BeforeTheTide/Rebuild All Assets & Scenes"
```

에디터가 닫혀 있으면 `unity test . --mode EditMode --filter <이름>`으로 배치 실행한다. 결과 파일 `test-results.xml`은 `.gitignore`에 없으므로 커밋하지 않는다.

테스트는 EditMode뿐이고 모두 `Tests/Editor/TideDefenseTests.cs`에 있다. `PlaytestBot`이 실제 규칙으로 10스테이지를 완주하는 밸런스 검사도 들어 있으므로 수치를 바꾸면 반드시 돌린다. 게임 안에서는 F1 패널의 「자동 플레이」가 같은 봇을 쓴다. 웹 빌드는 메뉴 `BeforeTheTide/Build Web`(`Editor/WebBuilder.cs`)이 설정까지 맞춰 `Builds/Web`에 만든다(2~4분, 결과는 `Builds/web_result.txt`). `python Tools/serve_web.py`로 띄워 `http://localhost:8123`에서 확인한다.
- 빌드는 `Assets/ThirdParty/Settings/`와 `GraphicsSettings.asset`을 자동으로 바꾼다. 커밋하지 말고 되돌린다.
- 빌드는 코드에 이름이 없는 엔진 클래스를 잘라 낸다(High stripping). `CreatePrimitive`의 충돌체가 그 예다.
- 앱 내장 브라우저는 빈 WebGL 캔버스도 약 30fps로 제한한다. 프레임 수는 일반 브라우저에서 잰다.
- 페이지 모양은 `Assets/WebGLTemplates/Beach`, 웹 화질은 `Visuals/WebQuality.cs`에서 고친다.

## 에셋과 씬은 코드가 생성한다

메뉴 `Rebuild All Assets & Scenes`(`ProjectBuilder.BuildAll`)는 다음을 코드 값으로 **덮어쓴다**. 에셋이나 씬을 에디터에서 직접 고치면 다음 재생성 때 사라진다.

| 결과물 | 고칠 곳 |
| --- | --- |
| `03.Data/BalanceConfig.asset` | `Data/Models/DesignModels.cs`의 `BalanceData` 필드 기본값 |
| `03.Data/`의 Workers, Upgrades, Tides | `Data/Models/DefaultDesign.cs`의 표 (폴더를 비우고 다시 만든다) |
| 머티리얼, 프리팹, `VisualAssetCatalog.asset` | `Editor/AssetPrefabBaker.cs` |
| 두 씬의 오브젝트와 참조 연결 | `Editor/SceneBuilder.cs` |

- `GameManager`에 씬 참조 필드를 추가하면 `SceneBuilder.BuildGameScene`에서도 연결해야 한다.
- 수치를 바꾸면 코드 기본값과 `.asset`이 함께 맞아야 한다. 게임은 `.asset`을 읽고, 테스트는 `GameDesignDatabase.CreateDefault()`를 쓴다.
- UI 아이콘은 `Tools/generate_*.py`(SVG를 Edge 헤드리스로 PNG 렌더링)로 `04.Image/Icons`에 만든 뒤 메뉴 `Import & Bind UI Icons`로 카탈로그에 묶는다. `BuildAll`에는 포함되지 않는다.

## 구조

**씬 흐름**: `TitleScene` → `GameScene`. 강화(스킬 트리)는 씬이 아니라 게임 위에 여는 화면이고, 여는 동안 게임이 멈춘다. 씬 사이의 상태는 static `SessionContext`로 넘기며 `GameManager.Save()`가 `InitialSaveData`까지 갱신한다.

**규칙**: UnityEngine에 기대지 않는 순수 C#이라 에디터 없이도 시뮬레이션할 수 있다. 이 성질을 유지한다.
- `GameState`: 저장되는 모든 것(스테이지, 모래, 벽 높이, 일꾼 수, 강화 레벨)
- `SandEconomy`: 고용, 강화, 초당 수치. 수치는 무언가를 살 때만 다시 계산한다
- `TideDefense`: `Calm → Warning → Surge → (Breach) → Calm`, 마지막 파도를 막으면 `Cleared`. 시간은 `Tick`에서만 흐른다
- `GameBalanceFormulas`: 공식. 데이터는 `ScriptableObject → ToRuntimeData() → GameDesignDatabase`로 읽는다

**조립**: `GameManager`가 씬 참조를 쥐고 규칙을 만들어 뷰에 주입한다. 뷰는 규칙을 읽기만 하고, UI의 상태 변경은 `GameManager`, `SandEconomy`, `TideDefense`의 메서드를 거친다. 소리, 입자, 흔들림, 문구는 모두 `GameFeedback`이 규칙 이벤트에 연결한다(규칙 안에 연출을 넣지 않는다). `Time.timeScale`은 `GameTimeController`에서만 바꾼다.

**월드**: `BeachGrid`는 비탈과 활성 구역, 성과 벽의 위치만 안다. 두 스테이지마다 단계(tier)가 하나 올라 해변, 카메라, 성, 일꾼이 함께 바뀐다. `WaterMeshRenderer`(바다와 파도), `CastleDefenseView`(성과 벽), `WorkerCrowdView`(일꾼)가 `TideDefense`를 보고 매 프레임 자세를 잡는다. 단계별 크기는 `BalanceData`의 `...ByTier`, `...ByStage` 배열이다.

**UI**: 프리팹 없이 `UiBuilderHelper`로 런타임에 uGUI를 만든다(기준 해상도 1280×720). UI는 이벤트를 구독해 표시하고, 상태 변경은 `GameManager`나 시스템 메서드를 거친다. 색·글자 크기·시간은 `UiTheme`, 모양은 `UiShapes`, 움직임은 `UiMotion`에서만 가져온다. 글꼴(`주아`)은 정적 아틀라스라 이모지나 `·` 같은 글자는 표시되지 않는다.

**저장**: 로컬 `PlayerPrefs`(`save_v3`) JSON과 Base64 내보내기. Supabase 구현체(`Services/SupabaseServices.cs`)는 있지만 `SupabaseConfig.asset`에서 꺼져 있다.

## 제약

- 웹 대응: 스레드, `Task.Run`, 컴퓨트 셰이더를 쓰지 않는다. 비동기는 `Awaitable`. 매 프레임 할당 금지(버퍼는 미리 할당), 칸마다 GameObject를 만들지 않는다.
- WebGL은 Mobile 품질(Forward 렌더러), Windows는 PC 품질(Forward+ 렌더러)을 쓴다. 웹에서 Forward+는 멈춤 보고가 있어 쓰지 않는다. 깊이·불투명 텍스처에 의존하는 효과도 금지.
- 입력은 New Input System(`Mouse.current`, `Keyboard.current`)만 쓴다.
- `Assets/ThirdParty/` 원본은 수정하지 않는다. 필요한 것만 `02.Prefab`, `04.Image` 등으로 복사해 쓴다. 라이선스 때문에 저장소는 비공개로 유지한다.
- 밸런스 수치는 코드에 직접 쓰지 않고 데이터(`BalanceData`, 정의 에셋)에 둔다.
- 화면 문구는 한국어다.

## 문서

화면, UI, 연출을 만들거나 고칠 때는 먼저 `Docs/09_Design_And_Feel_Rules.md`를 읽고 따른다(04보다 우선).

`Docs/README.md`가 목차다. 게임 규칙은 `Docs/10_Cousin_Castle_Design.md`가 최우선이다. 01, 02, 03, 08과 `Docs/rework/`는 2026-12-22 이전 게임(칸마다 짓고 물길을 돌리던 방식)의 기록이므로 규칙의 근거로 쓰지 않는다.
