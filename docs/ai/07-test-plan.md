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
| 14 | 습관 사용 | HAB-07~12 | 새로 작성 |
| 15 | Bridge + 통합·성능 | STEP-07, ROOM-07, PERF-* | 새로 작성 |

1~11단계가 끝나면 습관 없이도 "가르치기 → 시험 → 진단 → 맵 검사" 전체가 돌아간다. 습관(12~14)은 그 위에 얹는다.

## 성능 기준 (측정 후 확정)

| ID | 대상 | 기준 |
| --- | --- | --- |
| PERF-01 | Final 크기(40×36) 맵, 레버 3개, 오브젝트 4종 `MapValidator.Validate` | 1회 2초 이하 (Release, 개발 PC) |
| PERF-02 | 같은 맵 `Agent.Run` 1회 | 0.3초 이하 |
| PERF-03 | `Planner` 상태 수 | 한도(200만) 안에서 끝남 |

기준을 넘으면: 계획기의 상태 키 사전을 배열로 바꾸기, 탐색 계획을 매 턴 새로 하지 않고 믿음이 바뀔 때만 하기, ② 검사의 주행을 병렬로 돌리기 순으로 검토한다.
