using System;
using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Data
{
    /// <summary>A pool used by a level, with an optional number of questions just for this level.</summary>
    [Serializable]
    public sealed class LevelQuestionPool
    {
        public QuestionPoolResource pool;

        [Tooltip("On: this level uses Question Count below instead of the number set on the pool itself.")]
        public bool overrideCount;

        [Tooltip("How many questions this level takes from the pool. Only used when Override Count is on.")]
        [Min(0)] public int questionCount = 1;
    }

    /// <summary>
    /// One level of an Act. For now it owns the dialogue that plays before the battle and
    /// the questions asked in it. Who speaks first is simply the order of the lines.
    /// Enemy and end dialogue will join this resource later.
    /// </summary>
    [CreateAssetMenu(
        fileName = "LevelResource_Act1_1",
        menuName = "Math Quest/Resources/Level Resource")]
    public sealed class LevelResource : ScriptableObject
    {
        public ActId act = ActId.Act1;

        [Tooltip("Who the player fights in this level. Must be a Character Resource with the Enemy role.")]
        public CharacterResource enemy;

        [Tooltip("How many hearts the enemy has in this level, which is how many right answers win it. 0 uses the enemy's "
                 + "own Max Hearts (from its Character Resource).")]
        [Min(0)] public int enemyHearts;

        /// <summary>The enemy's hearts in this level: Enemy Hearts, or the enemy's own Max Hearts when that is 0.</summary>
        public int EnemyHearts => enemyHearts > 0 ? enemyHearts : enemy != null ? enemy.maxHearts : 0;

        [Tooltip("How many hearts the player has in this level, which is how many wrong answers they can survive minus one. "
                 + "0 uses the player's own Max Hearts (from the player's Character Resource).")]
        [Min(0)] public int playerHearts;

        [Tooltip("Optional. Plays in this level's battle instead of the act's Battle Music, for example a boss theme on "
                 + "the last level. Empty: the act's Battle Music.")]
        public AudioClip battleMusic;

        /// <summary>The music for this level's battle: its own Battle Music, or the act's.</summary>
        public AudioClip BattleMusicIn(ActResource act) => battleMusic != null ? battleMusic : act != null ? act.battleMusic : null;

        [Tooltip("Plays before the battle. Each line says who speaks, so either side can go first.")]
        public List<DialogueLine> startDialogue = new();

        [Tooltip("Plays when the player defeats the enemy. It replaces the enemy's praise on the winning hit.")]
        public List<DialogueLine> victoryDialogue = new();

        [Tooltip("Plays when the enemy defeats the player. It replaces the taunt and solution on the losing hit.")]
        public List<DialogueLine> defeatDialogue = new();

        [Tooltip("Question pools, used in order. Each pool decides which of its questions are asked; tick Override Count to change how many for this level only. Mix fixed and weighted pools, for example 3 easy then 2 moderate.")]
        public List<LevelQuestionPool> questionPools = new();

        [Header("Stars")]
        [Tooltip("Finish within this many seconds of answering time for 3 stars.")]
        [Min(0f)] public float threeStarTime = 60f;

        [Tooltip("Finish within this many seconds of answering time for 2 stars. Slower than this still earns 1 star.")]
        [Min(0f)] public float twoStarTime = 120f;

        private void OnValidate()
        {
            if (enemy != null && enemy.role != CharacterRole.Enemy)
            {
                Debug.LogWarning($"{name}: '{enemy.name}' is not an Enemy character.", this);
            }

            if (twoStarTime < threeStarTime)
            {
                twoStarTime = threeStarTime;
            }
        }

        /// <summary>Stars for finishing this level in the given answering time: 3, 2, or 1 (finishing always earns 1).</summary>
        public int StarsForTime(float seconds)
        {
            if (seconds <= threeStarTime)
            {
                return 3;
            }

            return seconds <= twoStarTime ? 2 : 1;
        }

        /// <summary>
        /// Asks every pool for its picks, in order. Call once when the level starts.
        /// <paramref name="seen"/> is the texts of the questions the player has already seen (any level, this session).
        /// Each pool draws around them; when a pool has too few unseen questions left for its draw, it refills: its
        /// questions are taken out of <paramref name="seen"/> so they can be drawn again. The same question never
        /// appears twice in one run.
        /// <paramref name="minimumCount"/>: if the pools' own picks are fewer, spare questions are added after them,
        /// one per pool in turn (same pools, same order), until there are enough or the pools have nothing new left.
        /// Spares are only reached when wrong answers use up questions, so the battle never has to repeat one.
        /// </summary>
        public List<QuestionResource> BuildQuestionList(ISet<string> seen = null, int minimumCount = 0)
        {
            List<QuestionResource> result = new();
            HashSet<string> picked = new();

            foreach (LevelQuestionPool entry in questionPools)
            {
                if (entry != null && entry.pool != null)
                {
                    Draw(entry.pool, entry.overrideCount ? entry.questionCount : entry.pool.DefaultCount, seen, picked, result);
                }
            }

            // Spares: one more from each pool in turn. A pool that only has repeats left adds nothing.
            bool added = true;
            while (result.Count < minimumCount && added)
            {
                added = false;
                foreach (LevelQuestionPool entry in questionPools)
                {
                    if (result.Count >= minimumCount)
                    {
                        break;
                    }

                    if (entry != null && entry.pool != null && Draw(entry.pool, 1, seen, picked, result) > 0)
                    {
                        added = true;
                    }
                }
            }
            return result;
        }

        // Draws 'count' questions from one pool into the run, skipping seen ones and ones already in the run.
        // Refills the pool first if it has fewer unseen questions than that. Returns how many were added.
        private static int Draw(QuestionPoolResource pool, int count, ISet<string> seen, HashSet<string> picked,
            List<QuestionResource> result)
        {
            if (count <= 0)
            {
                return 0;
            }

            if (seen != null)
            {
                var all = new List<QuestionResource>();
                pool.CollectAll(all);
                var unseen = new HashSet<string>();
                foreach (QuestionResource question in all)
                {
                    if (question != null && !seen.Contains(question.question) && !picked.Contains(question.question))
                    {
                        unseen.Add(question.question);
                    }
                }

                if (unseen.Count < count)
                {
                    // Used up: the whole pool comes back (except what this run already has).
                    foreach (QuestionResource question in all)
                    {
                        if (question != null)
                        {
                            seen.Remove(question.question);
                        }
                    }
                }
            }

            var avoid = new HashSet<string>(picked);
            if (seen != null)
            {
                avoid.UnionWith(seen);
            }

            var draw = new List<QuestionResource>();
            pool.Pick(draw, count, avoid);

            int added = 0;
            foreach (QuestionResource question in draw)
            {
                if (question == null || !picked.Add(question.question))
                {
                    continue; // already in this run
                }

                result.Add(question);
                added++;
            }
            return added;
        }
    }
}
