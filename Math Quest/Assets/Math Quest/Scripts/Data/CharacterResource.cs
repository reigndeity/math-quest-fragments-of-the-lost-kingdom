using System;
using System.Collections.Generic;
using MathQuest.Core.Save;
using UnityEngine;

namespace MathQuest.Data
{
    /// <summary>The skill this character uses against questions of one difficulty.</summary>
    [Serializable]
    public sealed class DifficultySkill
    {
        public QuestionDifficulty difficulty;
        public SkillResource skill;
    }

    [CreateAssetMenu(
        fileName = "CharacterResource_Enemy",
        menuName = "Math Quest/Resources/Character Resource")]
    public sealed class CharacterResource : ScriptableObject
    {
        [Tooltip("Player or Enemy. Decides which side of the battle scene this character is shown on.")]
        public CharacterRole role = CharacterRole.Enemy;

        [Tooltip("Shown in the character's stats box.")]
        public string displayName = "NAME";

        [Tooltip("How many hearts this character starts the battle with.")]
        [Min(1)] public int maxHearts = 3;

        [Tooltip("The character prefab (for example Player_Boy).")]
        public GameObject characterPrefab;

        [Tooltip("Player only: the prefab used when the player picked the girl (Player_Girl).")]
        public GameObject girlPrefab;

        [Tooltip("How big the character is drawn in battle (1 = the prefab's own size).")]
        [Min(0.1f)] public float modelScale = 1f;

        [Tooltip("Moves the character from its usual spot in battle, in UI units (10 = one art pixel; +Y up, +X right).")]
        public Vector2 modelOffset;

        [Tooltip("The dissolve used when this character is defeated: one of the PixelDissolve materials (Fire, Nature, Shadow, Frost...).")]
        public Material defeatDissolve;

        [Tooltip("The picture shown on the question when this character is the one asking.")]
        public Sprite askerSprite;

        [Tooltip("The skills for each question difficulty: the player uses one when answering right, the enemy when the player answers wrong.")]
        public List<DifficultySkill> skills = new();

        /// <summary>
        /// The prefab to show: the girl's when the player picked her (and one is set), otherwise Character Prefab.
        /// </summary>
        public GameObject GetPrefab(PlayerCharacter chosen)
        {
            if (role == CharacterRole.Player && chosen == PlayerCharacter.Girl && girlPrefab != null)
            {
                return girlPrefab;
            }

            return characterPrefab;
        }

        /// <summary>A skill for a difficulty (a random one if there are several), or null if none is set.</summary>
        public SkillResource GetSkill(QuestionDifficulty difficulty)
        {
            var matches = new List<SkillResource>();
            foreach (DifficultySkill entry in skills)
            {
                if (entry != null && entry.difficulty == difficulty && entry.skill != null)
                {
                    matches.Add(entry.skill);
                }
            }

            return matches.Count == 0 ? null : matches[UnityEngine.Random.Range(0, matches.Count)];
        }
    }
}
