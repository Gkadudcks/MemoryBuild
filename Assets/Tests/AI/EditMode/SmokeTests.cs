using NUnit.Framework;

namespace TeachAI.Core.Tests
{
    /// <summary>테스트 환경(Unity Test Runner, dotnet test)이 이 어셈블리를 찾아 돌리는지 확인.</summary>
    public class SmokeTests
    {
        [Test]
        public void TestRunner_Runs_Passes()
        {
            Assert.Pass();
        }
    }
}
