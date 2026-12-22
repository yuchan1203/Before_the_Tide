# 05. 아키텍처와 저장 구조

## 기술 기준

- Unity **6000.3.22f1**, URP, **Forward** 렌더링 경로(Forward+는 웹 빌드 멈춤 보고가 있어 사용 안 함).
- 대상: Windows + Web(WebGL2). 플랫폼은 Build Profiles에 Web / Windows 두 개.
- 입력: New Input System (`activeInputHandler = 1`). 마우스+숫자키뿐이라 어느 쪽이든 무방하지만 레거시 `Input`은 사용 금지.
- 웹 제약: `System.Threading`, `Task.Run`, 컴퓨트 셰이더, 시스템 글꼴, 클릭 전 소리 재생, 매 프레임 임시 할당 모두 불가/금지.
  비동기는 Unity 6 `Awaitable` + `UnityWebRequest`.

## 폴더 구조 (현재 프로젝트)

```text
Assets/
  00.Scene/    TitleScene, GameScene
  01.Script/   (asmdef: BeforeTheTide.Runtime / .Editor / .Tests.Editor)
    Core/      GameManager, GameState(RunState), SaveData, NumberFormat
    Data/      Models(순수 C# 데이터), ScriptableObjects(정의 에셋)
    Grid/      Cell, BeachGrid, TerrainMeshBuilder, CameraRig, GridInput
    Water/     TideClock, FloodSolver, WaveDirector, DamageSystem, WaterMeshRenderer
    Build/     BuildSystem, RepairSystem
    Economy/   Wallet, ClickHarvester, AppealSystem, ShellDrops, HelperSystem
    Prestige/  SettlementSystem, UpgradeShopSystem
    Services/  저장·기획데이터 인터페이스와 로컬 구현 (SessionContext), 미사용 서버 구현체(Supabase)
    Visuals/   절차적 모델, 구조물/일꾼 뷰, 하늘·조명, 배치 미리보기
    Audio/     AudioManager
    UI/        TitleSceneController, GameUiController, UiBuilderHelper
    Editor/    ProjectBuilder (에셋·씬 자동 생성)  Tests/Editor/ (EditMode 테스트)
  02.Prefab/  03.Data/  04.Image/(Shaders, Materials)  05.Sound/
  ThirdParty/  외부 에셋 (원본 비수정)
Docs/          이 문서들
```

- 메뉴 `BeforeTheTide/Rebuild All Assets & Scenes` → 기획 수치 에셋(`Assets/03.Data`), 머티리얼, 두 씬을 다시 생성.
- 시스템 간 직접 호출을 피하고 `GameManager`가 참조를 쥔다. UI는 이벤트만 구독하고 게임 상태를 바꾸지 않는다. 매 프레임 `new` 금지.
- 칸마다 GameObject를 만들지 않고, 구조물이 있는 칸에만 오브젝트를 놓는다.

## 데이터

게임 코드는 ScriptableObject가 아닌 **순수 C# 데이터 클래스**(`GameDesignDatabase`)만 읽는다. 현재 버전은 로컬(SO)에서 데이터를 채운다.

| 데이터 | 주요 필드 |
| --- | --- |
| BuildingData | id, 이름, 높이/층, 모래·물·조개 비용과 증가율, 내구도/층, 감탄, 최대 층, 드래그 여부, 해금 |
| ToolData | id, 종류(모래/물), 파워, 조개 가격, 특수 효과 |
| HelperData | id, 생산 종류·양, 기본 가격, 증가율 1.15, 마일스톤 [10,25,50], 해금 판 |
| UpgradeData | id, 갈래, 설명, 기본가, 증가율, 최대 레벨, 선행, 효과 |
| TideData(12) | 판 번호, 새로 여는 것, 하늘/해 설정, 파도 덮어쓰기 |
| BalanceData | 격자·수위·파도·피해·정산 계수 전부 |

## 저장

```csharp
[Serializable] public class SaveData {
  public int version = 1;
  public int tideIndex;               // 다음에 할 판
  public double seaGlass;
  public string[] upgradeIds; public int[] upgradeLevels;
  public bool endingSeen; public float musicVolume, sfxVolume;
  public RunSnapshot run;             // 판 중간 저장 (P0에서는 null, 판 끝/상점에서만 저장)
}
```

- 로컬: `JsonUtility` → `PlayerPrefs` 키 `save_v1` → `PlayerPrefs.Save()` 직접 호출 (판 끝, 상점 구매, 60초마다).
- 내보내기: 같은 JSON을 Base64로 복사. 불러오기는 클립보드 읽기(웹에서 막히면 PC 전용).
- 버전이 다르면 판 스냅샷은 버리고 바다유리·강화만 살린다.
- 웹 PlayerPrefs는 IndexedDB 최대 1MB. Safari iframe 환경에서는 IndexedDB가 제한되므로 Chrome·Edge·Firefox를 권장한다.
- 탭이 백그라운드로 가면 밀물 시계를 멈춘다 (오프라인 진행 없음).

## 저장 및 실행 흐름 (로컬 전용)

- 기획 데이터와 플레이어 세이브는 로컬 `ScriptableObject` 및 `PlayerPrefs`(IndexedDB)만 사용한다.
- 백업·기기 이동은 Base64 세이브 코드 내보내기/불러오기를 사용한다.
- 타이틀 `"클릭해서 시작"` 클릭 시 곧바로 로컬 세션으로 `GameScene`에 진입한다.
- 저장 시점: 판 끝 정산, 영구 강화 구매, 판 중 60초마다.
