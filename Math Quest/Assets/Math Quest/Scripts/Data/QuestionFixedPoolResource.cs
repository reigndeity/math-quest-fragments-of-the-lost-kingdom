using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Data
{
    public enum FixedPoolStrategy
    {
        All = 0,
        First = 1,
        Last = 2
    }

    [CreateAssetMenu(
        fileName = "QuestionPool_Fixed",
        menuName = "Math Quest/Resources/Question Pool (Fixed)")]
    public sealed class QuestionFixedPoolResource : QuestionPoolResource
    {
        [SerializeField] private List<QuestionResource> questions = new();

        [SerializeField] private FixedPoolStrategy strategy = FixedPoolStrategy.All;

        [Tooltip("Shuffle the order of the picked questions each time the level starts.")]
        [SerializeField] private bool shuffle;

        public override int DefaultCount => strategy == FixedPoolStrategy.All ? questions.Count : 1;

        public override void CollectAll(List<QuestionResource> into)
        {
            foreach (QuestionResource question in questions)
            {
                if (question != null)
                {
                    into.Add(question);
                }
            }
        }

        // A hand-picked list is asked as written, so the avoid list does not apply here.
        public override void Pick(List<QuestionResource> into, int countOverride = -1, ICollection<string> avoid = null)
        {
            List<QuestionResource> valid = new();
            foreach (QuestionResource question in questions)
            {
                if (question != null)
                {
                    valid.Add(question);
                }
            }

            if (valid.Count == 0)
            {
                return;
            }

            switch (strategy)
            {
                case FixedPoolStrategy.First:
                    into.Add(valid[0]);
                    return;
                case FixedPoolStrategy.Last:
                    into.Add(valid[valid.Count - 1]);
                    return;
            }

            if (shuffle)
            {
                for (int i = valid.Count - 1; i > 0; i--)
                {
                    int j = Random.Range(0, i + 1);
                    (valid[i], valid[j]) = (valid[j], valid[i]);
                }
            }

            if (countOverride >= 0 && countOverride < valid.Count)
            {
                valid.RemoveRange(countOverride, valid.Count - countOverride);
            }

            into.AddRange(valid);
        }
    }
}
