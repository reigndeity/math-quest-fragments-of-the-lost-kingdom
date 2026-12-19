using System.Collections;
using System.Collections.Generic;
using MathQuest.Core;
using MathQuest.Core.Save;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MathQuest.Audio
{
    /// <summary>
    /// Plays the game's sound effects and music. It starts by itself when the game starts and lasts across scenes, so
    /// no scene needs to hold it.
    /// </summary>
    public sealed class AudioManager : MonoBehaviour
    {
        private const string LibraryName = "Config/AudioLibrary";
        private const int SfxVoices = 8;
        private const float OpenCutoff = 22000f; // the filter wide open: the music sounds as it is
        private const float MuffledCutoff = 450f; // the filter closed: the music sounds far away, as if behind a wall

        private static AudioManager instance;

        private AudioLibrary library;
        private readonly List<AudioSource> sfxSources = new();
        private int nextVoice;
        private readonly Dictionary<Sfx, float> lastPlayed = new();
        // Two music players, so the next track can start on the beat while the last one fades under it.
        private readonly AudioSource[] music = new AudioSource[2];
        private readonly float[] musicLevels = new float[2];
        private readonly AudioLowPassFilter[] musicFilters = new AudioLowPassFilter[2];
        private int currentMusic;
        private Coroutine musicRoutine;
        private AudioClip pendingClip;
        private int waitingForBeat = -1;
        private bool ducked;
        private bool quietForCutscene; // apart from ducked, so resuming from pause mid-cutscene keeps it down
        private AudioSource heartbeat;
        private float heartbeatLevel;
        private bool heartbeatOn;
        private Coroutine heartbeatRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null; // in case Enter Play Mode skips the domain reload

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            if (instance != null)
            {
                return;
            }

            var go = new GameObject("AudioManager");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            library = Resources.Load<AudioLibrary>(LibraryName);
            if (library == null)
            {
                Debug.LogWarning("No AudioLibrary in a Resources folder: the game plays no sounds.");
            }

            gameObject.AddComponent<AudioListener>(); // the only listener: it lasts across scene changes

            for (int i = 0; i < SfxVoices; i++)
            {
                sfxSources.Add(NewSource(loop: false));
            }

            for (int i = 0; i < music.Length; i++)
            {
                // Each music player on its own child, so each can have its own filter.
                var child = new GameObject($"Music {i + 1}");
                child.transform.SetParent(transform, false);
                music[i] = child.AddComponent<AudioSource>();
                music[i].playOnAwake = false;
                music[i].loop = true;
                music[i].spatialBlend = 0f;
                musicFilters[i] = child.AddComponent<AudioLowPassFilter>();
                musicFilters[i].cutoffFrequency = OpenCutoff;
            }

            var beat = new GameObject("Heartbeat");
            beat.transform.SetParent(transform, false);
            heartbeat = beat.AddComponent<AudioSource>();
            heartbeat.playOnAwake = false;
            heartbeat.loop = false;
            heartbeat.spatialBlend = 0f;

            ApplyVolumes();
            GameSettings.Changed += ApplyVolumes;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private AudioSource NewSource(bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            return source;
        }

        private void OnDestroy()
        {
            GameSettings.Changed -= ApplyVolumes;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (instance == this)
            {
                instance = null;
            }
        }

        /// <summary>Plays one sound effect (a random variant and pitch, if its library entry has them).</summary>
        public static void Play(Sfx sound)
        {
            if (instance == null || instance.library == null || !instance.library.TryGet(sound, out AudioLibrary.SfxEntry entry))
            {
                return;
            }

            float now = Time.unscaledTime;
            if (entry.minInterval > 0f && instance.lastPlayed.TryGetValue(sound, out float last) && now - last < entry.minInterval)
            {
                return; // pressed again too quickly: do not stack the same sound
            }

            instance.lastPlayed[sound] = now;

            AudioSource voice = instance.sfxSources[instance.nextVoice];
            instance.nextVoice = (instance.nextVoice + 1) % instance.sfxSources.Count;
            voice.pitch = 1f + Random.Range(-entry.pitchVariation, entry.pitchVariation);
            voice.PlayOneShot(entry.Pick(), entry.volume);

            if (entry.vibrate)
            {
                Haptics.Tap(entry.vibrationDuration, entry.vibrationStrength);
            }
        }

        /// <summary>
        /// Plays a clip that is not in the library (for example an attack's own sound) on a sound-effect voice, at the
        /// Sound volume, with a touch of pitch variation so repeats do not sound identical.
        /// </summary>
        public static void PlayClip(AudioClip clip, float volume = 1f, float pitchVariation = 0.04f)
        {
            if (instance == null || clip == null)
            {
                return;
            }

            AudioSource voice = instance.sfxSources[instance.nextVoice];
            instance.nextVoice = (instance.nextVoice + 1) % instance.sfxSources.Count;
            voice.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
            voice.PlayOneShot(clip, volume);
        }

        /// <summary>
        /// Plays one sound effect at a given pitch (1 normal, 2 an octave up), for example rising notes in a row.
        /// </summary>
        public static void PlayPitched(Sfx sound, float pitch)
        {
            if (instance == null || instance.library == null || !instance.library.TryGet(sound, out AudioLibrary.SfxEntry entry))
            {
                return;
            }

            AudioSource voice = instance.sfxSources[instance.nextVoice];
            instance.nextVoice = (instance.nextVoice + 1) % instance.sfxSources.Count;
            voice.pitch = pitch;
            voice.PlayOneShot(entry.Pick(), entry.volume);
        }

        /// <summary>Plays one sound effect after a short wait (real time, so it still plays while paused).</summary>
        public static void Play(Sfx sound, float delay)
        {
            if (instance == null)
            {
                return;
            }

            if (delay <= 0f)
            {
                Play(sound);
            }
            else
            {
                instance.StartCoroutine(instance.PlayLater(sound, delay));
            }
        }

        /// <summary>The results screen's star sound for the star at this index (0, 1, 2), rising in pitch.</summary>
        public static void PlayStar(int index) =>
            Play(index <= 0 ? Sfx.StarPop1 : index == 1 ? Sfx.StarPop2 : Sfx.StarPop3);

        /// <summary>How much louder (or softer) the dialogue typing beeps are, from the library.</summary>
        public static float DialogueBeepVolume => instance != null && instance.library != null ? instance.library.dialogueBeepVolume : 1f;

        private IEnumerator PlayLater(Sfx sound, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            Play(sound);
        }

        /// <summary>The main menu's music (main menu, character creation, act selection).</summary>
        public static void PlayTitleMusic(float fadeIn = 0.8f) =>
            PlayMusic(instance != null && instance.library != null ? instance.library.titleMusic : null, fadeIn);

        /// <summary>Plays a music clip in a loop. The same clip already playing carries on.</summary>
        public static void PlayMusic(AudioClip clip, float fadeIn = 0.8f)
        {
            if (instance == null)
            {
                return;
            }

            if (clip == null)
            {
                StopMusic(fadeIn);
                return;
            }

            if (instance.musicRoutine != null && instance.pendingClip == clip)
            {
                return;
            }

            AudioSource current = instance.music[instance.currentMusic];
            if (instance.musicRoutine != null)
            {
                instance.StopCoroutine(instance.musicRoutine);
            }

            instance.CancelScheduled();
            instance.pendingClip = clip;

            if (current.isPlaying && current.clip == clip)
            {
                instance.musicRoutine = instance.StartCoroutine(instance.Resume(fadeIn));
            }
            else if (!current.isPlaying)
            {
                instance.musicRoutine = instance.StartCoroutine(instance.StartFresh(clip, fadeIn));
            }
            else
            {
                instance.musicRoutine = instance.StartCoroutine(instance.ChangeOnBeat(clip));
            }
        }

        /// <summary>Fades the music out and stops it.</summary>
        public static void StopMusic(float fadeOut = 0.6f)
        {
            if (instance == null)
            {
                return;
            }

            if (instance.musicRoutine != null)
            {
                instance.StopCoroutine(instance.musicRoutine);
            }

            instance.CancelScheduled();
            instance.pendingClip = null;
            instance.musicRoutine = instance.StartCoroutine(instance.FadeAllOut(fadeOut));
        }

        /// <summary>Allows the player's last-heart heartbeat (true) or fades it away (false).</summary>
        public static void SetHeartbeat(bool on)
        {
            if (instance == null || instance.heartbeat == null || instance.heartbeatOn == on)
            {
                return;
            }

            instance.heartbeatOn = on;
            if (instance.heartbeatRoutine != null)
            {
                instance.StopCoroutine(instance.heartbeatRoutine);
            }

            instance.heartbeatRoutine = instance.StartCoroutine(instance.FadeHeartbeat(on ? 1f : 0f));
        }

        /// <summary>
        /// Plays one heartbeat. The beating heart calls it at the start of each beat, so the sound always follows the
        /// animation.
        /// </summary>
        public static void HeartbeatPulse()
        {
            if (instance == null || !instance.heartbeatOn || instance.heartbeat == null
                || instance.library == null || instance.library.heartbeat == null)
            {
                return;
            }

            instance.heartbeat.PlayOneShot(instance.library.heartbeat);
        }

        private IEnumerator FadeHeartbeat(float target)
        {
            float seconds = library != null ? library.heartbeatFade : 0.6f;
            float start = heartbeatLevel;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime) // real time: it keeps fading while paused
            {
                heartbeatLevel = Mathf.Lerp(start, target, t / seconds);
                ApplyVolumes();
                yield return null;
            }

            heartbeatLevel = target;
            ApplyVolumes();
            if (target <= 0f)
            {
                heartbeat.Stop();
            }

            heartbeatRoutine = null;
        }

        /// <summary>Keeps the music down (to the paused level) while a cutscene plays, so its dialogue is heard.</summary>
        public static void SetMusicQuietForCutscene(bool quiet)
        {
            if (instance == null)
            {
                return;
            }

            instance.quietForCutscene = quiet;
            instance.ApplyVolumes();
        }

        public static void SetMusicDucked(bool duck)
        {
            if (instance == null)
            {
                return;
            }

            instance.ducked = duck;
            instance.ApplyVolumes();
        }

        // A track that was interrupted (for example the same music asked for again while fading out) comes back up.
        private IEnumerator Resume(float fade)
        {
            int other = 1 - currentMusic;
            musicFilters[currentMusic].cutoffFrequency = OpenCutoff;
            yield return FadeBoth(currentMusic, 1f, other, 0f, fade);
            if (musicLevels[other] <= 0f)
            {
                music[other].Stop();
            }

            Done();
        }

        private IEnumerator StartFresh(AudioClip clip, float fade)
        {
            int other = 1 - currentMusic;
            AudioSource source = music[currentMusic];
            source.clip = clip;
            source.time = 0f;
            musicLevels[currentMusic] = 0f;
            musicFilters[currentMusic].cutoffFrequency = OpenCutoff;
            ApplyVolumes();
            source.Play();
            yield return FadeBoth(currentMusic, 1f, other, 0f, fade);
            music[other].Stop();
            Done();
        }

        private IEnumerator ChangeOnBeat(AudioClip clip)
        {
            int from = currentMusic, to = 1 - currentMusic;
            AudioSource oldTrack = music[from], newTrack = music[to];

            // The playing track's next half bar (a tiny margin so it can still be scheduled in time).
            float halfBar = oldTrack.clip.length / (Mathf.Max(1, library != null ? library.musicLoopBars : 16) * 2f);
            float position = (float)oldTrack.timeSamples / oldTrack.clip.frequency;
            double wait = halfBar - position % halfBar;
            if (wait < 0.06)
            {
                wait += halfBar;
            }

            double beat = AudioSettings.dspTime + wait;
            newTrack.Stop();
            newTrack.clip = clip;
            newTrack.time = 0f;
            musicLevels[to] = 0f;
            musicFilters[to].cutoffFrequency = MuffledCutoff;
            ApplyVolumes();
            newTrack.PlayScheduled(beat);
            waitingForBeat = to;

            while (AudioSettings.dspTime < beat)
            {
                yield return null;
            }

            waitingForBeat = -1;
            currentMusic = to;

            // The blend: the old track closes up and fades, the new one rises quickly and opens up over the whole time.
            float duration = library != null ? library.musicCrossfade : 1.4f;
            float oldStart = musicLevels[from];
            float oldCutoff = musicFilters[from].cutoffFrequency;
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                float t = time / duration;
                musicLevels[to] = Mathf.Clamp01(t / 0.45f);
                musicFilters[to].cutoffFrequency = Sweep(MuffledCutoff, OpenCutoff, t * t);
                musicLevels[from] = oldStart * Mathf.Cos(t * Mathf.PI * 0.5f); // equal power: no dip in loudness
                musicFilters[from].cutoffFrequency = Sweep(oldCutoff, MuffledCutoff, Mathf.Sqrt(t));
                ApplyVolumes();
                yield return null;
            }

            musicLevels[to] = 1f;
            musicLevels[from] = 0f;
            musicFilters[to].cutoffFrequency = OpenCutoff;
            ApplyVolumes();
            oldTrack.Stop();
            musicFilters[from].cutoffFrequency = OpenCutoff;
            Done();
        }

        // Frequencies sweep evenly to the ear when they move by the same ratio each step, not the same amount.
        private static float Sweep(float from, float to, float t) => from * Mathf.Pow(to / from, Mathf.Clamp01(t));

        private IEnumerator FadeAllOut(float duration)
        {
            yield return FadeBoth(0, 0f, 1, 0f, duration);
            music[0].Stop();
            music[1].Stop();
            Done();
        }

        // Fades two players at once, each from where it is to its target. The fading-out side follows an equal-power
        // curve, so the change does not dip in loudness.
        private IEnumerator FadeBoth(int a, float aTo, int b, float bTo, float duration)
        {
            float aFrom = musicLevels[a], bFrom = musicLevels[b];
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                float t = time / duration;
                musicLevels[a] = Mathf.Lerp(aFrom, aTo, t);
                musicLevels[b] = bTo < bFrom ? bFrom * Mathf.Cos(t * Mathf.PI * 0.5f) : Mathf.Lerp(bFrom, bTo, t);
                ApplyVolumes();
                yield return null;
            }

            musicLevels[a] = aTo;
            musicLevels[b] = bTo;
            ApplyVolumes();
        }

        private void CancelScheduled()
        {
            // A change that was still waiting for its beat: its track must not start later on its own.
            if (waitingForBeat >= 0)
            {
                music[waitingForBeat].Stop();
                musicLevels[waitingForBeat] = 0f;
                musicFilters[waitingForBeat].cutoffFrequency = OpenCutoff;
                waitingForBeat = -1;
            }
        }

        private void Done()
        {
            musicRoutine = null;
            pendingClip = null;
        }

        private void ApplyVolumes()
        {
            foreach (AudioSource source in sfxSources)
            {
                source.volume = GameSettings.SoundVolume;
            }

            float own = library != null ? library.musicVolume : 0.55f;
            float duck = (ducked || quietForCutscene) && library != null ? library.pausedMusicLevel : 1f;

            if (heartbeat != null)
            {
                heartbeat.volume = GameSettings.SoundVolume * (library != null ? library.heartbeatVolume : 0.4f) * duck * heartbeatLevel;
            }

            for (int i = 0; i < music.Length; i++)
            {
                if (music[i] != null)
                {
                    music[i].volume = GameSettings.MusicVolume * own * duck * musicLevels[i];
                }
            }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                // This object listens for the whole game; a camera's own listener would make two.
                foreach (AudioListener listener in root.GetComponentsInChildren<AudioListener>(true))
                {
                    listener.enabled = false;
                }

                foreach (Button button in root.GetComponentsInChildren<Button>(true))
                {
                    if (!button.TryGetComponent(out NoClickSound _))
                    {
                        button.onClick.AddListener(PlayClick);
                    }
                }
            }
        }

        private static void PlayClick() => Play(Sfx.UiClick);
    }
}
