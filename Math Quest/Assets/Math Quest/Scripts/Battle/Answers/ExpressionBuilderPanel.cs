using System;
using System.Collections;
using System.Collections.Generic;
using MathQuest.Audio;
using MathQuest.Data;
using MathQuest.UI.Common;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace MathQuest.Battle.Answers
{
    /// <summary>The ExpressionBuilderHolder prefab: questions answered by dragging tiles into slots.</summary>
    [DisallowMultipleComponent]
    public sealed class ExpressionBuilderPanel : MonoBehaviour, IExpressionDragHost
    {
        [SerializeField] private RectTransform slotContainer;
        [SerializeField] private RectTransform tileContainer;
        [SerializeField] private ExpressionSlotView slotPrefab;
        [SerializeField] private ExpressionTileView tilePrefab;

        [Header("Dragging")]
        [Tooltip("The tile follows the finger while it is dragged.")]
        [SerializeField] private bool showDraggedTile = true;
        [Tooltip("Covers the whole panel and is ignored by the layout.")]
        [SerializeField] private RectTransform dragLayer;
        [Tooltip("Offset of the dragged tile from the finger, so a thumb does not hide it.")]
        [SerializeField] private Vector2 ghostOffset = new(0f, 90f);

        [Header("Slot sprites (an empty slot keeps the ExpressionSlot prefab's own sprite)")]
        [Tooltip("A slot with a tile in it (also a slot whose tile is placed from the start).")]
        [SerializeField] private Sprite filledSlotSprite;
        [Tooltip("The slot under the dragged tile.")]
        [SerializeField] private Sprite hoverSlotSprite;

        [Header("Word tiles (answers with Word Tiles on)")]
        [Tooltip("Rough width of one letter on a tile.")]
        [SerializeField] private float wordLetterWidth = 26f;
        [Tooltip("Space added around a tile's words.")]
        [SerializeField] private float wordTilePadding = 56f;
        [Tooltip("The narrowest a word tile gets, so short words like a are still easy to grab.")]
        [SerializeField] private float wordTileMinWidth = 130f;
        [Tooltip("The widest a word tile gets. Keep it a little under half the answer area's width (860) so at least two tiles fit on a line; a longer phrase shrinks its text to fit instead of taking a line of its own.")]
        [SerializeField] private float wordTileMaxWidth = 420f;
        [Tooltip("How wide an empty slot is in a word answer.")]
        [SerializeField] private float wordEmptySlotWidth = 200f;
        [Tooltip("Gap between word tiles and between their lines.")]
        [SerializeField] private Vector2 wordSpacing = new(14f, 14f);

        private readonly List<ExpressionSlotView> slotViews = new();
        private readonly Dictionary<string, ExpressionTileView> tileViews = new();

        private CanvasGroup group;
        private Animator animator;
        private ExpressionBuilderAnswerResource answer;
        private Action changed;
        private string[] placed = Array.Empty<string>();
        private bool[] locked = Array.Empty<bool>();
        private bool interactable;
        private bool words;
        private float tileHeight, slotHeight;

        // Drag state. dragFromSlot is -1 when the tile came from the pool.
        private bool dragging;
        private GameObject ghost;
        private string dragTileId;
        private int dragFromSlot = -1;
        private int hoverSlot = -1;

        private RectTransform DragLayer => dragLayer != null ? dragLayer : (RectTransform)transform;

        /// <summary>True when every slot has a tile (prefilled slots count).</summary>
        public bool AllFilled
        {
            get
            {
                foreach (string tileId in placed)
                {
                    if (tileId == null)
                    {
                        return false;
                    }
                }

                return placed.Length > 0;
            }
        }

        /// <summary>The tile id in every slot, in slot order.</summary>
        public IReadOnlyList<string> PlacedTileIds => (string[])placed.Clone();

        /// <summary>
        /// The built expression as the player's answer line: every placed tile's math, in slot order, for example
        /// "$\frac{x^2-4}{3y+2}$ $+$ $[2(x-y)]^3$".
        /// </summary>
        public string AnswerText
        {
            get
            {
                var parts = new List<string>();
                foreach (string tileId in placed)
                {
                    if (tileId != null && answer != null && answer.TryGetTile(tileId, out ExpressionTile tile))
                    {
                        parts.Add(tile.math);
                    }
                }

                return string.Join(" ", parts);
            }
        }

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            animator = GetComponent<Animator>();
        }

        private void OnDisable()
        {
            ResetDrag();
        }

        /// <summary>Builds the slots and the tile pool. onChanged fires whenever the placement changes.</summary>
        public void Show(ExpressionBuilderAnswerResource answerResource, Action onChanged)
        {
            answer = answerResource;
            changed = onChanged;
            interactable = true;
            ResetDrag();

            ClearViews();
            ApplyLayoutMode();
            BuildSlots();
            BuildTiles();
            Refresh();
        }

        private void ApplyLayoutMode()
        {
            words = answer.WordTiles;
            SetFlow(slotContainer, words);
            SetFlow(tileContainer, words);

            tileHeight = ((RectTransform)tilePrefab.transform).rect.height;
            slotHeight = ((RectTransform)slotPrefab.transform).rect.height;
        }

        private void SetFlow(RectTransform container, bool flow)
        {
            if (container == null)
            {
                return;
            }

            foreach (LayoutGroup layoutGroup in container.GetComponents<LayoutGroup>())
            {
                layoutGroup.enabled = !flow;
            }

            FlowLayoutGroup flowLayout = container.GetComponent<FlowLayoutGroup>();
            if (flow && flowLayout == null)
            {
                flowLayout = container.gameObject.AddComponent<FlowLayoutGroup>();
            }

            if (flowLayout != null)
            {
                flowLayout.Spacing = wordSpacing;
                flowLayout.enabled = flow;
            }

            LayoutRebuilder.MarkLayoutForRebuild(container);
        }

        private float WordWidth(string text)
        {
            int letters = string.IsNullOrEmpty(text) ? 0 : text.Length;
            return Mathf.Clamp(letters * wordLetterWidth + wordTilePadding, wordTileMinWidth, Mathf.Max(wordTileMinWidth, wordTileMaxWidth));
        }

        private void SizeForWords(Component view, float width, float height)
        {
            if (!words)
            {
                return;
            }

            if (!view.TryGetComponent(out LayoutElement element))
            {
                element = view.gameObject.AddComponent<LayoutElement>();
            }

            element.preferredWidth = width;
            element.preferredHeight = height;
        }

        /// <summary>Hides the panel without taking it out of the layout, and stops it taking input.</summary>
        public void Conceal()
        {
            if (animator != null)
            {
                animator.enabled = false;
            }

            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        /// <summary>
        /// Lets the panel take input and shows it: by playing its Animator's intro animation if it has one, otherwise
        /// by fading in over fadeDuration.
        /// </summary>
        public void Reveal(float fadeDuration)
        {
            group.interactable = true;
            group.blocksRaycasts = true;

            if (animator != null)
            {
                animator.enabled = true;
            }
            else
            {
                StartCoroutine(FadeIn(fadeDuration));
            }
        }

        /// <summary>Stops the tiles and slots reacting, for example once the answer is submitted.</summary>
        public void Lock()
        {
            interactable = false;
            group.interactable = false;
            ResetDrag();
            Refresh();
        }

        private IEnumerator FadeIn(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                group.alpha = Mathf.SmoothStep(0f, 1f, elapsed / duration);
                yield return null;
            }

            group.alpha = 1f;
        }

        private void ClearViews()
        {
            foreach (ExpressionSlotView slot in slotViews)
            {
                Destroy(slot.gameObject);
            }

            foreach (ExpressionTileView tile in tileViews.Values)
            {
                Destroy(tile.gameObject);
            }

            slotViews.Clear();
            tileViews.Clear();
        }

        private void BuildSlots()
        {
            int count = answer.Slots.Count;
            placed = new string[count];
            locked = new bool[count];

            for (int i = 0; i < count; i++)
            {
                ExpressionSlotView view = Instantiate(slotPrefab, slotContainer);
                view.Bind(this, i);
                slotViews.Add(view);

                string prefilled = answer.Slots[i].prefilledTileId;
                if (!string.IsNullOrEmpty(prefilled))
                {
                    placed[i] = prefilled;
                    locked[i] = true;
                }
            }
        }

        private void BuildTiles()
        {
            var pool = new List<ExpressionTile>();
            foreach (ExpressionTile tile in answer.Tiles)
            {
                if (tile != null && Array.IndexOf(placed, tile.id) < 0)
                {
                    pool.Add(tile);
                }
            }

            // Shuffle so the pool order does not hint at the answer.
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int swapWith = Random.Range(0, i + 1);
                (pool[i], pool[swapWith]) = (pool[swapWith], pool[i]);
            }

            foreach (ExpressionTile tile in pool)
            {
                ExpressionTileView view = Instantiate(tilePrefab, tileContainer);
                view.Show(tile.math);
                view.Bind(this, tile.id);
                SizeForWords(view, WordWidth(tile.math), tileHeight);
                tileViews[tile.id] = view;
            }
        }

        public bool BeginTileDrag(string tileId, Vector2 screenPoint, Camera eventCamera)
        {
            return BeginDrag(tileId, -1, screenPoint, eventCamera);
        }

        public bool BeginSlotDrag(int slotIndex, Vector2 screenPoint, Camera eventCamera)
        {
            if (slotIndex < 0 || slotIndex >= placed.Length || locked[slotIndex] || placed[slotIndex] == null)
            {
                return false;
            }

            return BeginDrag(placed[slotIndex], slotIndex, screenPoint, eventCamera);
        }

        public void UpdateDrag(Vector2 screenPoint, Camera eventCamera)
        {
            if (!dragging)
            {
                return;
            }

            if (ghost != null)
            {
                MoveGhost(screenPoint, eventCamera);
            }

            int over = SlotAt(screenPoint, eventCamera);
            hoverSlot = over >= 0 && !locked[over] ? over : -1;
            Refresh();
        }

        public void EndDrag(Vector2 screenPoint, Camera eventCamera)
        {
            if (!dragging)
            {
                return;
            }

            AudioManager.Play(Sfx.TileDrop);
            int target = SlotAt(screenPoint, eventCamera);
            bool overSlot = target >= 0 && !locked[target];

            if (dragFromSlot < 0)
            {
                if (overSlot)
                {
                    placed[target] = dragTileId;
                }
            }
            else if (overSlot)
            {
                if (target != dragFromSlot)
                {
                    (placed[dragFromSlot], placed[target]) = (placed[target], placed[dragFromSlot]);
                }
            }
            else if (RectangleContains(tileContainer, screenPoint, eventCamera))
            {
                placed[dragFromSlot] = null;
            }

            ResetDrag();
            Refresh();
            changed?.Invoke();
        }

        private bool BeginDrag(string tileId, int fromSlot, Vector2 screenPoint, Camera eventCamera)
        {
            if (!interactable || answer == null || !answer.TryGetTile(tileId, out ExpressionTile tile))
            {
                return false;
            }

            ResetDrag();
            AudioManager.Play(Sfx.TilePick);
            dragging = true;
            dragTileId = tileId;
            dragFromSlot = fromSlot;

            if (showDraggedTile)
            {
                ExpressionTileView ghostView = Instantiate(tilePrefab, DragLayer);
                ghostView.Show(tile.math); // Never bound, so the ghost cannot start drags of its own.
                if (words)
                {
                    ((RectTransform)ghostView.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, WordWidth(tile.math));
                }

                CanvasGroup ghostGroup = ghostView.gameObject.AddComponent<CanvasGroup>();
                ghostGroup.blocksRaycasts = false;
                ghostGroup.alpha = 0.9f;

                ghost = ghostView.gameObject;
                ghost.transform.SetAsLastSibling();
                MoveGhost(screenPoint, eventCamera);
            }

            Refresh();
            return true;
        }

        private void MoveGhost(Vector2 screenPoint, Camera eventCamera)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    DragLayer, screenPoint, eventCamera, out Vector2 local))
            {
                ((RectTransform)ghost.transform).anchoredPosition = local + ghostOffset;
            }
        }

        private void ResetDrag()
        {
            if (ghost != null)
            {
                Destroy(ghost);
            }

            ghost = null;
            dragging = false;
            dragTileId = null;
            dragFromSlot = -1;
            hoverSlot = -1;
        }

        private int SlotAt(Vector2 screenPoint, Camera eventCamera)
        {
            for (int i = 0; i < slotViews.Count; i++)
            {
                if (RectangleContains((RectTransform)slotViews[i].transform, screenPoint, eventCamera))
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool RectangleContains(RectTransform rect, Vector2 screenPoint, Camera eventCamera)
        {
            return RectTransformUtility.RectangleContainsScreenPoint(rect, screenPoint, eventCamera);
        }

        private void Refresh()
        {
            for (int i = 0; i < slotViews.Count; i++)
            {
                bool dragSource = dragFromSlot == i;

                string math = string.Empty;
                if (!dragSource && placed[i] != null && answer.TryGetTile(placed[i], out ExpressionTile tile))
                {
                    math = tile.math;
                }

                Sprite look = locked[i] ? filledSlotSprite
                    : dragSource ? null
                    : hoverSlot == i ? hoverSlotSprite
                    : placed[i] != null ? filledSlotSprite
                    : null;

                slotViews[i].Show(math, look);

                // A slot keeps its width while its tile is dragged out, so the line does not reflow under the finger.
                string sized = placed[i] != null && answer.TryGetTile(placed[i], out ExpressionTile held) ? held.math : null;
                SizeForWords(slotViews[i], sized != null ? WordWidth(sized) : wordEmptySlotWidth, slotHeight);
            }

            // Placed tiles are hidden, not removed, so the pool keeps its shape. A tile that is in a slot, or is being
            // dragged from the pool, leaves an empty spot in the pool instead of a visible copy. It is hidden, not
            // removed, so the pool keeps its shape.
            foreach (KeyValuePair<string, ExpressionTileView> pair in tileViews)
            {
                bool placedInSlot = Array.IndexOf(placed, pair.Key) >= 0;
                bool held = dragging && dragFromSlot < 0 && dragTileId == pair.Key;
                pair.Value.SetAvailable(!placedInSlot && !held);
            }
        }
    }
}
