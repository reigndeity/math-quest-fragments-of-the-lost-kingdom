using System;
using System.Collections.Generic;
using MathQuest.Audio;
using MathQuest.Battle.Dialogue;
using MathQuest.Core.Save;
using MathQuest.Data;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace MathQuest.Battle.Flow
{
    /// <summary>The typing sound: a short beep as letters appear, a different voice for each side.</summary>
    [Serializable]
    public sealed class DialogueSoundSettings
    {
        [Tooltip("The beeps. One is picked at random each time, so the voice does not sound like a machine gun.")]
        public AudioClip[] beeps;

        [Range(0f, 1f)] public float volume = 0.5f;

        [Tooltip("A beep plays on every Nth letter. 1 is every letter, 2 is every other letter.")]
        [Min(1)] public int everyNthLetter = 2;

        [Tooltip("Each beep's pitch is random between these two, so repeated beeps vary a little.")]
        [Min(0.1f)] public float pitchMin = 0.95f;
        [Min(0.1f)] public float pitchMax = 1.05f;

        [Tooltip("Multiplies the pitch for the player's bubbles.")]
        [Min(0.1f)] public float playerPitch = 1.2f;
        [Tooltip("Multiplies the pitch for the enemy's bubbles.")]
        [Min(0.1f)] public float enemyPitch = 0.85f;
        [Tooltip("Multiplies the pitch for the guide's bubbles.")]
        [Min(0.1f)] public float guidePitch = 1f;
        [Tooltip("Multiplies the pitch for the cutscene character's lines (for example the old man).")]
        [Min(0.1f)] public float cutsceneCharacterPitch = 0.9f;

        [Tooltip("On: spaces beep too. Off: only letters do.")]
        public bool beepOnSpaces;
    }

    /// <summary>
    /// Runs dialogue in the battle. One chat box exists at a time: it is spawned under the holder of whoever is
    /// speaking and destroyed when the next line starts.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleDialogueController : MonoBehaviour
    {
        [Header("Chat box")]
        [SerializeField] private DialogueChatBox chatBoxPrefab;
        [Tooltip("Where the player's bubble spawns (PlayerDialogueHolder).")]
        [SerializeField] private RectTransform playerDialogueHolder;
        [Tooltip("Where the enemy's bubble spawns (EnemyDialogueHolder).")]
        [SerializeField] private RectTransform enemyDialogueHolder;
        [Tooltip("Where the guide's bubble spawns (GuideBookDialogueHolder).")]
        [SerializeField] private RectTransform guideDialogueHolder;

        [Header("Chat box (tune live in Play mode)")]
        [FormerlySerializedAs("chatBoxFit")]
        [SerializeField] private ChatBoxSettings chatBox = new();

        [Header("Cutscene box (tune live in Play mode)")]
        [Tooltip("How the cutscene's box (the scene's DialogueBox) types and sizes itself: it keeps Max Bubble Width and its height adapts, growing down from its top edge.")]
        [SerializeField] private ChatBoxSettings cutsceneBox = new()
        {
            plainTextAlign = ChatBoxTextAlign.Left,
            maxFontSize = 48f,
            minFontSize = 28f,
            minBubbleHeight = 140f,
            maxBubbleHeight = 420f,
            growFrom = ChatBoxGrow.Top,
            minBubbleWidth = 750f,
            maxBubbleWidth = 750f,
        };

        [Header("Typing sound (tune live in Play mode)")]
        [SerializeField] private DialogueSoundSettings sound = new();

        [Header("Input")]
        [Tooltip("Button covering the screen. Tapping it advances the dialogue.")]
        [SerializeField] private Button tapArea;

        private enum Mode { Idle, Lines, Hold }

        private Mode mode;
        private DialogueChatBox current;
        private AudioSource beepSource;
        private int letterCount;
        private float voicePitch = 1f;
        private IReadOnlyList<DialogueLine> lines;
        private int index;
        private Action onFinished;
        private int fitHash;
        private ChatBoxSettings currentSettings;

        /// <summary>How the cutscene's box sizes itself, so the cutscene can size it for its first line before it shows.</summary>
        public ChatBoxSettings CutsceneBoxSettings => cutsceneBox;

        // While a cutscene plays: its lines and who to tell when a line starts.
        private IReadOnlyList<CutsceneLine> cutsceneLines;
        private Action<int> cutsceneLineStarted;

        // The cutscene types into a box that lives in the scene, so it is reused, never spawned or destroyed.
        private DialogueChatBox sceneBox;

        private int LineCount => cutsceneLines != null ? cutsceneLines.Count : lines != null ? lines.Count : 0;

        private void Awake()
        {
            if (tapArea != null)
            {
                tapArea.onClick.AddListener(OnTap);
                SetTappable(false);
            }
        }

        private void Update()
        {
            ChatBoxSettings settings = currentSettings ?? chatBox;
            if (current == null || settings.Hash == fitHash)
            {
                return;
            }

            fitHash = settings.Hash;
            current.Refit();
        }

        /// <summary>Plays the lines in order, one bubble at a time, then calls finished.</summary>
        public void PlayLines(IReadOnlyList<DialogueLine> dialogue, Action finished)
        {
            if (dialogue == null || dialogue.Count == 0)
            {
                finished?.Invoke();
                return;
            }

            cutsceneLines = null;
            lines = dialogue;
            index = 0;
            onFinished = finished;
            mode = Mode.Lines;
            SetTappable(true);
            ShowLine();
        }

        /// <summary>
        /// Plays a cutscene's lines in its box (one that lives in the scene), one at a time on tap, then calls finished.
        /// lineStarted gets each line's index as it appears, so the cutscene can change faces and play effects.
        /// </summary>
        public void PlayCutscene(IReadOnlyList<CutsceneLine> dialogue, DialogueChatBox box, Action<int> lineStarted, Action finished)
        {
            if (dialogue == null || dialogue.Count == 0)
            {
                finished?.Invoke();
                return;
            }

            lines = null;
            cutsceneLines = dialogue;
            sceneBox = box;
            cutsceneLineStarted = lineStarted;
            index = 0;
            onFinished = finished;
            mode = Mode.Lines;
            SetTappable(true);
            ShowLine();
        }

        /// <summary>
        /// One speaker says one line and the bubble stays up. typed fires as soon as the line has finished typing (or a
        /// tap finished it).
        /// </summary>
        public void SayAndHold(DialogueSpeaker speaker, string text, Action typed)
        {
            mode = Mode.Hold;
            onFinished = typed;
            SetTappable(true);

            DialogueChatBox box = Spawn(speaker, text);
            if (box == null)
            {
                Release();
                return;
            }

            box.Typed += OnHeldTyped;
            if (!box.IsTyping)
            {
                OnHeldTyped();
            }
        }

        public void ClearBubble()
        {
            DestroyChatBox();
        }

        private void ShowLine()
        {
            if (cutsceneLines != null)
            {
                CutsceneLine cutsceneLine = cutsceneLines[index];
                cutsceneLineStarted?.Invoke(index);
                ShowCutsceneLine(cutsceneLine.speaker == CutsceneSpeaker.Player, cutsceneLine.text);
                return;
            }

            DialogueLine line = lines[index];
            Spawn(line.speaker, line.text);
        }

        // A cutscene line types into the cutscene's own box in the scene.
        private DialogueChatBox ShowCutsceneLine(bool isPlayer, string text)
        {
            DestroyChatBox();
            if (sceneBox == null)
            {
                Debug.LogWarning("No box was given for the cutscene.", this);
                return null;
            }

            current = sceneBox;
            currentSettings = cutsceneBox;
            fitHash = cutsceneBox.Hash;

            letterCount = 0;
            voicePitch = isPlayer ? sound.playerPitch : sound.cutsceneCharacterPitch;
            current.LetterTyped += OnLetterTyped;

            current.Show(text, cutsceneBox);
            return current;
        }

        private DialogueChatBox Spawn(DialogueSpeaker speaker, string text)
        {
            DestroyChatBox();

            bool isPlayer = speaker == DialogueSpeaker.Player;
            RectTransform holder = speaker == DialogueSpeaker.Guide ? guideDialogueHolder
                                 : isPlayer ? playerDialogueHolder : enemyDialogueHolder;

            if (holder == null)
            {
                Debug.LogWarning($"No dialogue holder is assigned for the {speaker}.", this);
                return null;
            }

            current = Instantiate(chatBoxPrefab, holder, false);
            // The prefab is laid out for the enemy; the player's faces the other way.
            current.SetMirrored(isPlayer);
            current.SetGuideStyle(speaker == DialogueSpeaker.Guide);
            currentSettings = chatBox;
            fitHash = chatBox.Hash;

            letterCount = 0;
            voicePitch = speaker == DialogueSpeaker.Guide ? sound.guidePitch
                       : isPlayer ? sound.playerPitch : sound.enemyPitch;
            current.LetterTyped += OnLetterTyped;

            current.Show(text, chatBox);
            return current;
        }

        private void OnLetterTyped(char letter)
        {
            if (sound.beeps == null || sound.beeps.Length == 0)
            {
                return;
            }

            if (!sound.beepOnSpaces && char.IsWhiteSpace(letter))
            {
                return;
            }

            letterCount++;
            if (letterCount % Mathf.Max(1, sound.everyNthLetter) != 0)
            {
                return;
            }

            AudioClip clip = sound.beeps[UnityEngine.Random.Range(0, sound.beeps.Length)];
            if (clip == null)
            {
                return;
            }

            if (beepSource == null)
            {
                beepSource = gameObject.AddComponent<AudioSource>();
                beepSource.playOnAwake = false;
                beepSource.spatialBlend = 0f;
            }

            beepSource.pitch = UnityEngine.Random.Range(sound.pitchMin, sound.pitchMax) * voicePitch;
            beepSource.PlayOneShot(clip, sound.volume * AudioManager.DialogueBeepVolume * GameSettings.SoundVolume);
        }

        private void OnHeldTyped()
        {
            if (mode != Mode.Hold)
            {
                return;
            }

            Action callback = onFinished;
            Release();
            callback?.Invoke();
        }

        private void OnTap()
        {
            switch (mode)
            {
                case Mode.Hold:
                    if (current != null && current.IsTyping)
                    {
                        current.Skip();
                    }

                    break;

                case Mode.Lines:
                    if (current != null && current.IsTyping)
                    {
                        current.Skip();
                        break;
                    }

                    index++;
                    if (index < LineCount)
                    {
                        ShowLine();
                        break;
                    }

                    // A cutscene keeps its last box so it can fade out with the rest of the scene (it clears it then).
                    if (cutsceneLines == null)
                    {
                        DestroyChatBox();
                    }

                    Action callback = onFinished;
                    Release();
                    callback?.Invoke();
                    break;
            }
        }

        private void Release()
        {
            mode = Mode.Idle;
            onFinished = null;
            cutsceneLines = null;
            cutsceneLineStarted = null;
            SetTappable(false);
        }

        private void SetTappable(bool tappable)
        {
            if (tapArea != null)
            {
                tapArea.interactable = tappable;
            }
        }

        private void DestroyChatBox()
        {
            if (current != null)
            {
                if (current == sceneBox)
                {
                    current.LetterTyped -= OnLetterTyped; // the scene's box stays; it is only let go
                }
                else
                {
                    Destroy(current.gameObject);
                }
            }

            current = null;
            currentSettings = null;
        }
    }
}
