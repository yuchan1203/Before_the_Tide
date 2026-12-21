# 05. 아키텍처와 서버 연동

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
    Services/  인증·저장·기획데이터 인터페이스와 Local/Supabase 구현, SessionContext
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

게임 코드는 ScriptableObject가 아닌 **순수 C# 데이터 클래스**(`GameDesignDatabase`)만 읽는다. 로컬(SO)과 서버가 같은 클래스를 채운다.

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
- 웹 PlayerPrefs는 IndexedDB 최대 1MB. Safari는 iframe에서 IndexedDB 불가 → itch 페이지에 "Chrome·Edge·Firefox 권장" 표기.
- 탭이 백그라운드로 가면 밀물 시계를 멈춘다 (오프라인 진행 없음).

## 서버 연동 (잼 필수 3가지)

수업 스택인 **Supabase**를 UnityWebRequest REST로 직접 호출하는 것이 기본(HTTPS라 itch 웹 빌드에서 바로 가능, **RLS 필수**). FastAPI 경유는 강사가 자체 서버를 요구할 때만(공개 HTTPS + CORS 필요). 22일 아침에 강사님께 한 줄 확인.
Supabase 공식 C# 라이브러리는 웹 동작 미확인이라 쓰지 않는다.

### 테이블

| 테이블 | 열 | 접근(RLS) |
| --- | --- | --- |
| `buildings` | id, name, height, sand_cost, water_cost, cost_growth, hp, appeal, appeal_growth, max_level, unlock_tide | 누구나 읽기 |
| `tools` | id, kind(sand/water), power, shell_cost, effect | 읽기 |
| `helpers` | id, name, resource, per_sec, base_cost, growth, unlock_tide | 읽기 |
| `upgrades` | id, branch, name, desc, base_cost, growth, max_level, requires, effect_type, effect_value | 읽기 |
| `tides` | tide, wave_height, wave_volume, sky, music | 읽기 |
| `balance` | key, value | 읽기 |
| `player_saves` | user_id(uuid, PK, auth.users 참조), data(jsonb), version(int), updated_at | **본인 행만 읽기·쓰기** (`auth.uid() = user_id`) |

- 기획 표는 `02_Systems_And_Balance.md`의 표를 CSV로 만들어 Table Editor CSV 가져오기로 넣는다 → 이후 **빌드 없이 표만 고쳐서 밸런스 조정** 가능.
- `player_saves.data`에는 `SaveData` JSON을 그대로 넣는다.

### Unity 인터페이스

| 인터페이스 | 서버 구현 | 로컬 구현 | 역할 |
| --- | --- | --- | --- |
| `IAuthService` | `SupabaseAuthService` (`/auth/v1/signup`, `/auth/v1/token`) | `LocalAuthService` | 가입, 로그인, 토큰, 로그아웃, 게스트 |
| `IPlayerDataRepository` | `SupabasePlayerDataRepository` (`/rest/v1/player_saves`) | `LocalPlayerDataRepository` | 저장·불러오기 |
| `IDesignDataProvider` | `ServerDesignDataProvider` (`/rest/v1/*`) | `LocalDesignDataProvider` | 기획 표 읽기 |

요청마다 `apikey` 헤더 + 로그인 토큰. `SupabaseConfig.asset`에서 `UseSupabase=true`, `SupabaseUrl`, `AnonKey`를 채우면 서버 모드.
**현재 상태**: 로컬 구현이 기본으로 동작. 서버 구현은 골격(로그인·저장 REST, 기획 표는 `balance` 응답 확인 수준)이며 **기획 표 7개 전체를 읽어 `GameDesignDatabase`로 변환하는 부분은 미완성**. 잼 필수 조건이므로 1일차에 완성.

### 실행 흐름

1. 타이틀 "클릭해서 시작" → 로그인(가입/로그인/게스트)
2. 성공 → 기획 데이터 읽기(로딩) → 유저 데이터 읽기, 없으면 새 저장 → 게임 시작
3. 저장: 판 끝 정산, 바다유리 상점 구매, 판 중 60초마다, 창 닫을 때(가능하면). 같은 내용이면 보내지 않음
4. 로그아웃은 설정 화면

### 예외 처리

| 상황 | 처리 |
| --- | --- |
| 요청 10초 초과 | 2번 재시도(1초, 3초 뒤), 실패 시 "저장 대기 중" 표시 |
| 저장 실패 | PlayerPrefs에 먼저 써 두고 다음 저장 때 함께 전송 |
| 기획 데이터 실패 | 빌드에 포함된 로컬 기획 데이터로 시작, 안내 문구 |
| 토큰 만료 | refresh token으로 갱신 후 1회 재시도 *(미구현)* |
| 로그인 실패 | 이유별 문구 (비밀번호, 이메일 형식, 이미 있는 계정) |
| 이메일 인증 | 잼에서는 Supabase Auth의 이메일 확인을 끄면 바로 로그인 (직접 결정) |

### 포트폴리오용 기록

기술 목표는 "게임 서버 및 네트워크"가 적합. 저장소에 `DEVLOG.md`를 두고 하루 3줄(무엇을 왜 / 막힌 것과 해결 / AI에 맡긴 것과 검증 방법).
