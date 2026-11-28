# TeachAI 테스트 (Unity 밖)

`Assets/Scripts/AI/Core`(AI 코어)와 `Assets/Tests/AI/EditMode`(테스트)를 Unity 없이 빌드·테스트한다.
같은 `.cs` 파일을 Unity Test Runner에서도 돌린다. 명세: `docs/ai/`.

    dotnet test Tools/TeachAI/Tests

- Core는 netstandard2.1 + C# 9로 빌드해서 Unity에서도 컴파일되는지 확인한다.
- Unity 없이 `Assets/Scripts/AI`, `Assets/Tests` 아래에 파일·폴더를 만들었으면 커밋 전에 `.meta`를 만든다.
  이미 있는 `.meta`는 건드리지 않는다. asmdef끼리는 이름으로 참조하므로 GUID는 무작위여도 된다.

      bash Tools/TeachAI/gen-meta.sh
- 레포 `.gitignore`가 `*.csproj`를 무시하므로, 이 폴더의 csproj를 커밋하려면 `.gitignore`에 아래 줄이 필요하다.

      !/Tools/**/*.csproj
