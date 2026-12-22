# T10 밸런스 조정 패스

- 단계: D · 선행: T09 · 규모: M · 결정: 전체 ([08](../08_Fun_Rework_Plan.md) 7절 성공 기준)

## 목표 (플레이어 입장)

원정 모드(T04~T06)와 실시간 파도(T07~T09)가 맞물렸을 때, 초반 10초부터 재미있고 **스테이지 3~6에서 첫 원정이 끝났다가 스킬 트리로 강해져 체크포인트 6을 넘는** 흐름이 자연스럽게 만들어진다.

## 왜 이 카드가 마지막인가

T01(시작 자원), T04(성·자원·일꾼 유지), T08(나눠 들어가는 피해 × 1.5) 때문에 기존 파도 높이·양·일꾼 가격 밸런스는 반드시 어긋난다. 모든 기능 카드가 끝난 뒤 한 번에 조정한다.

## 목표 수치 ([08](../08_Fun_Rework_Plan.md) 7절)

| 지표 | 목표 |
| --- | --- |
| 첫 모래 퍼기 | 시작 후 10초 이내 |
| 첫 성벽 긋기 | 시작 후 30초 이내 |
| 스테이지 1개 길이 | 60~90초 (예고 3s + 차오름 4.5s + 휴식 포함) |
| 첫 원정 종료 | 스테이지 3~6 (트리 강화 2~3회 후 체크포인트 6 돌파) |
| 파도 1회당 무너지는 구조물 | 보통 0~3개 |
| 긴장 순간 | 스테이지마다 "아슬아슬" 또는 파도 중 수리 생존 1회 이상 |

## 조절할 다이얼 (코드에 매직 넘버 금지, 데이터만 수정!)

| 위치 | 필드 / 메서드 | 현재값(T09 후) | 조정 방향 |
| --- | --- | --- | --- |
| `BalanceData` | `BaseStartSand` / `BaseStartWater` | `20` / `6` | 30초 안에 성벽 못 그으면 올림 |
| `BalanceData` | `WaveIntervalSec` | `14f` | 스테이지가 너무 길면 줄이고, 숨 쉴 틈 없으면 늘림 |
| `BalanceData` | `WavePreviewSec` / `WaveSurgeSec` | `3.0f` / `4.5f` | 손 쓸 시간 부족 시 늘림 |
| `BalanceData` | `LiveDamageScale` | `1.5f` | 너무 쉬우면 올림, 순식간에 터지면 내림 |
| `BalanceData` | `EbbHealRatio` | `0.30f` | 원정이 너무 쉽게 무한 유지되면 내림 |
| `BalanceData` | `CheckpointInterval` | `5` | 첫 원정이 너무 길/짧으면 `4` 또는 `5` |
| `BalanceData` | `RepairSandCost` / `RepairHpGain` | `2.0` / `10f` | 파도 중 수리 효율 조절 |
| `BalanceData` | `DigsPerTrenchLevel` | `4` | 퍼다 원치 않는 도랑이 자주 생기면 `5~6` |
| `GameDesignDatabase.cs` | `CalculateWaveHeightCm` | `16 + 1.9*(s-1) + 5*tier` | 3~6스테이지에서 본성 위협이 되도록 기울기 조정 |
| `GameDesignDatabase.cs` | `CalculateWaveVolume` | `(40 + 12*sm1 + 0.45*sm1^2) * ...` | 도랑이 너무 쉬우/무력하면 계수 조정 |
| `DesignDatabaseBuilder.cs` | `HelperDefSO.CostGrowth` | `1.15f` | 원정 눈덩이 억제 시 `1.20~1.25f` |
| `DesignDatabaseBuilder.cs` | `UpgradeDefSO` 초기 비용 | 3~20 유리 | 첫 패배 후 2~3개 살 수 있게 유지 |

## 점검 절차

1. Unity Play Mode 진입 후 **×1 배속**으로 스테이지 1~3을 직접 플레이하며 10초/30초/긴장감 체크 (사용자와 함께 확인).
2. 디버그 패널(`F1`)의 배속(`×3~×10`)으로 스테이지 1~15를 돌리며 눈덩이 현상/막히는 구간 기록:
   - 일꾼이 무한 증식해 파도를 신경 안 써도 깨지는가?
   - 스테이지 10 → 11 해변 확장 때 체감 난이도/시야가 적절한가?
   - 본성이 체크포인트 직후 스테이지(예: S6 빈 해변)에서 합리적으로 버틸 수 있는가?
   - **중요**: 체크포인트 S6/S11에서 빈 해변으로 시작할 때 `BaseStartSand`/`BaseStartWater`가 부족해 바로 죽는다면, `RunSetupService.ComputeStartingSand()`/`Water()`에 체크포인트 티어 보정을 고려한다 (필요할 때만 추가!).
3. 수치 수정 후 반드시 `ProjectBuilder.BuildAll()` (또는 `DesignDatabaseBuilder.Build()`)로 `Assets/03.Data/` 에셋을 갱신한다.
4. 변경한 수치 표와 전/후 체감을 [PROGRESS.md](PROGRESS.md)에 기록한다.
5. EditMode 테스트 전부 통과 & Console 오류 0 확인.

## 하지 말 것

- 새 시스템·새 건물·새 UI를 추가하지 않는다 (순수 밸런스/체감 조정).
- 한 번에 5개 이상의 다이얼을 크게 바꾸지 않는다 (변경당 15~30%씩).
- `Assets/03.Data/` 갱신을 잊고 코드 기본값만 고친 채 끝내지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과, Console 오류 0
- [ ] 위 목표 수치 표 6개 항목을 직접 플레이로 확인하고 결과를 [PROGRESS.md](PROGRESS.md)에 기록
- [ ] `Assets/03.Data/` 에셋이 최종 `BalanceData`/`DesignDatabaseBuilder`와 동기화됨

## 커밋

`[T10] 원정 및 실시간 파도 밸런스 조정`
