using System.Collections;
using System.Collections.Generic;
using MathQuest.Audio;
using MathQuest.Core;
using MathQuest.Core.Save;
using UnityEngine;

namespace MathQuest.UI.Menu
{
    /// <summary>
    /// On the MainMenuPanel. Each time the panel opens (once the loading circle has gone):
    /// 1. the title pops in, from nothing past full size and back (0 → 1.25 → 1);
    /// 2. the floaters fade in, and from then on bob up and down by themselves;
    /// 3. the Play button fades in while sliding up into place;
    /// 4. only then do the Setting and About buttons fade in.
    /// Nothing can be pressed until it has appeared.
    ///
    /// <see cref="PlayExit"/> sends it all away again (used by New Game): the corner buttons fade out, then the Play
    /// button dips and drops out of the bottom while the title dips and flies out of the top.
    /// </summary>
    public sealed class MainMenuIntro : MonoBehaviour
    {
        [Header("Initial fade (only when the game starts)")]
        [Tooltip("A black cover over the main menu (InitialFade) that fades from 1 to 0 before the intro, right after the splash "
                 + "screen. Empty: the child called InitialFade.")]
        [SerializeField] private CanvasGroup initialFade;
        [SerializeField, Min(0.01f)] private float initialFadeDuration = 0.6f;

        [Header("Title")]
        [SerializeField] private RectTransform title;
        [Tooltip("How far past full size the title grows before settling (1.25 = 125%).")]
        [SerializeField, Min(1f)] private float titleOvershoot = 1.25f;
        [SerializeField, Min(0.01f)] private float titleGrowDuration = 0.3f;
        [SerializeField, Min(0.01f)] private float titleSettleDuration = 0.15f;

        [Header("Floaters")]
        [Tooltip("The floating pieces around the title, each with a Canvas Group. Empty: every child of the title whose name starts with Floater_.")]
        [SerializeField] private List<CanvasGroup> floaters = new();
        [SerializeField, Min(0.01f)] private float floaterFadeDuration = 0.4f;
        [Tooltip("Seconds between one floater starting to fade in and the next.")]
        [SerializeField, Min(0f)] private float floaterFadeStagger = 0.04f;
        [Tooltip("How far each floater drifts up and down, in UI units.")]
        [SerializeField, Min(0f)] private float bobHeight = 8f;
        [Tooltip("Seconds for one full up-and-down. Each floater gets a slightly different speed and starting point so they never move together.")]
        [SerializeField, Min(0.1f)] private float bobPeriod = 2.4f;

        [Header("Play button")]
        [SerializeField] private CanvasGroup playButton;
        [Tooltip("How far below its place the Play button starts.")]
        [SerializeField] private float playSlideDistance = 100f;
        [SerializeField, Min(0.01f)] private float playDuration = 0.35f;

        [Header("Setting and About buttons")]
        [SerializeField] private CanvasGroup settingButton;
        [SerializeField] private CanvasGroup aboutButton;
        [SerializeField, Min(0.01f)] private float cornerFadeDuration = 0.3f;

        [Header("Exit (New Game)")]
        [SerializeField, Min(0.01f)] private float exitCornerFadeDuration = 0.2f;
        [Tooltip("How far the Play button and the title first move the wrong way before they go (the pull before the throw).")]
        [SerializeField, Min(0f)] private float exitAnticipation = 10f;
        [SerializeField, Min(0.01f)] private float exitAnticipationDuration = 0.12f;
        [Tooltip("How far down the Play button drops. Enough to leave the screen.")]
        [SerializeField] private float playExitDistance = 700f;
        [SerializeField, Min(0.01f)] private float playExitDuration = 0.35f;
        [Tooltip("How far up the title flies. Enough to leave the screen.")]
        [SerializeField] private float titleExitDistance = 1300f;
        [SerializeField, Min(0.01f)] private float titleExitDuration = 0.45f;
        [Tooltip("Seconds after the Play button starts leaving before the title follows.")]
        [SerializeField, Min(0f)] private float titleExitDelay = 0.08f;

        [Header("Timing")]
        [Tooltip("Seconds after the loading circle has gone before the title pops in.")]
        [SerializeField, Min(0f)] private float startDelay = 0.1f;
        [Tooltip("Pause between one step finishing and the next starting.")]
        [SerializeField, Min(0f)] private float gap = 0.05f;

        private static bool initialFadeDone; // once per game: coming back to the main menu later does not fade from black

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => initialFadeDone = false; // in case Enter Play Mode skips the domain reload

        private readonly List<RectTransform> floaterRects = new();
        private readonly List<Vector2> floaterRest = new();
        private readonly List<float> bobSpeed = new();
        private readonly List<float> bobPhase = new();
        private RectTransform playRect;
        private Vector2 playRest;
        private Vector2 titleRest;
        private bool exiting;
        private bool bobbing;
        private float bobTime;

        private void Awake()
        {
            if (initialFade == null)
            {
                Transform cover = transform.Find("InitialFade");
                if (cover != null)
                {
                    cover.TryGetComponent(out initialFade);
                }
            }

            if (floaters.Count == 0 && title != null)
            {
                foreach (CanvasGroup group in title.GetComponentsInChildren<CanvasGroup>(true))
                {
                    if (group.name.StartsWith("Floater_"))
                    {
                        floaters.Add(group);
                    }
                }
            }

            foreach (CanvasGroup floater in floaters)
            {
                var rect = floater != null ? floater.transform as RectTransform : null;
                floaterRects.Add(rect);
                floaterRest.Add(rect != null ? rect.anchoredPosition : Vector2.zero);
                bobSpeed.Add(Random.Range(0.85f, 1.15f)); // not all at the same pace
                bobPhase.Add(Random.Range(0f, Mathf.PI * 2f)); // nor in step
            }

            if (playButton != null)
            {
                playRect = playButton.transform as RectTransform;
                if (playRect != null)
                {
                    playRest = playRect.anchoredPosition;
                }
            }

            if (title != null)
            {
                titleRest = title.anchoredPosition;
            }
        }

        /// <summary>
        /// Sends the menu away: the corner buttons fade out, then the Play button drops out of the bottom and the title
        /// flies out of the top, each after a small pull the other way. <paramref name="done"/> runs once all have gone.
        /// </summary>
        public void PlayExit(System.Action done)
        {
            if (exiting)
            {
                return;
            }

            if (!isActiveAndEnabled)
            {
                done?.Invoke();
                return;
            }

            StopAllCoroutines(); // an unfinished intro stops where it is
            AudioManager.PlayTitleMusic(0.25f); // in case the intro was cut short before its music cue
            AudioManager.Play(Sfx.Whoosh);
            StartCoroutine(Exit(done));
        }

        private IEnumerator Exit(System.Action done)
        {
            exiting = true;

            // Nothing can be pressed on the way out.
            foreach (CanvasGroup group in new[] { playButton, settingButton, aboutButton })
            {
                if (group == null)
                {
                    continue;
                }

                group.interactable = false;
                group.blocksRaycasts = false;
            }

            // 1. The corner buttons fade out.
            if (settingButton != null)
            {
                StartCoroutine(Fade(settingButton, 0f, exitCornerFadeDuration));
            }

            if (aboutButton != null)
            {
                StartCoroutine(Fade(aboutButton, 0f, exitCornerFadeDuration));
            }

            yield return Wait(exitCornerFadeDuration);

            // 2. The Play button drops out of the bottom, and a moment later the title flies out of the top.
            if (playRect != null)
            {
                StartCoroutine(Throw(playRect, playButton, -1f, playExitDistance, playExitDuration));
            }

            yield return Wait(titleExitDelay);

            if (title != null)
            {
                yield return Throw(title, null, 1f, titleExitDistance, titleExitDuration);
            }
            else
            {
                yield return Wait(playExitDuration);
            }

            exiting = false;
            done?.Invoke();
        }

        // A small pull the opposite way, then away in that direction (up is 1, down is -1), speeding up as it goes.
        private IEnumerator Throw(RectTransform rect, CanvasGroup fade, float direction, float distance, float duration)
        {
            Vector2 start = rect.anchoredPosition;
            Vector2 pulled = start - new Vector2(0f, direction * exitAnticipation);
            Vector2 gone = start + new Vector2(0f, direction * distance);

            if (exitAnticipation > 0f)
            {
                yield return Tween(exitAnticipationDuration, t => rect.anchoredPosition = Vector2.Lerp(start, pulled, EaseOutSine(t)));
            }

            float fromAlpha = fade != null ? fade.alpha : 1f;
            yield return Tween(duration, t =>
            {
                rect.anchoredPosition = Vector2.LerpUnclamped(pulled, gone, EaseIn(t));
                if (fade != null)
                {
                    fade.alpha = Mathf.Lerp(fromAlpha, 0f, t);
                }
            });
            rect.anchoredPosition = gone;
        }

        private void OnEnable()
        {
            // Coming back to the main menu (not the first launch): the title music starts now, while the screen covers,
            // like every other screen's music. Only the very first intro saves it for after its own sounds.
            if (initialFadeDone)
            {
                AudioManager.PlayTitleMusic();
            }

            SaveSystem.Changed += RefreshAboutButton; // a reset in Settings hides it again
            RefreshAboutButton();
            HideAll();
            StartCoroutine(Play());
        }

        // The About button is only there once the player has a save, so a new player goes straight for Play.
        private void RefreshAboutButton()
        {
            if (aboutButton != null)
            {
                aboutButton.gameObject.SetActive(SaveSystem.HasSave);
            }
        }

        private void OnDisable()
        {
            SaveSystem.Changed -= RefreshAboutButton;
            // Leave everything in place for the editor and for the next time the panel opens.
            bobbing = false;
            ShowAllNow();
        }

        private void Update()
        {
            if (!bobbing)
            {
                return;
            }

            bobTime += Time.unscaledDeltaTime;
            float angular = Mathf.PI * 2f / bobPeriod;
            for (int i = 0; i < floaterRects.Count; i++)
            {
                if (floaterRects[i] == null)
                {
                    continue;
                }

                float y = Mathf.Sin(bobTime * angular * bobSpeed[i] + bobPhase[i]) * bobHeight;
                floaterRects[i].anchoredPosition = floaterRest[i] + new Vector2(0f, y);
            }
        }

        private IEnumerator Play()
        {
            while (ScreenTransition.IsRunning)
            {
                yield return null;
            }

            // 0. When the game has just started: the black cover fades away first.
            if (initialFade != null && !initialFadeDone)
            {
                initialFadeDone = true;
                yield return Fade(initialFade, 0f, initialFadeDuration);
            }
            if (startDelay > 0f)
            {
                yield return Wait(startDelay);
            }

            // 1. The title pops in (its sound rises with it and hits as it reaches full size).
            AudioManager.Play(Sfx.TitlePop);
            if (title != null)
            {
                yield return Tween(titleGrowDuration, t => SetScale(title, Mathf.LerpUnclamped(0f, titleOvershoot, EaseOut(t))));
                yield return Tween(titleSettleDuration, t => SetScale(title, Mathf.Lerp(titleOvershoot, 1f, EaseInOut(t))));
                SetScale(title, 1f);
            }

            // 2. The floaters fade in one after another and start drifting straight away.
            bobbing = true;
            for (int i = 0; i < floaters.Count; i++)
            {
                if (floaters[i] != null)
                {
                    StartCoroutine(Fade(floaters[i], 1f, floaterFadeDuration));
                    AudioManager.PlayPitched(Sfx.FloaterSparkle, FloaterPitch(i)); // each one a step higher
                }
                if (floaterFadeStagger > 0f)
                {
                    yield return Wait(floaterFadeStagger);
                }
            }
            yield return Wait(floaterFadeDuration);
            yield return Wait(gap);

            // 3. The Play button slides up into place while fading in.
            if (playButton != null)
            {
                AudioManager.Play(Sfx.PlaySlide);
                Vector2 from = playRest - new Vector2(0f, playSlideDistance);
                yield return Tween(playDuration, t =>
                {
                    if (playRect != null)
                    {
                        playRect.anchoredPosition = Vector2.LerpUnclamped(from, playRest, EaseOut(t));
                    }

                    playButton.alpha = t;
                });
                SetGroup(playButton, 1f);
                if (playRect != null)
                {
                    playRect.anchoredPosition = playRest;
                }
            }
            yield return Wait(gap);

            // 4. Then the corner buttons fade in together, and the music starts with them.
            AudioManager.PlayTitleMusic(0.25f);
            if (settingButton != null)
            {
                StartCoroutine(Fade(settingButton, 1f, cornerFadeDuration));
            }

            if (aboutButton != null)
            {
                StartCoroutine(Fade(aboutButton, 1f, cornerFadeDuration));
            }
        }

        // ------------------------------------------------------------ helpers

        // Up a major pentatonic scale, one step per floater (and on into the next octave), so they sparkle upward.
        private static readonly int[] PentatonicSteps = { 0, 2, 4, 7, 9 };

        private static float FloaterPitch(int index)
        {
            int semitones = PentatonicSteps[index % 5] + 12 * (index / 5);
            return Mathf.Pow(2f, semitones / 12f);
        }

        private void HideAll()
        {
            bobbing = false;
            SetCover(initialFadeDone ? 0f : 1f);
            if (title != null)
            {
                SetScale(title, 0f);
                title.anchoredPosition = titleRest;
            }
            for (int i = 0; i < floaters.Count; i++)
            {
                SetGroup(floaters[i], 0f);
                if (i < floaterRects.Count && floaterRects[i] != null)
                {
                    floaterRects[i].anchoredPosition = floaterRest[i]; // lists are empty after a recompile in Play mode
                }
            }
            SetGroup(playButton, 0f);
            if (playRect != null)
            {
                playRect.anchoredPosition = playRest;
            }

            SetGroup(settingButton, 0f);
            SetGroup(aboutButton, 0f);
        }

        private void ShowAllNow()
        {
            exiting = false;
            if (initialFadeDone)
            {
                SetCover(0f); // before the first fade the cover stays black, so nothing flashes
            }

            if (title != null)
            {
                SetScale(title, 1f);
                title.anchoredPosition = titleRest;
            }
            for (int i = 0; i < floaters.Count; i++)
            {
                SetGroup(floaters[i], 1f);
                if (i < floaterRects.Count && floaterRects[i] != null)
                {
                    floaterRects[i].anchoredPosition = floaterRest[i]; // lists are empty after a recompile in Play mode
                }
            }
            SetGroup(playButton, 1f);
            if (playRect != null)
            {
                playRect.anchoredPosition = playRest;
            }

            SetGroup(settingButton, 1f);
            SetGroup(aboutButton, 1f);
        }

        private IEnumerator Fade(CanvasGroup group, float to, float duration)
        {
            float from = group.alpha;
            yield return Tween(duration, t => group.alpha = Mathf.Lerp(from, to, t));
            SetGroup(group, to);
        }

        // The black cover never catches taps, whatever its alpha.
        private void SetCover(float alpha)
        {
            if (initialFade == null)
            {
                return;
            }

            initialFade.alpha = alpha;
            initialFade.interactable = false;
            initialFade.blocksRaycasts = false;
        }

        // Faded out means it cannot be pressed either.
        private static void SetGroup(CanvasGroup group, float alpha)
        {
            if (group == null)
            {
                return;
            }

            group.alpha = alpha;
            group.interactable = alpha > 0.99f;
            group.blocksRaycasts = alpha > 0.99f;
        }

        private static void SetScale(Transform target, float scale) => target.localScale = new Vector3(scale, scale, 1f);

        private static IEnumerator Tween(float duration, System.Action<float> step)
        {
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                step(time / duration);
                yield return null;
            }
            step(1f);
        }

        private static IEnumerator Wait(float seconds)
        {
            if (seconds > 0f)
            {
                yield return new WaitForSecondsRealtime(seconds);
            }
        }

        private static float EaseOut(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
        private static float EaseIn(float t) => t * t * t;
        private static float EaseOutSine(float t) => Mathf.Sin(t * Mathf.PI * 0.5f);
        private static float EaseInOut(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;
    }
}
