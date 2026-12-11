using System;
using System.Collections;
using System.Collections.Generic;
using MathQuest.Audio;
using MathQuest.Battle.Answers;
using MathQuest.Battle.Characters;
using MathQuest.Battle.Vfx;
using MathQuest.Core;
using MathQuest.Core.Save;
using MathQuest.Data;
using MathQuest.Testing;
using TexDrawLib;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Flow
{
    /// <summary>
    /// Drives a battle from a LevelResource: start dialogue, then each question. The enemy
    /// says the question; once it has typed, the screen blurs and the question and answers
    /// fade and pop in, one step after the other. Submitting closes it again; the player then
    /// says their answer and the enemy reacts (praise, or taunt and solution). Hearts and the
    /// hurt animation come next.
    ///
    /// Opening, in order (all times are the Timing fields below):
    ///   1. Everything is prepared invisibly: the question box is fitted, the options are
    ///      spawned hidden and the answer area is sized for all of them, so nothing re-lays out.
    ///   2. The blur fades in.
    ///   3. After Holder Fade Delay, QuestionAndAnswerHolder fades from 0 to 1.
    ///   4. After Question Box Delay, QuestionBoxHolder is activated and plays its animation.
    ///   5. The answer input reveals itself. For multiple choice (see its own timing group): after
    ///      Options Delay the options pop in one by one, Option Interval apart.
    ///   6. When the input has finished revealing, Submit Delay later the SubmitButton is
    ///      activated, which plays its own animation.
    ///
    /// The steps up to 4 are common to every question type. Step 5 and the Submit Delay belong to
    /// the answer input, so each type (multiple choice, keypad and expression builder) has its own
    /// timing group.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleController : MonoBehaviour
    {
        [SerializeField] private LevelResource level;
        [Tooltip("The act the level belongs to. Its background layers and ambience are shown in the battle.")]
        [SerializeField] private ActResource act;
        [Tooltip("The Images under BattleCanvas > Environement. Each gets the act's sprite for that layer (an empty one on the act keeps the scene's).")]
        [SerializeField] private BattleBackgroundLayers backgroundLayers = new();
        [Tooltip("Environement > AmbienceHolder. The act's ambience effects are spawned inside it.")]
        [SerializeField] private RectTransform ambienceHolder;
        [Tooltip("Shows the player and the level's enemy (names, hearts, pictures). Optional while setting up.")]
        [SerializeField] private CharacterAssetConfig characters;
        [Tooltip("Spawns the skill effects. Optional: without it the hit still lands, just without an effect.")]
        [SerializeField] private VfxManager vfx;
        [SerializeField] private BattleDialogueController dialogue;
        [Tooltip("The guide book's part of the screen (GuideBookHolder). It fades in only while the guide speaks.")]
        [SerializeField] private GuideStage guideStage;
        [SerializeField] private BlurBackdropController blur;
        [Tooltip("Optional. Lets the player swap the answers for a calculator during a question.")]
        [SerializeField] private CalculatorToggle calculator;

        [Header("Answer panel (AnswerPanel itself stays active; only its contents come and go)")]
        [Tooltip("The CanvasGroup on QuestionAndAnswerHolder. Faded in and out as a whole.")]
        [SerializeField] private CanvasGroup questionAndAnswer;
        [Tooltip("The QuestionBoxFitter on QuestionBoxHolder. Repeats the question and sizes the box to fit it.")]
        [SerializeField] private QuestionBoxFitter questionBox;
        [Tooltip("The AnswerArea inside the panel. Answer inputs are spawned here.")]
        [SerializeField] private RectTransform answerArea;
        [Tooltip("The AnswerAreaFitter on AnswerAndSubmitHolder. Sizes the answer area to its options and moves the submit area to match. Optional.")]
        [SerializeField] private AnswerAreaFitter answerFitter;
        [Tooltip("The QuestionIndicator inside QuestionBox. Shows who is asking and slides in once the question box has appeared. Optional.")]
        [SerializeField] private QuestionIndicator questionIndicator;

        [Header("Tutorial")]
        [Tooltip("The TutorialController on TutorialPanel. The first time the player meets an answer method it shows how that method works, right before the answer panel opens. Optional.")]
        [SerializeField] private TutorialController tutorial;

        [Header("Submit")]
        [Tooltip("The one submit button used by every answer input. Only interactable while the player has an answer to submit.")]
        [SerializeField] private Button submitButton;
        [Tooltip("The SubmitArea that holds the button. Shown only while a question waits for an answer.")]
        [SerializeField] private GameObject submitArea;

        [Header("Timing: before the question (seconds)")]
        [Tooltip("Pause before the start dialogue begins.")]
        [SerializeField, Min(0f)] private float startDelay = 0.3f;
        [Tooltip("After the enemy's question has finished typing, how long it can be read before the blur starts.")]
        [SerializeField, Min(0f)] private float readDelay = 0.8f;

        [Header("Timing: opening the panel, same for every question type (seconds)")]
        [Tooltip("After the blur starts, wait this long before QuestionAndAnswerHolder starts fading in.")]
        [SerializeField, Min(0f)] private float holderFadeDelay = 0.2f;
        [Tooltip("How long QuestionAndAnswerHolder takes to fade from 0 to 1.")]
        [SerializeField, Min(0.01f)] private float holderFadeDuration = 0.3f;
        [Tooltip("After the holder starts fading in, wait this long before QuestionBoxHolder is activated (its own animation plays then).")]
        [SerializeField, Min(0f)] private float questionBoxDelay = 0.15f;
        [Tooltip("How long QuestionBoxHolder's own animation takes. The answer area stays put during it instead of sliding along with the question box.")]
        [SerializeField, Min(0f)] private float questionBoxAnimationTime = 0.4f;

        // Timing of the multiple choice input. The keypad and the expression builder each have a
        // group like this of their own, since their entrances differ.
        [Serializable]
        private sealed class MultipleChoiceTiming
        {
            [Tooltip("After QuestionBoxHolder is activated, wait this long before the first option pops in.")]
            [Min(0f)] public float optionsDelay = 0.3f;
            [Tooltip("Time between one option popping in and the next.")]
            [Min(0f)] public float optionInterval = 0.1f;
            [Tooltip("After the last option has popped in, wait this long before the SubmitButton is activated.")]
            [Min(0f)] public float submitDelay = 0.15f;
        }

        [Header("Timing: multiple choice (seconds)")]
        [SerializeField] private MultipleChoiceTiming multipleChoice = new();

        // Timing of the number keypad: its intro plays as a whole, then the submit button follows.
        [Serializable]
        private sealed class KeypadTiming
        {
            [Tooltip("After QuestionBoxHolder is activated, wait this long before the keypad starts fading in.")]
            [Min(0f)] public float keypadDelay = 0.3f;
            [Tooltip("How long the keypad's intro takes. Set it to the length of the KeypadHolder animation. If the prefab has no Animator, the keypad fades in over this time instead.")]
            [Min(0.01f)] public float keypadAnimationTime = 0.35f;
            [Tooltip("After the keypad's intro has finished, wait this long before the SubmitButton is activated.")]
            [Min(0f)] public float submitDelay = 0.15f;
        }

        [Header("Timing: number keypad (seconds)")]
        [SerializeField] private KeypadTiming keypad = new();

        // Timing of the expression builder: its intro plays as a whole, then the submit button follows.
        [Serializable]
        private sealed class BuilderTiming
        {
            [Tooltip("After QuestionBoxHolder is activated, wait this long before the builder's intro plays.")]
            [Min(0f)] public float builderDelay = 0.3f;
            [Tooltip("How long the builder's intro takes. Set it to the length of the ExpressionBuilderHolder animation. If the prefab has no Animator, the builder fades in over this time instead.")]
            [Min(0.01f)] public float builderAnimationTime = 0.35f;
            [Tooltip("After the builder's intro has finished, wait this long before the SubmitButton is activated.")]
            [Min(0f)] public float submitDelay = 0.15f;
        }

        [Header("Timing: expression builder (seconds)")]
        [SerializeField] private BuilderTiming builder = new();

        [Header("Timing: closing and after (seconds)")]
        [Tooltip("When Submit is pressed, how long QuestionAndAnswerHolder takes to fade back to 0.")]
        [SerializeField, Min(0.01f)] private float closeFadeDuration = 0.5f;
        [Tooltip("How long the blur takes to fade out when Submit is pressed. Set it equal to Close Fade Duration to make them match. (Blurring in uses Fade In Duration on the BlurBackdropController.)")]
        [SerializeField, Min(0.01f)] private float blurFadeOutDuration = 0.8f;
        [Tooltip("On: the player's answer line waits until BOTH the panel and the blur have finished fading, so nothing is still fading when the bubble appears. Off: it starts as soon as the panel has faded, while the blur may still be fading out behind it.")]
        [SerializeField] private bool waitForBothFades = true;
        [Tooltip("After the fade-out, extra pause before the player says their answer.")]
        [SerializeField, Min(0f)] private float afterAnswerDelay = 0f;
        [Tooltip("After the last reaction line, pause before the next question is asked.")]
        [SerializeField, Min(0f)] private float nextQuestionDelay = 0.3f;

        [Header("Health")]
        [Tooltip("Hearts lost per hit. A right answer hurts the enemy; a wrong answer hurts the player.")]
        [SerializeField, Min(1)] private int damagePerHit = 1;
        [Tooltip("After the hit lands (heart lost, hurt animation), how long to wait before the enemy replies. Only used when the skill has no VFX; a VFX has its own Reply Delay.")]
        [SerializeField, Min(0f)] private float hitDuration = 0.6f;
        [Tooltip("If an attack animation never fires its PlaySkill animation event, the effect is played anyway after this many seconds.")]
        [SerializeField, Min(0.1f)] private float attackEventTimeout = 2f;

        [Header("Names and hearts")]
        [Tooltip("How long both CharacterStatsHolders take to fade in when the battle starts, before the first dialogue.")]
        [SerializeField, Min(0f)] private float statsFadeInDuration = 0.4f;
        [Tooltip("How long the CharacterStatsHolder takes to fade out on the last heart, before the victory or defeat dialogue.")]
        [SerializeField, Min(0f)] private float statsFadeOutDuration = 0.3f;
        [Tooltip("On: only the defeated side's name and hearts fade out. Off: both fade out.")]
        [SerializeField] private bool fadeOnlyDefeatedStats;

        [Header("Ending")]
        [Tooltip("How long the defeated enemy takes to dissolve, using its Defeat Dissolve material.")]
        [SerializeField, Min(0.05f)] private float defeatDissolveDuration = 1.2f;
        [Tooltip("On: the enemy says its Victory Dialogue lines first, then dissolves. Off: it dissolves first, then the dialogue plays.")]
        [SerializeField] private bool dissolveAfterVictoryDialogue = true;

        [Header("Player's answer line")]
        [Tooltip("What the player says before the answer. The answer follows it, for example: My answer is: -15")]
        [SerializeField] private string answerPrefix = "My answer is: ";

        [Header("Debug")]
        [Tooltip("Optional. The DebugController object: while it is active, the answer hint and forced skills work. Deactivate it to turn all of that off.")]
        [SerializeField] private BattleDebugController debug;

        [Header("Answer inputs")]
        [SerializeField] private MultipleChoicePanel multipleChoicePrefab;
        [Tooltip("The KeypadHolder prefab, used for questions answered with a number.")]
        [SerializeField] private NumberKeypadPanel keypadPrefab;
        [Tooltip("The ExpressionBuilderHolder prefab, used for questions answered by building an expression.")]
        [SerializeField] private ExpressionBuilderPanel builderPrefab;

        private readonly struct Submission
        {
            public readonly string text;
            public readonly bool correct;

            public Submission(string text, bool correct)
            {
                this.text = text;
                this.correct = correct;
            }
        }

        private int questionIndex;
        private List<QuestionResource> questions = new(); // built from the level's pools when the battle starts
        private GameObject answerUi;
        private QuestionResource activeQuestion;
        private Func<Submission?> readAnswer; // the open input's current answer, or null if none yet
        private Coroutine openRoutine;
        private Coroutine fadeRoutine;

        // Answering time: only the seconds the question panel is open count (not dialogue, hits or pauses).
        private float answerStartedAt = -1f;
        private float answeringTime;

        // QuestionAndAnswerHolder's alpha = the battle's fade x the pause fade.
        private float baseAlpha = 1f;
        private float pauseVisibility = 1f;
        private Coroutine pauseVisibilityRoutine;

        /// <summary>The level being played (the one picked on the map, or the Inspector's).</summary>
        public LevelResource Level => level;

        /// <summary>The battle is over: true if the player won, and the total answering time in seconds.</summary>
        public event Action<bool, float> BattleEnded;

        private void Awake()
        {
            // Started from the level map: play the level that was picked there instead of the Inspector's one.
            if (LevelSession.HasSelection)
            {
                level = LevelSession.Level;
                act = LevelSession.Act;
            }

            // This act's battle music, asked for straight away, while the loading transition still covers the screen.
            // (Pressing Play on the map usually started it already; then it simply carries on.)
            AudioManager.PlayMusic(level != null ? level.BattleMusicIn(act) : act != null ? act.battleMusic : null);

            if (submitButton == null)
            {
                Debug.LogError("BattleController needs the Submit Button assigned.", this);
            }
            else
            {
                submitButton.onClick.AddListener(OnSubmitPressed);
            }

            if (questionAndAnswer == null)
            {
                Debug.LogError("BattleController needs the Question And Answer CanvasGroup assigned.", this);
            }
            else
            {
                baseAlpha = questionAndAnswer.alpha;
            }
        }

        private void Start()
        {
            // Dev: the DebugController's test level replaces the picked one (read here, once every object is awake).
            LevelResource testLevel = debug != null ? debug.TestLevel : null;
            if (testLevel != null)
            {
                level = testLevel;
                Debug.Log($"Playing the DebugController's test level: {testLevel.name}.", this);
            }

            HidePanelContents();
            ShowActBackground();

            // Names and hearts start hidden; they fade in once everything is ready.
            if (characters != null)
            {
                characters.SetStatsAlpha(CharacterRole.Player, 0f);
                characters.SetStatsAlpha(CharacterRole.Enemy, 0f);
            }

            StartCoroutine(Begin());
        }

        private void ShowActBackground()
        {
            if (act == null)
            {
                return;
            }

            if (level != null && !act.Contains(level))
            {
                Debug.LogWarning($"{level.name} is not in {act.name}'s level list.", this);
            }

            backgroundLayers.Apply(act);

            if (act.ambience != null)
            {
                foreach (ActAmbience entry in act.ambience)
                {
                    SpawnAmbience(entry);
                }
            }
        }

        private void SpawnAmbience(ActAmbience entry)
        {
            if (ambienceHolder == null || entry == null || entry.prefab == null)
            {
                return;
            }

            GameObject ambience = Instantiate(entry.prefab, ambienceHolder, false);
            ambience.name = entry.prefab.name;

            if (ambience.transform is RectTransform)
            {
                return; // a UI prefab: it lays itself out inside the holder
            }

            // A particle effect: the Canvas is tiny in the world, so keep the prefab's own size,
            // and draw it at the entry's depth.
            Vector3 parentScale = ambienceHolder.lossyScale;
            Vector3 size = entry.prefab.transform.localScale;
            ambience.transform.localScale = new Vector3(
                size.x / Mathf.Max(1e-5f, parentScale.x), size.y / Mathf.Max(1e-5f, parentScale.y), size.z / Mathf.Max(1e-5f, parentScale.z));

            foreach (Renderer renderer in ambience.GetComponentsInChildren<Renderer>(true))
            {
                renderer.sortingOrder = entry.sortingOrder;
            }
        }

        private IEnumerator Begin()
        {
            if (characters != null)
            {
                characters.Apply(level);
            }

            // Arriving from the menu (or restarting) plays the loading transition. The intro only starts counting once
            // the screen is clear again, so none of it is missed whatever the transition's timings are.
            while (ScreenTransition.IsRunning)
            {
                yield return null;
            }

            yield return new WaitForSeconds(startDelay);

            // Both sides' names and hearts appear together, then the battle's dialogue starts.
            if (characters != null)
            {
                characters.PlayHeartsAppear(CharacterRole.Player);
                characters.PlayHeartsAppear(CharacterRole.Enemy);
                StartCoroutine(characters.FadeStats(CharacterRole.Player, 1f, statsFadeInDuration));
                yield return characters.FadeStats(CharacterRole.Enemy, 1f, statsFadeInDuration);
            }

            // Questions the player has already seen in any level this session are left out until their pool is used up.
            // Enough for the longest battle there can be: every enemy heart, plus every wrong answer the player can
            // survive (one less than their hearts). Wrong answers use up questions too, so without spares a battle
            // with misses would come back round to questions it already asked.
            int playerHearts = characters != null ? Mathf.Max(1, characters.Health(CharacterRole.Player)) : 1;
            int longestBattle = level.EnemyHearts + playerHearts - 1;
            questions = level.BuildQuestionList(LevelSession.SeenQuestions, longestBattle);
            questionIndex = 0;
            dialogue.PlayLines(level.startDialogue, AskQuestion);
        }

        private void AskQuestion()
        {
            if (questions.Count == 0 || questions[questionIndex] == null)
            {
                Debug.LogWarning("The level has no question to ask.", this);
                return;
            }

            QuestionResource question = questions[questionIndex];
            LevelSession.MarkSeen(question);
            dialogue.SayAndHold(
                DialogueSpeaker.Enemy,
                question.question,
                () => openRoutine = StartCoroutine(OpenAnswerPanel(question)));
        }

        private IEnumerator OpenAnswerPanel(QuestionResource question)
        {
            // In practice the guide is already on screen over the blur, so there is nothing to wait for or capture.
            bool blurShown = false;
            if (!practiceMode)
            {
                // The question has finished typing; give the player a moment to read it.
                yield return new WaitForSeconds(readDelay);

                // The snapshot must be taken while the panel's contents are still hidden.
                yield return blur.Capture();

                // The first time the player meets this kind of answer, a tutorial shows over the blur first.
                if (tutorial != null && question.answer != null && tutorial.NeedsTutorial(question.answer.Method, debug != null && debug.ShowEveryTutorial))
                {
                    blur.FadeIn();
                    blurShown = true;
                    yield return new WaitForSeconds(blur.FadeInDuration);
                    yield return tutorial.Show(question.answer.Method);
                }
            }

            // 1. Prepare everything while it is invisible, so nothing re-lays out later.
            SetGroup(0f, false);
            if (calculator != null)
            {
                calculator.ResetForQuestion(); // a new question: back to answering, calculator cleared
            }

            questionAndAnswer.gameObject.SetActive(true); // may be inactive in the scene; its children need it on
            answerArea.gameObject.SetActive(true);
            if (submitArea != null)
            {
                submitArea.SetActive(true);
            }

            submitButton.gameObject.SetActive(false); // appears after the input, with its own animation

            questionBox.Prepare(question.question); // fitted now; its own animation waits for Reveal
            if (questionIndicator != null)
            {
                questionIndicator.Prepare(AskerSprite(question));
            }

            SpawnAnswerInput(question);             // options spawned hidden, answer area sized for all of them
            questionBox.Conceal();

            // 2. The blur, then the holder, then the question box, then the options.
            if (!practiceMode && !blurShown)
            {
                blur.FadeIn();
            }

            yield return new WaitForSeconds(holderFadeDelay);

            FadeGroup(1f, holderFadeDuration, true);
            if (calculator != null)
            {
                calculator.ShowButton(); // fades in with the holder
            }

            answerStartedAt = practiceMode ? -1f : Time.time; // the player can start answering now (practice time is not counted)
            yield return new WaitForSeconds(questionBoxDelay);

            if (answerFitter != null)
            {
                answerFitter.SetFollowPaused(true); // the question box slides in; the answers stay put
            }

            questionBox.Reveal();
            StartCoroutine(ResumeFollowAfter(questionBoxAnimationTime));
            StartCoroutine(PlayIndicatorAfter(questionBoxAnimationTime));

            yield return RevealInput();

            openRoutine = null;
        }

        // Who asks: the guide the question names, otherwise the level's enemy.
        private Sprite AskerSprite(QuestionResource question)
        {
            if (practiceMode && practiceGuide != null)
            {
                return practiceGuide.askerSprite;
            }

            if (question.askedByGuide != null)
            {
                return question.askedByGuide.askerSprite;
            }

            return level != null && level.enemy != null ? level.enemy.askerSprite : null;
        }

        // The asker slides in once the question box has finished its own animation.
        private IEnumerator PlayIndicatorAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (questionIndicator != null)
            {
                questionIndicator.Play();
            }
        }

        private IEnumerator ResumeFollowAfter(float seconds)
        {
            yield return new WaitForSeconds(seconds);
            if (answerFitter != null)
            {
                answerFitter.SetFollowPaused(false);
            }
        }

        // The answer input's entrance, then the submit button. Each question type has its own timing.
        private IEnumerator RevealInput()
        {
            float submitDelay = 0f;

            if (answerUi != null && answerUi.TryGetComponent(out MultipleChoicePanel panel))
            {
                yield return RevealMultipleChoice(panel);
                submitDelay = multipleChoice.submitDelay;
            }
            else if (answerUi != null && answerUi.TryGetComponent(out NumberKeypadPanel pad))
            {
                yield return new WaitForSeconds(keypad.keypadDelay);
                pad.Reveal(keypad.keypadAnimationTime);
                yield return new WaitForSeconds(keypad.keypadAnimationTime);
                submitDelay = keypad.submitDelay;
            }
            else if (answerUi != null && answerUi.TryGetComponent(out ExpressionBuilderPanel expressionPanel))
            {
                yield return new WaitForSeconds(builder.builderDelay);
                expressionPanel.Reveal(builder.builderAnimationTime);
                yield return new WaitForSeconds(builder.builderAnimationTime);
                submitDelay = builder.submitDelay;
            }

            yield return new WaitForSeconds(submitDelay);
            submitButton.gameObject.SetActive(true); // plays the SubmitButton's animation
        }

        // Pops the options in one after another. They already exist, so the layout is final.
        private IEnumerator RevealMultipleChoice(MultipleChoicePanel panel)
        {
            yield return new WaitForSeconds(multipleChoice.optionsDelay);

            for (int i = 0; i < panel.OptionCount; i++)
            {
                panel.RevealOption(i);
                if (i < panel.OptionCount - 1)
                {
                    yield return new WaitForSeconds(multipleChoice.optionInterval);
                }
            }
        }

        private void SpawnAnswerInput(QuestionResource question)
        {
            hintText = DescribeAnswer(question.answer);
            RefreshHintLabel();
            if (debug != null && debug.ShowAnswerHint)
            {
                UnityEngine.Debug.Log($"[Answer hint] {question.name}: {PlainMath(hintText)}", this); // the Console cannot draw math
            }

            switch (question.answer)
            {
                case MultipleChoiceAnswerResource choice:
                    MultipleChoicePanel panel = Instantiate(multipleChoicePrefab, answerArea, false);
                    answerUi = panel.gameObject;
                    activeQuestion = question;

                    // Tapping an option only selects it; Submit unlocks once something is selected.
                    panel.Show(choice, () => submitButton.interactable = panel.HasSelection, concealed: true);
                    submitButton.interactable = false;
                    readAnswer = () => panel.HasSelection
                        ? new Submission(
                            choice.GetOption(panel.SelectedIndex),
                            panel.SelectedIndex == choice.CorrectIndex)
                        : (Submission?)null;

                    if (answerFitter != null)
                    {
                        answerFitter.Fit(PreferredHeight(panel));
                    }

                    break;

                case NumberAnswerResource number:
                    if (keypadPrefab == null)
                    {
                        Debug.LogError("Assign the Keypad Prefab (the KeypadHolder prefab) on BattleController.", this);
                        break;
                    }

                    NumberKeypadPanel pad = Instantiate(keypadPrefab, answerArea, false);
                    answerUi = pad.gameObject;
                    activeQuestion = question;

                    // Any key press can change what is typed; Submit unlocks once something is.
                    pad.Show(() => submitButton.interactable = pad.HasValue);
                    pad.Conceal();
                    submitButton.interactable = false;
                    readAnswer = () => pad.TryGetValue(out double typed)
                        ? new Submission(pad.DisplayText, number.IsCorrect(typed))
                        : (Submission?)null;

                    if (answerFitter != null)
                    {
                        answerFitter.Fit(PreferredHeight(pad));
                    }

                    break;

                case ExpressionBuilderAnswerResource expression:
                    if (builderPrefab == null)
                    {
                        Debug.LogError("Assign the Builder Prefab (the ExpressionBuilderHolder prefab) on BattleController.", this);
                        break;
                    }

                    ExpressionBuilderPanel builderPanel = Instantiate(builderPrefab, answerArea, false);
                    answerUi = builderPanel.gameObject;
                    activeQuestion = question;

                    // Submit unlocks once every slot has a tile. Word slots grow with their words and can wrap onto
                    // another line, so the answer area is fitted again after every change, pushing Submit down.
                    builderPanel.Show(expression, () =>
                    {
                        submitButton.interactable = builderPanel.AllFilled;
                        if (answerFitter != null && expression.WordTiles)
                        {
                            answerFitter.Fit(PreferredHeight(builderPanel));
                        }
                    });
                    builderPanel.Conceal();
                    submitButton.interactable = false;
                    readAnswer = () => builderPanel.AllFilled
                        ? new Submission(builderPanel.AnswerText, expression.IsCorrect(builderPanel.PlacedTileIds))
                        : (Submission?)null;

                    if (answerFitter != null)
                    {
                        answerFitter.Fit(PreferredHeight(builderPanel));
                    }

                    break;

                default:
                    Debug.LogWarning(
                        $"No answer input exists yet for '{question.name}' ({question.answer}).", this);
                    break;
            }
        }

        // Height the spawned input's layout needs, for example the rows of a grid of options.
        private static float PreferredHeight(Component input)
        {
            var rect = (RectTransform)input.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

            LayoutGroup group = input.GetComponent<LayoutGroup>();
            return group != null ? group.preferredHeight : rect.rect.height;
        }

        // ---- Debug: answer hint -------------------------------------------------------------

        private string hintText;

        // Turns TEXDraw math into something readable on one line: $\frac{x+5}{2}$ becomes (x+5)/2.
        private static string PlainMath(string math)
        {
            if (string.IsNullOrEmpty(math))
            {
                return math;
            }

            string text = math.Replace("$", string.Empty);
            var fraction = new System.Text.RegularExpressions.Regex(@"\\frac\{([^{}]*)\}\{([^{}]*)\}");
            string previous;
            do
            {
                previous = text;
                text = fraction.Replace(text, match => Wrap(match.Groups[1].Value) + "/" + Wrap(match.Groups[2].Value));
            }
            while (text != previous);

            return text.Replace("\\cdot", "*").Replace("\\times", "*").Replace("\\", string.Empty);
        }

        // Parentheses only when the part is more than a plain number or letter.
        private static string Wrap(string part)
        {
            return System.Text.RegularExpressions.Regex.IsMatch(part, @"^[\w.]+$") ? part : "(" + part + ")";
        }

        private static string DescribeAnswer(AnswerResource answer)
        {
            switch (answer)
            {
                case MultipleChoiceAnswerResource choice:
                    return choice.GetOption(choice.CorrectIndex);
                case NumberAnswerResource number:
                    return number.CorrectValue.ToString("0.####");
                case ExpressionBuilderAnswerResource expression:
                    if (expression.AcceptedArrangements.Count == 0)
                    {
                        return "(no accepted arrangement)";
                    }

                    // One line per accepted arrangement, the tiles in slot order.
                    var lines = new List<string>();
                    foreach (ExpressionArrangement arrangement in expression.AcceptedArrangements)
                    {
                        var parts = new List<string>();
                        foreach (string tileId in arrangement.tileIds)
                        {
                            parts.Add(expression.TryGetTile(tileId, out ExpressionTile tile) ? tile.math : tileId);
                        }

                        lines.Add(string.Join(" ", parts));
                    }

                    return string.Join("\nor\n", lines);
                default:
                    return "?";
            }
        }

        // Above the answer panel (Sort Order 200).
        private const int HintSortingOrder = 300;

        // The hint is drawn with TEXDraw, like the question, so fractions and exponents look right.
        private TEXDraw hintLabel;

        private void RefreshHintLabel()
        {
            bool visible = debug != null && debug.ShowAnswerHint && !string.IsNullOrEmpty(hintText);

            if (hintLabel == null)
            {
                if (!visible)
                {
                    return;
                }

                hintLabel = CreateHintLabel();
                if (hintLabel == null)
                {
                    return;
                }

                // The answer panel has its own Canvas above the characters, so the hint needs one that is higher still.
                Canvas hintCanvas = hintLabel.gameObject.GetComponent<Canvas>();
                if (hintCanvas == null)
                {
                    hintCanvas = hintLabel.gameObject.AddComponent<Canvas>();
                }

                hintCanvas.overrideSorting = true;
                hintCanvas.sortingOrder = HintSortingOrder;
            }

            hintLabel.gameObject.SetActive(visible);
            if (visible)
            {
                // Two backslashes are TEXDraw's line break.
                hintLabel.text = "Answer:\\\\ " + hintText.Replace("\n", "\\\\ ");
                hintLabel.transform.SetAsLastSibling(); // on top of the panel
            }
        }

        private TEXDraw CreateHintLabel()
        {
            Canvas canvas = questionAndAnswer != null ? questionAndAnswer.GetComponentInParent<Canvas>() : null;
            if (canvas == null)
            {
                return null;
            }

            if (debug != null && debug.AnswerHintPrefab != null)
            {
                return Instantiate(debug.AnswerHintPrefab, canvas.rootCanvas.transform, false);
            }

            var go = new GameObject("AnswerHint (debug)", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(canvas.rootCanvas.transform, false);

            // Top left, clear of the camera notch.
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(150f, -30f);
            rect.sizeDelta = new Vector2(900f, 700f);

            TEXDraw label = go.AddComponent<TEXDraw>();
            label.size = 60f;
            label.color = Color.yellow;
            label.alignment = new Vector2(0f, 1f);
            label.overflow = TexDrawLib.Core.Overflow.DownScale;
            label.raycastTarget = false;
            return label;
        }

        private void OnSubmitPressed()
        {
            Submission? submission = readAnswer?.Invoke();
            if (submission == null)
            {
                return; // nothing selected yet
            }

            if (answerStartedAt >= 0f)
            {
                answeringTime += Time.time - answerStartedAt; // Time.time stands still while paused
                answerStartedAt = -1f;
            }

            // Submitting mid-cascade stops the options still popping in.
            if (openRoutine != null)
            {
                StopCoroutine(openRoutine);
                openRoutine = null;
            }

            readAnswer = null;
            submitButton.interactable = false;
            if (calculator != null)
            {
                calculator.HideButton();
            }

            if (answerUi != null && answerUi.TryGetComponent(out MultipleChoicePanel panel))
            {
                panel.Lock();
            }
            else if (answerUi != null && answerUi.TryGetComponent(out NumberKeypadPanel pad))
            {
                pad.Lock();
            }
            else if (answerUi != null && answerUi.TryGetComponent(out ExpressionBuilderPanel expressionPanel))
            {
                expressionPanel.Lock();
            }

            OnAnswered(activeQuestion, submission.Value.text, submission.Value.correct);
        }

        private void OnAnswered(QuestionResource question, string answerText, bool correct)
        {
            hintText = null;
            RefreshHintLabel();
            Debug.Log(correct ? "Correct answer." : "Wrong answer.");

            // Only practice (with the guide) chimes or buzzes: there the quick feedback helps. In battle the attack says it.
            if (practiceMode)
            {
                AudioManager.Play(correct ? Sfx.Correct : Sfx.Wrong);
            }

            if (practiceMode)
            {
                StartCoroutine(ClosePracticePanel(correct));
                return;
            }

            StartCoroutine(CloseAnswerPanel(BuildReaction(question, answerText, correct), correct, question));
        }

        // The player says their answer, then the enemy answers back: praise if it was right,
        // otherwise the taunt (optional) and the solution.
        private List<DialogueLine> BuildReaction(QuestionResource question, string answerText, bool correct)
        {
            var lines = new List<DialogueLine>
            {
                new DialogueLine { speaker = DialogueSpeaker.Player, text = answerPrefix + answerText }
            };

            if (correct)
            {
                AddEnemyLines(lines, question.encourageDialogue);
            }
            else
            {
                AddEnemyLines(lines, question.tauntDialogue);
                if (question.explainedByGuide != null)
                {
                    AddLines(lines, question.solutionDialogue, DialogueSpeaker.Guide);
                }
                else
                {
                    AddEnemyLines(lines, question.solutionDialogue);
                }
            }

            return lines;
        }

        private static void AddEnemyLines(List<DialogueLine> into, List<string> texts)
        {
            AddLines(into, texts, DialogueSpeaker.Enemy);
        }

        private static void AddLines(List<DialogueLine> into, List<string> texts, DialogueSpeaker speaker)
        {
            if (texts == null)
            {
                return;
            }

            foreach (string text in texts)
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    into.Add(new DialogueLine { speaker = speaker, text = text });
                }
            }
        }

        private IEnumerator CloseAnswerPanel(List<DialogueLine> reaction, bool correct, QuestionResource question)
        {
            // The enemy's bubble goes at once; the panel fades out and the blur fades with it.
            dialogue.ClearBubble();
            FadeGroup(0f, closeFadeDuration, false);
            blur.FadeOut(blurFadeOutDuration);

            float fadeTime = waitForBothFades
                ? Mathf.Max(closeFadeDuration, blurFadeOutDuration)
                : closeFadeDuration;
            yield return new WaitForSeconds(fadeTime + afterAnswerDelay);

            HidePanelContents();

            // The player says their answer first, then the hit lands, then the enemy replies.
            List<DialogueLine> answerLine = reaction.GetRange(0, 1);
            List<DialogueLine> reply = reaction.GetRange(1, reaction.Count - 1);
            dialogue.PlayLines(answerLine, () => StartCoroutine(HitThenReply(reply, correct, question)));
        }

        // A right answer hurts the enemy, a wrong one hurts the player.
        private IEnumerator HitThenReply(List<DialogueLine> reply, bool correct, QuestionResource question)
        {
            dialogue.ClearBubble();

            CharacterRole attacker = correct ? CharacterRole.Player : CharacterRole.Enemy;
            CharacterRole loser = correct ? CharacterRole.Enemy : CharacterRole.Player;
            if (characters != null)
            {
                // The attacker's attack animation starts (if it has one for this difficulty). Its
                // PlaySkill animation event says when the effect appears.
                // One skill is picked for this attack (a character can have several per difficulty); it names
                // its own animation trigger, or the difficulty's trigger is used.
                SkillResource skill = characters.GetSkill(attacker, question.difficulty);

                // Dev: a skill picked on the DebugController replaces the random pick.
                SkillResource forced = debug != null ? debug.ForcedSkill(attacker) : null;
                if (forced != null)
                {
                    skill = forced;
                }

                string trigger = skill != null && !string.IsNullOrEmpty(skill.attackTrigger)
                    ? skill.attackTrigger
                    : CharacterAssetConfig.AttackTrigger(question.difficulty);

                CharacterAnimationEvents events = characters.GetAnimationEvents(attacker);
                if (events != null && characters.TryPlayAttackTrigger(attacker, trigger))
                {
                    bool requested = false;
                    Action onSkill = () => requested = true;
                    events.SkillRequested += onSkill;

                    float waited = 0f;
                    while (!requested && waited < attackEventTimeout)
                    {
                        waited += Time.deltaTime;
                        yield return null;
                    }

                    events.SkillRequested -= onSkill;
                    if (!requested)
                    {
                        Debug.LogWarning($"The {trigger} animation never fired its PlaySkill animation event.", this);
                    }
                }

                // The attacker's skill for this question's difficulty: Start steps play, the hit
                // lands after the VFX's Impact Delay (Impact steps play with it), then End steps.
                VfxRun run = vfx != null
                    ? vfx.Begin(skill, attacker, loser)
                    : null;

                // The attack's own sound if it has one; else the effect's own sound; else the shared slash or lunge.
                if (skill != null && skill.attackSound != null)
                {
                    AudioManager.PlayClip(skill.attackSound, skill.attackSoundVolume);
                }
                else if (run == null || !run.HasOwnSound)
                {
                    AudioManager.Play(attacker == CharacterRole.Player ? Sfx.PlayerAttack : Sfx.EnemyAttack);
                }

                if (run != null && run.ImpactDelay > 0f)
                {
                    yield return new WaitForSeconds(run.ImpactDelay);
                }

                characters.Damage(loser, damagePerHit);
                run?.Impact();
                // A VFX decides how long the hit lingers; without one the battle's Hit Duration is used.
                yield return new WaitForSeconds(run != null && run.ReplyDelay >= 0f ? run.ReplyDelay : hitDuration);
                run?.End();
                events?.ResetSortingOrder(); // in case the animation moved the character in front of others

                // The last heart: no praise or taunt, the level's ending plays instead. If a guide explains this
                // question, though, it still steps in first (explanation, practice, a word of encouragement).
                if (characters.IsDefeated(loser))
                {
                    List<DialogueLine> guideLines = reply.FindAll(line => line.speaker == DialogueSpeaker.Guide);
                    if (loser == CharacterRole.Player && question.explainedByGuide != null && guideLines.Count > 0)
                    {
                        StartCoroutine(GuideThenEnding(guideLines, question));
                    }
                    else
                    {
                        StartCoroutine(PlayEnding(playerWon: loser == CharacterRole.Enemy));
                    }

                    yield break;
                }
            }

            if (reply.Count > 0)
            {
                StartCoroutine(PlayReply(reply, question));
            }
            else
            {
                AfterReply();
            }
        }

        // The enemy's lines first, then, if the guide has lines, it fades in and says them.
        private IEnumerator PlayReply(List<DialogueLine> reply, QuestionResource failed)
        {
            int split = reply.FindIndex(line => line.speaker == DialogueSpeaker.Guide);
            List<DialogueLine> enemyPart = split < 0 ? reply : reply.GetRange(0, split);
            List<DialogueLine> guidePart = split < 0 ? new List<DialogueLine>() : reply.GetRange(split, reply.Count - split);

            yield return PlayAndWait(enemyPart);

            if (guidePart.Count > 0)
            {
                yield return RunGuide(guidePart, failed, finalLoss: false);
            }

            AfterReply();
        }

        // The wrong answer took the last heart: the guide still explains and practises, then encourages a retry,
        // and only then does the level's defeat ending play.
        private IEnumerator GuideThenEnding(List<DialogueLine> guideLines, QuestionResource failed)
        {
            yield return RunGuide(guideLines, failed, finalLoss: true);
            StartCoroutine(PlayEnding(playerWon: false));
        }

        // The whole guide scene: blur in, the book pops in and explains, practice questions, then the book leaves
        // the way it came and the blur fades away. With finalLoss the guide ends with a word of encouragement.
        private IEnumerator RunGuide(List<DialogueLine> explanation, QuestionResource failed, bool finalLoss)
        {
            // The blur comes back behind the guide (the guide sits above it, so it stays sharp).
            blur.FadeIn();
            yield return new WaitForSeconds(blur.FadeInDuration); // the blur finishes first, then the book appears
            if (guideStage != null)
            {
                yield return guideStage.Show(failed.explainedByGuide);
            }

            yield return PlayAndWait(explanation);

            practiceSolved = false;
            GuideResource guide = failed.explainedByGuide;
            if (guide != null && guide.maxPracticeQuestions > 0)
            {
                yield return PracticeLoop(failed, praiseOnCorrect: !finalLoss);
            }

            if (finalLoss && guide != null)
            {
                yield return PlayAndWait(GuideLine(practiceSolved ? guide.tryAgainPraiseLines : guide.tryAgainLines));
            }

            // Leaves the way it came: the book pops out first, then the blur fades away.
            if (guideStage != null)
            {
                yield return guideStage.Hide();
            }

            blur.FadeOut(blurFadeOutDuration);
            yield return new WaitForSeconds(blurFadeOutDuration);
        }

        // ---- Practice: the guide asks similar questions after a wrong answer -------------------

        private bool practiceMode;            // the panel is being used for a guide's practice question
        private GuideResource practiceGuide;  // who is asking
        private bool? practiceResult;         // set when a practice answer has been given and the panel has closed
        private bool practiceSolved;          // the player got one of the practice questions right

        // Practice does not end until the player answers one right. The guide picks up to Max Practice Questions
        // similar ones and cycles through them, so after the last it starts again with the first. A wrong answer costs
        // nothing: the guide explains that question and asks the next.
        private IEnumerator PracticeLoop(QuestionResource failed, bool praiseOnCorrect = true)
        {
            GuideResource guide = failed.explainedByGuide;
            var used = new List<QuestionResource> { failed };
            var cycle = new List<QuestionResource>();
            practiceGuide = guide;

            for (int attempt = 0; ; attempt++)
            {
                // Fill the cycle as it goes. Questions the enemy asks (or already asked) in this battle are left alone
                // when there are others.
                if (cycle.Count < guide.maxPracticeQuestions)
                {
                    QuestionResource found = FindSimilar(failed, used, guide, avoidBattleQuestions: true)
                                             ?? FindSimilar(failed, used, guide, avoidBattleQuestions: false);
                    if (found != null)
                    {
                        used.Add(found);
                        cycle.Add(found);
                        TakeOutOfBattle(found); // practised now, so the enemy will not ask it later
                    }
                }

                if (cycle.Count == 0)
                {
                    break; // nothing similar to practise with
                }

                // A new question while the cycle is still filling, otherwise the next one round again.
                QuestionResource practice = attempt < cycle.Count ? cycle[attempt] : cycle[attempt % cycle.Count];

                yield return PlayAndWait(GuideLine(attempt == 0 ? guide.practiceIntroLines : guide.retryIntroLines));

                // The question takes the screen: the book steps aside (the asker picture still shows it).
                if (guideStage != null)
                {
                    yield return guideStage.ShrinkBook();
                }

                practiceMode = true;
                practiceResult = null;
                LevelSession.MarkSeen(practice); // the next levels will not ask it again soon
                openRoutine = StartCoroutine(OpenAnswerPanel(practice));
                while (practiceResult == null)
                {
                    yield return null;
                }

                practiceMode = false;
                bool correct = practiceResult.Value;
                practiceResult = null;

                // Then it pops back in to react.
                if (guideStage != null)
                {
                    yield return guideStage.PopBook();
                }

                if (correct)
                {
                    practiceSolved = true;
                    if (praiseOnCorrect)
                    {
                        yield return PlayAndWait(GuideLine(guide.praiseLines));
                    }

                    break;
                }

                // Wrong: show how it is done, then loop to the next question.
                var explanation = new List<DialogueLine>();
                AddLines(explanation, practice.solutionDialogue, DialogueSpeaker.Guide);
                yield return PlayAndWait(explanation);
            }

            practiceMode = false;
            practiceGuide = null;
        }

        private IEnumerator ClosePracticePanel(bool correct)
        {
            FadeGroup(0f, closeFadeDuration, false);
            yield return new WaitForSeconds(closeFadeDuration + afterAnswerDelay);
            HidePanelContents();
            practiceResult = correct;
        }

        // One random line of the guide as dialogue (empty when the list has none).
        private static List<DialogueLine> GuideLine(List<string> texts)
        {
            var lines = new List<DialogueLine>();
            if (texts == null)
            {
                return lines;
            }

            var valid = new List<string>();
            foreach (string text in texts)
            {
                if (!string.IsNullOrWhiteSpace(text))
                {
                    valid.Add(text);
                }
            }

            if (valid.Count > 0)
            {
                lines.Add(new DialogueLine { speaker = DialogueSpeaker.Guide, text = valid[UnityEngine.Random.Range(0, valid.Count)] });
            }

            return lines;
        }

        // Another question like the failed one, from the level's pools and the guide's own. It must share the failed
        // question's topic and kind of answer; the same difficulty is preferred. Among those, the closest in structure
        // wins (QuestionSimilarity: the same kind of phrase and the same shape of math, whatever the numbers): one of
        // the few closest is picked at random, so practice is not always the same question.
        private const float CloseEnough = 0.03f; // how far below the best score a question can be and still be picked

        private QuestionResource FindSimilar(QuestionResource failed, List<QuestionResource> used, GuideResource guide, bool avoidBattleQuestions)
        {
            var all = new List<QuestionResource>();
            if (level != null)
            {
                foreach (LevelQuestionPool entry in level.questionPools)
                {
                    if (entry != null && entry.pool != null)
                    {
                        entry.pool.CollectAll(all);
                    }
                }
            }

            foreach (QuestionPoolResource pool in guide.practicePools)
            {
                if (pool != null)
                {
                    pool.CollectAll(all);
                }
            }

            var sameDifficulty = new List<QuestionResource>();
            var otherDifficulty = new List<QuestionResource>();
            var seenTexts = new HashSet<string>();

            foreach (QuestionResource candidate in all)
            {
                if (candidate == null || candidate.answer == null || used.Contains(candidate) || candidate.question == failed.question)
                {
                    continue;
                }

                if (!seenTexts.Add(candidate.question))
                {
                    continue; // the same question listed in two pools
                }

                if (avoidBattleQuestions && questions.Exists(asked => asked != null && asked.question == candidate.question))
                {
                    continue;
                }

                if (candidate.topic != failed.topic || candidate.answer.GetType() != failed.answer.GetType())
                {
                    continue;
                } (candidate.difficulty == failed.difficulty ? sameDifficulty : otherDifficulty).Add(candidate);
            }

            return Closest(failed, sameDifficulty.Count > 0 ? sameDifficulty : otherDifficulty);
        }

        // A practice question can be one the enemy has yet to ask (when nothing else was similar enough). The enemy then
        // asks a fresh question of the same difficulty from the level's pools in its place; if there is none left,
        // the question is just dropped from what is still to come.
        private void TakeOutOfBattle(QuestionResource practised)
        {
            if (practised == null || level == null)
            {
                return;
            }

            for (int i = questions.Count - 1; i > questionIndex; i--)
            {
                if (questions[i] == null || questions[i].question != practised.question)
                {
                    continue;
                }

                QuestionResource replacement = FreshQuestion(questions[i], practised);
                if (replacement != null)
                {
                    questions[i] = replacement;
                }
                else
                {
                    questions.RemoveAt(i);
                }
            }
        }

        // A random question like the one being replaced (same difficulty, same topic when possible) from the level's
        // pools that this battle has not used and the player has not seen, or null.
        private QuestionResource FreshQuestion(QuestionResource replaced, QuestionResource practised)
        {
            var all = new List<QuestionResource>();
            foreach (LevelQuestionPool entry in level.questionPools)
            {
                if (entry != null && entry.pool != null)
                {
                    entry.pool.CollectAll(all);
                }
            }

            var fresh = new List<QuestionResource>();
            foreach (QuestionResource candidate in all)
            {
                if (candidate == null || candidate.difficulty != replaced.difficulty || candidate.question == practised.question)
                {
                    continue;
                }

                if (LevelSession.SeenQuestions.Contains(candidate.question))
                {
                    continue;
                }

                if (questions.Exists(q => q != null && q.question == candidate.question))
                {
                    continue;
                }

                fresh.Add(candidate);
            }
            List<QuestionResource> sameTopic = fresh.FindAll(q => q.topic == replaced.topic);
            List<QuestionResource> pick = sameTopic.Count > 0 ? sameTopic : fresh;
            return pick.Count > 0 ? pick[UnityEngine.Random.Range(0, pick.Count)] : null;
        }

        // One of the candidates closest in structure to the failed question, or null if there are none.
        private static QuestionResource Closest(QuestionResource failed, List<QuestionResource> candidates)
        {
            if (candidates.Count == 0)
            {
                return null;
            }

            QuestionSimilarity.Shape target = QuestionSimilarity.Of(failed.question);
            var scores = new float[candidates.Count];
            float best = 0f;
            for (int i = 0; i < candidates.Count; i++)
            {
                scores[i] = QuestionSimilarity.Score(target, QuestionSimilarity.Of(candidates[i].question));
                if (scores[i] > best)
                {
                    best = scores[i];
                }
            }

            var closest = new List<QuestionResource>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (scores[i] >= best - CloseEnough)
                {
                    closest.Add(candidates[i]);
                }
            }
            return closest[UnityEngine.Random.Range(0, closest.Count)];
        }

        private IEnumerator PlayAndWait(List<DialogueLine> lines)
        {
            if (lines.Count == 0)
            {
                yield break;
            }

            bool finished = false;
            dialogue.PlayLines(lines, () => finished = true);
            while (!finished)
            {
                yield return null;
            }
        }

        private void AfterReply()
        {
            if (characters != null && characters.IsDefeated(CharacterRole.Enemy))
            {
                EndBattle(playerWon: true);
                return;
            }

            if (characters != null && characters.IsDefeated(CharacterRole.Player))
            {
                EndBattle(playerWon: false);
                return;
            }

            StartCoroutine(NextQuestion());
        }

        // Victory: the enemy's last words, then it dissolves (or the other way round).
        // Defeat: the level's defeat dialogue. Then the battle is over.
        private IEnumerator PlayEnding(bool playerWon)
        {
            List<DialogueLine> lines = playerWon ? level.victoryDialogue : level.defeatDialogue;

            // The names and hearts go first: only the loser's, or both.
            CharacterRole loser = playerWon ? CharacterRole.Enemy : CharacterRole.Player;
            CharacterRole winner = playerWon ? CharacterRole.Player : CharacterRole.Enemy;
            if (!fadeOnlyDefeatedStats)
            {
                StartCoroutine(characters.FadeStats(winner, 0f, statsFadeOutDuration));
            }

            yield return characters.FadeStats(loser, 0f, statsFadeOutDuration);

            if (playerWon && !dissolveAfterVictoryDialogue)
            {
                yield return characters.Dissolve(CharacterRole.Enemy, defeatDissolveDuration);
            }

            bool finished = false;
            dialogue.PlayLines(lines, () => finished = true);
            while (!finished)
            {
                yield return null;
            }

            if (playerWon && dissolveAfterVictoryDialogue)
            {
                dialogue.ClearBubble();
                yield return characters.Dissolve(CharacterRole.Enemy, defeatDissolveDuration);
            }

            EndBattle(playerWon);
        }

        // Both endings land here: the enemy has dissolved (win) or the player's last words are done (loss).
        private void EndBattle(bool playerWon)
        {
            Debug.Log(playerWon ? "Battle over: the enemy has no hearts left." : "Battle over: the player has no hearts left.");
            BattleEnded?.Invoke(playerWon, answeringTime);
        }

        // Right or wrong, move on. The list holds enough questions for the longest battle (see BuildQuestionList), so it
        // only wraps around if the level's pools ran out of different questions.
        private IEnumerator NextQuestion()
        {
            yield return new WaitForSeconds(nextQuestionDelay);
            questionIndex = (questionIndex + 1) % questions.Count;
            AskQuestion();
        }

        // ---- QuestionAndAnswerHolder fade --------------------------------------------------

        private void SetGroup(float alpha, bool takesInput)
        {
            if (questionAndAnswer == null)
            {
                return;
            }

            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
                fadeRoutine = null;
            }

            SetBaseAlpha(alpha);
            questionAndAnswer.interactable = takesInput;
            questionAndAnswer.blocksRaycasts = takesInput;
        }

        // The holder's alpha is the battle's fade (baseAlpha) times the pause fade (pauseVisibility), so
        // hiding the question while paused never fights with a fade that is still running.
        private void SetBaseAlpha(float alpha)
        {
            baseAlpha = alpha;
            if (questionAndAnswer != null)
            {
                questionAndAnswer.alpha = baseAlpha * pauseVisibility;
            }
        }

        /// <summary>
        /// Fades the question and answers out while the game is paused (so the question cannot be studied
        /// for free while the clock is stopped), and back in on resume. Runs on unscaled time.
        /// </summary>
        public void SetQuestionHiddenByPause(bool hidden, float duration)
        {
            if (questionAndAnswer == null)
            {
                return;
            }

            if (pauseVisibilityRoutine != null)
            {
                StopCoroutine(pauseVisibilityRoutine);
            }

            pauseVisibilityRoutine = StartCoroutine(PauseVisibilityRoutine(hidden ? 0f : 1f, Mathf.Max(0.01f, duration)));
        }

        private IEnumerator PauseVisibilityRoutine(float target, float duration)
        {
            float from = pauseVisibility;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                pauseVisibility = Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                questionAndAnswer.alpha = baseAlpha * pauseVisibility;
                yield return null;
            }

            pauseVisibility = target;
            questionAndAnswer.alpha = baseAlpha * pauseVisibility;
            pauseVisibilityRoutine = null;
        }

        private void FadeGroup(float target, float duration, bool takesInput)
        {
            if (questionAndAnswer == null)
            {
                return;
            }

            if (fadeRoutine != null)
            {
                StopCoroutine(fadeRoutine);
            }

            // Fading in takes input from the start; fading out stops taking it at once.
            questionAndAnswer.interactable = takesInput;
            questionAndAnswer.blocksRaycasts = takesInput;
            fadeRoutine = StartCoroutine(FadeGroupRoutine(target, duration));
        }

        private IEnumerator FadeGroupRoutine(float target, float duration)
        {
            float from = baseAlpha;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                SetBaseAlpha(Mathf.Lerp(from, target, Mathf.SmoothStep(0f, 1f, elapsed / duration)));
                yield return null;
            }

            SetBaseAlpha(target);
            fadeRoutine = null;
        }

        private void HidePanelContents()
        {
            if (calculator != null)
            {
                calculator.ResetForQuestion();
            }

            if (answerUi != null)
            {
                Destroy(answerUi);
            }

            answerUi = null;
            readAnswer = null;
            if (submitButton != null)
            {
                submitButton.interactable = false;
                submitButton.gameObject.SetActive(false);
            }

            if (submitArea != null)
            {
                submitArea.SetActive(false);
            }

            if (answerFitter != null)
            {
                answerFitter.Clear();
                answerFitter.SetFollowPaused(false);
            }

            questionBox.Hide();
            answerArea.gameObject.SetActive(false);
            SetGroup(0f, false);

            // Nothing in it is shown between questions, so the holder can rest switched off.
            if (questionAndAnswer != null)
            {
                questionAndAnswer.gameObject.SetActive(false);
            }
        }
    }
}
