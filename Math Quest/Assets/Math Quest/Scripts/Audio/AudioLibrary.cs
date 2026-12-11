using System;
using System.Collections.Generic;
using UnityEngine;

namespace MathQuest.Audio
{
    /// <summary>
    /// All of the game's sounds in one place. Lives at Resources/Config/AudioLibrary so the AudioManager finds it on its own.
    /// Change a clip or its volume here; the code only says which sound to play.
    /// </summary>
    [CreateAssetMenu(fileName = "AudioLibrary", menuName = "Math Quest/Audio Library")]
    public sealed class AudioLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class SfxEntry
        {
            public Sfx sound;
            public AudioClip clip;
            [Tooltip("Optional. Other versions of this sound; each play picks one of these or the clip at random.")]
            public AudioClip[] variants = System.Array.Empty<AudioClip>();
            [Tooltip("This sound's own loudness, before the player's Sound volume.")]
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("Each play's pitch is up to this much higher or lower, so repeats do not sound identical.")]
            [Range(0f, 0.3f)] public float pitchVariation;
            [Tooltip("Seconds before this sound can play again. Presses faster than this stay silent instead of stacking up.")]
            [Min(0f)] public float minInterval;

            [Tooltip("On: the phone gives a short buzz with this sound (button taps), if the player has vibration on.")]
            public bool vibrate;
            [Tooltip("How strong the buzz is, 0 to 1. Keep taps light so they feel like a click, not a rumble.")]
            [Range(0f, 1f)] public float vibrationStrength = 0.35f;
            [Tooltip("How long the buzz lasts, in seconds.")]
            [Range(0.005f, 0.2f)] public float vibrationDuration = 0.02f;

            public AudioClip Pick()
            {
                int extra = variants != null ? variants.Length : 0;
                int i = UnityEngine.Random.Range(0, extra + 1);
                AudioClip picked = i == 0 ? clip : variants[i - 1];
                return picked != null ? picked : clip;
            }
        }

        [Header("Music (each act's level map and battle music are on its ActResource)")]
        [Tooltip("Plays on the main menu, character creation and act selection.")]
        public AudioClip titleMusic;
        [Tooltip("The music's own loudness, before the player's Music volume. Keep it low so it stays in the background.")]
        [Range(0f, 1f)] public float musicVolume = 0.55f;
        [Tooltip("How loud the music stays while the game is paused, as a fraction of its normal loudness.")]
        [Range(0f, 1f)] public float pausedMusicLevel = 0.35f;

        [Header("Changing music")]
        [Tooltip("Bars in each music loop. Changes between tracks wait for the next half bar of the playing music, so they land on the beat.")]
        [Min(1)] public int musicLoopBars = 16;
        [Tooltip("Seconds the blend between two tracks takes: the old one grows muffled and fades, the new one opens up from muffled to clear.")]
        [Min(0.05f)] public float musicCrossfade = 1.4f;

        [Header("Dialogue")]
        [Tooltip("Loudness of the dialogue typing beeps, on top of the volume set on the BattleDialogueController. Above 1 makes them louder.")]
        [Range(0f, 3f)] public float dialogueBeepVolume = 1.8f;

        [Header("Heartbeat (the player's last heart)")]
        [Tooltip("One heartbeat (lub-dub). The player's last heart plays it at the start of each of its beats, so the thumps land as the heart swells.")]
        [UnityEngine.Serialization.FormerlySerializedAs("heartbeatLoop")]
        public AudioClip heartbeat;
        [Tooltip("How loud the heartbeat is (times the Sound volume). Keep it low: it should be felt, not distract.")]
        [Range(0f, 1f)] public float heartbeatVolume = 0.4f;
        [Tooltip("Seconds the heartbeat takes to fade in or out when the last heart starts or stops beating.")]
        [Min(0f)] public float heartbeatFade = 0.6f;

        [Header("Sound effects")]
        public List<SfxEntry> sounds = new();

        public bool TryGet(Sfx sound, out SfxEntry entry)
        {
            entry = sounds.Find(e => e != null && e.sound == sound);
            return entry != null && entry.clip != null;
        }
    }
}
