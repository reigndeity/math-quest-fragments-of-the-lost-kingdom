using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MathQuest.UI.Common
{
    /// <summary>
    /// Put on any UI element with a raycast target. A sideways drag across it reports where the finger is while it moves
    /// (<see cref="Dragging"/>), so something can follow it, and how it was let go (<see cref="Released"/>).
    /// <see cref="Swiped"/> is also raised when the release counts as a swipe, for anything that only needs that.
    /// A drag that starts mostly up or down is ignored. Works with a finger or a mouse drag.
    /// </summary>
    public sealed class SwipeHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("How far the drag must travel sideways to count as a swipe, as a fraction of the screen width.")]
        [SerializeField, Range(0.02f, 0.5f)] private float minDistance = 0.08f;

        [Tooltip("A quick flick counts as a swipe even if it is short: how fast it must be moving when let go, in screen "
                 + "widths per second.")]
        [SerializeField, Min(0.1f)] private float flickSpeed = 0.6f;

        /// <summary>A sideways drag started.</summary>
        public event Action DragStarted;

        /// <summary>While dragging: how far the finger is from where it started, sideways, in screen pixels.</summary>
        public event Action<float> Dragging;

        /// <summary>
        /// The drag ended. The value is +1 if it counts as a swipe to the left (next), -1 to the right (previous), and 0
        /// if it does not count as a swipe (too short and too slow).
        /// </summary>
        public event Action<int> Released;

        /// <summary>+1 = swiped left (next), -1 = swiped right (previous).</summary>
        public event Action<int> Swiped;

        private bool dragging;
        private float velocity; // pixels per second, sideways

        public void OnBeginDrag(PointerEventData eventData)
        {
            Vector2 delta = eventData.position - eventData.pressPosition;
            dragging = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y); // mostly up or down: not a swipe
            velocity = 0f;
            if (!dragging)
            {
                return;
            }

            DragStarted?.Invoke();
            Dragging?.Invoke(delta.x);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            float dt = Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            velocity = Mathf.Lerp(velocity, eventData.delta.x / dt, 0.5f); // smoothed, so one jittery frame does not count
            Dragging?.Invoke(eventData.position.x - eventData.pressPosition.x);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            float distance = eventData.position.x - eventData.pressPosition.x;
            float width = Mathf.Max(1, Screen.width);

            int direction = 0;
            if (Mathf.Abs(velocity) >= width * flickSpeed)
            {
                direction = velocity < 0f ? 1 : -1; // a flick goes the way it was moving
            }
            else if (Mathf.Abs(distance) >= width * minDistance)
            {
                direction = distance < 0f ? 1 : -1;
            }

            Released?.Invoke(direction);
            if (direction != 0)
            {
                Swiped?.Invoke(direction);
            }
        }
    }
}
