# 06. 에셋과 라이선스

> 라이선스·가격은 원본 기획서 조사 시점(2026-12-21) 기준. 배포 전에 각 에셋의 License/README 파일을 다시 확인할 것.

## ThirdParty 운영 규칙

1. **`Assets/ThirdParty/` 안의 원본은 수정하지 않는다.** 임포트/컴파일 오류 해결 같은 불가피한 경우만 예외.
2. 고쳐서 써야 하면 **해당 파일만 프로젝트 폴더로 복사**한다 (예: 프리팹 → `Assets/02.Prefab/`, 머티리얼·텍스처 → `Assets/04.Image/`, 소리 → `Assets/05.Sound/`). 참조·참고는 원본에서 해도 된다.
3. 오류를 일으키는 부분은 삭제하지 않고 **이름 끝에 `~`가 붙은 폴더**로 옮겨 Unity가 무시하게 한다.
   - `PrimeTween-main/PrimeTween-main/Benchmarks~`, `Demo~` — 저장소 통째로 임포트된 것이라 라이브러리가 아닌 벤치마크/데모 서브 프로젝트가 컴파일 에러(및 DOTween.dll 중복)를 일으킴. 문서(`README.md`, `Documentation/`)만 남김.
   - `Ultimate Nature Pack by Quaternius/Blends~` — Blender 미설치 환경에서 `.blend` 150개가 임포트 에러. 같은 모델이 `FBX/`, `OBJ/`에 이미 있음.
   - `crab/crab/BlendSource~/crab.blend` — 동일 사유. 텍스처(`crab.png`)와 미리보기는 그대로.
4. **PrimeTween 실제 패키지는 아직 프로젝트에 설치되지 않았다.** `PrimeTween-main`은 사용 가능한 라이브러리가 아니라 참고 자료(README)다. 쓰려면 UPM(npm 레지스트리 `com.kyrylokuzyk.primetween`)으로 설치할 것. 현재 코드는 자체 간단 트윈을 사용.
5. 저장소는 **비공개(Private)** 유지. 공개 전환 시 `Assets/ThirdParty/`는 제외 (Asset Store EULA는 에셋 자체의 재배포를 금지).
6. 큰 파일: GitHub 50MiB 경고 / 100MiB 거부. 현재 에셋은 모두 수 MB 수준이라 LFS 없이 시작. 필요 시 `.gitattributes`로 LFS (`.asset`은 LFS/텍스트 강제 금지).

## 현재 임포트된 에셋

| 폴더 | 내용 | 라이선스(조사 기준) | 크레딧 | 용도 |
| --- | --- | --- | --- | --- |
| `kenney_castle-kit` | 성 부품 모델(탑·벽 등), FBX/GLB/OBJ | CC0 | 불필요(적으면 좋음) | 성탑·성벽 모양, 모래 재질로 교체 사용 |
| `kenney_survival-kit` | 생존 소품 모델 | CC0 | 불필요 | 도구/소품 (양동이·삽 포함 여부 확인 필요) |
| `kenney_pirate-kit` | 해적 소품 모델 | CC0 | 불필요 | 해변 소품 |
| `kenney_watercraft-pack` | 배 모델 | CC0 | 불필요 | 수평선의 배 |
| `kenney_ui-pack` | 버튼·패널 스프라이트(PNG/SVG), 폰트 | CC0 | 불필요 | UI 이미지 (현재 UI는 단색 패널) |
| `kenney_particle-pack` | 파티클 텍스처 (+ unitypackage 샘플) | CC0 | 불필요 | 모래 먼지, 물보라, 반짝임 |
| `kenney_interface-sounds` / `kenney_ui-audio` / `kenney_rpg-audio` | OGG 효과음 | CC0 | 불필요 | UI 클릭, 조개 줍기·동전, 정산 |
| `Beach_Low_Poly_Pack_FREE` | 해변 소품(양동이·파라솔 등), FBX/GLB | 자체 라이선스(상업 OK, **원본 재배포 금지**, AI 미사용 명시) | 선택 | 해변 소품. 비공개 저장소에서만 |
| `kyrises-voxel-beach-environment-pack` | 복셀 해변 모델(모래성·파라솔·불가사리 등) | **CC BY 4.0** | **필수 (Kyrise)** | 복셀 스타일 대안/소품 |
| `Ultimate Nature Pack by Quaternius` | 바위·나무 등 FBX/OBJ | CC0 | 불필요 | 해변 확장 단계 장식 (야자·바위) |
| `crab` | 게 모델(.blend 원본 + PNG 텍스처) | CC0 (OpenGameArt) | 불필요 | 장식용 게(적 아님). FBX 변환 필요 |
| `Plugins/Demigiant/DOTween` | DOTween (+`Resources/DOTweenSettings.asset`) | DOTween 자체 라이선스 + Asset Store EULA | 불필요 | 트윈 대안. 웹 지원 명시 못 찾음 |
| `PrimeTween-main` | PrimeTween GitHub 저장소(README·문서) | 자체 라이선스 | 불필요 | 참고용 (위 4번) |
| `TextMesh Pro` | TMP 기본 + 한글 폰트 에셋 `주아`, `꾸불림`, `생존자` | 폰트별 확인 필요 | 폰트 고지 | UI 글꼴 (`주아`+폴백 `생존자`) |
| `Settings` | URP 렌더러/프로파일 | Unity | – | |

> 폰트(주아·꾸불림·생존자)의 라이선스/출처는 이 조사에 포함되어 있지 않다. 제출 전에 원 폰트 라이선스(임베딩 허용 여부, 고지 문구)를 확인하고 크레딧 화면에 반영할 것.
> 원본 기획서가 추천했던 Pretendard / 잘난체2 / 카페24 써라운드는 아직 사용하지 않음.

## 쓰지 말 것

- Mixkit **음악**: 라이선스가 비디오 게임 사용을 금지. (Mixkit 효과음은 허용)
- freesound의 CC BY-NC(비상업)·Sampling+ 파일: 이후 유료 배포/후원 시 문제.
- 라이선스가 페이지에 명시되지 않은 itch 팩.
- AI 생성물·외부 에셋 허용 여부는 잼 규칙 미확인 → 강사 확인 후 itch 페이지에 사용 여부 기재.

## 추천/보류 중인 추가 에셋 (미임포트)

| 에셋 | 라이선스 | 용도 |
| --- | --- | --- |
| Shovel in dirt (freesound) | CC0 | 모래 퍼기 소리 |
| Water Splash and sand footsteps (OpenGameArt) | CC0 | 물보라, 모래 발소리 |
| Solo Seagull Sound Effects (OpenGameArt) | CC0 | 갈매기 |
| Gentle Waves - Quiet Beach (freesound) | CC0 (작성자가 크레딧 요청) | 파도 앰비언스 |
| vintage hawaii (OpenGameArt) | CC0 (길이·루프 미확인) | 낮 음악 |
| Mixkit 파도·물보라 효과음 | Mixkit SFX 라이선스 | 파도 덮침 |
| loopable.seawaves.03 (dobroide) | CC BY 4.0 | 대체 파도 루프, 크레딧 필수 |
| Poly Pizza 불가사리/갈매기/조개/등대 | CC BY 3.0 | 크레딧 필수, 색을 팔레트에 맞춰야 함 |

## 크레딧 화면 초안

- Kyrise's Free Voxel Beach Environment Pack — CC BY 4.0 (사용하는 경우)
- Poly by Google 및 각 모델 작성자 — CC BY 3.0 (사용하는 경우)
- dobroide / cjfilmmaker 사운드 (사용하는 경우), amholma(요청)
- 각 글꼴의 OFL/자체 라이선스 고지
- CC0(Kenney, Quaternius, crab 등)은 의무는 없지만 함께 적으면 좋음
