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
        const string TemplateFolder = "Assets/MapTemplates";
        const string StartTemplateName = "Room_Start";

        [MenuItem("Tools/TeachAI/통합 검사 (시드 20개)")]
        static void RunQuick() { Run(20); }

        [MenuItem("Tools/TeachAI/통합 검사 (시드 100개)")]
        static void RunFull() { Run(100); }

        static void Run(int seeds)
        {
            var shapes = new List<RoomShape>();
            RoomShape start = null;
            foreach (var guid in AssetDatabase.FindAssets("t:RoomTemplate", new[] { TemplateFolder }))
            {
                var t = AssetDatabase.LoadAssetAtPath<RoomTemplate>(AssetDatabase.GUIDToAssetPath(guid));
                var shape = t != null ? t.ToShape() : null;
                if (shape == null) { Debug.LogWarning("[TeachAI] 템플릿을 읽을 수 없음: " + AssetDatabase.GUIDToAssetPath(guid)); continue; }
                if (t.name == StartTemplateName) start = shape; else shapes.Add(shape);
            }
            if (shapes.Count == 0) { Debug.LogError("[TeachAI] " + TemplateFolder + " 에 방 템플릿이 없음"); return; }

            var results = new List<IntegrationResult>();
            int genFail;
            try { genFail = Collect(shapes, start, seeds, results); }
            finally { EditorUtility.ClearProgressBar(); }

            if (results.Count == 0) { Debug.LogError("[TeachAI] 만든 맵이 없음 (생성 실패 " + genFail + ")"); return; }
            string text = IntegrationCheck.Summarize(results) + (genFail > 0 ? "  (생성 실패 " + genFail + "개)\n" : "");
            bool failed = text.Contains("[실패]");
            if (failed) Debug.LogError(text); else Debug.Log(text);
        }

        /// <summary>맵을 만들어 검사하고 결과를 results 에 더한다. 생성 실패 수를 돌려준다. 취소하면 거기까지만.</summary>
        static int Collect(List<RoomShape> shapes, RoomShape start, int seeds, List<IntegrationResult> results)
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
                    var md = new MapGenerator().Generate(settings, shapes, seed, start);
                    if (md == null) { genFail++; continue; }
                    results.Add(IntegrationCheck.Check(md, settings.label));
                }
            return genFail;
        }
    }
}
