using System;
using System.Collections;
using System.Collections.Generic;
using MathQuest.Battle.Tutorials;
using MathQuest.Core.Save;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Flow
{
    /// <summary>
    /// On the TutorialPanel in the Battle scene. The first time the player meets an answer method (multiple choice,
    /// number keypad or expression builder), the panel opens, the matching demo is spawned inside TutorialHolder and
    /// its hand shows how the method works. The countdown bar runs out when the demo has been shown once; it then
    /// fades away and the close button becomes tappable. The demo keeps looping for as long as the player wants to
    /// watch. Closing remembers that the player has seen this method, so it never shows again (not even on a replay).
    ///
    /// The entrance animations (the holder sliding in, the countdown fading in, the close button sliding in) live in
    /// their own Animator controllers on those objects and start by themselves whenever this panel is switched on.
    /// The panel is hidden while the game is paused, and the demo stops with the game (it runs on game time).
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
        [Tooltip("The Image of CountdownFill (type Filled). Its fill amount runs from 1 down to 0.")]
        [SerializeField] private Image countdownFill;
        [Tooltip("The Animator on TutorialDemoCountdown. Its Done bool plays the fade out when the countdown is empty.")]
        [SerializeField] private Animator countdownAnimator;
        [SerializeField] private string doneParameter = "Done";
        [Tooltip("Seconds the countdown's fade out takes (the length of its Out clip). The close button becomes tappable after it.")]
        [SerializeField, Min(0.01f)] private float countdownFadeDuration = 0.35f;
        [SerializeField] private Button closeButton;

        [Header("Testing")]
        [Tooltip("On: the tutorial shows every time, even if the player has seen it. Turn off for the real game.")]
        [SerializeField] private bool alwaysShow;

        private CanvasGroup panelGroup;
        private Coroutine hideRoutine;
        private bool closeRequested;
        private bool countdownDone;

        private void Awake()
        {
            panelGroup = GetComponent<CanvasGroup>();
            if (panelGroup == null)
            {
                panelGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() => closeRequested = true);
            }

            // Hidden until a question needs it.
            gameObject.SetActive(false);
        }

        /// <summary>
        /// True when this answer method has a demo and the player has not seen it yet. <paramref name="force"/> shows it
        /// even if they have (the DebugController's test level uses this).
        /// </summary>
        public bool NeedsTutorial(AnswerMethod method, bool force = false)
        {
            if (FindDemo(method) == null)
            {
                return false;
            }

            return force || alwaysShow || !SaveSystem.HasSeenTutorial(method);
        }

        /// <summary>Opens the panel and returns when the player has closed it again.</summary>
        public IEnumerator Show(AnswerMethod method)
        {
            TutorialDemo prefab = FindDemo(method);
            if (prefab == null)
            {
                yield break;
            }

            closeRequested = false;
            countdownDone = false;

            if (countdownFill != null)
            {
                countdownFill.fillAmount = 1f;
            }

            if (closeButton != null)
            {
                closeButton.interactable = false;
            }

            // Switching the panel on starts the entrance animations of the holder, the countdown and the button.
            gameObject.SetActive(true);
            if (countdownAnimator != null)
            {
                countdownAnimator.SetBool(doneParameter, false);
            }

            TutorialDemo demo = Instantiate(prefab, holder, false);
            demo.name = prefab.name;
            demo.transform.SetAsFirstSibling();
            demo.Play(handPrefab, transform, OnProgress);

            while (!closeRequested)
            {
                yield return null;
            }

            if (closeButton != null)
            {
                closeButton.interactable = false;
            }

            SaveSystem.MarkTutorialSeen(method);

            Destroy(demo.gameObject);
            gameObject.SetActive(false);
        }

        /// <summary>
        /// The pause button hides the tutorial while the game is paused and brings it back on resume. It fades on
        /// real time, because the game is frozen while paused.
        /// </summary>
        public void SetHiddenByPause(bool hidden, float duration)
        {
            if (panelGroup == null)
            {
                return;
            }

            if (hideRoutine != null)
            {
                StopCoroutine(hideRoutine);
            }

            if (!gameObject.activeInHierarchy)
            {
                panelGroup.alpha = hidden ? 0f : 1f;
                panelGroup.blocksRaycasts = !hidden;
                return;
            }

            hideRoutine = StartCoroutine(HideRoutine(hidden, Mathf.Max(0.01f, duration)));
        }

        private IEnumerator HideRoutine(bool hidden, float duration)
        {
            float from = panelGroup.alpha;
            float target = hidden ? 0f : 1f;

            // Hidden means untouchable straight away; shown means touchable once it is back.
            if (hidden)
            {
                panelGroup.blocksRaycasts = false;
            }

            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                panelGroup.alpha = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, time / duration));
                yield return null;
            }

            panelGroup.alpha = target;
            panelGroup.blocksRaycasts = !hidden;
            hideRoutine = null;
        }

        private void OnProgress(float progress)
        {
            if (countdownFill != null)
            {
                countdownFill.fillAmount = 1f - Mathf.Clamp01(progress);
            }

            if (progress >= 1f && !countdownDone)
            {
                countdownDone = true;
                StartCoroutine(FinishCountdown());
            }
        }

        // The bar is empty: it fades away (its Animator plays the Out clip), and only once it has gone can the
        // player close the tutorial.
        private IEnumerator FinishCountdown()
        {
            if (countdownAnimator != null)
            {
                countdownAnimator.SetBool(doneParameter, true);
            }

            yield return new WaitForSeconds(countdownFadeDuration);

            if (closeButton != null)
            {
                closeButton.interactable = true;
            }
        }

        private TutorialDemo FindDemo(AnswerMethod method)
        {
            foreach (DemoEntry entry in demos)
            {
                if (entry != null && entry.method == method && entry.prefab != null)
                {
                    return entry.prefab;
                }
            }

            return null;
        }
    }
}
