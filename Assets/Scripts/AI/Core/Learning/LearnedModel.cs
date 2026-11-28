using System;

namespace TeachAI.Core
{
    /// <summary>시범에서 배운 것 전부: 오브젝트 사전(규칙) + 이동 습관(길 고르기용).</summary>
    public sealed class LearnedModel
    {
        public readonly KnowledgeBook Knowledge;
        public readonly HabitProfile Habits;

        public LearnedModel(KnowledgeBook knowledge, HabitProfile habits)
        {
            Knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
            Habits = habits ?? throw new ArgumentNullException(nameof(habits));
        }
    }
}
