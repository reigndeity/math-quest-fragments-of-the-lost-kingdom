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

        [Tooltip("The picture behind this act's level map in the Menu (CurrentActLevelBackground). It stays still and is "
                 + "trimmed to fit the screen. Empty keeps the scene's.")]
        [FormerlySerializedAs("background")]
        public Sprite levelSelectionBackground;

        [Header("Level map art (pixel art, 1 px = 10 UI units, 108 px wide; stretched evenly to the screen's width)")]
        [Tooltip("The ground, repeated up the whole map. Its top and bottom edges must join seamlessly. No path in it: the game draws the path.")]
        public Sprite mapTile;

        [Tooltip("Optional. The start of the map, over the bottom of the ground (for example the valley's edge).")]
        public Sprite mapBottom;

        [Tooltip("Optional. The end of the map, over the top of the ground (for example the courtyard where the act's guardian waits).")]
        public Sprite mapTop;

        [Header("Path between the levels (drawn by the game, so it follows the levels wherever they are)")]
        [Tooltip("One piece of the path (a stepping stone, a footprint...), stamped along the route.")]
        public Sprite pathPiece;

        [Tooltip("Map units between one path piece and the next.")]
        [Min(10f)] public float pathSpacing = 120f;

        [Tooltip("On: each piece turns to face along the path (footprints, planks). Off: they stay upright (stones, flowers).")]
        public bool pathPiecesFollowDirection;

        [Tooltip("The path to levels not reached yet is tinted with this.")]
        public Color lockedPathColor = new(0.35f, 0.35f, 0.35f, 0.75f);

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

        /// <summary>One piece of the path, in map units.</summary>
        public struct PathPiece
        {
            public Vector2 position;
            /// <summary>Degrees, 0 pointing up the map.</summary>
            public float angle;
            /// <summary>The level this piece leads to (0 for the stretch into level 1); levels.Count past the last one.</summary>
            public int leadsTo;
        }

        /// <summary>
        /// Where the path's pieces go: a smooth curve that comes in from below the first level, passes through every level
        /// in order and runs on past the last one, with a piece every Path Spacing map units.
        /// </summary>
        public List<PathPiece> BuildPath(float runIn = 260f, float runOut = 260f)
        {
            var pieces = new List<PathPiece>();
            var spots = new List<Vector2>();
            foreach (ActLevelSlot slot in levels)
            {
                if (slot != null)
                    spots.Add(slot.mapPosition);
            }

            if (spots.Count == 0)
                return pieces;

            // Control points: a run-in below level 1, the levels, a run-out above the last level.
            var points = new List<Vector2> { spots[0] + new Vector2(0f, -runIn) };
            points.AddRange(spots);
            points.Add(spots[^1] + new Vector2(0f, runOut));

            float spacing = Mathf.Max(10f, pathSpacing);
            float carried = spacing * 0.5f; // the first piece sits half a step in
            for (int i = 0; i + 1 < points.Count; i++)
            {
                Vector2 p0 = points[Mathf.Max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Mathf.Min(points.Count - 1, i + 2)];
                Vector2 previous = p1;
                const int steps = 40;
                for (int s = 1; s <= steps; s++)
                {
                    Vector2 point = CatmullRom(p0, p1, p2, p3, s / (float)steps);
                    Vector2 step = point - previous;
                    float length = step.magnitude;
                    while (length > 0f && carried <= length)
                    {
                        Vector2 at = previous + step * (carried / length);
                        pieces.Add(new PathPiece
                        {
                            position = at,
                            angle = -Mathf.Atan2(step.x, step.y) * Mathf.Rad2Deg,
                            leadsTo = i // segment i runs into level i (segment 0 is the run-in to level 1)
                        });
                        previous = at;
                        step = point - previous;
                        length = step.magnitude;
                        carried = spacing;
                    }

                    carried -= length;
                    previous = point;
                }
            }

            return pieces;
        }

        private static Vector2 CatmullRom(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }
    }
}
