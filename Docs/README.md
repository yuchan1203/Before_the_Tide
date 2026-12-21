# 밀물 전에 (Before the Tide) — 기획 문서 모음

> 밀물이 오기 전에, 파도에 쓸려가지 않는 모래성을 쌓는 인크리멘탈 + 물길 디펜스 게임.
> 원본: `모래성 인크리멘탈 게임 상세 기획서.md` (2026-12-21, @황유찬). 개발에 필요한 부분만 주제별로 나눠 옮겼습니다.
> 모든 수치는 **첫 시작값**이며 밸런스 테스트에서 조정합니다.

## 목차

| 문서 | 내용 |
| --- | --- |
| [01_GameDesign.md](01_GameDesign.md) | 컨셉, 코어 루프, 1판 흐름, 12판 진행 연출 |
| [02_Systems_And_Balance.md](02_Systems_And_Balance.md) | 자원, 구조물, 도구, 일꾼, 영구 강화, 정산·밸런스 공식 |
| [03_WaterSimulation.md](03_WaterSimulation.md) | 격자, 밀물, 파도, 홍수 채우기, 피해 |
| [04_UI_Art_Sound.md](04_UI_Art_Sound.md) | UI 배치, 팔레트, 아트 규칙, 사운드 |
| [05_Architecture_And_Server.md](05_Architecture_And_Server.md) | 프로젝트 구조, 데이터, 저장, 서버 연동(Supabase) |
| [06_Assets_And_Licenses.md](06_Assets_And_Licenses.md) | 임포트한 에셋 목록, 라이선스, 크레딧, ThirdParty 운영 규칙 |
| [07_WebGL_Deploy_And_Schedule.md](07_WebGL_Deploy_And_Schedule.md) | 웹 빌드 설정, itch.io 게시, 일정, 우선순위, 위험 |

## 잼 필수 조건 (12/21 강사 공지)

- 개발: **12/22(화) ~ 12/24(목)**, 제출: **12/24(목) 15:00까지** 웹 빌드를 itch.io에 업로드.
- 필수 기능 3가지
  1. 회원가입 · 로그인
  2. 유저 데이터 서버 연동 (재화·성장·진행)
  3. 기획 데이터 서버 연동 (아이템·업그레이드 비용·능력치 표)

## 작업 규칙

- 수치는 `Assets/03.Data/`의 ScriptableObject(또는 서버 표)에만 두고 코드에 매직 넘버를 쓰지 않는다.
- 웹(WebGL2) 제약: 스레드·`Task.Run`·컴퓨트 셰이더 금지, 매 프레임 할당 금지.
- 입력은 **New Input System**만 사용 (`Mouse.current`, `Keyboard.current`).
- **`Assets/ThirdParty/` 원본은 수정하지 않는다.** 고쳐야 하면 해당 부분만 `Assets/02.Prefab`, `Assets/04.Image` 등 프로젝트 폴더로 복사해서 쓴다. (자세한 내용은 [06](06_Assets_And_Licenses.md))
- 저장소는 비공개 유지. 에셋 라이선스 때문에 공개 전환 시 `Assets/ThirdParty/`는 제외한다.
