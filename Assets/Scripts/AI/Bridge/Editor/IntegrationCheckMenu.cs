using System.Collections.Generic;
using MemoryLabyrinth.Map;
using UnityEditor;
using UnityEngine;

namespace TeachAI.Bridge.EditorTools
{
    /// <summary>
    /// 메뉴 Tools/TeachAI/통합 검사 — 친구 생성기로 스테이지 기본값 × 시드 맵을 만들어 STEP-07·ROOM-07·PERF를 확인한다.
    /// 명세: docs/ai/07-test-plan.md "15단계"
    /// </summary>
    public static class IntegrationCheckMenu
    {
        [MenuItem("Tools/TeachAI/통합 검사 (시드 20개)")]
        static void RunQuick() { Run(20); }

        [MenuItem("Tools/TeachAI/통합 검사 (시드 100개)")]
        static void RunFull() { Run(100); }

        static void Run(int seeds)
        {
            // 맵 생성기 개편(12/2): 방 템플릿이 없어지고 방은 모두 직사각형 → 템플릿 읽기 제거
            var results = new List<IntegrationResult>();
            int genFail;
            try { genFail = Collect(seeds, results); }
            finally { EditorUtility.ClearProgressBar(); }

            if (results.Count == 0) { Debug.LogError("[TeachAI] 만든 맵이 없음 (생성 실패 " + genFail + ")"); return; }
            string text = IntegrationCheck.Summarize(results) + (genFail > 0 ? "  (생성 실패 " + genFail + "개)\n" : "");
            bool failed = text.Contains("[실패]");
            if (failed) Debug.LogError(text); else Debug.Log(text);
        }

        /// <summary>맵을 만들어 검사하고 결과를 results 에 더한다. 생성 실패 수를 돌려준다. 취소하면 거기까지만.</summary>
        static int Collect(int seeds, List<IntegrationResult> results)
        {
            var stages = StageMapSettings.Defaults();
            int total = stages.Length * seeds, done = 0, genFail = 0;
            foreach (var settings in stages)
                for (int seed = 1; seed <= seeds; seed++, done++)
                {
                    if (EditorUtility.DisplayCancelableProgressBar("TeachAI 통합 검사", settings.label + " seed " + seed, done / (float)total))
                    {
                        Debug.LogWarning("[TeachAI] 통합 검사 취소됨 — 여기까지 결과만 요약");
                        return genFail;
                    }
                    var md = new MapGenerator().Generate(settings, seed);
                    if (md == null) { genFail++; continue; }
                    results.Add(IntegrationCheck.Check(md, settings.label));
                }
            return genFail;
        }
    }
}
