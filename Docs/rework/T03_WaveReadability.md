# T03 예고선 기본화, 약한 지점, 무너진 이유 표시

- 단계: A · 선행: T01 · 규모: M · 결정: D3 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

파도가 오기 전에 어디까지 물이 올지, 어느 구조물이 먼저 넘쳐 무너질지 눈으로 바로 안다. 건물을 지으면 예고선이 즉시 다시 계산되어 "이 벽이면 막는다!"를 실시간으로 체감한다. 파도가 끝나면 왜 무너졌는지(또는 무엇이 막았는지) 한 줄로 알려 준다.

## 현재 코드 (사실)

- `WaveDirector.SolveAndApplyPreview` ([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)):
  - `int readSeaLv = _state.GetUpgradeLevel("read_sea");`
  - `if (readSeaLv >= 1 || y <= _grid.ActiveMinY + 1)`로 제한되어 `read_sea` 없이는 앞 2줄만 예고선이 뜬다.
  - Preview 동안 플레이어가 성벽을 지어도 예고선이 다시 계산되지 않는다.
- `TerrainMeshBuilder` ([TerrainMeshBuilder.cs](../../Assets/01.Script/Grid/TerrainMeshBuilder.cs)): `cell.PreviewEdge`와 `cell.PreviewFlooded`를 색상/줄무늬로 표시.
- `GameUiController.UpdateWaveTimeline` ([GameUiController.cs](../../Assets/01.Script/UI/GameUiController.cs)):
  - `if (readLv >= 2)`일 때 `[강함]` / `[만조!]` / `[대조수]` 표시.
- `DesignDatabaseBuilder.BuildUpgrades` ([DesignDatabaseBuilder.cs](../../Assets/01.Script/Editor/DesignDatabaseBuilder.cs)):
  - `read_sea`: `new[] { 10, 26 }`, `maxLv: 2`, `"Lv1 예고선 / Lv2 위험 등급"`.
- `DamageSystem.ApplyWaveImpact` ([DamageSystem.cs](../../Assets/01.Script/Water/DamageSystem.cs)): 피해 공식만 수행하며 넘침/침식 이유와 최대/최소 높이 비교 정보를 남기지 않는다.
- `GameFeedbackCoordinator.HandleWaveImpactCompleted` ([GameFeedbackCoordinator.cs](../../Assets/01.Script/Core/GameFeedbackCoordinator.cs)): 조개 스폰 안내만 보낸다.

## 할 일

1. `Cell`([Cell.cs](../../Assets/01.Script/Grid/Cell.cs))에 필드 1개 추가:
   - `public bool PreviewWeakSpot;`
   - `BeachGrid.ResetGrid`와 `BeachGrid.ClearWavePreview`에서 `PreviewWeakSpot = false;` 초기화.
2. `WaveDirector`([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)):
   - **예고선 기본화**: `SolveAndApplyPreview`에서 `readSeaLv` 조건을 제거하고, `Solver.FloodedOrder[0..FloodedCount-1]` 전부 `PreviewFlooded = true` (경계는 `PreviewEdge = true`)로 표시한다.
   - **가장 약한 지점 계산**: `public int PreviewWeakSpotIndex { get; private set; } = -1;`
     - `Solver.FloodedCount`를 순회해 `cell.IsStandingStructure`이면서 `Solver.FinalLevelCm > cell.EffectiveHeightCm`인 칸(즉, 넘치는 서 있는 구조물) 중 `EffectiveHeightCm`가 가장 낮은 칸(동률이면 `Y`가 작은 앞줄 우선)을 골라 `PreviewWeakSpotIndex`에 저장하고 `cell.PreviewWeakSpot = true`로 세팅한다.
     - 본성이 넘치면 본성도 후보에 포함된다(플레이어에게 가장 중요한 경고).
   - **실시간 예고 갱신**:
     - `Initialize`에서 `_grid.OnCellChanged += HandleGridChanged;` 구독, `OnDestroy`에서 해제.
     - `private bool _previewDirty;` / `private float _previewRefreshTimer;`
     - `HandleGridChanged(int idx)`는 `Phase == WavePhase.Preview`일 때 `_previewDirty = true;`.
     - `Update()`의 `Phase == WavePhase.Preview` 분기에서 `_previewRefreshTimer -= dt; if (_previewDirty && _previewRefreshTimer <= 0f) { _previewDirty = false; _previewRefreshTimer = 0.15f; SolveAndApplyPreview(CurrentWave); }`.
     - 단, `_previewDirty`로 다시 그릴 때 `PreviewProgress01`이나 `_phaseTimer`는 리셋하지 않는다.
   - **예고/결과 요약 속성 추가** (할당 없는 단순 값):
     - `public float LastFrontDefenseCm { get; private set; }` (넘친/맞닿은 앞줄 구조물 중 최소 `EffectiveHeightCm`, 없으면 0)
     - `public bool LastWaveStoppedByVolume { get; private set; }`
     - `public bool LastWaveStoppedByHeight { get; private set; }`
     - `public int LastOvertoppedCount { get; private set; }`
     - `CommitWaveImpact` 시 `Solver` 결과를 위 속성에 기록한다 (그 다음 `ApplyWaveImpact` 호출).
3. `TerrainMeshBuilder`([TerrainMeshBuilder.cs](../../Assets/01.Script/Grid/TerrainMeshBuilder.cs)):
   - `cell.PreviewWeakSpot`이 true이면 `PreviewEdge`/`PreviewFlooded`보다 우선해 산호색(`new Color(0.91f, 0.28f, 0.23f, 1f)`, `UiBuilderHelper.BucketRed` 계열)으로 강하게 칠한다.
   - `LateUpdate`에서 `PreviewWeakSpot` 깜박임을 위해 매 프레임 메시를 재빌드하지 말고(성능/WebGL 주의), `PreviewWeakSpot`일 때 0.90 강도로 고정 칠하거나 0.2초 간격으로만 토글한다. 권장: 고정 산호색 + 흰 테두리(`_previewFoamColor`와 교차 없이 확실히 구별).
4. `read_sea` 노드 축소:
   - `DesignDatabaseBuilder.cs`: `MakeNode("read_sea", UpgradeBranch.Explore, "바다 읽기", "파도 세기 등급 표시", 12, 1f, new[] { 12 }, 1, 1, "unlock_fever", 0, 0, UpgradeEffectType.ReadSea, 1f, true, -168f, -418f, "[행동]")`
   - `GameUiController.UpdateWaveTimeline`: `if (readLv >= 2)` → `if (readLv >= 1)`.
   - 예고 중(`_gm.WaveDirector.Phase == WavePhase.Preview`)일 때는 `_waveStatusText.text`에 높이 정보를 짧게 붙인다:
     - 예: `$"파도 {dispWave}/{clock.TotalWaves} | 예고 {Mathf.RoundToInt(_gm.WaveDirector.CurrentWave.HeightCm)}cm{threat}"`
     - 가운뎃점(`·`)과 이모지 금지!
5. 무너진/막은 이유 안내 (`GameFeedbackCoordinator.HandleWaveImpactCompleted`):
   - `_gm.WaveDirector`의 요약 값과 `StructuresCollapsedThisWave`를 이용해 한 줄 토스트를 띄운다 (마지막 파도 포함, 단 본성 붕괴로 패배한 경우 제외).
   - 예시:
     - 무너짐 0 + 높이로 막음: `$"파도 {h}cm 방어! 벽 높이로 막았어요"`
     - 무너짐 0 + 양으로 막음: `$"파도 {h}cm 방어! 도랑이 물을 받았어요"`
     - 무너짐 0 (기타): `$"파도 {h}cm 방어 성공!"`
     - 무너짐 >= 1 + 넘침: `$"파도 {h}cm > 방어 {defH}cm | 넘쳐서 {n}개 붕괴"`
     - 무너짐 >= 1 (침식): `$"파도 {h}cm 침식 | {n}개 붕괴 (수리 필요)"`
   - `Shells` 드롭 메시지가 있다면 한 줄에 합치거나(`" | 조개 {dropped}개"`), 붕괴 안내가 조개 안내에 덮이지 않게 한다.
6. 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md) 참고).
7. 테스트 추가 ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
   - `WeakSpotPicksLowestOvertoppedStructure`: 두 구조물(높이 15cm, 30cm)을 물길에 두고 파도 높이 25cm로 `Solve` → 넘친 구조물 중 15cm 칸이 선택되는지 확인.
   - 헬퍼 메서드를 `WaveDirector` 또는 `FloodSolver`에 `public static int FindWeakSpotCell(BeachGrid grid, FloodSolver solver)`로 뽑아두면 EditMode 테스트가 아주 깔끔하다.

## 하지 말 것

- `read_sea` 노드를 삭제하지 않는다 (다른 노드의 선행 조건이나 저장 호환성이 깨질 수 있음).
- `Preview` 중 매 프레임 `FloodSolver.Solve`를 호출하지 않는다 (`_previewDirty` + `0.15f` 간격 유지).
- UI 문구에 `·`(U+00B7)나 이모지를 넣지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 새 게임 첫 파도부터 예고선이 침수되는 모든 칸에 보인다
- [ ] 예고 중 성벽이나 도랑을 놓으면 0.15초 안에 예고선 모양이 바뀐다
- [ ] 파도가 넘치는 구조물이 있으면 그 칸이 빨간색(약한 지점)으로 표시된다
- [ ] 파도가 끝나면 왜 막혔는지/무너졌는지 한 줄 토스트가 뜬다
- [ ] 스킬 트리의 `바다 읽기`가 `MaxLevel = 1`, 유리 12, `"파도 세기 등급 표시"`로 보인다

## 커밋

`[T03] 예고선 기본화와 약한 지점 표시`
