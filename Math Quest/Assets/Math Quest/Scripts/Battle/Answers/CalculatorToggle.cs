using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Answers
{
    /// <summary>
    /// Swaps the answer panel for a calculator and back during a question. Put it on any object in the Battle scene
    /// (BattleController uses it).
    ///
    /// The Calculator Button only shows while a question can be answered. Tapping it tucks the answers away (they
    /// shrink and fade, nothing is cleared) and the calculator rises in under the question, its rows popping in one
    /// after another. Tapping the button again, or the calculator's own Back button, swaps back. The answer and the
    /// calculator both stay as they were until the next question, so the player can go back and forth to check.
    ///
    /// The calculator is spawned once from the prefab, as a sibling of AnswerAndSubmitHolder, and sits right under
    /// the question box like the answers do.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CalculatorToggle : MonoBehaviour
    {
        [Header("Scene")]
        [Tooltip("AnswerCanvas > CalculatorButton.")]
        [SerializeField] private Button calculatorButton;
        [Tooltip("QuestionAndAnswerHolder > AnswerAndSubmitHolder. Hidden (not cleared) while the calculator is open.")]
        [SerializeField] private RectTransform answerAndSubmitHolder;
        [Tooltip("The question box. The calculator's top sits just under it. Empty: the calculator lines up with the top of AnswerAndSubmitHolder.")]
        [SerializeField] private RectTransform below;
        [SerializeField] private float gapBelow = 40f;

        [Header("Calculator")]
        [Tooltip("The CalculatorHolder prefab.")]
        [SerializeField] private CalculatorPanel calculatorPrefab;
        [Tooltip("Width and height of the calculator, in canvas units. Its rows shrink to fit a shorter height.")]
        [SerializeField] private Vector2 calculatorSize = new(900f, 950f);

        [Header("Button icon (optional)")]
        [Tooltip("The button's icon Image. Its sprite swaps to show what tapping does next.")]
        [SerializeField] private Image buttonIcon;
        [Tooltip("Shown while answering: tap to open the calculator.")]
        [SerializeField] private Sprite calculatorIcon;
        [Tooltip("Shown while the calculator is open: tap to go back to the answer.")]
        [SerializeField] private Sprite answerIcon;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float hideDuration = 0.15f;
        [SerializeField, Min(0.01f)] private float showDuration = 0.28f;
        [Tooltip("How far the calculator rises as it comes in, in canvas units.")]
        [SerializeField] private float riseDistance = 80f;
        [Tooltip("Seconds between one calculator row popping in and the next.")]
        [SerializeField, Min(0f)] private float rowStagger = 0.03f;

        private CalculatorPanel calculator;
        private RectTransform calculatorRect;
        private CanvasGroup calculatorGroup;
        private CanvasGroup answerGroup;
        private CanvasGroup buttonGroup;
        private AnswerAreaFitter answerFitter;

        private bool inCalculator;
        private float rise;
        private Coroutine swap;
        private CanvasGroup followedGroup;
        private bool buttonShown;
        private readonly Vector3[] corners = new Vector3[4];

        /// <summary>True while the calculator is showing instead of the answers.</summary>
        public bool InCalculator => inCalculator;

        private void Awake()
        {
            if (answerAndSubmitHolder != null)
            {
                answerGroup = GetOrAdd<CanvasGroup>(answerAndSubmitHolder.gameObject);
                answerFitter = answerAndSubmitHolder.GetComponent<AnswerAreaFitter>();
                followedGroup = answerAndSubmitHolder.parent != null
                    ? answerAndSubmitHolder.parent.GetComponentInParent<CanvasGroup>(true)
                    : null; // QuestionAndAnswerHolder
            }

            if (calculatorButton != null)
            {
                buttonGroup = GetOrAdd<CanvasGroup>(calculatorButton.gameObject);
                calculatorButton.onClick.AddListener(Toggle);
            }

            SpawnCalculator();
            ResetForQuestion();
        }

        private void SpawnCalculator()
        {
            if (calculatorPrefab == null || answerAndSubmitHolder == null)
            {
                Debug.LogWarning("CalculatorToggle needs the Calculator Prefab and AnswerAndSubmitHolder assigned.", this);
                return;
            }

            calculator = Instantiate(calculatorPrefab, answerAndSubmitHolder.parent, false);
            calculator.name = calculatorPrefab.name;
            calculator.transform.SetSiblingIndex(answerAndSubmitHolder.GetSiblingIndex() + 1);
            calculator.BackPressed += ShowAnswer;

            calculatorRect = (RectTransform)calculator.transform;
            calculatorRect.anchorMin = calculatorRect.anchorMax = new Vector2(0.5f, 1f);
            calculatorRect.pivot = new Vector2(0.5f, 1f);
            calculatorRect.sizeDelta = calculatorSize;
            calculatorRect.localScale = Vector3.one;

            calculatorGroup = GetOrAdd<CanvasGroup>(calculator.gameObject);
            calculator.gameObject.SetActive(false);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component =>
            go.TryGetComponent(out T found) ? found : go.AddComponent<T>();

        // ---- Called by the battle ----------------------------------------------------------

        /// <summary>
        /// A new question (or none): back to the answers at once, the calculator cleared and the button hidden.
        /// </summary>
        public void ResetForQuestion()
        {
            StopSwap();
            inCalculator = false;

            if (answerGroup != null)
            {
                answerGroup.alpha = 1f;
                answerGroup.interactable = true;
                answerGroup.blocksRaycasts = true;
                answerAndSubmitHolder.localScale = Vector3.one;
            }

            if (calculator != null)
            {
                calculator.ClearAll();
                calculator.gameObject.SetActive(false);
            }

            if (answerFitter != null)
            {
                answerFitter.SetFollowPaused(false);
            }

            SetIcon();
            SetButton(false, false);
        }

        /// <summary>The question is coming in: the button shows and fades in along with it.</summary>
        public void ShowButton() => SetButton(true, true);

        /// <summary>The answer has been handed in: the button stops taking taps and fades out with the question.</summary>
        public void HideButton()
        {
            if (buttonShown)
            {
                SetButton(true, false);
            }
        }

        // ---- Swapping ----------------------------------------------------------------------

        public void Toggle()
        {
            if (inCalculator)
            {
                ShowAnswer();
            }
            else
            {
                ShowCalculator();
            }
        }

        public void ShowCalculator()
        {
            if (inCalculator || calculator == null || answerGroup == null)
            {
                return;
            }

            inCalculator = true;
            SetIcon();
            Play(ToCalculator());
        }

        public void ShowAnswer()
        {
            if (!inCalculator || calculator == null || answerGroup == null)
            {
                return;
            }

            inCalculator = false;
            SetIcon();
            Play(ToAnswer());
        }

        private IEnumerator ToCalculator()
        {
            // The answers stay exactly where they are while hidden, so they come back the same.
            if (answerFitter != null)
            {
                answerFitter.SetFollowPaused(true);
            }

            answerGroup.interactable = false;
            answerGroup.blocksRaycasts = false;
            float from = answerGroup.alpha;
            for (float t = 0f; t < hideDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / hideDuration;
                answerGroup.alpha = Mathf.Lerp(from, 0f, k);
                answerAndSubmitHolder.localScale = Vector3.one * Mathf.Lerp(1f, 0.94f, k);
                yield return null;
            }

            answerGroup.alpha = 0f;

            // The calculator rises in from below, its rows popping in one after another.
            calculator.gameObject.SetActive(true);
            calculatorGroup.alpha = 0f;
            calculatorGroup.interactable = false;
            calculatorGroup.blocksRaycasts = false;
            rise = -riseDistance;
            Place();
            StartCoroutine(PopRows());

            for (float t = 0f; t < showDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / showDuration;
                calculatorGroup.alpha = Mathf.Clamp01(k * 2f);
                rise = Mathf.LerpUnclamped(-riseDistance, 0f, EaseOutBack(k));
                yield return null;
            }

            rise = 0f;
            calculatorGroup.alpha = 1f;
            calculatorGroup.interactable = true;
            calculatorGroup.blocksRaycasts = true;
            swap = null;
        }

        private IEnumerator ToAnswer()
        {
            calculatorGroup.interactable = false;
            calculatorGroup.blocksRaycasts = false;
            float from = calculatorGroup.alpha;
            for (float t = 0f; t < hideDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / hideDuration;
                calculatorGroup.alpha = Mathf.Lerp(from, 0f, k);
                rise = Mathf.Lerp(0f, -riseDistance * 0.5f, k);
                yield return null;
            }

            calculator.gameObject.SetActive(false); // its typing stays for next time
            rise = 0f;

            float startAlpha = answerGroup.alpha;
            for (float t = 0f; t < showDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / showDuration;
                answerGroup.alpha = Mathf.Lerp(startAlpha, 1f, Mathf.Clamp01(k * 1.5f));
                answerAndSubmitHolder.localScale = Vector3.one * Mathf.LerpUnclamped(0.94f, 1f, EaseOutBack(k));
                yield return null;
            }

            answerGroup.alpha = 1f;
            answerAndSubmitHolder.localScale = Vector3.one;
            answerGroup.interactable = true;
            answerGroup.blocksRaycasts = true;

            if (answerFitter != null)
            {
                answerFitter.SetFollowPaused(false);
            }

            swap = null;
        }

        // Each part of the calculator (the display, then each row of keys) pops in a moment after the last.
        private IEnumerator PopRows()
        {
            Transform root = calculator.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                root.GetChild(i).localScale = Vector3.one * 0.85f;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                StartCoroutine(Pop(root.GetChild(i)));
                if (rowStagger > 0f)
                {
                    yield return new WaitForSecondsRealtime(rowStagger);
                }
            }
        }

        private static IEnumerator Pop(Transform part)
        {
            const float length = 0.2f;
            for (float t = 0f; t < length; t += Time.unscaledDeltaTime)
            {
                if (part == null)
                {
                    yield break;
                }

                part.localScale = Vector3.one * Mathf.LerpUnclamped(0.85f, 1f, EaseOutBack(t / length));
                yield return null;
            }

            if (part != null)
            {
                part.localScale = Vector3.one;
            }
        }

        private void Play(IEnumerator routine)
        {
            StopSwap();
            swap = StartCoroutine(routine);
        }

        private void StopSwap()
        {
            if (swap != null)
            {
                StopCoroutine(swap);
            }

            swap = null;
            rise = 0f;

            if (calculator != null)
            {
                foreach (Transform part in calculator.transform)
                {
                    part.localScale = Vector3.one;
                }
            }
        }

        // ---- Placement ---------------------------------------------------------------------

        private void LateUpdate()
        {
            if (calculator != null && calculator.gameObject.activeSelf)
            {
                Place();
            }

            if (buttonShown && buttonGroup != null)
            {
                buttonGroup.alpha = FollowedAlpha();
            }
        }

        // Top edge just under the question box (or level with the answers' holder), plus the rise animation.
        private void Place()
        {
            var parent = (RectTransform)calculatorRect.parent;
            float top;

            if (below != null)
            {
                below.GetWorldCorners(corners); // 0 is the bottom left corner
                top = parent.InverseTransformPoint(corners[0]).y - parent.rect.yMax - gapBelow;
            }
            else
            {
                answerAndSubmitHolder.GetWorldCorners(corners); // 1 is the top left corner
                top = parent.InverseTransformPoint(corners[1]).y - parent.rect.yMax;
            }

            calculatorRect.anchoredPosition = new Vector2(0f, top + rise);
            calculatorRect.sizeDelta = calculatorSize;
        }

        // ---- The button --------------------------------------------------------------------

        private void SetIcon()
        {
            if (buttonIcon == null)
            {
                return;
            }

            Sprite sprite = inCalculator ? answerIcon : calculatorIcon;
            if (sprite != null)
            {
                buttonIcon.sprite = sprite;
            }
        }

        // The button has no animation of its own: while shown it is exactly as visible as QuestionAndAnswerHolder,
        // so it fades in and out with the question (and hides with it while paused).
        private void SetButton(bool shown, bool takesInput)
        {
            buttonShown = shown;
            if (calculatorButton == null)
            {
                return;
            }

            calculatorButton.gameObject.SetActive(shown);
            if (buttonGroup != null)
            {
                buttonGroup.alpha = shown ? FollowedAlpha() : 0f;
                buttonGroup.interactable = takesInput;
                buttonGroup.blocksRaycasts = takesInput;
            }
        }

        private float FollowedAlpha()
        {
            if (followedGroup == null)
            {
                return 1f;
            }

            return followedGroup.gameObject.activeInHierarchy ? followedGroup.alpha : 0f;
        }

        private static float EaseOutBack(float k)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }
    }
}
