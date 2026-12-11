using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Tutorials
{
    /// <summary>
    /// On the root of MultipleChoiceTutorial. Each loop the hand taps one option (its Selected highlight switches on),
    /// then taps Submit, which looks pressed. The option changes every loop.
    /// </summary>
    public sealed class MultipleChoiceTutorialDemo : TutorialDemo
    {
        [Header("Pieces")]
        [Tooltip("The option buttons A, B, C and D. Each should have a child called Selected (the highlight).")]
        [SerializeField] private List<RectTransform> options = new();
        [Tooltip("The Submit button of this demo. Only its look is used; it never does anything.")]
        [SerializeField] private RectTransform submit;
        [Tooltip("Which option is tapped in the first loop (0 is the first one).")]
        [SerializeField, Min(0)] private int firstOption = 1;
        [Tooltip("The tapped option's picture is tinted with this, like a real option when it is selected (OptionChoice's "
                 + "Button > Selected Color). Its Selected child, the outline, also switches on.")]
        [SerializeField] private Color selectedTint = new(0.94117653f, 0.7568628f, 0.2f, 1f);
        [Tooltip("Seconds the tint takes to fade in, like the Button's Fade Duration.")]
        [SerializeField, Min(0f)] private float tintFade = 0.1f;

        private void Reset()
        {
            options.Clear();
            foreach (Transform child in transform)
            {
                if (child.name.StartsWith("TutoriaOptionChoice") || child.name.StartsWith("TutorialOptionChoice"))
                {
                    options.Add((RectTransform)child);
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
            // The Submit button's animation sets an absolute Y, which would move it away from where it is placed in
            // the prefab. This button is only a picture, so it simply stays where it is.
            if (submit != null && submit.TryGetComponent(out Animator animator))
            {
                animator.enabled = false;
            }

            if (submit != null && submit.TryGetComponent(out CanvasGroup group))
            {
                group.alpha = 1f;
            }
        }

        // Two glides and two presses, the last of which counts up to its touch-down.
        protected override float PlannedSeconds => 2f * MoveSeconds + 1.5f * PressSeconds;

        protected override void ResetPieces()
        {
            foreach (RectTransform option in options)
            {
                Highlight(option, false);
            }
        }

        protected override IEnumerator PlayLoop(int index, Action<float> report)
        {
            if (options.Count == 0 || submit == null)
            {
                yield break;
            }

            RectTransform choice = options[(firstOption + index) % options.Count];

            // Glide to the option and tap it: it lights up.
            report(0f);
            yield return MoveHand(FingerSpot(choice), t => report(t * 0.4f));
            yield return PressHand(() => Highlight(choice, true), t => report(0.4f + t * 0.15f));

            // Glide to Submit and tap it. The countdown ends exactly on the tap.
            yield return MoveHand(FingerSpot(submit), t => report(0.55f + t * 0.35f));
            Graphic look = submit.GetComponent<Graphic>();
            yield return PressHand(() =>
            {
                report(1f);
                StartCoroutine(PressedLook(look));
            });
        }

        // Looks like a real option that was tapped: its picture takes the selected tint and its Selected outline shows.
        private void Highlight(RectTransform option, bool on)
        {
            if (option == null)
            {
                return;
            }

            Transform marker = option.Find("Selected");
            if (marker != null)
            {
                marker.gameObject.SetActive(on);
            }

            if (option.TryGetComponent(out Graphic picture))
            {
                picture.CrossFadeColor(on ? selectedTint : Color.white, on && Application.isPlaying ? tintFade : 0f, true, true);
            }
        }
    }
}
