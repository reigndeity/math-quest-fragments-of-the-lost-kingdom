using System;
using System.Collections;
using MathQuest.Audio;
using MathQuest.Core;
using MathQuest.Core.Save;
using MathQuest.Data;
using MathQuest.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.ActSelection
{
    /// <summary>
    /// On the ActSelectionPanel. Shows one act at a time (ActId order) and lets the player move between them
    /// with the previous / next buttons or by swiping the island (it follows the finger, then carries on to the next act or
    /// springs back when let go). Updates the act label, the locked tint,
    /// the button interactability and the indicator dots.
    /// </summary>
    public sealed class ActSelectionView : MonoBehaviour
    {
        [Header("Display")]
        [SerializeField] private TMP_Text actLabel;
        [SerializeField] private string labelFormat = "ACT {0}";
        [Tooltip("Shown while the current act is locked. If it has an Image, it gets the act's island too, so with a black "
                 + "colour it shows the island blacked out.")]
        [SerializeField] private GameObject lockedTint;
        [Tooltip("The Island Image. It shows the island sprite from the act's ActResource. Acts without one keep the "
                 + "sprite this Image starts with.")]
        [SerializeField] private Image islandImage;

        [Header("Navigation")]
        [SerializeField] private Button previousButton;
        [SerializeField] private Button nextButton;
        [SerializeField] private SwipeHandler swipe;
        [Tooltip("Can only be pressed while the current act is unlocked.")]
        [SerializeField] private Button proceedButton;
        [Tooltip("The About button (the i). It can only be pressed while the shown act has something to tell: an ActResource with a story or lessons.")]
        [SerializeField] private Button aboutButton;

        [Header("Indicator dots (one per act, in order)")]
        [SerializeField] private Image[] indicators;
        [SerializeField] private Color activeColor = Color.white;
        [SerializeField] private Color inactiveColor = Color.black;

        [Header("Stars collected in the shown act")]
        [Tooltip("One ActResource per act, Act 1 first. Leave an act empty if it has not been made yet; it then shows no stars collected out of the default count below.")]
        [SerializeField] private ActResource[] acts = System.Array.Empty<ActResource>();
        [Tooltip("CurrentStars: how many stars the player has in this act.")]
        [SerializeField] private TMP_Text currentStars;
        [Tooltip("MaxStars: how many stars the act has in total.")]
        [SerializeField] private TMP_Text maxStars;
        [Tooltip("ProgressSlider: its fill (ProgressFill) shows stars collected out of the total. A Slider resizes the fill, "
                 + "so a Sliced image keeps its edges.")]
        [SerializeField] private Slider progressSlider;
        [Tooltip("ProgressDelaySlider, behind the Progress Slider: when the stars count up it jumps straight to the result, "
                 + "and the fill catches up to it.")]
        [SerializeField] private Slider progressDelaySlider;
        [SerializeField, Min(1)] private int starsPerLevel = 3;
        [Tooltip("Levels an act is assumed to have when its ActResource is not set.")]
        [SerializeField, Min(1)] private int defaultLevelCount = 10;

        [Header("Count up (stars and fill rise together)")]
        [Tooltip("When the panel opens (for example from Continue), the stars count up from 0 and the fill rises with them.")]
        [SerializeField] private bool countUpOnOpen = true;
        [Tooltip("Also count up when moving to another act. Off: the other act's stars just appear.")]
        [SerializeField] private bool countUpOnActChange = true;
        [Tooltip("Seconds after the loading circle has gone before anything moves.")]
        [SerializeField, Min(0f)] private float countStartDelay = 0.15f;
        [Tooltip("Seconds the delay bar takes to rise to the result.")]
        [SerializeField, Min(0.01f)] private float delayFillDuration = 0.5f;
        [Tooltip("Seconds after the delay bar starts rising before the count and the fill follow it.")]
        [SerializeField, Min(0f)] private float delayLead = 0.2f;
        [Tooltip("Seconds the count and the fill take to reach the result.")]
        [SerializeField, Min(0.01f)] private float countDuration = 0.8f;

        [Header("Island slide (when the act changes)")]
        [Tooltip("What slides: CurrentIslandActDisplay (the island and its locked tint). Empty uses the Island Image's parent.")]
        [SerializeField] private RectTransform islandSlider;
        [Tooltip("How far, in UI units, the island travels out to the side and comes back in from the other side.")]
        [SerializeField, Min(0f)] private float slideDistance = 520f;
        [Tooltip("Seconds the old island takes to slide out.")]
        [SerializeField, Min(0.01f)] private float slideOutDuration = 0.14f;
        [Tooltip("Seconds the new island takes to slide in and settle.")]
        [SerializeField, Min(0.01f)] private float slideInDuration = 0.26f;
        [Tooltip("How far past its spot the new island overshoots before settling, as a fraction of Slide Distance. 0 = no overshoot.")]
        [SerializeField, Range(0f, 0.2f)] private float slideOvershoot = 0.04f;
        [Tooltip("On: the island also fades out and in while it slides.")]
        [SerializeField] private bool fadeWhileSliding = true;

        [Header("Island drag (swiping)")]
        [Tooltip("Dragging past the first or last act: how much the island still moves with the finger (0 = not at all, "
                 + "1 = fully), so it feels like a rubber band.")]
        [SerializeField, Range(0f, 1f)] private float edgeResistance = 0.3f;
        [Tooltip("Seconds the island takes to spring back when a drag is let go without changing act.")]
        [SerializeField, Min(0.01f)] private float springBackDuration = 0.2f;

        [Header("Unlocking")]
        [Tooltip("Placeholder until saving exists: how many acts, counted from Act 1, are unlocked.")]
        [SerializeField, Min(1)] private int unlockedActCount = 1;

        private static readonly ActId[] Acts = (ActId[])Enum.GetValues(typeof(ActId));

        private int index;
        private Sprite defaultIsland;
        private Image lockedImage;
        private Coroutine countRoutine;
        private Coroutine slideRoutine;
        private CanvasGroup sliderGroup;
        private Vector2 sliderHome;
        private bool slideShownAct; // the running slide has already swapped in the new act
        private float dragStartX; // where the island was (from home) when the drag started
        private float canvasScale = 1f; // screen pixels per UI unit

        /// <summary>The act currently shown.</summary>
        public ActId CurrentAct => Acts[index];

        public bool IsCurrentActLocked => index >= unlockedActCount;

        // An act that is not set up yet (no ActResource, or nothing written on it) has nothing to show on the About panel.
        private static bool HasAboutInfo(ActResource act)
        {
            if (act == null)
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(act.story))
            {
                return true;
            }

            if (act.lessons != null)
            {
                foreach (string lesson in act.lessons)
                {
                    if (!string.IsNullOrWhiteSpace(lesson))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>The ActResource of the act shown, or null if that act has not been made yet.</summary>
        public ActResource CurrentActResource
        {
            get
            {
                return acts != null && index >= 0 && index < acts.Length ? acts[index] : null;
            }
        }

        /// <summary>Raised whenever the shown act changes.</summary>
        public event Action<ActId> ActChanged;

        private void Awake()
        {
            if (islandImage != null)
            {
                defaultIsland = islandImage.sprite;
            }

            if (islandSlider == null && islandImage != null)
            {
                islandSlider = islandImage.rectTransform.parent as RectTransform;
            }

            if (islandSlider != null)
            {
                sliderHome = islandSlider.anchoredPosition;
                if (fadeWhileSliding && !islandSlider.TryGetComponent(out sliderGroup))
                {
                    sliderGroup = islandSlider.gameObject.AddComponent<CanvasGroup>();
                }
            }
            if (lockedTint != null)
            {
                lockedTint.TryGetComponent(out lockedImage);
            }

            if (previousButton != null)
            {
                previousButton.onClick.AddListener(Previous);
            }

            if (nextButton != null)
            {
                nextButton.onClick.AddListener(Next);
            }

            if (swipe != null)
            {
                swipe.DragStarted += OnDragStarted;
                swipe.Dragging += OnDragging;
                swipe.Released += OnReleased;
            }
        }

        private void OnDestroy()
        {
            if (previousButton != null)
            {
                previousButton.onClick.RemoveListener(Previous);
            }

            if (nextButton != null)
            {
                nextButton.onClick.RemoveListener(Next);
            }

            if (swipe != null)
            {
                swipe.DragStarted -= OnDragStarted;
                swipe.Dragging -= OnDragging;
                swipe.Released -= OnReleased;
            }
        }

        private void OnEnable()
        {
            AudioManager.PlayTitleMusic(); // back from an act's level map
            SaveSystem.Changed += Refresh; // a reset clears the stars
            Refresh();
            if (countUpOnOpen)
            {
                StartCountUp();
            }
        }

        private void OnDisable()
        {
            SaveSystem.Changed -= Refresh;
            countRoutine = null;
            if (slideRoutine != null)
            {
                FinishSlide();
            }
        }

        public void Next() => Move(1);

        public void Previous() => Move(-1);

        // The finger takes hold of the island, from wherever it is (even halfway through a slide).
        private void OnDragStarted()
        {
            if (islandSlider == null)
            {
                return;
            }

            if (slideRoutine != null)
            {
                StopCoroutine(slideRoutine);
                slideRoutine = null;
                if (!slideShownAct)
                {
                    ShowNewAct(); // it was still sliding out: show the act it was going to
                }

                slideShownAct = false;
            }

            Canvas canvas = islandSlider.GetComponentInParent<Canvas>();
            canvasScale = canvas != null ? Mathf.Max(1e-4f, canvas.rootCanvas.scaleFactor) : 1f;
            dragStartX = islandSlider.anchoredPosition.x - sliderHome.x;
        }

        // The island follows the finger. Past the first or last act it only gives a little, like a rubber band.
        private void OnDragging(float pixels)
        {
            if (islandSlider == null || slideRoutine != null)
            {
                return;
            }

            float x = dragStartX + pixels / canvasScale;
            bool pastEdge = (x > 0f && index == 0) || (x < 0f && index == Acts.Length - 1);
            if (pastEdge)
            {
                x *= edgeResistance;
            }

            ShowIslandAt(x);
        }

        // Let go: carry on to the next act from where the island is, or spring back if it was not a swipe (or there is
        // no act that way).
        private void OnReleased(int direction)
        {
            if (islandSlider == null)
            {
                Move(direction);
                return;
            }

            int target = Mathf.Clamp(index + direction, 0, Acts.Length - 1);
            if (direction != 0 && target != index)
            {
                Move(direction);
            }
            else if (isActiveAndEnabled)
            {
                slideRoutine = StartCoroutine(SpringBack());
            }
            else
            {
                ShowIslandAt(0f);
            }
        }

        private void ShowIslandAt(float x)
        {
            islandSlider.anchoredPosition = sliderHome + new Vector2(x, 0f);
            if (sliderGroup != null && fadeWhileSliding && slideDistance > 0f)
            {
                sliderGroup.alpha = 1f - Mathf.Clamp01(Mathf.Abs(x) / slideDistance);
            }
        }

        private IEnumerator SpringBack()
        {
            float from = islandSlider.anchoredPosition.x - sliderHome.x;
            slideShownAct = true; // nothing new to show
            for (float time = 0f; time < springBackDuration; time += Time.unscaledDeltaTime)
            {
                ShowIslandAt(Mathf.Lerp(from, 0f, EaseOut(time / springBackDuration)));
                yield return null;
            }

            ShowIslandAt(0f);
            if (sliderGroup != null)
            {
                sliderGroup.alpha = 1f;
            }

            slideRoutine = null;
        }

        private void Move(int step)
        {
            int target = Mathf.Clamp(index + step, 0, Acts.Length - 1);
            if (target == index)
            {
                return;
            }

            index = target;

            if (islandSlider == null || !isActiveAndEnabled)
            {
                ShowNewAct();
                return;
            }

            // A slide still running (fast taps or swipes) is taken over from wherever the island is right now: no snap.
            if (slideRoutine != null)
            {
                StopCoroutine(slideRoutine);
            }

            slideRoutine = StartCoroutine(SlideTo(step > 0 ? 1 : -1));
        }

        private void ShowNewAct()
        {
            Refresh();
            if (countUpOnActChange)
            {
                StartCountUp();
            }

            ActChanged?.Invoke(CurrentAct);
        }

        // The island slides out the way the player swiped (next: to the left), the newest act is shown, and its island
        // slides in from the other side, overshooting a little before it settles. It starts from wherever the island is,
        // so a tap during another slide carries on smoothly instead of jumping.
        private IEnumerator SlideTo(int direction)
        {
            Vector2 outSpot = sliderHome + new Vector2(-direction * slideDistance, 0f);
            Vector2 inSpot = sliderHome + new Vector2(direction * slideDistance, 0f);
            Vector2 from = islandSlider.anchoredPosition;
            float fromAlpha = sliderGroup != null ? sliderGroup.alpha : 1f;
            slideShownAct = false;
            AudioManager.Play(Sfx.Whoosh);

            // Only the distance still to go: an island already halfway out finishes in half the time.
            float remaining = slideDistance > 0f ? Mathf.Clamp01(Vector2.Distance(from, outSpot) / slideDistance) : 0f;
            float outTime = slideOutDuration * remaining;
            if (sliderGroup != null && fadeWhileSliding && fromAlpha < 0.05f)
            {
                outTime = 0f; // it had only just started coming in and is not visible yet: swap straight away
            }

            for (float time = 0f; time < outTime; time += Time.unscaledDeltaTime)
            {
                float t = time / outTime;
                float eased = remaining >= 0.999f ? t * t : t; // speeds up from rest; keeps its pace if already moving
                islandSlider.anchoredPosition = Vector2.LerpUnclamped(from, outSpot, eased);
                if (sliderGroup != null && fadeWhileSliding)
                {
                    sliderGroup.alpha = Mathf.Lerp(fromAlpha, 0f, eased);
                }

                yield return null;
            }

            ShowNewAct();
            slideShownAct = true;
            islandSlider.anchoredPosition = inSpot;
            if (sliderGroup != null && fadeWhileSliding)
            {
                sliderGroup.alpha = 0f;
            }

            for (float time = 0f; time < slideInDuration; time += Time.unscaledDeltaTime)
            {
                float t = time / slideInDuration;
                islandSlider.anchoredPosition = Vector2.LerpUnclamped(inSpot, sliderHome, EaseOutBack(t, slideOvershoot));
                if (sliderGroup != null && fadeWhileSliding)
                {
                    sliderGroup.alpha = Mathf.Clamp01(t * 2f);
                }

                yield return null;
            }

            islandSlider.anchoredPosition = sliderHome;
            if (sliderGroup != null)
            {
                sliderGroup.alpha = 1f;
            }

            slideRoutine = null;
        }

        // Stops a running slide with the island home and the current act shown.
        private void FinishSlide()
        {
            if (slideRoutine != null)
            {
                StopCoroutine(slideRoutine);
            }

            slideRoutine = null;
            if (islandSlider != null)
            {
                islandSlider.anchoredPosition = sliderHome;
            }

            if (sliderGroup != null)
            {
                sliderGroup.alpha = 1f;
            }

            if (!slideShownAct)
            {
                ShowNewAct();
            }

            slideShownAct = false;
        }

        // 0 to 1, arriving fast, going past 1 by about overshoot, then settling back.
        private static float EaseOutBack(float t, float overshoot)
        {
            t = Mathf.Clamp01(t);
            if (overshoot <= 0f)
            {
                return EaseOut(t);
            }

            float c = overshoot * 25f; // overshoot 0.04 gives about 4% past the end
            float u = t - 1f;
            return 1f + (c + 1f) * u * u * u + c * u * u;
        }

        /// <summary>Stars the player has earned in an act, and how many the act has in total.</summary>
        public (int collected, int total) GetStars(ActId act)
        {
            int index = (int)act - 1;
            ActResource resource = acts != null && index >= 0 && index < acts.Length ? acts[index] : null;

            int levelCount = 0;
            int collected = 0;
            if (resource != null)
            {
                foreach (ActLevelSlot slot in resource.levels)
                {
                    if (slot == null || slot.level == null)
                    {
                        continue;
                    }

                    levelCount++;
                    LevelRecord record = SaveSystem.GetLevel(slot.level);
                    if (record != null)
                    {
                        collected += Mathf.Clamp(record.stars, 0, starsPerLevel);
                    }
                }
            }

            if (levelCount == 0)
            {
                levelCount = defaultLevelCount;
            }

            return (collected, levelCount * starsPerLevel);
        }

        // The act's own island, or the starting one for acts that have none yet. While locked, LockedTint shows the act's
        // locked island if it has one (and the island under it is hidden so its shape cannot peek out), otherwise the
        // same island in LockedTint's colour.
        private void RefreshIsland()
        {
            ActResource act = CurrentActResource;
            Sprite island = act != null && act.islandSprite != null ? act.islandSprite : defaultIsland;
            Sprite lockedArt = act != null ? act.lockedIslandSprite : null;
            bool useLockedArt = IsCurrentActLocked && lockedArt != null;

            if (islandImage != null)
            {
                islandImage.sprite = island;
                islandImage.enabled = !useLockedArt;
            }

            Sprite overlay = useLockedArt ? lockedArt : island;
            if (lockedImage != null && overlay != null)
            {
                lockedImage.sprite = overlay;
            }
        }

        // Shows the shown act's stars straight away, stopping any count in progress.
        private void RefreshStars()
        {
            if (countRoutine != null)
            {
                StopCoroutine(countRoutine);
            }

            countRoutine = null;

            (int collected, int total) = GetStars(CurrentAct);
            float fraction = total > 0 ? (float)collected / total : 0f;
            ShowStars(collected, total, fraction, fraction);
        }

        private void StartCountUp()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            if (countRoutine != null)
            {
                StopCoroutine(countRoutine);
            }

            countRoutine = StartCoroutine(CountUp());
        }

        // The delay bar rises to the result first; a moment later the number and the fill follow it together.
        private IEnumerator CountUp()
        {
            (int collected, int total) = GetStars(CurrentAct);
            float fraction = total > 0 ? (float)collected / total : 0f;
            if (collected <= 0)
            {
                countRoutine = null;
                yield break; // nothing to count; Refresh already shows 0
            }

            ShowStars(0, total, 0f, 0f);

            // When the panel opens under the loading circle, wait until it has gone.
            while (ScreenTransition.IsRunning)
            {
                yield return null;
            }

            if (countStartDelay > 0f)
            {
                yield return new WaitForSecondsRealtime(countStartDelay);
            }

            float end = Mathf.Max(delayFillDuration, delayLead + countDuration);
            for (float time = 0f; time < end; time += Time.unscaledDeltaTime)
            {
                float delay = EaseOut(time / delayFillDuration);
                float count = EaseOut((time - delayLead) / countDuration);
                ShowStars(Mathf.RoundToInt(collected * count), total, fraction * count, fraction * delay);
                yield return null;
            }

            ShowStars(collected, total, fraction, fraction);
            countRoutine = null;
        }

        // 0 to 1, slowing down as it arrives. Below 0 stays 0, above 1 stays 1.
        private static float EaseOut(float t)
        {
            t = Mathf.Clamp01(t);
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        private void ShowStars(int shown, int total, float fill, float delay)
        {
            if (currentStars != null)
            {
                currentStars.text = shown.ToString();
            }

            if (maxStars != null)
            {
                maxStars.text = total.ToString();
            }

            if (progressSlider != null)
            {
                progressSlider.normalizedValue = fill;
            }

            if (progressDelaySlider != null)
            {
                progressDelaySlider.normalizedValue = delay;
            }
        }

        private void Refresh()
        {
            if (actLabel != null)
            {
                actLabel.text = string.Format(labelFormat, (int)CurrentAct);
            }

            if (lockedTint != null)
            {
                lockedTint.SetActive(IsCurrentActLocked);
            }

            RefreshIsland();

            if (proceedButton != null)
            {
                proceedButton.interactable = !IsCurrentActLocked;
            }

            if (aboutButton != null)
            {
                aboutButton.interactable = HasAboutInfo(CurrentActResource);
            }

            if (previousButton != null)
            {
                previousButton.interactable = index > 0;
            }

            if (nextButton != null)
            {
                nextButton.interactable = index < Acts.Length - 1;
            }

            RefreshStars();

            if (indicators == null)
            {
                return;
            }

            for (int i = 0; i < indicators.Length; i++)
            {
                if (indicators[i] == null)
                {
                    continue;
                }

                indicators[i].gameObject.SetActive(i < Acts.Length);
                indicators[i].color = i == index ? activeColor : inactiveColor;
            }
        }
    }
}
