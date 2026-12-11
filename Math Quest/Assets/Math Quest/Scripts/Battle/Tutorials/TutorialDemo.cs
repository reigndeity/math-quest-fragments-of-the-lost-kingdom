using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Tutorials
{
    /// <summary>
    /// The root of one tutorial demo prefab (for example MultipleChoiceTutorial). It plays a hand that shows how an
    /// answer method works, over and over. The hand is spawned from the TutorialHand prefab and lives inside the demo,
    /// so it is removed with it.
    ///
    /// A demo reports its progress to the TutorialController: it goes from 0 to 1 during the first run, reaching 1 at
    /// the moment the hand presses Submit. After that it keeps looping for as long as the tutorial stays open.
    /// </summary>
    public abstract class TutorialDemo : MonoBehaviour
    {
        [Header("Looping")]
        [Tooltip("Seconds to wait when the demo appears, so the pieces can finish their own pop-in first.")]
        [SerializeField, Min(0f)] private float startDelay = 0.8f;
        [Tooltip("Seconds the demo rests after the hand has pressed Submit, before it starts again.")]
        [SerializeField, Min(0f)] private float pauseBeforeLoop = 1.5f;

        [Header("Hand")]
        [Tooltip("Seconds the hand takes to glide from one spot to the next.")]
        [SerializeField, Min(0.05f)] private float moveTime = 0.7f;
        [Tooltip("Seconds one press takes (the hand dips, the ripple shows, the hand comes back up).")]
        [SerializeField, Min(0.05f)] private float pressTime = 0.35f;
        [Tooltip("How far the hand shrinks while pressing (1 = not at all).")]
        [SerializeField, Range(0.5f, 1f)] private float pressScale = 0.82f;
        [Tooltip("Pixels the fingertip is moved away from the centre of what it presses (in the demo's own units).")]
        [SerializeField] private Vector2 fingerOffset = new Vector2(0f, -10f);

        [Header("Submit button look")]
        [Tooltip("The color the demo's Submit button turns while it is pressed. The button itself does nothing.")]
        [SerializeField] private Color pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        [SerializeField, Range(0.5f, 1f)] private float pressedButtonScale = 0.94f;

        private RectTransform hand;
        private RectTransform handRipple;
        private Image rippleImage;
        private Action<float> progress;
        private Coroutine routine;
        private bool contacted; // the hand has pressed Submit in the first run

        /// <summary>Starts the demo. The progress callback gets 0 to 1 during the first run.</summary>
        public void Play(RectTransform handPrefab, Transform handParent, Action<float> onProgress)
        {
            progress = onProgress;

            if (handPrefab != null)
            {
                // The hand lives on the panel, above everything (countdown bar and close button included).
                hand = Instantiate(handPrefab, handParent != null ? handParent : transform, false);
                hand.name = "TutorialHand";
                hand.SetAsLastSibling();

                handRipple = hand.Find("Ripple") as RectTransform;
                if (handRipple != null)
                {
                    rippleImage = handRipple.GetComponent<Image>();
                    handRipple.anchoredPosition = Vector2.zero; // the ripple sits on the fingertip
                    handRipple.gameObject.SetActive(false);
                }

                // The hand is only a picture; it must never catch a tap.
                foreach (Graphic graphic in hand.GetComponentsInChildren<Graphic>(true))
                {
                    graphic.raycastTarget = false;
                }

                hand.gameObject.SetActive(false);
            }

            routine = StartCoroutine(Run());
            StartCoroutine(RunCountdown());
        }

        /// <summary>Seconds a run takes from its start until the hand presses Submit. The countdown drains evenly over this time.</summary>
        protected abstract float PlannedSeconds { get; }

        /// <summary>Seconds one glide (or drag) takes.</summary>
        protected float MoveSeconds => moveTime;

        /// <summary>Seconds one press takes. The press touches down halfway through.</summary>
        protected float PressSeconds => pressTime;

        // The countdown drains at a steady speed from the moment the tutorial opens until the hand presses Submit,
        // instead of jumping with every part of the demo. It is exactly empty on that press.
        private IEnumerator RunCountdown()
        {
            float total = Mathf.Max(0.1f, startDelay + PlannedSeconds);
            float began = Time.time;

            while (!contacted)
            {
                progress?.Invoke(Mathf.Min(0.999f, (Time.time - began) / total));
                yield return null;
            }

            progress?.Invoke(1f);
        }

        private void OnDisable()
        {
            routine = null;
        }

        private void OnDestroy()
        {
            // The hand is not a child of the demo, so it goes with it here.
            if (hand != null)
            {
                Destroy(hand.gameObject);
            }
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(startDelay);

            if (hand != null)
            {
                hand.position = transform.TransformPoint(((RectTransform)transform).rect.center);
                hand.gameObject.SetActive(true);
            }

            int index = 0;
            while (true)
            {
                ResetPieces();

                int counted = index;
                yield return PlayLoop(index, t =>
                {
                    if (counted == 0 && t >= 1f)
                    {
                        contacted = true; // the countdown itself runs on time, see RunCountdown
                    }
                });

                index++;
                yield return new WaitForSeconds(pauseBeforeLoop);
            }
        }

        /// <summary>Puts the demo back to how it looked at the start (highlights off and so on).</summary>
        protected abstract void ResetPieces();

        /// <summary>
        /// One run of the demo. Call report(t) as it goes, t from 0 up to 1; it must be exactly 1 at the moment the
        /// hand presses Submit.
        /// </summary>
        protected abstract IEnumerator PlayLoop(int index, Action<float> report);

        // ---------------------------------------------------------------- helpers for the demos

        /// <summary>The middle of a piece of the demo, where the fingertip is aimed.</summary>
        protected Vector3 FingerSpot(RectTransform target)
        {
            Vector3 centre = target.TransformPoint(target.rect.center);
            return centre + transform.TransformVector(new Vector3(fingerOffset.x, fingerOffset.y, 0f));
        }

        /// <summary>Glides the hand to a world position. The step callback gets 0 to 1 while it moves.</summary>
        protected IEnumerator MoveHand(Vector3 worldTarget, Action<float> step = null)
        {
            if (hand == null)
            {
                yield break;
            }

            Vector3 from = hand.position;
            for (float time = 0f; time < moveTime; time += Time.deltaTime)
            {
                float t = time / moveTime;
                hand.position = Vector3.LerpUnclamped(from, worldTarget, t * t * (3f - 2f * t));
                step?.Invoke(t);
                yield return null;
            }

            hand.position = worldTarget;
            step?.Invoke(1f);
        }

        /// <summary>
        /// A tap: the hand dips, the ripple shows, and onContact is called at the lowest point. The step callback
        /// gets 0 to 1 while it plays.
        /// </summary>
        protected IEnumerator PressHand(Action onContact, Action<float> step = null)
        {
            bool touched = false;
            for (float time = 0f; time < pressTime; time += Time.deltaTime)
            {
                float t = time / pressTime;

                // Down for the first half, back up for the second.
                float dip = t < 0.5f ? t * 2f : (1f - t) * 2f;
                if (hand != null)
                {
                    hand.localScale = Vector3.one * Mathf.Lerp(1f, pressScale, dip);
                }

                if (!touched && t >= 0.5f)
                {
                    touched = true;
                    StartCoroutine(Ripple());
                    onContact?.Invoke();
                }

                step?.Invoke(t);
                yield return null;
            }

            if (!touched)
            {
                StartCoroutine(Ripple());
                onContact?.Invoke();
            }

            if (hand != null)
            {
                hand.localScale = Vector3.one;
            }

            step?.Invoke(1f);
        }

        /// <summary>
        /// A drag: the hand grabs (dips and stays down), carries a piece of the demo to a world position, then lets go.
        /// The carried piece moves by exactly what the hand moves. The step callback gets 0 to 1 while it moves.
        /// </summary>
        protected IEnumerator DragHand(Vector3 worldTarget, Transform carried, Action<float> step = null)
        {
            if (hand == null)
            {
                yield break;
            }

            StartCoroutine(Ripple());
            hand.localScale = Vector3.one * pressScale;

            Vector3 from = hand.position;
            Vector3 carriedFrom = carried != null ? carried.position : Vector3.zero;
            for (float time = 0f; time < moveTime; time += Time.deltaTime)
            {
                float t = time / moveTime;
                Vector3 position = Vector3.LerpUnclamped(from, worldTarget, t * t * (3f - 2f * t));
                hand.position = position;
                if (carried != null)
                {
                    carried.position = carriedFrom + (position - from);
                }

                step?.Invoke(t);
                yield return null;
            }

            hand.position = worldTarget;
            if (carried != null)
            {
                carried.position = carriedFrom + (worldTarget - from);
            }

            // Let go.
            hand.localScale = Vector3.one;
            StartCoroutine(Ripple());
            step?.Invoke(1f);
        }

        /// <summary>Makes the demo's Submit button look pressed for a moment. The button does nothing.</summary>
        /// <summary>The button looks pressed for a moment: tinted (Submit Button Look's colour unless one is given) and shrunk.</summary>
        protected IEnumerator PressedLook(Graphic image, float seconds = 0.3f, Color? tint = null)
        {
            if (image == null)
            {
                yield break;
            }

            Color normal = image.color;
            Vector3 scale = image.rectTransform.localScale;

            image.color = tint ?? pressedColor;
            image.rectTransform.localScale = scale * pressedButtonScale;
            yield return new WaitForSeconds(seconds);
            image.color = normal;
            image.rectTransform.localScale = scale;
        }

        private IEnumerator Ripple()
        {
            if (handRipple == null || rippleImage == null)
            {
                yield break;
            }

            handRipple.gameObject.SetActive(true);
            const float duration = 0.4f;
            for (float time = 0f; time < duration; time += Time.deltaTime)
            {
                float t = time / duration;
                handRipple.localScale = Vector3.one * Mathf.Lerp(0.4f, 1.4f, t);
                Color color = rippleImage.color;
                color.a = 1f - t;
                rippleImage.color = color;
                yield return null;
            }

            handRipple.gameObject.SetActive(false);
            Color reset = rippleImage.color;
            reset.a = 1f;
            rippleImage.color = reset;
        }
    }
}
