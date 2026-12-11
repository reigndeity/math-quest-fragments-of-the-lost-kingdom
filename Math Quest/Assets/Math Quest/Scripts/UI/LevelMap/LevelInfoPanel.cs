using System.Collections;
using MathQuest.Audio;
using MathQuest.Core;
using MathQuest.Core.Save;
using MathQuest.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.LevelMap
{
    /// <summary>
    /// On the AboutCurrentLevelPanel. One panel is reused for every level: <see cref="Show"/> fills it for the
    /// tapped level and opens it, and the Play button starts that level in the Battle scene.
    /// It shows the stars and best time saved for the level, and what each star asks for: the requirement bubble of
    /// one star at a time slides and fades in. When the panel opens it is the top star's; tapping another star shows
    /// that star's instead (earned or not, so the best time can be compared with it).
    /// </summary>
    public sealed class LevelInfoPanel : MonoBehaviour
    {
        [Tooltip("The star holders in order: star 1 first (the one that fills first).")]
        [SerializeField] private RectTransform[] stars = System.Array.Empty<RectTransform>();
        [Tooltip("The child of each star holder turned on when that star is earned.")]
        [SerializeField] private string starFillName = "StarFill";

        [Header("Star requirements")]
        [Tooltip("The child of each star holder that tells what the star asks for (it needs a CanvasGroup).")]
        [SerializeField] private string requirementName = "RequirementForStar";
        [Tooltip("The text inside the requirement that shows the time.")]
        [SerializeField] private string requirementValueName = "LevelTimerRequiredValue";
        [Tooltip("Shown on the first star's requirement: it only asks for the level to be won.")]
        [SerializeField] private string winText = "Win";
        [Tooltip("Where the requirement starts, relative to where it rests. It slides from there to its place while it fades in.")]
        [SerializeField] private Vector2 requirementSlideOffset = new Vector2(0f, 40f);
        [SerializeField, Min(0.01f)] private float requirementSlideDuration = 0.3f;
        [Tooltip("Seconds after the panel opens before the first requirement slides in.")]
        [SerializeField, Min(0f)] private float requirementDelay = 0.15f;

        [Header("Best time")]
        [Tooltip("The BestTimeValue text. Shows the fastest winning time from the save, or --:-- if the level has not been won.")]
        [SerializeField] private TMP_Text bestTimeValue;
        [SerializeField] private string noTimeText = "--:--";

        [Header("Play")]
        [SerializeField] private Button playButton;
        [Tooltip("Gives the act the level belongs to.")]
        [SerializeField] private LevelMapView map;
        [Tooltip("Must be in Build Settings.")]
        [SerializeField] private string battleSceneName = "Battle";
        [Tooltip("On: a loading transition plays while the Battle scene loads.")]
        [SerializeField] private bool useTransition = true;
        [Tooltip("Which transition plays when a level starts. The rest of the game uses the default one.")]
        [SerializeField] private WipeStyle transitionStyle = WipeStyle.PixelWave;

        /// <summary>The level the panel is showing.</summary>
        public LevelNode Current { get; private set; }

        private RectTransform[] requirements;
        private Vector2[] requirementRest;
        private CanvasGroup[] requirementGroups;
        private int shownRequirement = -1;
        private Coroutine slideRoutine;

        private void Awake()
        {
            if (playButton != null)
            {
                playButton.onClick.AddListener(Play);
            }

            // Tapping a star shows what that star asks for.
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null)
                {
                    continue;
                }

                if (!stars[i].TryGetComponent(out LevelStarTap tap))
                {
                    tap = stars[i].gameObject.AddComponent<LevelStarTap>();
                }

                int index = i;
                tap.Tapped += () => ShowRequirement(index);
            }
        }

        private void OnDestroy()
        {
            if (playButton != null)
            {
                playButton.onClick.RemoveListener(Play);
            }
        }

        public void Show(LevelNode node)
        {
            Current = node;

            int earned = node != null ? node.Stars : 0;
            for (int i = 0; i < stars.Length; i++)
            {
                if (stars[i] == null)
                {
                    continue;
                }

                Transform fill = stars[i].Find(starFillName);
                if (fill != null)
                {
                    fill.gameObject.SetActive(i < earned);
                }
            }

            if (bestTimeValue != null)
            {
                bool won = node != null && node.State == LevelNodeState.Completed && node.BestTime > 0f;
                bestTimeValue.text = won ? TimeFormat.Minutes(node.BestTime) : noTimeText;
            }

            // By default the top star's requirement shows.
            FindRequirements();
            HideAllRequirements();
            shownRequirement = -1;

            if (!gameObject.activeSelf)
            {
                AudioManager.Play(Sfx.SlideIn);
            }

            gameObject.SetActive(true);

            if (stars.Length > 0)
            {
                ShowRequirement(stars.Length - 1, requirementDelay);
            }
        }

        public void Hide()
        {
            if (gameObject.activeSelf && gameObject.activeInHierarchy)
            {
                AudioManager.Play(Sfx.SlideOut); // only when it was open
            }

            gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            // Closing the panel stops a slide half way; the next one starts again from its own spot.
            slideRoutine = null;
        }

        // The requirement bubbles and where they rest, noted before anything moves them.
        private void FindRequirements()
        {
            if (requirements != null)
            {
                return;
            }

            requirements = new RectTransform[stars.Length];
            requirementRest = new Vector2[stars.Length];
            requirementGroups = new CanvasGroup[stars.Length];

            for (int i = 0; i < stars.Length; i++)
            {
                Transform found = stars[i] != null ? stars[i].Find(requirementName) : null;
                if (found == null)
                {
                    continue;
                }

                requirements[i] = (RectTransform)found;
                requirementRest[i] = requirements[i].anchoredPosition;
                requirementGroups[i] = found.GetComponent<CanvasGroup>();
                if (requirementGroups[i] == null)
                {
                    requirementGroups[i] = found.gameObject.AddComponent<CanvasGroup>();
                }
            }
        }

        private void HideAllRequirements()
        {
            if (requirements == null)
            {
                return;
            }

            foreach (RectTransform requirement in requirements)
            {
                if (requirement != null)
                {
                    requirement.gameObject.SetActive(false);
                }
            }
        }

        /// <summary>
        /// Shows what the star at this position (0 is the first) asks for, in place of the one shown before. It shows
        /// for earned stars too, so the player can compare their time with what each star needs.
        /// </summary>
        public void ShowRequirement(int index)
        {
            ShowRequirement(index, 0f);
        }

        private void ShowRequirement(int index, float delay)
        {
            FindRequirements();
            if (requirements == null || index < 0 || index >= requirements.Length || requirements[index] == null)
            {
                return;
            }

            if (index == shownRequirement)
            {
                return; // already showing
            }

            if (slideRoutine != null)
            {
                StopCoroutine(slideRoutine);
                slideRoutine = null;
            }

            HideAllRequirements();
            shownRequirement = index;

            SetRequirementText(index);

            // Show() calls this just as the panel switches on, so wait until it is on before sliding.
            if (isActiveAndEnabled)
            {
                slideRoutine = StartCoroutine(SlideIn(index, delay));
            }
            else
            {
                StartCoroutine(StartWhenActive(index, delay));
            }
        }

        private IEnumerator StartWhenActive(int index, float delay)
        {
            while (!isActiveAndEnabled)
            {
                yield return null;
            }

            if (shownRequirement == index)
            {
                slideRoutine = StartCoroutine(SlideIn(index, delay));
            }
        }

        // Fades in while sliding from the offset to its place, both at once.
        private IEnumerator SlideIn(int index, float delay)
        {
            RectTransform bubble = requirements[index];
            CanvasGroup group = requirementGroups[index];
            Vector2 rest = requirementRest[index];

            bubble.gameObject.SetActive(true);
            group.alpha = 0f;
            bubble.anchoredPosition = rest + requirementSlideOffset;

            if (delay > 0f)
            {
                yield return new WaitForSecondsRealtime(delay);
            }

            for (float time = 0f; time < requirementSlideDuration; time += Time.unscaledDeltaTime)
            {
                float t = time / requirementSlideDuration;
                float eased = 1f - (1f - t) * (1f - t) * (1f - t); // slows down as it arrives
                group.alpha = t;
                bubble.anchoredPosition = Vector2.LerpUnclamped(rest + requirementSlideOffset, rest, eased);
                yield return null;
            }

            group.alpha = 1f;
            bubble.anchoredPosition = rest;
            slideRoutine = null;
        }

        // The time this star needs: the top star's time, the middle star's time, and just winning for the first.
        private void SetRequirementText(int index)
        {
            Transform label = FindDeep(requirements[index], requirementValueName);
            if (label == null || !label.TryGetComponent(out TMP_Text text))
            {
                return;
            }

            LevelResource level = Current != null ? Current.Level : null;
            if (level == null)
            {
                return;
            }

            if (index == 0)
            {
                text.text = winText;
            }
            else if (index == 1)
            {
                text.text = TimeFormat.Minutes(level.twoStarTime);
            }
            else
            {
                text.text = TimeFormat.Minutes(level.threeStarTime);
            }
        }

        private static Transform FindDeep(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>Starts the shown level: remembers it, then swaps this scene for the Battle scene.</summary>
        public void Play()
        {
            if (Current == null || Current.Level == null || map == null || map.Act == null)
            {
                return;
            }

            LevelSession.Set(map.Act, Current.Level);
            AudioManager.PlayMusic(Current.Level.BattleMusicIn(map.Act)); // changes while the screen covers, so the battle opens with its music
            SceneLoader.Replace(battleSceneName, gameObject.scene, useTransition, transitionStyle);
        }
    }
}
