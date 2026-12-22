# 밀물 전에 (Before the Tide) — 기획 문서 모음

> 사촌동생이 쌓은 모래성을 파도에서 지키는 인크리멘탈 게임. **지금 규칙은 [10_Cousin_Castle_Design.md](10_Cousin_Castle_Design.md)에 있다.** 01, 02, 03, 08과 rework/는 2026-12-22 이전 게임의 기록이다.
> 원본: `모래성 인크리멘탈 게임 상세 기획서.md` (2026-12-21, @황유찬). 개발에 필요한 부분만 주제별로 나눠 옮겼습니다.
> 모든 수치는 **첫 시작값**이며 밸런스 테스트에서 조정합니다.

## 목차

| 문서 | 내용 |
| --- | --- |
| [01_GameDesign.md](01_GameDesign.md) | 컨셉, 코어 루프, 1판 흐름, 12판 진행 연출 |
| [02_Systems_And_Balance.md](02_Systems_And_Balance.md) | 자원, 구조물, 도구, 일꾼, 영구 강화, 정산·밸런스 공식 |
| [03_WaterSimulation.md](03_WaterSimulation.md) | 격자, 밀물, 파도, 홍수 채우기, 피해 |
| [04_UI_Art_Sound.md](04_UI_Art_Sound.md) | UI 배치, 팔레트, 아트 규칙, 사운드 |
| [05_Architecture_And_Server.md](05_Architecture_And_Server.md) | 프로젝트 구조, 데이터, 로컬 저장 |
| [06_Assets_And_Licenses.md](06_Assets_And_Licenses.md) | 임포트한 에셋 목록, 라이선스, 크레딧, ThirdParty 운영 규칙 |
| [07_WebGL_Deploy_And_Schedule.md](07_WebGL_Deploy_And_Schedule.md) | 웹 빌드 설정, 웹 제약, 우선순위, 기술 위험 |
| [08_Fun_Rework_Plan.md](08_Fun_Rework_Plan.md) | **재미 개편 설계 (우선 적용)** — D1~D13 결정, T01~T10 순서 |
| [09_Design_And_Feel_Rules.md](09_Design_And_Feel_Rules.md) | **디자인과 게임 필 규칙 (화면·연출 작업에 우선 적용)** — 색 역할, 글자 크기, 연출 세기 |
| [10_Cousin_Castle_Design.md](10_Cousin_Castle_Design.md) | **현재 게임 규칙 (최우선)** — 모래, 일꾼, 벽과 파도, 밸런스, 남은 일 |
| [rework/PROGRESS.md](rework/PROGRESS.md) | 재미 개편 진행 표, 플레이 점검 A/B/C, 시작 프롬프트 |
| [GEMINI.md](../GEMINI.md) | Gemini/에이전트 작업 규칙, Unity CLI 명령, 폰트/인코딩 제약 |

> **충돌 시 우선순위**: `10_Cousin_Castle_Design.md` > `08_Fun_Rework_Plan.md` > `01_GameDesign.md`, `02_Systems_And_Balance.md`
> 화면·UI·연출은 `09_Design_And_Feel_Rules.md` > `04_UI_Art_Sound.md`

## 작업 규칙

- 수치는 `Assets/03.Data/`의 ScriptableObject에만 두고 코드에 매직 넘버를 쓰지 않는다.
- 웹(WebGL2) 제약: 스레드·`Task.Run`·컴퓨트 셰이더 금지, 매 프레임 할당 금지.
- 입력은 **New Input System**만 사용 (`Mouse.current`, `Keyboard.current`).
- **`Assets/ThirdParty/` 원본은 수정하지 않는다.** 고쳐야 하면 해당 부분만 `Assets/02.Prefab`, `Assets/04.Image` 등 프로젝트 폴더로 복사해서 쓴다. (자세한 내용은 [06](06_Assets_And_Licenses.md))
- 저장소는 비공개 유지. 에셋 라이선스 때문에 공개 전환 시 `Assets/ThirdParty/`는 제외한다.
