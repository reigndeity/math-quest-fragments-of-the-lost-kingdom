using TexDrawLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MathQuest.Battle.Answers
{
    /// <summary>
    /// A slot in the expression being built. Lives on the slot prefab. Tapping is handled
    /// by the button; dragging the tile out of the slot is forwarded to the owner
    /// (an <see cref="IExpressionDragHost"/>).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExpressionSlotView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image background;
        [SerializeField] private TEXDraw label;

        private IExpressionDragHost owner;
        private Sprite emptySprite;
        private bool emptySpriteKnown;
        private int slotIndex;
        private bool dragging;

        public Button Button => button;

        /// <summary>
        /// Shows the slot's text and its look: the given sprite (filled, hover), or null for the slot's own sprite, the
        /// one set on the ExpressionSlot prefab (empty).
        /// </summary>
        public void Show(string math, Sprite sprite = null)
        {
            label.text = math ?? string.Empty;
            if (background == null)
            {
                return;
            }

            if (!emptySpriteKnown)
            {
                emptySprite = background.sprite; // the prefab's sprite, read before anything swaps it
                emptySpriteKnown = true;
            }

            background.sprite = sprite != null ? sprite : emptySprite;
        }

        /// <summary>Connects this view to its input so drags can be reported.</summary>
        public void Bind(IExpressionDragHost builder, int index)
        {
            owner = builder;
            slotIndex = index;
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            dragging = owner != null && owner.BeginSlotDrag(slotIndex, eventData.position, eventData.pressEventCamera);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (dragging)
            {
                owner.UpdateDrag(eventData.position, eventData.pressEventCamera);
            }
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            owner.EndDrag(eventData.position, eventData.pressEventCamera);
        }
    }
}
