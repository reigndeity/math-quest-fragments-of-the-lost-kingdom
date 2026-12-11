using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Tutorials
{
    /// <summary>
    /// On the root of KeypadHolderTutorial. Each loop the hand taps a few keys one after the other (each tapped key
    /// looks pressed and its number appears in the display), then taps Submit. The keypad of this demo is only a
    /// picture: it cannot be tapped.
    /// </summary>
    public sealed class KeypadTutorialDemo : TutorialDemo
    {
        [Header("Pieces")]
        [Tooltip("The keys the hand taps, in order. Each key's label is typed into the display.")]
        [SerializeField] private List<RectTransform> keysToTap = new();
        [Tooltip("The Value text inside the Display. It shows the typed number, and the empty text again at the start of every loop.")]
        [SerializeField] private TMP_Text display;
        [Tooltip("The Submit button of this demo. Only its look is used; it never does anything.")]
        [SerializeField] private RectTransform submit;
        [Tooltip("The CanvasGroup on the KeypadHolder. It stops blocking raycasts so the player cannot tap the keys.")]
        [SerializeField] private CanvasGroup keypadGroup;
        [Tooltip("The colour a key turns while the hand presses it, like a real key's Button > Pressed Color "
                 + "(KeypadHolder). Submit keeps the Submit Button Look colour below.")]
        [SerializeField] private Color keyPressedColor = new(0.94117653f, 0.7568628f, 0.2f, 1f);

        private string emptyText = "?";

        private void Reset()
        {
            keysToTap.Clear();
            foreach (string name in new[] { "Key_4", "Key_2" })
            {
                Transform key = FindDeep(transform, name);
                if (key != null)
                {
                    keysToTap.Add((RectTransform)key);
                }
            }

            Transform value = FindDeep(transform, "Value");
            if (value != null)
            {
                display = value.GetComponent<TMP_Text>();
            }

            Transform found = transform.Find("SubmitButton");
            if (found != null)
            {
                submit = (RectTransform)found;
            }

            Transform holder = transform.Find("KeypadHolder");
            if (holder != null)
            {
                keypadGroup = holder.GetComponent<CanvasGroup>();
            }
        }

        private void Awake()
        {
            if (display != null)
            {
                emptyText = display.text;
            }

            // The demo is only a picture: nothing in it can be tapped. (Raycasts are blocked instead of switching
            // interactable off, which would tint the buttons as if they were disabled.)
            if (keypadGroup != null)
            {
                keypadGroup.blocksRaycasts = false;
            }

            if (submit != null && submit.TryGetComponent(out CanvasGroup group))
            {
                group.alpha = 1f;
                group.blocksRaycasts = false;
            }
        }

        // A glide and a press for every key, then a glide to Submit and its press up to the touch-down.
        protected override float PlannedSeconds => keysToTap.Count * (MoveSeconds + PressSeconds) + MoveSeconds + 0.5f * PressSeconds;

        protected override void ResetPieces()
        {
            if (display != null)
            {
                display.text = emptyText;
            }
        }

        protected override IEnumerator PlayLoop(int index, Action<float> report)
        {
            if (keysToTap.Count == 0 || submit == null)
            {
                yield break;
            }

            // Each key (and finally Submit) gets an equal share of the progress; the last tap lands on 1.
            int stops = keysToTap.Count + 1;
            float span = 0.9f / stops;
            string typed = string.Empty;

            report(0f);
            for (int i = 0; i < keysToTap.Count; i++)
            {
                RectTransform key = keysToTap[i];
                float start = i * span;

                yield return MoveHand(FingerSpot(key), t => report(start + t * span * 0.7f));

                string label = LabelOf(key);
                Graphic keyImage = key.GetComponent<Graphic>();
                yield return PressHand(() =>
                {
                    typed += label;
                    if (display != null)
                    {
                        display.text = typed;
                    }

                    StartCoroutine(PressedLook(keyImage, 0.2f, keyPressedColor));
                }, t => report(start + span * 0.7f + t * span * 0.3f));
            }

            float last = keysToTap.Count * span;
            yield return MoveHand(FingerSpot(submit), t => report(last + t * span));

            Graphic submitImage = submit.GetComponent<Graphic>();
            yield return PressHand(() =>
            {
                report(1f);
                StartCoroutine(PressedLook(submitImage));
            });
        }

        private static string LabelOf(RectTransform key)
        {
            TMP_Text text = key.GetComponentInChildren<TMP_Text>();
            return text != null ? text.text : string.Empty;
        }

        private static Transform FindDeep(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name)
                {
                    return child;
                }
            }

            return null;
        }
    }
}
