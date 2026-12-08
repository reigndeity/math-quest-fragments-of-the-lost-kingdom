using System.Collections.Generic;
using MathQuest.Data;
using TMPro;
using System.Collections;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace MathQuest.UI
{
    /// <summary>
    /// Shows an act's level map inside a scroll area. Put it on the area the levels scroll in (for example
    /// LevelScrollArea): it adds a Scroll Rect and a Rect Mask 2D there if they are missing, and makes a
    /// "LevelMapContent" child that holds the levels. The area itself keeps its size; only the content
    /// inside it grows with the act.
    ///
    /// One Level prefab is spawned per level at the spot saved on the ActResource (laid out in
    /// Math Quest > Act Level Designer). The content is as tall as the highest level plus the act's
    /// Top Padding, so the scroll stops there. Optionally sets an Image (like CurrentActLevelBackground)
    /// to the act's background, so the same scene works for every act.
    ///
    /// Which levels are open, and their stars and best times, come from the save (SaveSystem).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RectTransform))]
    public sealed class LevelMapView : MonoBehaviour
    {
        private const string ContentName = "LevelMapContent";

        [Tooltip("The act shown when the scene starts. Later the act selection screen will choose it with Show().")]
        [SerializeField] private ActResource act;
        [Tooltip("Spawned once per level.")]
        [SerializeField] private GameObject levelPrefab;
        [Tooltip("The TextMeshPro child of the Level prefab that shows the level number.")]
        [SerializeField] private string numberTextName = "CurrentLevelText";
        [Tooltip("Optional. Its sprite is set to the act's background when the act is shown (for example CurrentActLevelBackground).")]
        [SerializeField] private Image actBackground;
        [Tooltip("Whenever the map is shown (also when coming back from a battle), scroll so the current level, the newest open one, is in the middle. Levels near the start or the end of the map stop at the edge.")]
        [FormerlySerializedAs("startAtBottom")]
        [SerializeField] private bool centerOnCurrentLevel = true;
        [SerializeField] private float scrollSensitivity = 30f;
        [Tooltip("How far, in UI units, levels fade out at the top and bottom edges of the scroll area instead of being cut off. 0 is a hard edge.")]
        [SerializeField, Min(0)] private int edgeFade = 120;
        [Tooltip("Optional, only for the Act Level Designer: UI drawn over the scroll area, like the act banner "
                 + "(LevelEnvironmentHolder). The designer shades where each one covers the map, so levels can be placed clear of it.")]
        [SerializeField] private RectTransform[] coveredBy = new RectTransform[0];

        [Header("Back from a won battle: that level's stars pop in, like on the results panel")]
        [Tooltip("Seconds after the loading transition has cleared before the first star pops in.")]
        [SerializeField, Min(0f)] private float starsStartDelay = 0.25f;
        [Tooltip("Seconds between one star popping in and the next one starting.")]
        [SerializeField, Min(0f)] private float starInterval = 0.3f;
        [Tooltip("How long one star takes to settle.")]
        [SerializeField, Min(0.01f)] private float starPopDuration = 0.25f;
        [Tooltip("The scale a star starts at when it pops in. It then eases down to its normal size.")]
        [SerializeField, Min(1f)] private float starPopStartScale = 1.5f;

        private readonly List<GameObject> spawned = new();
        private readonly List<LevelNode> nodes = new();
        private RectTransform rectTransform;
        private RectTransform content;

        public ActResource Act => act;

        /// <summary>The scroll area: the visible window the map scrolls in. Its size is never changed.</summary>
        public RectTransform Area => rectTransform != null ? rectTransform : rectTransform = (RectTransform)transform;

        public IReadOnlyList<GameObject> SpawnedLevels => spawned;

        /// <summary>UI drawn over the scroll area (like the act banner), for the Act Level Designer.</summary>
        public IReadOnlyList<RectTransform> CoveredBy => coveredBy;
        public IReadOnlyList<LevelNode> Nodes => nodes;

        /// <summary>The selected level, or null. Always an unlocked or completed one.</summary>
        public LevelNode Selected { get; private set; }

        /// <summary>The selection changed. The Proceed button will listen to this.</summary>
        public event System.Action<LevelNode> SelectionChanged;

        /// <summary>An unlocked or finished level was tapped (even if it was already selected). Opens its info panel.</summary>
        public event System.Action<LevelNode> LevelClicked;

        /// <summary>A locked level was tapped. Nothing listens yet: a hook for a later shake or sound.</summary>
        public event System.Action<LevelNode> LockedLevelTapped;

        private void Start()
        {
            if (act != null)
                Show(act);
        }

        /// <summary>Clears the map and shows this act's levels.</summary>
        public void Show(ActResource actToShow, bool editorPreview = false)
        {
            act = actToShow;
            Clear();
            if (act == null)
                return;

            if (actBackground != null && act.levelSelectionBackground != null)
            {
                actBackground.sprite = act.levelSelectionBackground;

                // The backdrop covers the screen and is trimmed to fit (never stretched): an Aspect Ratio Fitter set to
                // Envelope Parent on it does that, as long as it knows the picture's shape.
                Rect r = act.levelSelectionBackground.rect;
                if (actBackground.TryGetComponent(out AspectRatioFitter fitter) && r.height > 0f)
                    fitter.aspectRatio = r.width / r.height;
            }

            if (levelPrefab == null)
                return;

            RectTransform map = EnsureContent(editorPreview);
            EnsureScrolling(map);
            float mapHeight = SizeContent(map);
            ShowMapArt(map, editorPreview, mapHeight);
            ShowPath(map, editorPreview);

            float scale = MapScale;

            for (int i = 0; i < act.levels.Count; i++)
            {
                ActLevelSlot slot = act.levels[i];
                if (slot == null)
                    continue;

                GameObject level = Instantiate(levelPrefab, map, false);
                level.name = $"Level {i + 1}";
                if (editorPreview)
                    level.hideFlags = HideFlags.DontSave; // a preview is never saved into the scene

                var rect = (RectTransform)level.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f); // bottom middle of the map
                rect.anchoredPosition = slot.mapPosition * scale; // evenly, so it stays on its spot of the map art

                if (level.TryGetComponent(out LevelNode node))
                {
                    node.Setup(i, slot.level);
                    node.Clicked += tapped =>
                    {
                        Select(tapped);
                        LevelClicked?.Invoke(tapped);
                    };
                    node.LockedClicked += tapped => LockedLevelTapped?.Invoke(tapped);
                    nodes.Add(node);
                }
                else
                {
                    SetNumber(level.transform, i + 1);
                }

                spawned.Add(level);
            }

            ApplyProgress();
            TintPath();
            Select(CurrentLevel());
            if (!editorPreview)
                CelebrateJustWon();

            if (editorPreview)
            {
                ScrollToBottom(); // the Act Level Designer preview always starts at level 1
            }
            else if (centerOnCurrentLevel)
            {
                CenterOnCurrentLevel();

                // The layout of a map that was just built (or just switched on) can still settle for a frame.
                if (isActiveAndEnabled)
                    StartCoroutine(CenterNextFrame());
            }
        }

        /// <summary>Selects this level (and unselects the last one). Locked levels and null are ignored.</summary>
        public void Select(LevelNode node)
        {
            if (node == null || !node.CanSelect || node == Selected)
                return;

            if (Selected != null)
                Selected.SetSelected(false);

            Selected = node;
            Selected.SetSelected(true);
            SelectionChanged?.Invoke(Selected);
        }

        // Levels unlock strictly in order, from the save: a finished level shows its best stars and time, the first
        // level that is not finished (after a finished one) is unlocked, everything after is locked. A spot with no
        // level made yet is always locked.
        private void ApplyProgress()
        {
            bool previousFinished = true; // the first level is always open
            for (int i = 0; i < nodes.Count; i++)
            {
                LevelNode node = nodes[i];
                if (node.Level == null)
                {
                    node.SetProgress(LevelNodeState.Locked);
                    previousFinished = false;
                    continue;
                }

                LevelRecord record = SaveSystem.GetLevel(node.Level);
                if (record != null)
                {
                    node.SetProgress(LevelNodeState.Completed, record.stars, record.bestTime);
                    previousFinished = true;
                }
                else if (previousFinished)
                {
                    node.SetProgress(LevelNodeState.Unlocked);
                    previousFinished = false;
                }
                else
                {
                    node.SetProgress(LevelNodeState.Locked);
                }
            }
        }

        /// <summary>Reads the save again (after a win or a reset) and updates every level.</summary>
        public void RefreshProgress()
        {
            if (nodes.Count == 0)
                return;

            ApplyProgress();
            TintPath();

            if (Selected != null && !Selected.CanSelect)
                Selected = null;

            Select(CurrentLevel());
        }

        private void OnEnable()
        {
            SaveSystem.Changed += RefreshProgress;
            RefreshProgress(); // coming back to the map after a battle
            if (nodes.Count > 0)
                CelebrateJustWon();

            // The map is on screen again (for example after a battle): scroll to where the player is up to.
            if (centerOnCurrentLevel && nodes.Count > 0)
                StartCoroutine(CenterNextFrame());
        }

        private void OnDisable()
        {
            SaveSystem.Changed -= RefreshProgress;
        }

        // Back from a won battle: that level's stars are hidden straight away and pop in once the loading transition
        // has cleared. Only once per win.
        private void CelebrateJustWon()
        {
            LevelResource won = LevelSession.TakeJustWon();
            if (won == null || !isActiveAndEnabled)
                return;

            LevelNode node = nodes.Find(n => n.Level == won && n.State == LevelNodeState.Completed);
            if (node == null || node.Stars == 0)
                return;

            node.HideStarsForPopIn();
            StartCoroutine(PopInStarsAfterTransition(node));
        }

        private IEnumerator PopInStarsAfterTransition(LevelNode node)
        {
            yield return null; // the transition may only start covering the screen this frame
            while (MathQuest.Bootstrap.ScreenTransition.IsRunning)
                yield return null;

            yield return new WaitForSecondsRealtime(starsStartDelay);
            // Run on the level itself, so it simply stops if the map is rebuilt meanwhile.
            if (node != null && node.isActiveAndEnabled)
                node.StartCoroutine(node.PopInStars(starInterval, starPopDuration, starPopStartScale));
        }

        // The level to preselect: the newest unlocked one, or the last finished one if every level is done.
        private LevelNode CurrentLevel()
        {
            LevelNode lastCompleted = null;
            foreach (LevelNode node in nodes)
            {
                if (node.State == LevelNodeState.Unlocked)
                    return node;
                if (node.State == LevelNodeState.Completed)
                    lastCompleted = node;
            }

            return lastCompleted;
        }

        /// <summary>Removes the levels this view spawned.</summary>
        public void Clear()
        {
            foreach (GameObject level in spawned)
                DestroyObject(level);
            spawned.Clear();
            nodes.Clear();
            Selected = null;

            // A preview left over from before a script reload (no longer in the list above).
            if (!Application.isPlaying)
            {
                Transform map = transform.Find(ContentName);
                if (map != null && (map.gameObject.hideFlags & HideFlags.DontSave) != 0)
                {
                    DestroyImmediate(map.gameObject);
                    content = null;
                }
                else if (map != null)
                {
                    for (int i = map.childCount - 1; i >= 0; i--)
                    {
                        GameObject child = map.GetChild(i).gameObject;
                        if ((child.hideFlags & HideFlags.DontSave) != 0)
                            DestroyImmediate(child);
                    }
                }
            }
        }

        private IEnumerator CenterNextFrame()
        {
            yield return null; // after the canvas has laid the map out
            CenterOnCurrentLevel();
        }

        /// <summary>Scrolls so the current level (the newest open one, or the last finished one) is in the middle.</summary>
        public void CenterOnCurrentLevel()
        {
            LevelNode current = CurrentLevel();
            if (current != null)
                CenterOn(current);
        }

        /// <summary>Scrolls so this level is in the middle of the scroll area (it stops at the edge near the ends of the map).</summary>
        public void CenterOn(LevelNode node)
        {
            if (node == null || content == null || !TryGetComponent(out ScrollRect scroll))
                return;

            Canvas.ForceUpdateCanvases();

            float areaHeight = Area.rect.height;
            float scrollable = content.rect.height - areaHeight; // how far the map can move
            scroll.StopMovement();

            if (scrollable <= 0.01f)
            {
                scroll.verticalNormalizedPosition = 0f; // the whole map fits: nothing to scroll
                return;
            }

            // The level's middle, measured up from the bottom of the map.
            RectTransform rect = (RectTransform)node.transform;
            float fromBottom = content.InverseTransformPoint(rect.TransformPoint(rect.rect.center)).y - content.rect.yMin;

            // 0 is the bottom of the map, 1 the top. The visible window is areaHeight tall.
            scroll.verticalNormalizedPosition = Mathf.Clamp01((fromBottom - areaHeight * 0.5f) / scrollable);
        }

        public void ScrollToBottom()
        {
            if (!TryGetComponent(out ScrollRect scroll))
                return;

            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0f;
        }

        // The child the levels live in. Made on demand; an editor preview's one is never saved.
        private RectTransform EnsureContent(bool editorPreview)
        {
            if (content == null)
            {
                Transform found = transform.Find(ContentName);
                content = found as RectTransform;
            }

            if (content == null)
            {
                var go = new GameObject(ContentName, typeof(RectTransform));
                go.layer = gameObject.layer;
                if (editorPreview)
                    go.hideFlags = HideFlags.DontSave;
                content = (RectTransform)go.transform;
                content.SetParent(transform, false);
            }

            return content;
        }

        private void EnsureScrolling(RectTransform map)
        {
            if (!TryGetComponent(out ScrollRect scroll))
            {
                scroll = gameObject.AddComponent<ScrollRect>();
                scroll.movementType = ScrollRect.MovementType.Elastic;
                scroll.inertia = true;
                scroll.scrollSensitivity = scrollSensitivity;
            }

            scroll.content = map;
            scroll.viewport = Area;
            scroll.horizontal = false;
            scroll.vertical = true;

            if (!TryGetComponent(out RectMask2D mask))
                mask = gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(0, edgeFade); // fade the top and bottom, keep the sides sharp
        }

#if UNITY_EDITOR
        // Change Edge Fade in the Inspector and see it at once.
        private void OnValidate()
        {
            if (TryGetComponent(out RectMask2D mask))
                mask.softness = new Vector2Int(0, edgeFade);
        }
#endif

        /// <summary>
        /// How much the map is scaled on this screen: the area's width over the 1080 the map is laid out for. It scales
        /// evenly (up and down as well as sideways), so painted map art and the level circles stay together on every
        /// device; a wider screen just shows less of the map at once.
        /// </summary>
        public float MapScale => Area.rect.width > 0f ? Area.rect.width / ActResource.MapReferenceWidth : 1f;

        // ---- Map art: the ground repeated up the whole map, with optional pieces over its bottom and top ----------------

        private const string ArtName = "MapArt";
        private const string PathName = "Path";
        private readonly List<(Image image, int leadsTo)> pathPieces = new();

        /// <summary>Height on this screen of a sprite stretched evenly to the area's width.</summary>
        private float WidthFitHeight(Sprite sprite) =>
            sprite != null && sprite.rect.width > 0f ? Area.rect.width * sprite.rect.height / sprite.rect.width : 0f;

        private void ShowMapArt(RectTransform map, bool editorPreview, float height)
        {
            RectTransform holder = Holder(map, ArtName, editorPreview);
            holder.SetSiblingIndex(0); // behind the path and the levels
            for (int i = holder.childCount - 1; i >= 0; i--)
                DestroyObject(holder.GetChild(i).gameObject);

            if (act.mapTile != null)
            {
                Image tile = Picture(holder, "Ground", act.mapTile, editorPreview);
                tile.type = Image.Type.Tiled;
                // Each tile as wide as the area (the tile is drawn at sprite pixels / multiplier).
                Canvas canvas = GetComponentInParent<Canvas>();
                float reference = canvas != null ? canvas.referencePixelsPerUnit : 100f;
                tile.pixelsPerUnitMultiplier = act.mapTile.rect.width * reference / (act.mapTile.pixelsPerUnit * Mathf.Max(1f, Area.rect.width));
                Place((RectTransform)tile.transform, 0f, height, bottom: true);
            }

            if (act.mapBottom != null)
                Place((RectTransform)Picture(holder, "Bottom", act.mapBottom, editorPreview).transform, 0f, WidthFitHeight(act.mapBottom), bottom: true);

            if (act.mapTop != null)
                Place((RectTransform)Picture(holder, "Top", act.mapTop, editorPreview).transform, 0f, WidthFitHeight(act.mapTop), bottom: false);
        }

        // ---- The path: drawn between the levels, so it follows them wherever they are put --------------------------------

        private void ShowPath(RectTransform map, bool editorPreview)
        {
            RectTransform holder = Holder(map, PathName, editorPreview);
            holder.SetSiblingIndex(1); // over the ground, under the levels
            for (int i = holder.childCount - 1; i >= 0; i--)
                DestroyObject(holder.GetChild(i).gameObject);
            pathPieces.Clear();

            if (act.pathPiece == null)
                return;

            float scale = MapScale;
            Vector2 size = new Vector2(act.pathPiece.rect.width, act.pathPiece.rect.height) * 10f * scale; // 1 px = 10 units
            foreach (ActResource.PathPiece piece in act.BuildPath())
            {
                Image image = Picture(holder, "Piece", act.pathPiece, editorPreview);
                var rect = (RectTransform)image.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = size;
                rect.anchoredPosition = piece.position * scale;
                rect.localRotation = act.pathPiecesFollowDirection ? Quaternion.Euler(0f, 0f, piece.angle) : Quaternion.identity;
                pathPieces.Add((image, piece.leadsTo));
            }
        }

        // The path is bright up to the level the player is on, and dim on the way to levels not reached yet.
        private void TintPath()
        {
            if (act == null)
                return;

            foreach ((Image image, int leadsTo) in pathPieces)
            {
                if (image == null)
                    continue;

                bool reached = leadsTo < nodes.Count
                    ? nodes[leadsTo].State != LevelNodeState.Locked
                    : nodes.Count > 0 && nodes[^1].State == LevelNodeState.Completed; // past the last level: once it is finished
                image.color = reached ? Color.white : act.lockedPathColor;
            }
        }

        private RectTransform Holder(RectTransform map, string holderName, bool editorPreview)
        {
            Transform found = map.Find(holderName);
            if (found != null)
                return (RectTransform)found;

            var go = new GameObject(holderName, typeof(RectTransform));
            go.layer = gameObject.layer;
            if (editorPreview)
                go.hideFlags = HideFlags.DontSave;
            var rect = (RectTransform)go.transform;
            rect.SetParent(map, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Image Picture(RectTransform parent, string pictureName, Sprite sprite, bool editorPreview)
        {
            var go = new GameObject(pictureName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = gameObject.layer;
            if (editorPreview)
                go.hideFlags = HideFlags.DontSave;
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false; // taps go to the levels and the scroll
            return image;
        }

        // Full width, a given height, at the bottom or the top of the map.
        private static void Place(RectTransform rect, float offset, float height, bool bottom)
        {
            float y = bottom ? 0f : 1f;
            rect.anchorMin = new Vector2(0f, y);
            rect.anchorMax = new Vector2(1f, y);
            rect.pivot = new Vector2(0.5f, y);
            rect.anchoredPosition = new Vector2(0f, bottom ? offset : -offset);
            rect.sizeDelta = new Vector2(0f, height);
        }

        // Full width of the area, anchored to its bottom, as tall as the act's levels need on this screen (and its top and
        // bottom pieces together), never shorter than the area. Returns the height.
        private float SizeContent(RectTransform map)
        {
            float pieces = WidthFitHeight(act.mapBottom) + WidthFitHeight(act.mapTop);
            float height = Mathf.Max(act.MapHeight * MapScale, pieces, Area.rect.height);
            map.anchorMin = new Vector2(0f, 0f);
            map.anchorMax = new Vector2(1f, 0f);
            map.pivot = new Vector2(0.5f, 0f);
            map.sizeDelta = new Vector2(0f, height);
            map.anchoredPosition = Vector2.zero;
            return height;
        }

        private static void DestroyObject(GameObject target)
        {
            if (target == null)
                return;

            if (Application.isPlaying)
                Destroy(target);
            else
                DestroyImmediate(target);
        }

        private void SetNumber(Transform level, int number)
        {
            Transform label = FindDeep(level, numberTextName);
            if (label != null && label.TryGetComponent(out TMP_Text text))
                text.text = number.ToString();
        }

        private static Transform FindDeep(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                    return child;

                Transform found = FindDeep(child, childName);
                if (found != null)
                    return found;
            }

            return null;
        }
    }
}
