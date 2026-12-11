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
        [Tooltip("The level played from this spot.")]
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

        [Tooltip("Where its particles draw (ignored for UI prefabs).")]
        public int sortingOrder = 50;
    }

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

        [Tooltip("A few short sentences about the act.")]
        [TextArea(3, 8)] public string story;

        [Tooltip("What the player learns in this act, one line each.")]
        public List<string> lessons = new();

        [Header("Act Selection")]
        [Tooltip("The island shown for this act on the Act Selection panel once it is unlocked.")]
        public Sprite islandSprite;

        [Tooltip("Optional. The island shown while the act is locked, for example a blacked-out version.")]
        public Sprite lockedIslandSprite;

        [Header("Levels")]
        [Tooltip("The levels of this act in play order, level 1 first, each with its place on the level map.")]
        public List<ActLevelSlot> levels = new();

        [Header("Music")]
        [Tooltip("Plays in a loop on this act's level map (the level selection screen).")]
        public AudioClip levelMapMusic;
        [Tooltip("Plays in a loop during this act's battles.")]
        public AudioClip battleMusic;

        [Header("Level map")]
        [Tooltip("The whole level map in one picture, path included, bottom (level 1) to top.")]
        [FormerlySerializedAs("mapTile")]
        public Sprite mapPicture;

        [Header("Level map banner (LevelEnvironmentHolder)")]
        [Tooltip("The banner's title, with line breaks where you want them.")]
        [TextArea(1, 3)] public string mapTitle;
        [Tooltip("The banner behind the act's title on the level map.")]
        public Sprite mapBanner;
        [Tooltip("The decoration drawn over the banner, for example Act 1's vines.")]
        public Sprite mapBannerOverlay;
        [Tooltip("The colour of the banner's title.")]
        public Color mapTitleColor = new(0f, 0f, 0f, 0f);

        [Header("Battle background (back to front)")]
        [Tooltip("The furthest layer, drawn first.")]
        public Sprite background3;
        public Sprite background2;
        public Sprite fillerGround;
        public Sprite background1;
        [Tooltip("Drawn in front of the characters.")]
        public Sprite foreground;

        [Header("Battle ambience")]
        [Tooltip("Effects spawned into Environment > AmbienceHolder for every battle of this act, each at its own depth.")]
        public List<ActAmbience> ambience = new();

        [Header("Level map ambience")]
        [Tooltip("Effects shown over this act's level map (by LevelMapAmbience in the Menu scene), drawn the same size as in battle.")]
        public List<ActAmbience> mapAmbience = new();

        private const float NoPictureTopSpace = 400f;

        /// <summary>How tall the level map is, in map units (a 1080-wide map): the Map Picture's height at that width.</summary>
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
