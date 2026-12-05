using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace MathQuest.Data
{
    /// <summary>One level of an act and where it sits on the act's level map.</summary>
    [Serializable]
    public sealed class ActLevelSlot
    {
        [Tooltip("The level played from this spot. Empty is a placeholder you can fill later.")]
        public LevelResource level;

        [Tooltip("Where the level sits on the map, in UI units: x from the middle of a 1080-wide map, y up from the bottom.")]
        public Vector2 mapPosition;
    }

    /// <summary>One ambience effect of an act and how deep in the battle scene it draws.</summary>
    [Serializable]
    public sealed class ActAmbience
    {
        [Tooltip("A particle effect (a Pixel Arsenal Environment effect or your own), or a UI prefab.")]
        public GameObject prefab;

        [Tooltip("Where its particles draw (ignored for UI prefabs). The Battle scene's layers are:\n"
                 + "-40 Background-3   -30 Background-2   -20 FillerGround   -10 Background-1\n"
                 + "99 Enemy   100 Player   150 speech bubbles   200 Foreground\n"
                 + "Pick a number between two layers, for example -25 between Background-2 and FillerGround, "
                 + "50 behind the characters, 120 in front of the characters but behind the speech bubbles, "
                 + "210 in front of everything.")]
        public int sortingOrder = 50;
    }

    /// <summary>
    /// One Act: its levels in play order (each with its place on the level map), and the background every
    /// one of its battles uses. Lay the map out in Math Quest > Act Level Designer.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ActResource_Act1",
        menuName = "Math Quest/Resources/Act Resource")]
    public sealed class ActResource : ScriptableObject
    {
        /// <summary>Map positions are authored for a map this wide; a wider or narrower screen scales x to match.</summary>
        public const float MapReferenceWidth = 1080f;

        public ActId act = ActId.Act1;

        public string displayName;

        [Header("About (shown on the About Act panel)")]
        [Tooltip("The name of the place, for example The Overgrown Valley of Variables.")]
        public string areaName;

        [Tooltip("A few short sentences about the act. Keep it to about 250 characters so it fits the panel.")]
        [TextArea(3, 8)] public string story;

        [Tooltip("What the player learns in this act, one line each.")]
        public List<string> lessons = new();

        [Tooltip("The levels of this act in play order, level 1 first, each with its place on the level map. Edit them in Math Quest > Act Level Designer.")]
        public List<ActLevelSlot> levels = new();

        [Tooltip("Space above the highest level on the map, so the scroll stops a little past it.")]
        [Min(0f)] public float mapTopPadding = 400f;

        [Tooltip("The picture behind this act's level map in the Menu (CurrentActLevelBackground). Empty keeps the scene's.")]
        [FormerlySerializedAs("background")]
        public Sprite levelSelectionBackground;

        [Header("Battle background (back to front)")]
        [Tooltip("The furthest layer, drawn first. Empty keeps what the Battle scene already shows.")]
        public Sprite background3;
        public Sprite background2;
        public Sprite fillerGround;
        public Sprite background1;
        [Tooltip("Drawn in front of the characters.")]
        public Sprite foreground;

        [Header("Battle ambience")]
        [Tooltip("Effects spawned into Environment > AmbienceHolder for every battle of this act, each at its own depth. "
                 + "See Sorting Order on an entry for where each number draws.")]
        public List<ActAmbience> ambience = new();

        /// <summary>How tall the level map is: the highest level plus Map Top Padding. 0 with no levels.</summary>
        public float MapHeight
        {
            get
            {
                if (levels.Count == 0)
                    return 0f;

                float top = 0f;
                foreach (ActLevelSlot slot in levels)
                {
                    if (slot != null)
                        top = Mathf.Max(top, slot.mapPosition.y);
                }

                return top + mapTopPadding;
            }
        }

        public bool Contains(LevelResource level) => levels.Exists(slot => slot != null && slot.level == level);
    }
}
