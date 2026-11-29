using System;
using System.Collections;
using System.Collections.Generic;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle
{
    /// <summary>
    /// On the TutorialPanel in the Battle scene. The first time the player meets an answer method (multiple choice,
    /// number keypad or expression builder), the panel opens, the matching demo is spawned inside TutorialHolder and
    /// its hand shows how the method works. The countdown bar runs out when the demo has been shown once; it then
    /// fades away and the close button becomes tappable. The demo keeps looping for as long as the player wants to
    /// watch. Closing remembers that the player has seen this method, so it never shows again (not even on a replay).
    ///
    /// There are no open or close animations yet: the panel simply appears and disappears.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialController : MonoBehaviour
    {
        [Serializable]
        private sealed class DemoEntry
        {
            public AnswerMethod method;
            [Tooltip("The demo prefab (with a TutorialDemo on its root). It is spawned inside TutorialHolder.")]
            public TutorialDemo prefab;
        }

        [Header("Panel")]
        [Tooltip("TutorialHolder: the demo is spawned inside it.")]
        [SerializeField] private RectTransform holder;

        [Header("Demos")]
        [SerializeField] private List<DemoEntry> demos = new();
        [Tooltip("The TutorialHand prefab. The hand is spawned on this panel, above everything else.")]
        [SerializeField] private RectTransform handPrefab;

        [Header("Countdown and close button")]
        [Tooltip("The CanvasGroup on TutorialDemoCountdown. It fades out when the countdown is empty.")]
        [SerializeField] private CanvasGroup countdownGroup;
        [Tooltip("The Image of CountdownFill (type Filled). Its fill amount runs from 1 down to 0.")]
        [SerializeField] private Image countdownFill;
        [SerializeField, Min(0.01f)] private float countdownFadeDuration = 0.35f;
        [SerializeField] private Button closeButton;

        [Header("Testing")]
        [Tooltip("On: the tutorial shows every time, even if the player has seen it. Turn off for the real game.")]
        [SerializeField] private bool alwaysShow;

        private bool closeRequested;
        private bool countdownDone;

        private void Awake()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(() => closeRequested = true);

            // Hidden until a question needs it.
            gameObject.SetActive(false);
        }

        /// <summary>True when this answer method has a demo and the player has not seen it yet.</summary>
        public bool NeedsTutorial(AnswerMethod method)
        {
            if (FindDemo(method) == null)
                return false;

            return alwaysShow || !SaveSystem.HasSeenTutorial(method);
        }

        /// <summary>Opens the panel and returns when the player has closed it again.</summary>
        public IEnumerator Show(AnswerMethod method)
        {
            TutorialDemo prefab = FindDemo(method);
            if (prefab == null)
                yield break;

            closeRequested = false;
            countdownDone = false;

            if (countdownFill != null)
                countdownFill.fillAmount = 1f;
            if (countdownGroup != null)
                countdownGroup.alpha = 1f;
            if (closeButton != null)
                closeButton.interactable = false;

            gameObject.SetActive(true);

            TutorialDemo demo = Instantiate(prefab, holder, false);
            demo.name = prefab.name;
            demo.transform.SetAsFirstSibling();
            demo.Play(handPrefab, transform, OnProgress);

            while (!closeRequested)
                yield return null;

            if (closeButton != null)
                closeButton.interactable = false;

            SaveSystem.MarkTutorialSeen(method);

            Destroy(demo.gameObject);
            gameObject.SetActive(false);
        }

        private void OnProgress(float progress)
        {
            if (countdownFill != null)
                countdownFill.fillAmount = 1f - Mathf.Clamp01(progress);

            if (progress >= 1f && !countdownDone)
            {
                countdownDone = true;
                StartCoroutine(FinishCountdown());
            }
        }

        // The bar is empty: it fades away, and only once it has gone can the player close the tutorial.
        private IEnumerator FinishCountdown()
        {
            if (countdownGroup != null)
            {
                float from = countdownGroup.alpha;
                for (float time = 0f; time < countdownFadeDuration; time += Time.unscaledDeltaTime)
                {
                    countdownGroup.alpha = Mathf.Lerp(from, 0f, time / countdownFadeDuration);
                    yield return null;
                }

                countdownGroup.alpha = 0f;
            }

            if (closeButton != null)
                closeButton.interactable = true;
        }

        private TutorialDemo FindDemo(AnswerMethod method)
        {
            foreach (DemoEntry entry in demos)
            {
                if (entry != null && entry.method == method && entry.prefab != null)
                    return entry.prefab;
            }

            return null;
        }
    }
}
