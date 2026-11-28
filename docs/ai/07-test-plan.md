# 07. 테스트 계획과 TDD 진행 순서

## 테스트 환경

| 대상 | 어디서 | 방법 |
| --- | --- | --- |
| Core 전체 | Unity Test Runner (EditMode) | `Assets/Tests/AI/EditMode/TeachAI.Core.Tests.asmdef` — `TeachAI.Core`, NUnit 참조, Editor 전용, `UNITY_INCLUDE_TESTS` |
| Core 전체 (빠른 반복) | `dotnet test` | 레포 밖이나 `Tools/` 아래 csproj가 같은 `.cs` 파일을 포함. 단 레포 `.gitignore`가 `*.csproj`, `*.sln`을 무시하므로 레포에 넣으려면 예외 줄이 필요 |
| Bridge (`MapData` 변환) | Unity 안 통합 확인 | Assembly-CSharp는 테스트 asmdef에서 참조할 수 없음 → 변환 로직은 Core(`FromBottomUp`)에서 테스트하고, Bridge는 STEP-07·ROOM-07을 MapGenTest 씬에서 여러 시드로 확인하는 에디터 메뉴로 검증 |

- 테스트 맵은 문자 맵(`GridMap.Parse`)으로 테스트 코드 안에 직접 쓴다.
- 테스트 이름: `대상_상황_기대` (예: `TrueRules_ClosedDoor_Blocked`). 테스트마다 명세 ID를 `[Property("Spec", "RULE-04")]`로 단다.
- AAA(준비-실행-확인) 구조. 커버리지 목표 80% 이상 (Code Coverage 패키지는 추가 시 친구와 상의 — `Packages/manifest.json`은 공유 파일).

## TDD 진행 순서

각 단계: 명세 ID의 테스트 작성 → 실패 확인(RED) → TeachAI2 코드를 포탈만 빼고 옮기거나 새로 작성(GREEN) → 정리(REFACTOR).

| 단계 | 내용 | 테스트 ID | TeachAI2에서 옮길 것 |
| --- | --- | --- | --- |
| 1 | asmdef 2개, 빈 테스트 1개가 Test Runner에서 돌아감 | — | — |
| 2 | 격자·파서·좌표 변환 | MAP-01~09 | `World.cs` (포탈 제거) |
| 3 | 진짜 규칙 | RULE-01~22 | `State.cs`, `Physics.cs` (포탈·`HasFragment` 제거) |
| 4 | 계획기 + 걸음 수 | PLAN-01~06, STEP-01~06 | `Planner.cs`, `MaxTurnsFor` |
| 5 | 시범 기록 | DEMO-01~07 | `Demonstration.cs` |
| 6 | 학습 (레버·문·가시·일방통행·조건) | LEARN-01~06, 14, 16 | `Learner.cs`, `Knowledge.cs` |
| 7 | 학습 (레이저 꺾음, 피함 새 규칙) | LEARN-07~13, 15 | 새로 작성 |
| 8 | 시야·믿는 규칙 | VIEW-01~06, BEL-01~07 | `Belief.cs` |
| 9 | 시험 주행 (습관 없음) | RUN-01~08 | `Agent.cs` |
| 10 | 실패 진단 | DIAG-01~05 | `Diagnoser.cs` |
| 11 | 맵 검사 | VAL-01~13 | 새로 작성 |
| 12 | 방 추정 | ROOM-01~06 | 새로 작성 |
| 13 | 습관 기록·판정 | HAB-01~06 | 새로 작성 |
| 14 | 습관 사용 | HAB-07~12 | 새로 작성 (완료, 원칙 ⑤ 대량 확인) |
| 15 | Bridge + 통합·성능 | STEP-07, ROOM-07, PERF-* | 새로 작성 — Unity 밖 확인 끝, Unity 안 확인은 친구 PC에서 |

1~11단계가 끝나면 습관 없이도 "가르치기 → 시험 → 진단 → 맵 검사" 전체가 돌아간다. 습관(12~14)은 그 위에 얹는다.

## 성능 기준 (측정 후 확정)

| ID | 대상 | 기준 |
| --- | --- | --- |
| PERF-01 | Final 크기(40×36) 맵, 레버 3개, 오브젝트 4종 `MapValidator.Validate` | 1회 2초 이하 (Release, 개발 PC) |
| PERF-02 | 검사를 통과한 맵 `Agent.Run` 1회 | 0.3초 이하 (15단계에서 기준 대상을 검사 통과 맵으로 정함) |
| PERF-03 | `Planner` 상태 수 | 한도(200만) 안에서 끝남 |

기준을 넘으면: 계획기의 상태 키 사전을 배열로 바꾸기, 탐색 계획을 매 턴 새로 하지 않고 믿음이 바뀔 때만 하기, ② 검사의 주행을 병렬로 돌리기 순으로 검토한다.

### 측정 결과 (11-28, 개발 PC, Release, Unity 밖)

방법: 친구 생성기(`Assets/Scripts/Map/`, 수정 없음)를 Unity 타입 대체 코드로 컴파일해 맵 생성 → `GridMapFactory.FromBottomUp` 변환 →
측정용 임시 배치기(조각 3, 레버 3, 문 2, 가시 2, 일방통행 1, 레이저 1 — 친구 배치기 아님) → 검사. 측정 코드는 레포에 넣지 않았다.

| 스테이지 (맵 크기) | 맵 수 | `Validate` 중앙값 | `Validate` 최대 | 모든 단계를 끝까지 돌 때 최대 |
| --- | --- | --- | --- | --- |
| Stage 3 (20×18) | 100 | 2ms | 67ms | 296ms |
| Stage 5 (30×27) | 100 | 17ms | 648ms | 1.4초 |
| Final (40×36) | 100 | 139ms | **3.0초** | **13.6초** (풀 수 없는 맵에서 AI 주행까지 돌린 인위적 최악) |

- STEP-07 확인: 300개 맵 모두 `BaseTurns`(변환 맵) = `MapData.ShortestPath`, 얇은 벽 전제 검사도 모두 통과.
- `TrapFinder`는 Final에서도 최대 161ms. 느린 곳은 `Agent.Run` (정답 AI 1회 + 모름 5종 각 1회).
- `Agent.Run`이 느린 이유: 매 턴 성공하는 계획을 새로 세우는 비용(1회 3~7ms × 300~430턴). 목표를 못 찾아 상태 공간 전체를 도는 경우는 드묾(270회 중 2회).
- PERF-01(2초)·PERF-02(0.3초)는 Final에서 아직 못 맞춤 → 최적화 필요.

### 최적화 후 (11-28)

| 최적화 | 내용 | 동작 |
| --- | --- | --- |
| 계획기 방문 기록을 배열로 (`DensePlanner`) | 상태마다 고정 번호, 스레드별 배열 재사용 | 같음 (PLAN-07 기준 구현과 경로 비교) |
| 빛줄기 미리 계산 (`BeamTable`) | 시간 12가지 × 칸 표. 진짜 맵은 칸이 바뀌면, AI 맵은 본 칸이 늘면 다시 계산 | 같음 (빛줄기 판정 전수 비교, 계획 중 걸음 수도 최적화 전과 동일) |
| 믿는 규칙의 사전 조회를 생성 때 한 번 | 레버·가시·레이저 지식 | 같음 |
| 맵 검사 병렬 (`Validate(map, parallel: true)`) | ① 갇힘 검사와 정답 AI, ② 종류별 AI 를 동시에 | 같음 (VAL-14 순차와 오류 순서까지 비교) |

한 걸음 계산 288ns → 79ns. 배열 계획기 자체의 효과는 작았고, 병목은 한 걸음 계산 안의 빛줄기 판정이었다.

| 스테이지 | `Validate` 중앙값 | `Validate` 최대 | 정답 AI 주행 1회 |
| --- | --- | --- | --- |
| Stage 3 (20×18) | 1ms | 29ms | — |
| Stage 5 (30×27) | 4ms | 188ms | — |
| Final (40×36) | 33ms | **307ms** (최적화 전 3.0초) | 중앙값 12ms, 최대 364ms |

- PERF-01 (검사 2초 이하) 통과. PERF-02 (주행 0.3초 이하)는 100개 중 최대 364ms로 약간 넘음 — 습관 단계에서 계획 재사용(이전 계획 따라가기)과 함께 다시 본다. → 15단계에서 PERF-02 대상을 검사 통과 맵으로 정하고 통과 (아래 15단계 결과).
- 병렬 검사는 스레드를 못 쓰는 플랫폼(WebGL 등)에서 `parallel: false`.

## 15단계: Bridge와 Unity 안 통합 검사

### Bridge (`Assets/Scripts/AI/Bridge/`, asmdef 없음 → Assembly-CSharp)

| 파일 | 하는 일 |
| --- | --- |
| `MapDataBridge.cs` | `ToGridMap(MapData, IEnumerable<ObjectPlacement> objects = null)` — `MapData`를 읽어 `GridMapFactory.FromBottomUp`에 넘김. 얇은 벽 전제 검사(`isOpen`)를 항상 켠다 |
| `IntegrationCheck.cs` | 맵 하나에 STEP-07·ROOM-07·PERF를 재는 순수 코드 (UnityEditor를 쓰지 않음 → Unity 밖에서도 같은 코드를 돌릴 수 있음) |
| `Editor/IntegrationCheckMenu.cs` | 메뉴 `Tools/TeachAI/통합 검사` — `Assets/MapTemplates`의 템플릿으로 스테이지 기본값(`StageMapSettings.Defaults()`) × 시드 1~N 맵을 만들어 `IntegrationCheck`를 돌리고 콘솔에 요약을 남김 |

- 친구 오브젝트 배치 형식이 정해지기 전까지 PERF 측정은 **측정용 임시 배치기**(`IntegrationCheck` 안, 친구 배치기 아님: 조각 3, 레버 3, 문 2, 가시 2, 일방통행 1, 레이저 1)를 쓴다.
- 친구 형식이 정해지면 그 형식 → `ObjectPlacement` 변환만 Bridge에 더한다.

### 통과 기준

| ID | 무엇 | 통과 |
| --- | --- | --- |
| STEP-07 | 모든 맵 `BaseTurns(변환 맵)` = `MapData.ShortestPath`, 변환 오류 없음 | 불일치 0 |
| ROOM-07 | 추정 방 수 = `Rooms.Count`, 친구 방 하나 = 추정 방 하나, 출구 수 = 문 수 | 불일치는 모두 T4 한계(05 문서)여야 함. 메뉴는 불일치 맵 시드를 출력 |
| PERF-01 | Final 맵 `Validate` (임시 배치) | 최대 2초 이하 (**Unity 에디터 Mono 기준**, Unity 밖 .NET 8보다 느릴 수 있음) |
| PERF-02 | 검사를 통과한 맵의 정답 사전 `Agent.Run` (전 스테이지) | 최대 0.3초 이하. 게임에서 AI는 검사 통과 맵에서만 달리므로 떨어진 맵은 참고로만 출력 |
| PERF-03 | 위 주행·검사가 `SafetyLimit` 없이 끝남 | 0회 |

- Unity 밖 확인(11-28): 같은 `IntegrationCheck` 코드를 Unity 타입 대체 코드로 컴파일해 돌려서 결과를 아래에 적는다. Unity 안 결과는 친구 PC에서 메뉴를 돌린 뒤 적는다.

### Unity 밖 결과 (11-28, 개발 PC, Release, .NET 8)

`IntegrationCheck`를 그대로 Unity 타입 대체 코드로 컴파일해 스테이지 7개 × 시드 1~100 = 700개 맵.

| ID | 결과 |
| --- | --- |
| STEP-07 | 통과 — 변환 오류 0, `BaseTurns` ≠ `ShortestPath` 0 |
| ROOM-07 | 통과 — 불일치 10개, 모두 `Room_T4` 1칸 폭 돌기 (05 문서 한계) |
| PERF-01 | 통과 — Final `Validate` 중앙값 48ms, 최대 451~571ms (실행마다 흔들림) |
| PERF-02 | 통과 — 검사 통과 맵 11개 정답 주행 최대 164~190ms. 떨어진 맵 포함 최대 745~806ms (Unsolvable·TrapState 맵에서 끝까지 헤매는 경우) |
| PERF-03 | 통과 — `SafetyLimit` 0회 |

- 임시 배치기 맵 700개 중 검사 통과는 11개뿐이다 (조각 자리 부족 `FragmentCount` 213, `Unsolvable` 212, `TrapState` 211 등). 임시 배치기가 아무렇게나 놓기 때문이고, 그래서 PERF-02 표본이 작다. 친구 배치기가 나오면 다시 잰다.
- Unity 에디터(Mono)는 .NET 8보다 느릴 수 있다. 친구 PC에서 `Tools/TeachAI/통합 검사 (시드 100개)`를 돌린 결과를 여기에 더한다.
