# T07 실시간 차오름 (파도 중 재계산)

- 단계: C · 선행: T03 (T06 완료 후 권장) · 규모: L · 결정: D11 ([08](../08_Fun_Rework_Plan.md))

## 목표 (플레이어 입장)

파도가 오면 4.5초에 걸쳐 물이 해변 위로 차오른다. 차오르는 도중에 플레이어가 빈 칸에 벽을 긋거나 도랑을 파면 물길이 **0.2초 안에 실시간으로 바뀌어** 뒤쪽 성을 지킬 수 있다.

## 현재 코드 (사실)

- `WaveDirector` ([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)):
  - `BeginWavePreview` 때 `Solver.Solve`를 1회 호출한다.
  - `Phase == WavePhase.Surge` 동안 `WaveSurgeSec`(현재 `1.4f`)에 걸쳐 `Solver.FloodedOrder`를 순서대로 `DisplayWaterDepthCm`에 드러내기만 하고, 도중에 지형 변경을 반영하지 않는다.
- `WaterDrainageSystem.Tick(float dt)` ([WaterDrainageSystem.cs](../../Assets/01.Script/Water/WaterDrainageSystem.cs)):
  - **주의(기존 버그)**: `Phase == WavePhase.Surge`일 때도 `cell.DisplayWaterDepthCm = Mathf.MoveTowards(..., targetDisplay, ...)`를 실행한다! Surge 중에는 아직 `WaterDepthCm`이 커밋되지 않아 `targetDisplay == 0`이므로 **차오르는 물을 매 프레임 지워 버리는 싸움**이 일어난다.
- `TideClock.Update()` ([TideClock.cs](../../Assets/01.Script/Water/TideClock.cs)):
  - `NextWaveTimerSec`가 `Preview` + `Surge` 시간 동안에도 계속 줄어든다. 예고 `3.0s` + 차오름 `4.5s` = `7.5s`가 되면 다음 파도까지 휴식이 `6.5s`밖에 안 남는다!
- `BalanceData` ([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs)):
  - 현재 `WavePreviewSec = 1.8f`, `WaveSurgeSec = 1.4f`.
- `WaterMeshRenderer.UpdateWaveCrestWall` ([WaterMeshRenderer.cs](../../Assets/01.Script/Water/WaterMeshRenderer.cs)):
  - `WaveDirector.SurgeProgress01`과 `WaveDirector.MaxFloodedRow`를 읽어 3D 파도벽을 움직인다.

## 할 일

1. `BalanceData`([DesignModels.cs](../../Assets/01.Script/Data/Models/DesignModels.cs)) 수정 및 추가:
   - `WavePreviewSec = 3.0f;`
   - `WaveSurgeSec = 4.5f;`
   - 신규:
     ```csharp
     public float LiveResolveIntervalSec = 0.2f;
     public float LiveSurgeStartRatio = 0.35f;
     ```
2. `WaveDirector`([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs))에 할당 없는(zero-GC) 실시간 상태 버퍼 추가:
   - 필드:
     - `private bool[] _revealedMask;` (길이 `grid.CellCount`, `Initialize`에서 1회 할당)
     - `private bool _surgeGridDirty;`
     - `private float _surgeResolveTimer;`
     - `public bool[] RevealedMask => _revealedMask;` (T08에서 사용)
   - `ResetState()`, `AbortCurrentWave()`, `CommitWaveImpact()`에서 `Array.Clear(_revealedMask, 0, _revealedMask.Length);` 및 `_surgeGridDirty = false;`.
   - `HandleGridChanged(int idx)` (T03에서 구독한 핸들러 확장):
     - `Phase == WavePhase.Preview`이면 `_previewDirty = true;`
     - `Phase == WavePhase.Surge`이면 `_surgeGridDirty = true;`
   - `Preview -> Surge` 전환 시:
     - `_surgeResolveTimer = _db.Balance.LiveResolveIntervalSec;`
     - `_surgeGridDirty = false;`
     - `Array.Clear(_revealedMask, 0, _revealedMask.Length);`
     - `RevealSurgeUpTo(Mathf.Lerp(_db.Balance.LiveSurgeStartRatio, 1f, 0f))` 호출해 시작 즉시 앞쪽 35% 물이 들어오게 해 답답함을 없앤다.
   - `Phase == WavePhase.Surge` 매 프레임:
     1. `_phaseTimer += dt;`
     2. `float progress = Mathf.Clamp01(_phaseTimer / Mathf.Max(0.1f, _db.Balance.WaveSurgeSec));`
        `SurgeProgress01 = progress;`
     3. `_surgeResolveTimer -= dt;`
        만약 `_surgeGridDirty && _surgeResolveTimer <= 0f`:
        - `_surgeGridDirty = false;`
        - `_surgeResolveTimer = _db.Balance.LiveResolveIntervalSec;`
        - `Solver.Solve(_grid, _clock.SeaLevelCm, CurrentWave.HeightCm, CurrentWave.Volume, true);`
        - `MaxFloodedRow` 재계산 (현재 `Solver.FloodedOrder` 기준).
        - 이미 물이 차 있었던 칸(`_revealedMask[idx] == true`) 중 새 해에서 더 이상 침수되지 않는 칸은 `DisplayWaterDepthCm`이 급격히 뚝 꺼지지 않게 유지하거나 부드럽게 줄어들게 둔다. 반대로 새로 막힌 **아직 안 닿은 뒤쪽 칸**은 `_revealedMask[idx]`가 false이므로 끝까지 안 차오른다!
     4. `float revealRatio = Mathf.Lerp(_db.Balance.LiveSurgeStartRatio, 1f, progress);`
        `int targetReveal = Mathf.RoundToInt(Solver.FloodedCount * revealRatio);`
        `for (int k = 0; k < targetReveal && k < Solver.FloodedCount; k++)`:
        - `int idx = Solver.FloodedOrder[k];`
        - `_revealedMask[idx] = true;`
        - `float d = Mathf.Max(1.5f, Solver.CellWaterDepthCm[idx]);`
        - `if (d > _grid.Cells[idx].DisplayWaterDepthCm) _grid.Cells[idx].DisplayWaterDepthCm = d;`
        - `_grid.Cells[idx].Wetness = 1f;`
        (매 프레임 `targetReveal`까지 훑어도 최대 960칸이라 매우 빠르고 GC 0이다. 재계산 후에도 순서가 바뀌어도 빠뜨리는 칸이 없다!)
     5. `_grid.IsTerrainDirty = true;`
     6. `if (progress >= 1f) CommitWaveImpact();`
3. `WaterDrainageSystem.Tick(float dt)` ([WaterDrainageSystem.cs](../../Assets/01.Script/Water/WaterDrainageSystem.cs)) 및 `WaveDirector.Update()`:
   - `WaveDirector.Update()`의 `_drainage?.Tick(dt);`를 `if (Phase != WavePhase.Surge)`일 때만 호출한다 (또는 `Tick(dt, bool relaxDisplayWater)` 인자를 추가해 Surge 중에는 `DisplayWaterDepthCm`를 0으로 내리지 않게 한다).
   - 권장: `if (Phase != WavePhase.Surge) _drainage?.Tick(dt);` — 파도가 밀려오는 4.5초 동안 배수가 물 높이를 깎는 혼선도 사라지고 깔끔하다.
4. `TideClock`([TideClock.cs](../../Assets/01.Script/Water/TideClock.cs)):
   - `public Func<bool> IsWaveActive;` 콜백 추가 (기본값 null).
   - `GameManager.InitializeSceneViews()`에서 `TideClock.IsWaveActive = () => WaveDirector.Phase != WavePhase.Idle;` 연결.
   - `TideClock.Update()`에서 `IsWaveActive != null && IsWaveActive()`가 true이면 `NextWaveTimerSec`를 줄이지 않는다 (파도가 지나간 뒤에만 다음 파도 카운트다운이 재개되어 충분한 준비 시간이 보장된다).
   - `ElapsedSec`와 `SeaLevelCm`도 같은 조건에서 잠시 멈추거나 그대로 둘지 결정: `NextWaveTimerSec`만 멈춰도 파도 간격과 만조 타이밍은 어긋나지 않으나, `ElapsedSec`도 같이 멈춰야 파도 타임라인 막대가 정상 비율로 보인다! 단, `HighTideTriggered`일 때는 기존대로 진행.
5. `ApplyMidWaveBreaker()` ([WaveDirector.cs](../../Assets/01.Script/Water/WaveDirector.cs)):
   - 기존에는 `Phase == WavePhase.Preview`일 때만 다시 `Solve`했다. 이제 `Phase == WavePhase.Surge`일 때도 `_surgeGridDirty = true; _surgeResolveTimer = 0f;`로 세팅해 `[X] 파도 가르개`를 파도 도중에 쓰면 물길이 즉시 줄어들게 한다!
6. 데이터 에셋 다시 생성 ([GEMINI.md](../../GEMINI.md) 참고).
7. 테스트 추가 ([FloodSolverTests.cs](../../Assets/01.Script/Tests/Editor/FloodSolverTests.cs)):
   - `MidWaveWallBlocksUnreachedCells`: 초기 해에서 뒤쪽 칸이 침수 예정이지만, 앞쪽에 `seawall`을 세우고 다시 `Solve`하면 뒤쪽 칸이 `IsFlooded == false`가 됨을 검증.

## 하지 말 것

- Surge 중 매 프레임 `Solver.Solve`를 호출하지 않는다 (`_surgeGridDirty && _surgeResolveTimer <= 0f` 유지).
- Surge 중 `new List`/`new bool[]` 등 힙 할당을 하지 않는다 (WebGL2 GC 스파이크 방지).
- `FloodSolver.Solve` 알고리즘 자체의 물 높이/양 계산식을 임의로 바꾸지 않는다.

## 완료 기준

- [ ] 컴파일 오류 0, EditMode 테스트 전부 통과
- [ ] 파도가 예고 3초 → 차오름 4.5초로 진행되며, 시작 즉시 앞줄 35% 물이 들어온다
- [ ] 차오르는 도중 빈 칸에 성벽을 긋거나 도랑을 파면 0.2초 안에 물길이 막히거나 돌아간다
- [ ] Surge 동안 물이 `WaterDrainageSystem` 때문에 깜박이거나 사라지지 않는다
- [ ] 파도 도중 `[X] 파도 가르개`를 쓰면 물이 즉시 약해진다
- [ ] 파도가 끝난 뒤 다음 파도까지 충분한 준비 시간이 확보된다

## 커밋

`[T07] 실시간 파도 차오름`
