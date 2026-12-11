using System.Collections.Generic;
using MathQuest.Data;

namespace MathQuest.Core.Save
{
    /// <summary>
    /// The level the player picked on the level map, carried over into the Battle scene.
    /// Empty when the Battle scene is opened directly, so it falls back to its own Inspector values.
    /// </summary>
    public static class LevelSession
    {
        public static ActResource Act { get; private set; }
        public static LevelResource Level { get; private set; }

        public static bool HasSelection => Act != null && Level != null;

        public static void Set(ActResource act, LevelResource level)
        {
            Act = act;
            Level = level;
        }

        public static void Clear()
        {
            Act = null;
            Level = null;
        }

        // The level just won, on the way back to the level map, so its stars can pop in there once.
        private static LevelResource justWon;

        /// <summary>Called when leaving a won battle for the level map.</summary>
        public static void MarkJustWon(LevelResource level) => justWon = level;

        /// <summary>The level just won (then forgets it, so it is only celebrated once), or null.</summary>
        public static LevelResource TakeJustWon()
        {
            LevelResource level = justWon;
            justWon = null;
            return level;
        }

        // Every question shown so far (battle and practice), by text, across all levels. A level draws around these,
        // so the player does not meet a question again until its pool has been used up and refills.
        // Kept for as long as the game runs; it does not need to survive closing the game.
        private static readonly HashSet<string> Seen = new();

        /// <summary>The texts of every question shown this session. Levels draw around them, and refill a pool by removing its texts.</summary>
        public static ISet<string> SeenQuestions => Seen;

        /// <summary>Remembers that the player has now seen this question.</summary>
        public static void MarkSeen(QuestionResource question)
        {
            if (question != null && !string.IsNullOrEmpty(question.question))
            {
                Seen.Add(question.question);
            }
        }

        /// <summary>Forgets every seen question (used when the game data is reset).</summary>
        public static void ForgetQuestions() => Seen.Clear();
    }
}
