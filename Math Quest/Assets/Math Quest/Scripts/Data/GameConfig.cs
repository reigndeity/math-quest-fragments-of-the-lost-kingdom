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
    /// Game-wide settings that are not tied to one level, act or scene. Lives at Resources/Config/GameConfig so any
    /// script can read it through <see cref="Current"/>, even before the first scene loads.
    /// </summary>
    [CreateAssetMenu(fileName = "GameConfig", menuName = "Math Quest/Game Config")]
    public sealed class GameConfig : ScriptableObject
    {
        private const string ResourceName = "Config/GameConfig";

        [Header("Performance")]
        [Tooltip("How many frames a second the game aims for. Only a target: a phone that cannot keep up runs slower. "
                 + "Android would otherwise default to 30.")]
        [SerializeField, Min(15)] private int targetFrameRate = 60;

        [Header("Battle")]
        [Tooltip("How each fighter's health is drawn in battle. Health works the same either way (whole hit points, 1 "
                 + "per wrong answer); this only changes how it is shown.")]
        [SerializeField] private HealthDisplay healthDisplay = HealthDisplay.Bar;

        public int TargetFrameRate => targetFrameRate;

        public HealthDisplay HealthDisplay => healthDisplay;

        private static GameConfig current;

        /// <summary>The project's config, or null if there is none (everything then uses its defaults).</summary>
        public static GameConfig Current => current != null ? current : current = Resources.Load<GameConfig>(ResourceName);

        /// <summary>The frame rate to aim for. 60 when there is no config.</summary>
        public static int CurrentTargetFrameRate => Current != null ? Current.targetFrameRate : 60;

        /// <summary>The health display to use. Hearts when there is no config.</summary>
        public static HealthDisplay CurrentHealthDisplay => Current != null ? Current.healthDisplay : HealthDisplay.Hearts;
    }
}
