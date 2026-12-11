using System;
using System.Collections;
using System.Collections.Generic;
using MathQuest.Battle.Answers;
using TexDrawLib;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Tutorials
{
    /// <summary>
    /// On the root of ExpressionBuilderTutorial. Each loop the hand drags a tile from the pool into the first slot,
    /// then the next tile into the next slot, and so on, and finally taps Submit. A dragged tile really moves (it
    /// follows the hand; when it lands, the tile leaves the pool and its text appears in the slot, exactly like in the
    /// real builder). Everything resets at the start of the next loop.
    /// </summary>
    public sealed class ExpressionBuilderTutorialDemo : TutorialDemo
    {
        [Header("Pieces")]
        [Tooltip("The tiles to drag, in order. The first goes into the first slot, the second into the second slot, and so on.")]
        [SerializeField] private List<RectTransform> tiles = new();
        [Tooltip("The slots, in the order they are filled.")]
        [SerializeField] private List<RectTransform> slots = new();
        [Tooltip("The Submit button of this demo. Only its look is used; it never does anything.")]
        [SerializeField] private RectTransform submit;

        [Header("Slot sprites (same as the real builder; an empty slot keeps its own sprite)")]
        [Tooltip("The slot while the dragged tile is over it. Empty: the slot's own sprite.")]
        [SerializeField] private Sprite hoverSlotSprite;
        [Tooltip("The slot once the tile has landed in it. Empty: the slot's own sprite.")]
        [SerializeField] private Sprite filledSlotSprite;

        private Vector2[] tileHome;
        private int[] tileSibling;
        private CanvasGroup[] tileGroup;

        private void Reset()
        {
            tiles.Clear();
            slots.Clear();

            // Hierarchy order of the names: ExpressionTile, ExpressionTile (1), ExpressionTile (2) and so on.
            foreach (string name in new[] { "ExpressionTile", "ExpressionTile (1)", "ExpressionTile (2)" })
            {
                Transform tile = transform.Find(name);
                if (tile != null)
                {
                    tiles.Add((RectTransform)tile);
                }
            }

            foreach (string name in new[] { "ExpressionSlot", "ExpressionSlot (1)", "ExpressionSlot (2)" })
            {
                Transform slot = transform.Find(name);
                if (slot != null)
                {
                    slots.Add((RectTransform)slot);
                }
            }

            Transform found = transform.Find("SubmitButton");
            if (found != null)
            {
                submit = (RectTransform)found;
            }
        }

        private void Awake()
        {
            // The demo is only a picture: nothing in it can be tapped or dragged by the player.
            if (!TryGetComponent(out CanvasGroup group))
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            group.blocksRaycasts = false;

            if (submit != null && submit.TryGetComponent(out CanvasGroup submitGroup))
            {
                submitGroup.alpha = 1f;
            }

            // Remember where every tile starts, to put it back each loop.
            tileHome = new Vector2[tiles.Count];
            tileSibling = new int[tiles.Count];
            tileGroup = new CanvasGroup[tiles.Count];
            for (int i = 0; i < tiles.Count; i++)
            {
                tileHome[i] = tiles[i].anchoredPosition;
                tileSibling[i] = tiles[i].GetSiblingIndex();
                if (!tiles[i].TryGetComponent(out tileGroup[i]))
                {
                    tileGroup[i] = tiles[i].gameObject.AddComponent<CanvasGroup>();
                }
            }

            ResetPieces(); // the slots start out looking empty
        }

        // A glide to the tile and a drag to the slot for every tile, then a glide to Submit and its press up to the touch-down.
        protected override float PlannedSeconds => Mathf.Min(tiles.Count, slots.Count) * 2f * MoveSeconds + MoveSeconds + 0.5f * PressSeconds;

        protected override void ResetPieces()
        {
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].anchoredPosition = tileHome[i];
                tiles[i].SetSiblingIndex(tileSibling[i]);
                tileGroup[i].alpha = 1f;
            }

            foreach (RectTransform slot in slots)
            {
                ShowSlot(slot, string.Empty, null);
            }
        }

        private static string TextOf(RectTransform tile)
        {
            TEXDraw label = tile.GetComponentInChildren<TEXDraw>();
            return label != null ? label.text : string.Empty;
        }

        private static void ShowSlot(RectTransform slot, string math, Sprite sprite)
        {
            if (slot != null && slot.TryGetComponent(out ExpressionSlotView view))
            {
                view.Show(math, sprite);
            }
        }

        protected override IEnumerator PlayLoop(int index, Action<float> report)
        {
            int count = Mathf.Min(tiles.Count, slots.Count);
            if (count == 0 || submit == null)
            {
                yield break;
            }

            // Each tile (and finally Submit) gets an equal share of the progress; the last tap lands on 1.
            float span = 0.9f / (count + 1);

            report(0f);
            for (int i = 0; i < count; i++)
            {
                RectTransform tile = tiles[i];
                RectTransform slot = slots[i];
                float start = i * span;

                // Go to the tile, then carry it into its slot.
                yield return MoveHand(FingerSpot(tile), t => report(start + t * span * 0.4f));

                tile.SetAsLastSibling(); // above the other tiles and the slots while it travels
                bool over = false;
                yield return DragHand(FingerSpot(slot), tile, t =>
                {
                    report(start + span * 0.4f + t * span * 0.6f);

                    // Close to the slot, it lights up (the tile is "over" it).
                    if (!over && t > 0.8f)
                    {
                        over = true;
                        ShowSlot(slot, string.Empty, hoverSlotSprite);
                    }
                });

                // Let go: the tile leaves the pool (its place stays empty) and its text appears in the slot.
                ShowSlot(slot, TextOf(tile), filledSlotSprite);
                tileGroup[i].alpha = 0f;
                tile.anchoredPosition = tileHome[i];
                tile.SetSiblingIndex(tileSibling[i]);
            }

            float last = count * span;
            yield return MoveHand(FingerSpot(submit), t => report(last + t * span));

            Graphic submitImage = submit.GetComponent<Graphic>();
            yield return PressHand(() =>
            {
                report(1f);
                StartCoroutine(PressedLook(submitImage));
            });
        }
    }
}
