using System;
using System.Collections.Generic;
using System.Linq;

namespace TeachAI.Core
{
    public sealed class Diagnosis
    {
        /// <summary>테스트 맵에 있는 종류 중 배운 것이 정답과 다른 종류.</summary>
        public readonly IReadOnlyList<CellType> Wrong;
        /// <summary>실패 원인으로 판정된 종류.</summary>
        public readonly IReadOnlyList<CellType> Culprits;
        /// <summary>하나씩 고쳐서는 안 되고 한꺼번에 고쳐야 성공함.</summary>
        public readonly bool MultipleWrong;
        /// <summary>화면에 보여 줄 줄들.</summary>
        public readonly IReadOnlyList<string> Lines;

        public Diagnosis(IReadOnlyList<CellType> wrong, IReadOnlyList<CellType> culprits, bool multipleWrong, IReadOnlyList<string> lines)
        {
            Wrong = wrong; Culprits = culprits; MultipleWrong = multipleWrong; Lines = lines;
        }
    }

    /// <summary>
    /// 실패 진단: 테스트 맵에 있는 오브젝트마다 "이것만 제대로 알았다면 성공했을까?"를 다시 돌려 본다.
    /// 하나씩 고쳐서 안 되면 오답을 한꺼번에 고쳐 본다. 습관은 바꾸지 않는다 (습관은 실패 원인이 될 수 없음).
    /// 명세: docs/ai/04-test-run-and-diagnosis.md §5
    /// </summary>
    public static class Diagnoser
    {
        public const string MultipleLine = "여러 오브젝트를 함께 잘못 배워서 실패했어요.";
        public const string NotFoundLine = "원인을 찾지 못했어요 (맵을 풀 수 없거나 검사 오류).";

        /// <summary>습관 없이 진단 (맵 검사 등).</summary>
        public static Diagnosis Diagnose(GridMap testMap, KnowledgeBook learned)
        {
            if (learned == null) throw new ArgumentNullException(nameof(learned));
            return Diagnose(testMap, new LearnedModel(learned, HabitProfile.Empty));
        }

        /// <summary>사용자의 습관은 그대로 두고 사전만 하나씩 고쳐 본다 (습관은 실패 원인이 될 수 없음).</summary>
        public static Diagnosis Diagnose(GridMap testMap, LearnedModel model)
        {
            if (testMap == null) throw new ArgumentNullException(nameof(testMap));
            if (model == null) throw new ArgumentNullException(nameof(model));
            var learned = model.Knowledge;
            bool Succeeds(KnowledgeBook book) => Agent.Run(testMap, new LearnedModel(book, model.Habits)).Success;
            var truth = KnowledgeBook.Truth();
            var wrong = KindsOnMap(testMap).Where(t => !learned.Get(t).Equals(truth.Get(t))).ToList();

            var culprits = wrong.Where(t => Succeeds(learned.With(t, truth.Get(t)))).ToList();
            bool multiple = false;
            if (culprits.Count == 0 && wrong.Count > 1 && Succeeds(FixAll(learned, wrong, truth)))
            {
                multiple = true;
                culprits = wrong;
            }

            var lines = new List<string>();
            if (multiple) lines.Add(MultipleLine);
            foreach (var t in culprits)
                lines.Add(CellTypes.Name(t) + " ─ 배운 것: " + KnowledgeText.Describe(t, learned.Get(t))
                        + "  |  실제: " + KnowledgeText.Describe(t, truth.Get(t)));
            if (culprits.Count == 0) lines.Add(NotFoundLine);
            return new Diagnosis(wrong, culprits, multiple, lines);
        }

        private static KnowledgeBook FixAll(KnowledgeBook learned, IEnumerable<CellType> kinds, KnowledgeBook truth)
        {
            var book = learned;
            foreach (var t in kinds) book = book.With(t, truth.Get(t));
            return book;
        }

        private static IEnumerable<CellType> KindsOnMap(GridMap map)
        {
            return CellTypes.Learnable.Where(t => map.AllPositions().Any(p => map[p].Type == t));
        }
    }
}
