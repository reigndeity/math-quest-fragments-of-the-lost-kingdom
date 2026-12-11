using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Data
{
    [CreateAssetMenu(
        fileName = "QuestionResource_Act1_1",
        menuName = "Math Quest/Resources/Question Resource")]
    public sealed class QuestionResource : ScriptableObject
    {
        [Header("Identity")]
        public ActId act = ActId.Act1;

        [Tooltip("Decides which skill the characters use when this question is answered.")]
        public QuestionDifficulty difficulty = QuestionDifficulty.Easy;

        [Tooltip("One of the Act's topics, for example Components of Algebraic Expressions.")]
        public string topic;

        [Header("Question")]
        [TextArea(2, 5)] public string question;

        [Tooltip("How this question is answered.")]
        public AnswerResource answer;

        [Tooltip("Who asks this question. Empty: the level's enemy.")]
        public GuideResource askedByGuide;

        [Tooltip("Who explains the solution after a wrong answer.")]
        public GuideResource explainedByGuide;

        [Header("Dialogue (optional lines are simply skipped when empty)")]
        [Tooltip("Plays after a correct answer. Optional.")]
        [TextArea(1, 3)] public List<string> encourageDialogue = new();

        [Tooltip("Plays after a wrong answer, before the solution.")]
        [TextArea(1, 3)] public List<string> tauntDialogue = new();

        [Tooltip("Plays after a wrong answer (after the taunt, if any).")]
        [TextArea(1, 5)] public List<string> solutionDialogue = new();
    }
}
