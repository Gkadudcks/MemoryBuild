# AI · 맵 검사 · 걸음 수 — 구현 명세

2026-11-28 작성. 기준 문서는 `AI_학습_규칙.md`(레포 밖, 팀 공유 문서)이고, 이 명세는 그 문서를 **테스트할 수 있는 수준으로 구체화**한 것이다.
문서와 이 명세가 다르면 문서가 맞다. 문서가 애매해서 이 명세에서 정한 것은 아래 "결정 기록"에 남긴다.

## 범위

| 담당 | 내용 |
| --- | --- |
| **이 명세 (AI 담당)** | 게임 규칙 엔진, 시범 기록, 학습, 시험 주행, 이동 습관, 실패 진단, 맵 검사, 걸음 수 계산 |
| 친구 담당 (건드리지 않음) | 맵 생성기 `Assets/Scripts/Map/`, 테스트 맵 오브젝트·조각 배치, 그리기, 입력, UI |

### 확정된 전제

- 사용자 맵과 테스트 맵은 **오브젝트만 다르고 나머지(크기, 벽, 방, 통로, 시작, 출구)는 모두 같다.**
  → 기준 문서의 검사 ③(두 맵이 비슷한가)은 하지 않는다.
- 맵 모양은 친구 생성기가 만든 그대로 따른다 (시작·출구 = 반대쪽 모서리 방, 좌우 반전, 곁가지 통로 등).
- 테스트 맵의 오브젝트와 조각 3개는 친구 쪽 배치기가 놓는다. AI 쪽은 **배치가 끝난 맵을 입력으로 받아** 검사한다.
- 포탈은 이번 버전에서 제외한다.
- `Assets/Scripts/Map/` 코드는 읽기만 한다. 변환은 AI 쪽 코드에서 한다.

## 문서 구성

| 파일 | 내용 | 테스트 ID |
| --- | --- | --- |
| [01-map-input-and-steps.md](01-map-input-and-steps.md) | 맵 입력(변환·오브젝트 배치 형식), 걸음 수 | `MAP-*`, `STEP-*` |
| [02-game-rules.md](02-game-rules.md) | 진짜 규칙: 한 턴 처리, 가시·레이저 주기 | `RULE-*` |
| [03-learning.md](03-learning.md) | 시범 기록과 오브젝트 학습 | `DEMO-*`, `LEARN-*` |
| [04-test-run-and-diagnosis.md](04-test-run-and-diagnosis.md) | 믿는 규칙, 시야, 시험 주행, 실패 진단 | `VIEW-*`, `BEL-*`, `RUN-*`, `DIAG-*` |
| [05-habits.md](05-habits.md) | 방 추정, 이동 습관 기록과 사용 | `ROOM-*`, `HAB-*` |
| [06-map-validation.md](06-map-validation.md) | 맵 검사 ⓪①② | `VAL-*` |
| [07-test-plan.md](07-test-plan.md) | 테스트 환경, TDD 진행 순서, 성능 기준 | `PERF-*` |

## 구조

```
Assets/Scripts/AI/
├─ Core/                  TeachAI.Core.asmdef (No Engine References) — 순수 C#, 모든 로직
│   ├─ Grid/              Pos, Dir, Tile, GridMap, 문자 맵 파서, 바닥-위 좌표 변환
│   ├─ Rules/             GameState, Motion(가시·레이저), TrueRules
│   ├─ Demo/              Recorder, Demonstration, StepCounter
│   ├─ Learning/          Knowledge, KnowledgeBook, Learner
│   ├─ Habits/            RoomEstimator, HabitRecorder, HabitProfile, HabitScorer
│   ├─ Run/               MapView, BeliefRules, Planner, Agent, RunResult
│   ├─ Diagnosis/         Diagnoser
│   └─ Validation/        MapValidator, ValidationResult
└─ Bridge/                (asmdef 없음 → Assembly-CSharp) MapData → GridMap 얇은 어댑터
Assets/Tests/AI/EditMode/ TeachAI.Core.Tests.asmdef — Core 단위·통합 테스트
```

- Core는 `UnityEngine`을 참조하지 않는다 (netstandard2.1, C# 9). 그래서 Unity 밖 `dotnet test`로도 돌릴 수 있다.
- 친구의 `MapData`는 asmdef가 없는 Assembly-CSharp에 있어서 asmdef 어셈블리(Core, 테스트)에서 참조할 수 없다.
  그래서 **좌표 뒤집기 같은 변환 로직은 전부 Core에 두고** (`GridMapFactory.FromBottomUp`), Bridge는 `MapData`를 읽어서 넘기기만 하는 10줄 안팎의 코드로 둔다.
- TeachAI2(구버전)는 참고용이다. 각 기능의 테스트를 먼저 쓰고, 그 테스트를 통과시키는 과정에서 해당 TeachAI2 코드를 포탈만 빼고 옮겨 온다.

## 공개 API (Unity 쪽에서 부르는 것)

```csharp
GridMap  GridMapFactory.FromBottomUp(int w, int h, Func<int,int,bool> isFloor, (int x,int y) start, (int x,int y) exit,
                                     IEnumerable<ObjectPlacement> objects);
int      StepCounter.BaseTurns(GridMap map);                 // 벽만 보고 시작→출구 최단 턴
int      StepCounter.MaxDemoTurns(GridMap userMap);          // 기준 턴 + 종류 수 × 8 + 10
Recorder new Recorder(GridMap userMap)                       // 시범 기록 (Apply(dir) 매 입력)
LearnedModel Learner.Learn(Demonstration demo);              // 오브젝트 사전 + 이동 습관
RunResult    Agent.Run(GridMap testMap, LearnedModel model);  // 시험 주행
Diagnosis    Diagnoser.Diagnose(GridMap testMap, LearnedModel model);
ValidationResult MapValidator.Validate(GridMap testMap, bool parallel = true);   // WebGL 등은 parallel: false
```

## 친구에게 맡기는 것 (친구 결정을 따르고 Bridge에서 맞춤)

| 항목 | 이 명세의 처리 |
| --- | --- |
| 테스트 맵 오브젝트 배치 결과 형식 | 친구 형식이 정해지면 Bridge만 맞춘다. Core는 `GridMap`만 받는다. 그전까지 `ObjectPlacement`(01 문서)로 테스트 |
| 시범 입력 방식 (이동마다 / 끝난 뒤 한 번에) | 어느 쪽이든 `Recorder.Apply`를 이동 순서대로 부르면 된다 |
| 사용자가 오브젝트를 설치할 수 있는 칸 | 친구 UI가 정한다. Core는 엔진이 돌아가는 데 필요한 것(바닥 칸, 시작·출구 칸 아님)만 확인 |
| 테스트 맵 배치 정책 (조각 위치·서로 다른 방, 새 오브젝트 포함, 꼭 지나야 하는 통로 등) | 친구 배치기 담당. 맵 검사는 이 정책을 검사하지 않는다 (06 문서) |
| 검사에 떨어진 맵 다시 만들기 | 친구 쪽이 `ValidationResult`를 보고 다시 생성 |

## 결정 기록

| 날짜 | 결정 |
| --- | --- |
| 11-28 | 사용자 맵과 테스트 맵은 오브젝트만 다르다. 검사 ③ 없음 |
| 11-28 | 친구 생성기와 배치기를 그대로 따른다. 인터페이스도 최대한 친구 쪽에 맞춘다 |
| 11-28 | 최대 턴의 "오브젝트 종류 수" = 사용자 맵에 놓인 학습 대상 종류 수 |
| 11-28 | 배운 규칙으로 갈 곳이 없으면 "갇힘" 실패 |
| 11-28 | 습관의 "아이템" = 사용자 맵에서는 레버, 테스트 맵에서는 레버·조각 |
| 11-28 | 곁가지 통로는 방 단위 습관에서 무시 |
| 11-28 | 스테이지 7~8 새 오브젝트는 정해질 때까지 없음 |
| 11-28 | 가시 위상: T = 0, 1 올라옴, 2 내려감 / 출구 칸은 처음부터 본 것 / 본 조각은 탐색보다 먼저 / 기준 턴에서 레이저 본체는 바닥 |
| 11-28 | 검사 ②는 습관 없는 AI로 돌린다 (플레이테스트 후 재검토) |
| 11-28 | 방 추정(기둥 + 2×2), 드문 선택(< 1/k), 같은 거리 길 고르기 순서, 한도값은 05·04 문서대로 |
| 11-28 | 테스트는 Unity Test Runner + `dotnet test` 둘 다 (07 문서) |
| 11-28 | PERF-02(주행 0.3초)는 검사를 통과한 맵에서 잰다. 게임에서 AI는 검사 통과 맵에서만 달린다. 떨어진 맵 주행 시간은 참고로만 남긴다 |
