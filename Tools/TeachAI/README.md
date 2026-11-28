# TeachAI 도구 (Unity 밖)

`Assets/Scripts/AI/Core`(AI 코어)와 `Assets/Tests/AI/EditMode`(테스트)를 Unity 없이 빌드·테스트한다.
같은 `.cs` 파일을 Unity Test Runner에서도 돌린다. 명세: `docs/ai/`.

## 테스트

    dotnet test Tools/TeachAI/Tests

- Core는 netstandard2.1 + C# 9로 빌드해서 Unity에서도 컴파일되는지 확인한다.
- Unity 없이 `Assets/Scripts/AI`, `Assets/Tests` 아래에 파일·폴더를 만들었으면 커밋 전에 `.meta`를 만든다.
  이미 있는 `.meta`는 건드리지 않는다. asmdef끼리는 이름으로 참조하므로 GUID는 무작위여도 된다.

      bash Tools/TeachAI/gen-meta.sh
- 이 폴더의 csproj는 레포 `.gitignore`의 `!/Tools/**/*.csproj` 예외로 커밋된다.

## 시뮬레이터

`TeachAI_시뮬레이터.html` — 더블클릭해서 브라우저로 연다. 시나리오마다 시범 → 학습 → 시험 → 진단 → 맵 검사를 한 턴씩 재생한다.

    dotnet run --project Tools/TeachAI/Simulator     # 다시 만들기 (코어·시나리오를 바꾼 뒤)

- 엔진은 C# 코어 하나다. `Simulator`가 코어로 시나리오를 돌려 턴별 기록(`Replay`)을 JSON으로 `Simulator/template.html`에 넣는다. HTML은 재생만 한다.
- 시나리오: `Simulator/Scenarios.cs`. 사용자 맵과 테스트 맵은 벽·시작·출구가 같아야 한다 (다르면 만들기 실패).
  시범 동작 `Teach`: `R3` = 오른쪽 3번, `@x,y` = 그 칸까지 진짜 규칙의 가장 빠른 길.
- 큰 맵 시나리오는 바탕 맵(`FiveRooms`)에 `On(바탕, "x,y 기호", ...)`으로 오브젝트만 얹어 만든다. 시범 동작이 레이저·가시에 죽거나 최대 턴을 넘으면 만들기가 사유와 함께 실패한다.
- 종료 코드 = 기대 결과(성공/실패, 원인)와 다른 시나리오 수. 0이 아니면 코어 변경이 시나리오 결과를 바꾼 것.
- 장면 바로 열기: 주소 뒤에 `#s=시나리오번호&m=demo|test|truth|plain&f=턴` (예: `#s=8&m=test&f=6`). `plain` = 습관을 뺀 같은 사전으로 시험 (④ 탭).
