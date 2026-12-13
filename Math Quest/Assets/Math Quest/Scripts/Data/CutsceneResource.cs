using System;
using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Data
{
    /// <summary>Who says a cutscene line: the player, or the cutscene's character (for example the old man).</summary>
    public enum CutsceneSpeaker
    {
        Player = 0,
        Character = 1,
    }

    /// <summary>The character's face while a line plays.</summary>
    public enum CutscenePose
    {
        Calm = 0,
        Smile = 1,
        Excited = 2,
    }

    /// <summary>An extra played on the character as the line starts.</summary>
    public enum CutsceneEffect
    {
        None = 0,
        Sigh = 1,
        Exclaim = 2,
    }

    /// <summary>One line of a cutscene: who says it, what, and (for the character) how.</summary>
    [Serializable]
    public struct CutsceneLine
    {
        public CutsceneSpeaker speaker;

        [TextArea(1, 4)]
        public string text;

        [Tooltip("The character's face for this line. On the player's lines the character keeps the face it had.")]
        public CutscenePose pose;

        [Tooltip("Sigh: a puff drifts away. Exclaim: the sparkle lines burst out. Only for the character's lines.")]
        public CutsceneEffect effect;
    }

    /// <summary>
    /// A dialogue scene between the player and a story character, played over a blur before a level's battle. The
    /// player's picture follows the character they picked (boy or girl).
    /// </summary>
    [CreateAssetMenu(
        fileName = "CutsceneResource_Act1_1",
        menuName = "Math Quest/Resources/Cutscene Resource")]
    public sealed class CutsceneResource : ScriptableObject
    {
        [Header("Character")]
        [Tooltip("Shown while the character's face is Calm.")]
        public Sprite calmSprite;
        [Tooltip("Shown while the character's face is Smile.")]
        public Sprite smileSprite;
        [Tooltip("Shown while the character's face is Excited.")]
        public Sprite excitedSprite;

        [Header("Effects")]
        [Tooltip("The puff for the Sigh effect.")]
        public Sprite sighSprite;
        [Tooltip("The sparkle lines for the Exclaim effect.")]
        public Sprite exclaimSprite;

        [Header("Dialogue")]
        public List<CutsceneLine> lines = new();

        public Sprite SpriteFor(CutscenePose pose)
        {
            Sprite chosen = pose switch
            {
                CutscenePose.Calm => calmSprite,
                CutscenePose.Excited => excitedSprite,
                _ => smileSprite,
            };

            return chosen != null ? chosen : smileSprite != null ? smileSprite : calmSprite;
        }
    }
}
