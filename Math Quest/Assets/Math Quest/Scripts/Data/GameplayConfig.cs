using UnityEngine;

namespace MathQuest.Data
{
    public enum HealthDisplay
    {
        /// <summary>One heart per hit point (the HealthHearts prefab).</summary>
        Hearts,
        /// <summary>A health bar with a heart at its start (the Healthbar prefab).</summary>
        Bar
    }

    /// <summary>
    /// Game-wide choices that are not tied to one level or act. Lives at Resources/GameplayConfig so any scene can read
    /// it through <see cref="Current"/>. Health works the same either way (whole hit points, 1 per wrong answer);
    /// Health Display only changes how it is drawn.
    /// </summary>
    [CreateAssetMenu(fileName = "GameplayConfig", menuName = "Math Quest/Gameplay Config")]
    public sealed class GameplayConfig : ScriptableObject
    {
        private const string ResourceName = "GameplayConfig";

        [Tooltip("How each fighter's health is drawn in battle.")]
        [SerializeField] private HealthDisplay healthDisplay = HealthDisplay.Bar;

        public HealthDisplay HealthDisplay => healthDisplay;

        private static GameplayConfig current;

        /// <summary>The project's config, or null if none is in a Resources folder (everything then uses its defaults).</summary>
        public static GameplayConfig Current => current != null ? current : current = Resources.Load<GameplayConfig>(ResourceName);

        /// <summary>The health display to use. Hearts when there is no config.</summary>
        public static HealthDisplay CurrentHealthDisplay => Current != null ? Current.healthDisplay : HealthDisplay.Hearts;
    }
}
