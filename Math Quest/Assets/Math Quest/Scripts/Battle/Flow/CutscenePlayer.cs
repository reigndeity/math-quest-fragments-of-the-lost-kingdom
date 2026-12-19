using System.Collections;
using System.Collections.Generic;
using MathQuest.Audio;
using MathQuest.Battle.Characters;
using MathQuest.Battle.Dialogue;
using MathQuest.Battle.Vfx;
using MathQuest.Core.Save;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Flow
{
    /// <summary>
    /// On CutsceneDialogue (AnswerCanvas). Plays a level's intro cutscene over the blur: the player's and the
    /// character's pictures rise from behind the box, the box types each line, and the character changes face and
    /// sighs or exclaims as the lines ask. Nothing in it catches taps, so the battle's tap area still moves it on.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CutscenePlayer : MonoBehaviour
    {
        [Header("Parts")]
        [SerializeField] private BattleDialogueController dialogue;
        [SerializeField] private BlurBackdropController blur;
        [Tooltip("The player's picture when they picked the boy (IconBoy).")]
        [SerializeField] private Image playerBoyIcon;
        [Tooltip("The player's picture when they picked the girl (IconGirl).")]
        [SerializeField] private Image playerGirlIcon;
        [Tooltip("The story character's picture (IconOldMan). Its sprite follows each line's pose.")]
        [SerializeField] private Image characterIcon;
        [Tooltip("The box the lines type into (DialogueBox, with its Text (TMP) and TEXDraw).")]
        [SerializeField] private DialogueChatBox dialogueBox;
        [Tooltip("Optional. The puff for the Sigh effect, placed where it should appear (a child of the character's picture).")]
        [SerializeField] private Image sighImage;
        [Tooltip("Optional. The sparkle lines for the Exclaim effect, placed where they should appear (a child of the character's picture).")]
        [SerializeField] private Image exclaimImage;

        [Header("Showing and hiding (seconds)")]
        [Tooltip("After the blur starts fading in, wait this long before the pictures and the box come in.")]
        [SerializeField, Min(0f)] private float blurLead = 0.25f;
        [Tooltip("The pictures rising and the box growing in.")]
        [SerializeField, Min(0.01f)] private float showDuration = 0.45f;
        [Tooltip("The pictures sinking and the box shrinking away at the end.")]
        [SerializeField, Min(0.01f)] private float hideDuration = 0.35f;
        [Tooltip("How far below their place the pictures start (and sink back to).")]
        [SerializeField] private float riseDistance = 160f;
        [Tooltip("The box's size as it starts growing in (and shrinks back to), as a fraction of its own.")]
        [SerializeField, Range(0.5f, 1f)] private float boxStartScale = 0.9f;

        [Header("Speaker")]
        [Tooltip("The colour the picture of whoever is listening is tinted with, so the speaker stands out.")]
        [SerializeField] private Color listenerTint = new(0.6f, 0.6f, 0.65f, 1f);
        [Tooltip("How long the tint takes to move to the new speaker.")]
        [SerializeField, Min(0.01f)] private float tintDuration = 0.2f;
        [Tooltip("On: the speaker does a little hop (its IdleMotion's Hop) when it starts talking after the other one, and on every Exclaim.")]
        [SerializeField] private bool hopOnTurn = true;

        [Header("Sigh (seconds)")]
        [Tooltip("Where the puff comes out, as a point on the character's picture (0,0 bottom-left, 1,1 top-right): the mouth.")]
        [SerializeField] private Vector2 sighMouth = new(0.4f, 0.35f);
        [Tooltip("The puff leaving the mouth and floating to its place.")]
        [SerializeField, Min(0.01f)] private float sighOutDuration = 0.45f;
        [Tooltip("The puff lingering at its place, drifting a little further while it fades.")]
        [SerializeField, Min(0.01f)] private float sighLingerDuration = 0.8f;
        [Tooltip("Where the puff settles, as an offset from where OldManSigh sits in the scene.")]
        [SerializeField] private Vector2 sighDrift = new(-28f, 34f);

        [Header("Exclaim (seconds)")]
        [SerializeField, Min(0.01f)] private float exclaimPopDuration = 0.22f;
        [Tooltip("The sparkle lines throb while the line is up: time between throbs.")]
        [SerializeField, Min(0.05f)] private float exclaimPulseInterval = 0.45f;
        [Tooltip("How big each throb gets.")]
        [SerializeField, Min(1f)] private float exclaimPulseScale = 1.12f;
        [Tooltip("The sparkle lines fading away when the line ends.")]
        [SerializeField, Min(0.01f)] private float effectFadeOutDuration = 0.15f;

        private CanvasGroup group;
        private readonly Dictionary<RectTransform, Vector2> offsets = new();
        private Image playerIcon;
        private CutsceneResource playing;
        private CutsceneSpeaker? lastSpeaker;
        private Coroutine tintRoutine;
        private Coroutine sighRoutine;
        private Coroutine exclaimRoutine;
        // A finished line's effect fading out; a new effect on the same picture stops it first.
        private Coroutine sighFade;
        private Coroutine exclaimFade;
        private Vector2 sighHome;
        private Vector2 exclaimHome;

        private bool initialized;

        // Leaving the battle mid-cutscene (quitting from the pause menu) must not leave the music down.
        private void OnDestroy()
        {
            AudioManager.SetMusicQuietForCutscene(false);
        }

        private void Awake()
        {
            Initialize();

            // Hidden until a cutscene plays (if this wakes up because Play switched it on, it stays on).
            if (playing == null)
            {
                gameObject.SetActive(false);
            }
        }

        private void Initialize()
        {
            if (initialized)
            {
                return;
            }

            initialized = true;
            group = GetComponent<CanvasGroup>();
            if (group == null)
            {
                group = gameObject.AddComponent<CanvasGroup>();
            }

            // The battle's tap area is behind this canvas: nothing here may catch a tap.
            group.interactable = false;
            group.blocksRaycasts = false;

            if (sighImage != null)
            {
                sighHome = sighImage.rectTransform.anchoredPosition;
                sighImage.gameObject.SetActive(false);
            }

            if (exclaimImage != null)
            {
                exclaimHome = exclaimImage.rectTransform.anchoredPosition;
                exclaimImage.gameObject.SetActive(false);
            }
        }

        /// <summary>Plays the cutscene from start to end; the battle carries on once this finishes.</summary>
        public IEnumerator Play(CutsceneResource cutscene)
        {
            if (cutscene == null || cutscene.lines == null || cutscene.lines.Count == 0 || dialogue == null || dialogueBox == null)
            {
                yield break;
            }

            Initialize();
            playing = cutscene;
            lastSpeaker = null;
            PrepareIcons(cutscene);

            gameObject.SetActive(true);
            // The box comes in empty but already sized for the first line, which types once the box is in place.
            dialogueBox.FitTo(cutscene.lines[0].text, dialogue.CutsceneBoxSettings);
            group.alpha = 0f;
            SetRise(-riseDistance);
            SetBoxScale(boxStartScale);

            if (blur != null)
            {
                blur.FadeIn();
            }

            AudioManager.SetMusicQuietForCutscene(true);

            yield return new WaitForSeconds(blurLead);
            yield return Animate(showDuration, t =>
            {
                group.alpha = Mathf.SmoothStep(0f, 1f, t);
                SetRise(Mathf.LerpUnclamped(-riseDistance, 0f, EaseOutBack(t)));
                SetBoxScale(Mathf.Lerp(boxStartScale, 1f, EaseOutCubic(t)));
            });

            bool finished = false;
            dialogue.PlayCutscene(cutscene.lines, dialogueBox, OnLineStarted, () => finished = true);
            while (!finished)
            {
                yield return null;
            }

            StopEffects();
            AudioManager.SetMusicQuietForCutscene(false);
            float blurOut = blur != null ? blur.FadeOutDuration : 0f;
            if (blur != null)
            {
                blur.FadeOut();
            }

            yield return Animate(hideDuration, t =>
            {
                group.alpha = Mathf.SmoothStep(1f, 0f, t);
                SetRise(Mathf.Lerp(0f, -riseDistance, EaseInCubic(t)));
                SetBoxScale(Mathf.Lerp(1f, boxStartScale, EaseInCubic(t)));
            });

            dialogue.ClearBubble();
            dialogueBox.Clear();
            HideEffectsNow();
            SetRise(0f);
            SetBoxScale(1f);
            playing = null;
            gameObject.SetActive(false);

            // Let the blur finish clearing before the battle's names and hearts come in.
            if (blurOut > hideDuration)
            {
                yield return new WaitForSeconds(blurOut - hideDuration);
            }
        }

        private void PrepareIcons(CutsceneResource cutscene)
        {
            bool girl = PlayerProfile.Character == PlayerCharacter.Girl;
            if (playerBoyIcon != null)
            {
                playerBoyIcon.gameObject.SetActive(!girl);
            }

            if (playerGirlIcon != null)
            {
                playerGirlIcon.gameObject.SetActive(girl);
            }

            playerIcon = girl ? playerGirlIcon : playerBoyIcon;

            // The character starts with the face of its first line.
            CutscenePose firstPose = CutscenePose.Smile;
            foreach (CutsceneLine line in cutscene.lines)
            {
                if (line.speaker == CutsceneSpeaker.Character)
                {
                    firstPose = line.pose;
                    break;
                }
            }

            if (characterIcon != null)
            {
                Sprite sprite = cutscene.SpriteFor(firstPose);
                if (sprite != null)
                {
                    characterIcon.sprite = sprite;
                }

                characterIcon.color = Color.white;
            }

            if (playerIcon != null)
            {
                playerIcon.color = Color.white;
            }

            if (sighImage != null && cutscene.sighSprite != null)
            {
                sighImage.sprite = cutscene.sighSprite;
            }

            if (exclaimImage != null && cutscene.exclaimSprite != null)
            {
                exclaimImage.sprite = cutscene.exclaimSprite;
            }
        }

        private void OnLineStarted(int index)
        {
            if (playing == null || index < 0 || index >= playing.lines.Count)
            {
                return;
            }

            CutsceneLine line = playing.lines[index];
            bool playerSpeaks = line.speaker == CutsceneSpeaker.Player;
            Image speaker = playerSpeaks ? playerIcon : characterIcon;
            Image listener = playerSpeaks ? characterIcon : playerIcon;

            if (tintRoutine != null)
            {
                StopCoroutine(tintRoutine);
            }

            tintRoutine = StartCoroutine(Tint(speaker, listener));

            if (!playerSpeaks && characterIcon != null)
            {
                Sprite face = playing.SpriteFor(line.pose);
                if (face != null)
                {
                    characterIcon.sprite = face;
                }
            }

            StopEffects();
            CutsceneEffect effect = playerSpeaks ? CutsceneEffect.None : line.effect;
            if (effect == CutsceneEffect.Sigh && sighImage != null)
            {
                sighRoutine = StartCoroutine(Sigh());
            }
            else if (effect == CutsceneEffect.Exclaim && exclaimImage != null)
            {
                exclaimRoutine = StartCoroutine(Exclaim());
            }

            bool newTurn = lastSpeaker != line.speaker;
            if (hopOnTurn && speaker != null && (newTurn || effect == CutsceneEffect.Exclaim) &&
                speaker.TryGetComponent(out IdleMotion motion))
            {
                motion.Hop();
            }

            lastSpeaker = line.speaker;
        }

        private IEnumerator Tint(Image speaker, Image listener)
        {
            Color speakerFrom = speaker != null ? speaker.color : Color.white;
            Color listenerFrom = listener != null ? listener.color : Color.white;
            yield return Animate(tintDuration, t =>
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                if (speaker != null)
                {
                    speaker.color = Color.Lerp(speakerFrom, Color.white, k);
                }

                if (listener != null)
                {
                    listener.color = Color.Lerp(listenerFrom, listenerTint, k);
                }
            });

            tintRoutine = null;
        }

        // The puff pops out by the character, then drifts away and fades.
        private IEnumerator Sigh()
        {
            StopFade(ref sighFade); // the last line's puff may still be fading; it must not hide this one
            RectTransform rect = sighImage.rectTransform;
            Vector2 mouth = sighHome + MouthOffset(rect);
            Vector2 settle = sighHome + sighDrift;
            Vector2 onward = (settle - mouth).normalized * 12f; // keeps drifting the same way while it fades

            rect.anchoredPosition = mouth;
            SetAlpha(sighImage, 0f);
            rect.localScale = Vector3.one * 0.3f;
            sighImage.gameObject.SetActive(true);

            yield return Animate(sighOutDuration, t =>
            {
                rect.anchoredPosition = Vector2.LerpUnclamped(mouth, settle, EaseOutCubic(t));
                rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, EaseOutBack(t));
                SetAlpha(sighImage, Mathf.Clamp01(t * 2.5f));
            });

            yield return Animate(sighLingerDuration, t =>
            {
                rect.anchoredPosition = settle + onward * t;
                rect.localScale = Vector3.one * Mathf.Lerp(1f, 1.1f, t);
                SetAlpha(sighImage, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, t)));
            });

            sighImage.gameObject.SetActive(false);
            rect.anchoredPosition = sighHome;
            sighRoutine = null;
        }

        // The sparkle lines burst out, then throb until the line ends.
        private IEnumerator Exclaim()
        {
            StopFade(ref exclaimFade); // the last line's sparkle may still be fading; it must not hide this one
            RectTransform rect = exclaimImage.rectTransform;
            rect.anchoredPosition = exclaimHome;
            SetAlpha(exclaimImage, 1f);
            rect.localScale = Vector3.zero;
            exclaimImage.gameObject.SetActive(true);

            yield return Animate(exclaimPopDuration, t => rect.localScale = Vector3.one * Mathf.LerpUnclamped(0f, 1f, EaseOutBack(t)));

            while (true)
            {
                yield return new WaitForSeconds(exclaimPulseInterval);
                yield return Animate(0.08f, t => rect.localScale = Vector3.one * Mathf.Lerp(1f, exclaimPulseScale, t));
                yield return Animate(0.12f, t => rect.localScale = Vector3.one * Mathf.Lerp(exclaimPulseScale, 1f, EaseOutCubic(t)));
            }
        }

        private void StopEffects()
        {
            if (sighRoutine != null)
            {
                StopCoroutine(sighRoutine);
                sighRoutine = null;
                sighFade = StartCoroutine(FadeAway(sighImage, sighHome));
            }

            if (exclaimRoutine != null)
            {
                StopCoroutine(exclaimRoutine);
                exclaimRoutine = null;
                exclaimFade = StartCoroutine(FadeAway(exclaimImage, exclaimHome));
            }
        }

        // How far the puff's resting spot (its centre) is from the mouth, in its parent's units.
        private Vector2 MouthOffset(RectTransform puff)
        {
            if (puff.parent is not RectTransform picture)
            {
                return Vector2.zero;
            }

            // Measured with the puff at its resting spot, so the offset does not depend on where it is right now.
            Vector2 now = puff.anchoredPosition;
            puff.anchoredPosition = sighHome;
            Vector2 centre = (Vector2)puff.localPosition + Vector2.Scale(new Vector2(0.5f, 0.5f) - puff.pivot, puff.rect.size);
            puff.anchoredPosition = now;

            Vector2 mouthPoint = picture.rect.min + Vector2.Scale(picture.rect.size, sighMouth);
            return mouthPoint - centre;
        }

        private void StopFade(ref Coroutine fade)
        {
            if (fade != null)
            {
                StopCoroutine(fade);
                fade = null;
            }
        }

        private void HideEffectsNow()
        {
            StopAllCoroutines();
            sighRoutine = exclaimRoutine = tintRoutine = sighFade = exclaimFade = null;
            foreach ((Image image, Vector2 home) in new[] { (sighImage, sighHome), (exclaimImage, exclaimHome) })
            {
                if (image != null)
                {
                    image.gameObject.SetActive(false);
                    image.rectTransform.anchoredPosition = home;
                    image.rectTransform.localScale = Vector3.one;
                }
            }
        }

        private IEnumerator FadeAway(Image image, Vector2 home)
        {
            if (image == null || !image.gameObject.activeSelf)
            {
                yield break;
            }

            float from = image.color.a;
            yield return Animate(effectFadeOutDuration, t => SetAlpha(image, Mathf.Lerp(from, 0f, t)));
            image.gameObject.SetActive(false);
            image.rectTransform.anchoredPosition = home;
            image.rectTransform.localScale = Vector3.one;
        }

        // The pictures move by an offset added to wherever they are, so their IdleMotion (which also adds and removes
        // its own offset each frame) keeps working underneath.
        private void SetRise(float y)
        {
            Offset(playerIcon, y);
            Offset(characterIcon, y);
        }

        private void Offset(Image icon, float y)
        {
            if (icon == null)
            {
                return;
            }

            RectTransform rect = icon.rectTransform;
            offsets.TryGetValue(rect, out Vector2 applied);
            Vector2 target = new(0f, y);
            rect.anchoredPosition += target - applied;
            offsets[rect] = target;
        }

        private void SetBoxScale(float scale)
        {
            if (dialogueBox != null)
            {
                dialogueBox.transform.localScale = Vector3.one * scale;
            }
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            Color color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private static IEnumerator Animate(float duration, System.Action<float> step)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                step(Mathf.Clamp01(elapsed / duration));
                yield return null;
            }

            step(1f);
        }

        private static float EaseOutCubic(float t)
        {
            return 1f - (1f - t) * (1f - t) * (1f - t);
        }

        private static float EaseInCubic(float t)
        {
            return t * t * t;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(t - 1f, 3f) + c1 * Mathf.Pow(t - 1f, 2f);
        }
    }
}
