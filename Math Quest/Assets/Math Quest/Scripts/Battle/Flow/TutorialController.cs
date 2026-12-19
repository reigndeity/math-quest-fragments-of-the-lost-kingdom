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
    /// On the TutorialPanel in the Battle scene. The BattleController switches it off when the battle starts and Show
    /// switches it on, so it works whether it was left on or off in the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TutorialController : MonoBehaviour
    {
        [Serializable]
        private sealed class DemoEntry
        {
            public AnswerMethod method;
            [Tooltip("The demo prefab (with a TutorialDemo on its root).")]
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
        [Tooltip("The Image of CountdownFill (type Filled).")]
        [SerializeField] private Image countdownFill;
        [Tooltip("The Animator on TutorialDemoCountdown.")]
        [SerializeField] private Animator countdownAnimator;
        [SerializeField] private string doneParameter = "Done";
        [Tooltip("Seconds the countdown's fade out takes (the length of its Out clip).")]
        [SerializeField, Min(0.01f)] private float countdownFadeDuration = 0.35f;
        [SerializeField] private Button closeButton;

        [Header("Testing")]
        [Tooltip("On: the tutorial shows every time, even if the player has seen it.")]
        [SerializeField] private bool alwaysShow;

        private CanvasGroup panelGroup;
        private Coroutine hideRoutine;
        private bool closeRequested;
        private bool countdownDone;

        // Only gets ready: switching itself off here would undo Show when Show is what woke it.
        private void Awake()
        {
            Initialize();
        }

        private void Initialize()
        {
            if (panelGroup != null)
            {
                return;
            }

            panelGroup = GetComponent<CanvasGroup>();
            if (panelGroup == null)
            {
                panelGroup = gameObject.AddComponent<CanvasGroup>();
            }

            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() => closeRequested = true);
            }
        }

        /// <summary>
        /// True when this answer method has a demo and the player has not seen it yet. force shows it even if they have
        /// (the DebugController's test level uses this).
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

            Initialize();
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

        /// <summary>The pause button hides the tutorial while the game is paused and brings it back on resume.</summary>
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

        // The bar is empty: it fades away (its Animator plays the Out clip), and only once it has gone can the player
        // close the tutorial.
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
