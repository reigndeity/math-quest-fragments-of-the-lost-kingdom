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
        [Tooltip("The name of the place, for example The Overgrown Valley of Variables. Also the title on the level map's banner.")]
        public string areaName;

        [Tooltip("A few short sentences about the act. Keep it to about 250 characters so it fits the panel.")]
        [TextArea(3, 8)] public string story;

        [Tooltip("What the player learns in this act, one line each.")]
        public List<string> lessons = new();

        [Header("Act Selection")]
        [Tooltip("The island shown for this act on the Act Selection panel once it is unlocked. Empty keeps the panel's own island.")]
        public Sprite islandSprite;

        [Tooltip("Optional. The island shown while the act is locked, for example a blacked-out version. "
                 + "Empty: the Island Sprite is shown under LockedTint's colour instead.")]
        public Sprite lockedIslandSprite;

        [Header("Levels")]
        [Tooltip("The levels of this act in play order, level 1 first, each with its place on the level map. Edit them in Math Quest > Act Level Designer.")]
        public List<ActLevelSlot> levels = new();

        [Header("Music")]
        [Tooltip("Plays in a loop on this act's level map (the level selection screen).")]
        public AudioClip levelMapMusic;
        [Tooltip("Plays in a loop during this act's battles. A level can play its own instead (its Battle Music).")]
        public AudioClip battleMusic;

        [Header("Level map")]
        [Tooltip("The whole level map in one picture, path included, bottom (level 1) to top. Pixel art 108 px wide, "
                 + "1 px = 10 UI units: it is stretched evenly to the screen's width, and the map is exactly as tall as it, "
                 + "so the scroll stops at its top edge. Place the levels on its path in Math Quest > Act Level Designer.")]
        [FormerlySerializedAs("mapTile")]
        public Sprite mapPicture;

        [Header("Level map banner (LevelEnvironmentHolder)")]
        [Tooltip("The banner's title, with line breaks where you want them. Empty uses the Area Name.")]
        [TextArea(1, 3)] public string mapTitle;
        [Tooltip("The banner behind the act's title on the level map. Empty keeps the scene's own.")]
        public Sprite mapBanner;
        [Tooltip("The decoration drawn over the banner, for example Act 1's vines. Empty keeps the scene's own.")]
        public Sprite mapBannerOverlay;
        [Tooltip("The colour of the banner's title. Fully transparent (the default) keeps the scene's own colour.")]
        public Color mapTitleColor = new(0f, 0f, 0f, 0f);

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

        [Header("Level map ambience")]
        [Tooltip("Effects shown over this act's level map (by LevelMapAmbience in the Menu scene), drawn the same size as in "
                 + "battle. Sorting Order only orders them among themselves here.")]
        public List<ActAmbience> mapAmbience = new();

        /// <summary>Map height used when there is no Map Picture yet: this much above the highest level.</summary>
        private const float NoPictureTopSpace = 400f;

        /// <summary>
        /// How tall the level map is, in map units (a 1080-wide map): the Map Picture's height at that width. Without a
        /// picture, the highest level plus a little space. 0 with neither.
        /// </summary>
        public float MapHeight
        {
            get
            {
                if (mapPicture != null && mapPicture.rect.width > 0f)
                {
                    return mapPicture.rect.height * MapReferenceWidth / mapPicture.rect.width;
                }

                if (levels.Count == 0)
                {
                    return 0f;
                }

                float top = 0f;
                foreach (ActLevelSlot slot in levels)
                {
                    if (slot != null)
                    {
                        top = Mathf.Max(top, slot.mapPosition.y);
                    }
                }

                return top + NoPictureTopSpace;
            }
        }

        public bool Contains(LevelResource level) => levels.Exists(slot => slot != null && slot.level == level);
    }
}
