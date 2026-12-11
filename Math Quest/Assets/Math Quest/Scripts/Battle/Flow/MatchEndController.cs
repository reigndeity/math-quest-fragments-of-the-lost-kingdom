using System.Collections;
using MathQuest.Audio;
using MathQuest.Battle.Vfx;
using MathQuest.Core;
using MathQuest.Core.Save;
using MathQuest.Data;
using MathQuest.UI.Menu;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Flow
{
    /// <summary>
    /// On UiCanvas. Opens the MatchEndPanel when the battle is over (after the enemy dissolves, or after the
    /// player's last words) and fills it: Victory or Defeat, this run's answering time, the best time, and the
    /// stars earned. Restart plays the same level again; Return goes back to the level selection.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MatchEndController : MonoBehaviour
    {
        [SerializeField] private BattleController battle;
        [SerializeField] private PauseController pause;
        [Tooltip("The BlurBackdropController. The background blurs while the match end panel is open.")]
        [SerializeField] private BlurBackdropController blur;

        [Header("Panel")]
        [Tooltip("The MatchEndPanel. It is turned on when the battle ends.")]
        [SerializeField] private GameObject matchEndPanel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private string victoryText = "VICTORY!";
        [SerializeField] private string defeatText = "DEFEAT...";
        [Tooltip("The MatchEndDisplay banner behind the title. It shows the Victory Banner or the Defeat Banner.")]
        [SerializeField] private Image banner;
        [Tooltip("The banner shown on a win (red). Empty keeps the banner's own sprite.")]
        [SerializeField] private Sprite victoryBanner;
        [Tooltip("The banner shown on a loss (blue). Empty keeps the banner's own sprite.")]
        [SerializeField] private Sprite defeatBanner;

        [Header("Times")]
        [SerializeField] private TMP_Text currentTimeValue;
        [SerializeField] private TMP_Text bestTimeValue;
        [Tooltip("Seconds after the panel opens before the current time starts counting (the length of the panel's own entrance).")]
        [SerializeField, Min(0f)] private float countStartDelay = 0.5f;
        [Tooltip("Seconds the current time takes to count up from 00:00.")]
        [SerializeField, Min(0.01f)] private float currentCountDuration = 1.2f;
        [Tooltip("Seconds the best time takes to count to the new best: down from the old best, or up from 00:00 on a first win.")]
        [SerializeField, Min(0.01f)] private float bestCountDuration = 1f;
        [Tooltip("Seconds between the current time landing and the best time starting to count.")]
        [SerializeField, Min(0f)] private float bestCountDelay = 0.25f;

        [Header("New best time")]
        [Tooltip("The NewHighscoreText. It is switched on when a new best time is set, and its Animator slides it in and then pulses it.")]
        [SerializeField] private GameObject newHighscoreText;
        [Tooltip("The Animator on BestTimeText. Its Shift bool makes room for the NewHighscoreText.")]
        [SerializeField] private Animator bestTimeTextAnimator;
        [SerializeField] private string shiftParameter = "Shift";

        [Header("Stars")]
        [Tooltip("One per star, star 1 first. Each is turned on when that star is earned.")]
        [SerializeField] private GameObject[] starFills = System.Array.Empty<GameObject>();
        [Tooltip("Seconds to wait after the current time has finished counting before the first star pops in.")]
        [SerializeField, Min(0f)] private float starsStartDelay = 0.15f;
        [Tooltip("Seconds between one star popping in and the next one starting.")]
        [SerializeField, Min(0f)] private float starInterval = 0.3f;
        [Tooltip("How long one star takes to settle.")]
        [SerializeField, Min(0.01f)] private float starPopDuration = 0.25f;
        [Tooltip("The scale an earned star starts at when it pops in. It then eases down to its normal size.")]
        [SerializeField, Min(1f)] private float starPopStartScale = 1.5f;

        [Header("Buttons")]
        [SerializeField] private Button restartButton;
        [SerializeField] private Button returnToLevelSelectionButton;
        [Tooltip("Must be in Build Settings.")]
        [SerializeField] private string menuSceneName = "Menu";
        [Tooltip("On: restarting and returning to the level selection play the loading transition (the circle).")]
        [SerializeField] private bool useTransition = true;

        private void Awake()
        {
            if (matchEndPanel != null)
            {
                matchEndPanel.SetActive(false);
            }

            if (battle != null)
            {
                battle.BattleEnded += OnBattleEnded;
            }

            if (restartButton != null)
            {
                restartButton.onClick.AddListener(Restart);
            }

            if (returnToLevelSelectionButton != null)
            {
                returnToLevelSelectionButton.onClick.AddListener(ReturnToLevelSelection);
            }
        }

        private void OnDestroy()
        {
            if (battle != null)
            {
                battle.BattleEnded -= OnBattleEnded;
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(Restart);
            }

            if (returnToLevelSelectionButton != null)
            {
                returnToLevelSelectionButton.onClick.RemoveListener(ReturnToLevelSelection);
            }
        }

        private bool resultsShown;

        private void OnBattleEnded(bool playerWon, float answeringTime)
        {
            // The battle music gives way to the fanfare or the game-over tune as the results open.
            AudioManager.StopMusic(0.4f);
            AudioManager.SetHeartbeat(false); // won on the last heart: no heartbeat under the fanfare
            AudioManager.Play(playerWon ? Sfx.Victory : Sfx.Defeat, 0.2f);
            // Only once: a second call would read the time this run just saved as the "old" best.
            if (resultsShown)
            {
                return;
            }

            resultsShown = true;

            LevelResource level = battle.Level;
            wonLevel = playerWon ? level : null;

            if (pause != null)
            {
                pause.DisablePausing();
            }

            int stars = playerWon && level != null ? level.StarsForTime(answeringTime) : 0;

            // The best time as it was before this run, to tell whether this run beats it.
            LevelRecord before = SaveSystem.GetLevel(level);
            bool hadBest = before != null && before.bestTime > 0f;
            float previousBest = hadBest ? before.bestTime : 0f;
            bool newBest = playerWon && level != null && (!hadBest || answeringTime < previousBest);

            // A win is saved (a better result replaces the old one), and it opens the next level on the map.
            if (playerWon && level != null)
            {
                SaveSystem.RecordWin(level, stars, answeringTime);
            }

            if (title != null)
            {
                title.text = playerWon ? victoryText : defeatText;
            }

            Sprite bannerSprite = playerWon ? victoryBanner : defeatBanner;
            if (banner != null && bannerSprite != null)
            {
                banner.sprite = bannerSprite;
            }

            // The current time starts at zero and counts up. The best time stands still: the old best, or the empty
            // text when there is none yet. If this run beats it, the sequence below counts it down.
            if (currentTimeValue != null)
            {
                currentTimeValue.text = Format(0f);
            }

            if (bestTimeValue != null)
            {
                bestTimeValue.text = hadBest ? Format(previousBest) : "--:--";
            }

            // The earned stars and the new best marker are not shown yet.
            foreach (GameObject fill in starFills)
            {
                if (fill != null)
                {
                    fill.SetActive(false);
                }
            }

            if (newHighscoreText != null)
            {
                newHighscoreText.SetActive(false);
            }

            if (blur != null && !blur.IsBlurred)
            {
                blur.FadeIn();
            }

            if (matchEndPanel != null)
            {
                matchEndPanel.SetActive(true);
            }

            StartCoroutine(ResultSequence(answeringTime, stars, hadBest, previousBest, newBest));
        }

        // The panel is up: the current time counts up, then the stars pop in, and a new best time counts the old one
        // down to it and announces itself.
        private IEnumerator ResultSequence(float answeringTime, int stars, bool hadBest, float previousBest, bool newBest)
        {
            yield return new WaitForSecondsRealtime(countStartDelay);

            yield return CountTime(currentTimeValue, 0f, answeringTime, currentCountDuration);

            if (stars > 0)
            {
                StartCoroutine(PopInStars(stars));
            }

            if (!newBest)
            {
                yield break;
            }

            // A beat after the current time lands, the best time counts to this run's time: down from the old best,
            // or up from 00:00 when this is the first win.
            yield return new WaitForSecondsRealtime(bestCountDelay);
            yield return CountTime(bestTimeValue, hadBest ? previousBest : 0f, answeringTime, bestCountDuration);

            // Then "Best Time:" moves aside while the NewHighscoreText slides in (both play from their Animators).
            if (bestTimeTextAnimator != null)
            {
                bestTimeTextAnimator.SetBool(shiftParameter, true);
            }

            if (newHighscoreText != null)
            {
                newHighscoreText.SetActive(true);
            }

            AudioManager.Play(Sfx.NewBest);
        }

        // A time that counts from one value to another and slows down as it arrives.
        private static IEnumerator CountTime(TMP_Text text, float from, float to, float duration)
        {
            if (text == null)
            {
                yield break;
            }

            int lastShown = int.MinValue;
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                float t = time / duration;
                float eased = 1f - (1f - t) * (1f - t);
                float value = Mathf.Lerp(from, to, eased);
                int shown = to >= from ? Mathf.FloorToInt(value) : Mathf.CeilToInt(value);
                text.text = FormatWhole(shown);
                if (shown != lastShown && lastShown != int.MinValue)
                {
                    AudioManager.Play(Sfx.TimeTick); // a tick each time the shown second changes
                }

                lastShown = shown;
                yield return null;
            }

            text.text = Format(to);
        }

        // Cascade: each earned star switches on at a bigger size and eases down to its normal one; the next star
        // starts a moment later, so they overlap a little.
        private IEnumerator PopInStars(int stars)
        {
            yield return new WaitForSecondsRealtime(starsStartDelay);

            for (int i = 0; i < starFills.Length && i < stars; i++)
            {
                if (starFills[i] != null)
                {
                    StartCoroutine(PopIn(starFills[i].transform));
                    AudioManager.PlayStar(i);
                }

                if (i < stars - 1)
                {
                    yield return new WaitForSecondsRealtime(starInterval);
                }
            }
        }

        private IEnumerator PopIn(Transform star)
        {
            Vector3 normal = Vector3.one;
            star.localScale = normal * starPopStartScale;
            star.gameObject.SetActive(true);

            for (float time = 0f; time < starPopDuration; time += Time.unscaledDeltaTime)
            {
                float t = time / starPopDuration;
                float eased = 1f - (1f - t) * (1f - t) * (1f - t); // eases out: quick at first, then settles
                star.localScale = Vector3.LerpUnclamped(normal * starPopStartScale, normal, eased);
                yield return null;
            }

            star.localScale = normal;
        }

        private LevelResource wonLevel; // set when this battle was won

        private void Restart()
        {
            // The level stays as it is: LevelSession (or the Inspector's level) is read again by the new battle.
            SceneLoader.Reload(gameObject.scene, useTransition);
        }

        private void ReturnToLevelSelection()
        {
            // The act's map music starts now, while the screen covers, so the map opens with it already playing.
            ActResource act = LevelSession.Act;
            if (act != null)
            {
                AudioManager.PlayMusic(act.levelMapMusic);
            }
            else
            {
                AudioManager.StopMusic();
            }

            LevelSession.Clear();
            if (wonLevel != null)
            {
                LevelSession.MarkJustWon(wonLevel); // its stars pop in on the map
            }

            MenuNavigation.OpenLevelSelection = true;
            SceneLoader.Replace(menuSceneName, gameObject.scene, useTransition);
        }

        // While counting, a time never shows its final number early (counting up rounds down, counting down rounds
        // up); the final number is rounded normally once the count lands.
        private static string Format(float seconds) => FormatWhole(Mathf.RoundToInt(seconds));

        private static string FormatWhole(int seconds)
        {
            int total = Mathf.Max(0, seconds);
            return $"{total / 60:00}:{total % 60:00}";
        }
    }
}
