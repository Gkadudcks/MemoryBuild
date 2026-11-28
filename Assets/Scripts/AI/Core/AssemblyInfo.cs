using System.Runtime.CompilerServices;

// 테스트 어셈블리(Unity asmdef 이름 = dotnet 프로젝트 어셈블리 이름)가 internal 진입점을 쓸 수 있게 한다.
[assembly: InternalsVisibleTo("TeachAI.Core.Tests")]
