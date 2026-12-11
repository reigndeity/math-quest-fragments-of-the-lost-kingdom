using System;
using System.Collections;
using MathQuest.Audio;
using MathQuest.Core;
using MathQuest.Core.Save;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace MathQuest.UI.Menu
{
    /// <summary>
    /// The intro cutscene, played once after a new character is named. Play runs the pixel transition; while it covers
    /// the screen the cutscene opens on black, the menu music fades and the video loads. Once the pixels uncover the
    /// black screen, the video and its sound fade in, and near the end both fade out to black again. Then it calls back
    /// with the screen still black, so the next step (the pixel transition to Act Selection) starts from black. Hide
    /// switches it off; call it while that transition covers the screen.
    ///
    /// Put this on a full-screen object at the top of the menu's Canvas (last child, so it draws over everything) and
    /// leave the object switched off. The video picture, the black fade, the Video Player and its Audio Source are
    /// made when it first plays. Taps are blocked while it runs, except on the Skip button: it shows once the video has
    /// faded in, and skipping fades out to black straight away and goes on as if the video had ended.
    /// </summary>
    public sealed class IntroCutscene : MonoBehaviour
    {
        [Tooltip("The cutscene video (with its own sound).")]
        [SerializeField] private VideoClip clip;
        [Tooltip("Off: the whole video is shown, with black bars where the screen is a different shape. On: the video " +
                 "fills the screen and its edges are cut off instead.")]
        [SerializeField] private bool fillScreen;

        [Header("Fades (seconds)")]
        [Tooltip("The menu music fades out while the transition covers the screen.")]
        [SerializeField, Min(0f)] private float fadeToBlack = 0.5f;
        [Tooltip("The video and its sound fade in from black.")]
        [SerializeField, Min(0f)] private float fadeIn = 0.8f;
        [Tooltip("The video and its sound fade out to black at the end.")]
        [SerializeField, Min(0f)] private float fadeOut = 1f;

        [Header("Sound")]
        [Tooltip("How loud the video's sound plays, times the player's Music volume.")]
        [SerializeField, Range(0f, 1f)] private float volume = 1f;

        [Tooltip("Seconds to wait for the video to load before giving up and going on without it.")]
        [SerializeField, Min(1f)] private float loadTimeout = 10f;

        [Header("Skip")]
        [Tooltip("A button inside this object (SkipButton). Hidden until the video has faded in; pressing it fades out to "
                 + "black and carries on as if the video had ended. Empty: the cutscene cannot be skipped.")]
        [SerializeField] private Button skipButton;

        private RawImage picture;
        private Image black;
        private VideoPlayer player;
        private AudioSource sound;
        private RenderTexture texture;
        private bool skipRequested;

        /// <summary>True from Play until the callback.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>Plays the cutscene; <paramref name="done"/> runs at the end, with the screen black.</summary>
        public void Play(Action done)
        {
            ScreenTransition.Run(() => Open(done));
        }

        // Runs while the transition covers the screen (the transition waits for it): the cutscene opens on black,
        // the music fades and the video loads, so the pixels uncover a black screen with the video ready to start.
        private IEnumerator Open(Action done)
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling(); // over every panel
            Build();
            StopAllCoroutines();
            IsPlaying = true;
            picture.enabled = false;
            SetBlack(1f);
            sound.volume = 0f;
            skipRequested = false;
            ShowSkip(false);

            AudioManager.StopMusic(fadeToBlack);
            player.Prepare();
            for (float waited = 0f; !player.isPrepared && waited < loadTimeout; waited += Time.unscaledDeltaTime)
            {
                yield return null;
            }

            StartCoroutine(Run(done));
        }

        /// <summary>Switches the cutscene off (call it while the next screen's transition covers it).</summary>
        public void Hide()
        {
            if (player != null)
            {
                player.Stop();
            }

            IsPlaying = false;
            gameObject.SetActive(false);
        }

        private IEnumerator Run(Action done)
        {
            // The pixels uncover the black screen first; then the video fades in.
            while (ScreenTransition.IsRunning)
            {
                yield return null;
            }

            if (player.isPrepared)
            {
                picture.enabled = true;
                player.Play();
                while (player.frame <= 0 && player.isPlaying)
                {
                    yield return null; // the first frame is up, so the fade in shows the video, not an empty texture
                }

                float loud = TargetVolume();
                yield return Fade(fadeIn, k => { SetBlack(1f - k); sound.volume = loud * k; });

                ShowSkip(true);
                double fadeAt = Math.Max(0.0, player.length - fadeOut);
                while (player.isPlaying && player.time < fadeAt && !skipRequested)
                {
                    sound.volume = TargetVolume(); // follows the Music slider if it changes
                    yield return null;
                }

                ShowSkip(false);
                float from = sound.volume;
                yield return Fade(fadeOut, k => { SetBlack(k); sound.volume = from * (1f - k); });
                player.Stop();
            }
            else
            {
                Debug.LogWarning("The intro cutscene did not load in time; going on without it.", this);
            }

            SetBlack(1f);
            IsPlaying = false;
            done?.Invoke();
        }

        /// <summary>Fades out to black now and carries on as if the video had ended. What the Skip button does.</summary>
        public void Skip()
        {
            if (IsPlaying)
            {
                skipRequested = true;
            }

            ShowSkip(false);
        }

        private void ShowSkip(bool show)
        {
            if (skipButton != null)
            {
                skipButton.gameObject.SetActive(show);
            }
        }

        private float TargetVolume() => volume * GameSettings.MusicVolume;

        private void SetBlack(float alpha)
        {
            if (black != null)
            {
                black.color = new Color(0f, 0f, 0f, alpha);
            }
        }

        private static IEnumerator Fade(float seconds, Action<float> step)
        {
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                step(t / seconds);
                yield return null;
            }
            step(1f);
        }

        // The picture, the black fade, the Video Player and its Audio Source, made once.
        private void Build()
        {
            if (player != null)
            {
                return;
            }

            var rect = (RectTransform)transform;
            Stretch(rect);

            var pictureObject = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            pictureObject.transform.SetParent(transform, false);
            Stretch((RectTransform)pictureObject.transform);
            picture = pictureObject.GetComponent<RawImage>();
            picture.raycastTarget = false;

            var blackObject = new GameObject("Black", typeof(RectTransform), typeof(Image));
            blackObject.transform.SetParent(transform, false);
            Stretch((RectTransform)blackObject.transform);
            black = blackObject.GetComponent<Image>();
            black.raycastTarget = true; // nothing behind can be tapped while the cutscene runs

            // Behind the video, black fills whatever the video does not cover (the bars when it fits the screen).
            if (!TryGetComponent(out Image backing))
            {
                backing = gameObject.AddComponent<Image>();
            }

            backing.color = Color.black;
            backing.raycastTarget = true;

            int width = clip != null ? Mathf.Max(16, (int)clip.width) : 1080;
            int height = clip != null ? Mathf.Max(16, (int)clip.height) : 1920;
            texture = new RenderTexture(width, height, 0) { name = "IntroCutscene" };
            picture.texture = texture;

            var fitter = pictureObject.GetComponent<AspectRatioFitter>();
            fitter.aspectMode = fillScreen ? AspectRatioFitter.AspectMode.EnvelopeParent : AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)width / height;

            sound = gameObject.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = 0f;

            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.skipOnDrop = true;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = texture;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, sound);
            player.clip = clip;

            if (skipButton != null)
            {
                skipButton.transform.SetAsLastSibling(); // over the video and the black fade
                skipButton.onClick.AddListener(Skip);
            }
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void OnDestroy()
        {
            if (texture != null)
            {
                texture.Release();
            }
        }
    }
}
