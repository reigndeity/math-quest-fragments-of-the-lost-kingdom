using System.Collections;
using MathQuest.Bootstrap;
using MathQuest.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI
{
    /// <summary>
    /// On the CharacterCreationPanel. It has two steps that slide into each other:
    ///
    /// 1. Choose your Character: the banner drops in, then the boy and the girl, then Proceed and Return.
    ///    Proceed works once a character is picked and moves on to step 2. Return goes back to the menu.
    /// 2. What is your Name: the boy and the girl slide away, the banner drops lower and the name field comes up.
    ///    Proceed works once a name is typed; it saves the new game and opens the next panel. Return goes back to step 1.
    ///
    /// The panel switches themselves are the Panel Toggle Buttons on Proceed and Return. This script turns
    /// them on only in the step where they belong (Proceed's in step 2, Return's in step 1).
    /// Positions are anchored positions, the numbers shown in the Rect Transform.
    /// </summary>
    public sealed class CharacterCreationView : MonoBehaviour
    {
        [Header("Boy")]
        [SerializeField] private Button boyButton;
        [SerializeField] private GameObject boySelected;

        [Header("Girl")]
        [SerializeField] private Button girlButton;
        [SerializeField] private GameObject girlSelected;

        [Header("Name")]
        [SerializeField] private TMP_InputField nameInput;

        [Header("Proceed and Return")]
        [Tooltip("Step 1: works once a character is picked. Step 2: works once a name is typed too.")]
        [SerializeField] private Button proceedButton;
        [SerializeField] private Button returnButton;

        [Header("Banner")]
        [SerializeField] private RectTransform bannerHolder;
        [SerializeField] private TMP_Text bannerText;
        [SerializeField] private string characterTitle = "Choose your Character";
        [SerializeField] private string nameTitle = "What is your Name?";

        [Header("Positions")]
        [Tooltip("Banner Y in step 1. When the panel opens it drops here from where it sits in the scene.")]
        [SerializeField] private float bannerCharacterY = -270f;
        [Tooltip("Banner Y in step 2.")]
        [SerializeField] private float bannerNameY = -550f;
        [SerializeField] private float boyShownX = 25f;
        [SerializeField] private float girlShownX = -25f;
        [Tooltip("How far the boy and the girl slide in from their sides.")]
        [SerializeField] private float characterSlideDistance = 100f;
        [Tooltip("Y of Proceed and Return once in place.")]
        [SerializeField] private float buttonsShownY = 270f;
        [Tooltip("How far below their place Proceed and Return start.")]
        [SerializeField] private float buttonsSlideDistance = 100f;
        [SerializeField] private float nameShownY = 1000f;
        [SerializeField] private float nameHiddenY = 800f;

        [Header("Banner motion")]
        [Tooltip("How far the banner goes past its target before settling back.")]
        [SerializeField] private float bannerOvershoot = 10f;
        [Tooltip("Between steps, how far the banner first moves the other way before it goes.")]
        [SerializeField] private float bannerAnticipation = 10f;
        [SerializeField] private float bannerAnticipationDuration = 0.12f;
        [SerializeField] private float bannerMoveDuration = 0.4f;
        [SerializeField] private float bannerSettleDuration = 0.15f;

        [Header("Slide and fade")]
        [SerializeField] private float slideDuration = 0.3f;
        [Tooltip("Pause between one group finishing and the next starting.")]
        [SerializeField] private float gapBetweenGroups = 0.05f;

        private bool hasPicked;
        private PlayerCharacter picked = PlayerCharacter.Boy;
        private bool onNameStep;
        private bool busy;

        private RectTransform boyRect, girlRect, proceedRect, returnRect, nameRect;
        private CanvasGroup boyGroup, girlGroup, proceedGroup, returnGroup, nameGroup;
        private PanelToggleButton[] proceedToggles = new PanelToggleButton[0];
        private PanelToggleButton[] returnToggles = new PanelToggleButton[0];
        private Vector2 bannerScenePosition;
        private Coroutine routine;

        public PlayerCharacter Picked => picked;

        /// <summary>The typed name without leading or trailing spaces.</summary>
        public string EnteredName => nameInput != null ? nameInput.text.Trim() : string.Empty;

        private bool CanProceed => hasPicked && (!onNameStep || EnteredName.Length > 0);

        private void Awake()
        {
            Prepare(boyButton, out boyRect, out boyGroup);
            Prepare(girlButton, out girlRect, out girlGroup);
            Prepare(proceedButton, out proceedRect, out proceedGroup);
            Prepare(returnButton, out returnRect, out returnGroup);
            Prepare(nameInput, out nameRect, out nameGroup);

            if (proceedButton != null) proceedToggles = proceedButton.GetComponents<PanelToggleButton>();
            if (returnButton != null) returnToggles = returnButton.GetComponents<PanelToggleButton>();
            if (bannerHolder != null) bannerScenePosition = bannerHolder.anchoredPosition;

            if (boyButton != null) boyButton.onClick.AddListener(PickBoy);
            if (girlButton != null) girlButton.onClick.AddListener(PickGirl);
            if (nameInput != null) nameInput.onValueChanged.AddListener(OnNameChanged);
            if (proceedButton != null) proceedButton.onClick.AddListener(Proceed);
            if (returnButton != null) returnButton.onClick.AddListener(Return);
        }

        private void OnDestroy()
        {
            if (boyButton != null) boyButton.onClick.RemoveListener(PickBoy);
            if (girlButton != null) girlButton.onClick.RemoveListener(PickGirl);
            if (nameInput != null) nameInput.onValueChanged.RemoveListener(OnNameChanged);
            if (proceedButton != null) proceedButton.onClick.RemoveListener(Proceed);
            if (returnButton != null) returnButton.onClick.RemoveListener(Return);
        }

        private void OnEnable()
        {
            ResetToStart();
            routine = StartCoroutine(PlayEntry());
        }

        private void OnDisable()
        {
            routine = null;
            busy = false;
        }

        public void PickBoy() => Pick(PlayerCharacter.Boy);

        public void PickGirl() => Pick(PlayerCharacter.Girl);

        private void Pick(PlayerCharacter character)
        {
            picked = character;
            hasPicked = true;
            PlayerProfile.Character = character;
            Refresh();
        }

        private void OnNameChanged(string _) => Refresh();

        private void Proceed()
        {
            if (busy || !CanProceed) return;

            if (!onNameStep)
            {
                Play(GoToNameStep());
                return;
            }

            // A character and a name are both chosen now, so this is where the game is first saved.
            // Proceed's Panel Toggle Buttons open the next panel on the same click.
            PlayerProfile.Character = picked;
            PlayerProfile.PlayerName = EnteredName;
            SaveSystem.StartNewGame(picked, EnteredName);
        }

        // In step 1 Return's Panel Toggle Buttons go back to the menu on their own.
        private void Return()
        {
            if (busy || !onNameStep) return;
            Play(GoToCharacterStep());
        }

        // ------------------------------------------------------------ steps

        private void ResetToStart()
        {
            if (routine != null) StopCoroutine(routine);
            routine = null;
            onNameStep = false;

            if (bannerHolder != null) bannerHolder.anchoredPosition = bannerScenePosition;
            if (bannerText != null) bannerText.text = characterTitle;

            Place(boyRect, boyGroup, BoyHidden, 0f);
            Place(girlRect, girlGroup, GirlHidden, 0f);
            Place(proceedRect, proceedGroup, Hidden(proceedRect), 0f);
            Place(returnRect, returnGroup, Hidden(returnRect), 0f);
            Place(nameRect, nameGroup, WithY(nameRect, nameHiddenY), 0f);
            if (nameInput != null) nameInput.gameObject.SetActive(false);

            SetToggles(proceedToggles, false);
            SetToggles(returnToggles, true);
            busy = true; // until the entry has played
            Refresh();
        }

        private IEnumerator PlayEntry()
        {
            busy = true;

            // When the panel opens under the loading circle, wait until the circle has gone.
            while (ScreenTransition.IsRunning)
                yield return null;

            yield return MoveBanner(bannerCharacterY, false);
            yield return Gap();
            yield return Both(SlideFade(boyRect, boyGroup, BoyShown, 1f), SlideFade(girlRect, girlGroup, GirlShown, 1f));
            yield return Gap();
            yield return Both(SlideFade(proceedRect, proceedGroup, Shown(proceedRect), 1f),
                              SlideFade(returnRect, returnGroup, Shown(returnRect), 1f));

            busy = false;
            routine = null;
            Refresh();
        }

        private IEnumerator GoToNameStep()
        {
            // On the name step from the click, so Proceed greys out at once until a name is typed.
            onNameStep = true;
            SetToggles(returnToggles, false); // from here on Return goes back to step 1, not to the menu
            Refresh();

            yield return Both(SlideFade(boyRect, boyGroup, BoyHidden, 0f), SlideFade(girlRect, girlGroup, GirlHidden, 0f));
            yield return Gap();

            if (bannerText != null) bannerText.text = nameTitle;
            yield return MoveBanner(bannerNameY, true);
            yield return Gap();

            if (nameInput != null) nameInput.gameObject.SetActive(true);
            yield return SlideFade(nameRect, nameGroup, WithY(nameRect, nameShownY), 1f);

            SetToggles(proceedToggles, true);
        }

        private IEnumerator GoToCharacterStep()
        {
            onNameStep = false;
            SetToggles(proceedToggles, false);
            Refresh();

            yield return SlideFade(nameRect, nameGroup, WithY(nameRect, nameHiddenY), 0f);
            if (nameInput != null) nameInput.gameObject.SetActive(false);
            yield return Gap();

            if (bannerText != null) bannerText.text = characterTitle;
            yield return MoveBanner(bannerCharacterY, true);
            yield return Gap();

            yield return Both(SlideFade(boyRect, boyGroup, BoyShown, 1f), SlideFade(girlRect, girlGroup, GirlShown, 1f));

            SetToggles(returnToggles, true);
        }

        private void Play(IEnumerator steps)
        {
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(Run(steps));
        }

        private IEnumerator Run(IEnumerator steps)
        {
            busy = true;
            Refresh();
            yield return steps;
            busy = false;
            routine = null;
            Refresh();
        }

        // ------------------------------------------------------------ motion

        /// <summary>
        /// Moves the banner to <paramref name="targetY"/>: optionally a small move the other way first, then
        /// past the target by the overshoot, then back to the target.
        /// </summary>
        private IEnumerator MoveBanner(float targetY, bool anticipate)
        {
            if (bannerHolder == null) yield break;

            float startY = bannerHolder.anchoredPosition.y;
            float direction = Mathf.Sign(targetY - startY);
            if (Mathf.Approximately(startY, targetY)) yield break;

            if (anticipate && bannerAnticipation > 0f)
            {
                float backY = startY - direction * bannerAnticipation;
                yield return Tween(bannerAnticipationDuration, t => SetBannerY(Mathf.Lerp(startY, backY, EaseOutSine(t))));
                startY = backY;
            }

            float pastY = targetY + direction * bannerOvershoot;
            float fromY = startY;
            yield return Tween(bannerMoveDuration, t => SetBannerY(Mathf.Lerp(fromY, pastY, EaseOutCubic(t))));
            yield return Tween(bannerSettleDuration, t => SetBannerY(Mathf.Lerp(pastY, targetY, EaseInOutSine(t))));
            SetBannerY(targetY);
        }

        private void SetBannerY(float y) => bannerHolder.anchoredPosition = new Vector2(bannerHolder.anchoredPosition.x, y);

        /// <summary>Slides from where it is to <paramref name="to"/> while fading to <paramref name="alpha"/>.</summary>
        private IEnumerator SlideFade(RectTransform rect, CanvasGroup group, Vector2 to, float alpha)
        {
            if (rect == null) yield break;

            Vector2 from = rect.anchoredPosition;
            float fromAlpha = group != null ? group.alpha : 1f;
            if (group != null) group.blocksRaycasts = false;

            yield return Tween(slideDuration, t =>
            {
                rect.anchoredPosition = Vector2.LerpUnclamped(from, to, EaseOutCubic(t));
                if (group != null) group.alpha = Mathf.Lerp(fromAlpha, alpha, t);
            });

            Place(rect, group, to, alpha);
        }

        private static IEnumerator Tween(float duration, System.Action<float> step)
        {
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                step(time / duration);
                yield return null;
            }

            step(1f);
        }

        // Runs two motions at the same time and waits for both.
        private IEnumerator Both(IEnumerator a, IEnumerator b)
        {
            Coroutine first = StartCoroutine(a);
            yield return b;
            yield return first;
        }

        private object Gap() => gapBetweenGroups > 0f ? new WaitForSecondsRealtime(gapBetweenGroups) : null;

        private static float EaseOutCubic(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
        private static float EaseOutSine(float t) => Mathf.Sin(t * Mathf.PI * 0.5f);
        private static float EaseInOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;

        // ------------------------------------------------------------ positions

        private Vector2 BoyShown => WithX(boyRect, boyShownX);
        private Vector2 GirlShown => WithX(girlRect, girlShownX);
        private Vector2 BoyHidden => WithX(boyRect, boyShownX - characterSlideDistance);
        private Vector2 GirlHidden => WithX(girlRect, girlShownX + characterSlideDistance);
        private Vector2 Shown(RectTransform rect) => WithY(rect, buttonsShownY);
        private Vector2 Hidden(RectTransform rect) => WithY(rect, buttonsShownY - buttonsSlideDistance);

        private static Vector2 WithX(RectTransform rect, float x) =>
            rect != null ? new Vector2(x, rect.anchoredPosition.y) : Vector2.zero;

        private static Vector2 WithY(RectTransform rect, float y) =>
            rect != null ? new Vector2(rect.anchoredPosition.x, y) : Vector2.zero;

        private static void Place(RectTransform rect, CanvasGroup group, Vector2 position, float alpha)
        {
            if (rect != null) rect.anchoredPosition = position;
            if (group == null) return;
            group.alpha = alpha;
            group.blocksRaycasts = alpha > 0f; // nothing faded out can be clicked
        }

        // ------------------------------------------------------------ helpers

        private static void Prepare(Component component, out RectTransform rect, out CanvasGroup group)
        {
            rect = null;
            group = null;
            if (component == null) return;

            rect = component.transform as RectTransform;
            if (!component.TryGetComponent(out group))
                group = component.gameObject.AddComponent<CanvasGroup>(); // Proceed and Return need one to fade
        }

        private static void SetToggles(PanelToggleButton[] toggles, bool on)
        {
            foreach (PanelToggleButton toggle in toggles)
                if (toggle != null) toggle.enabled = on;
        }

        private void Refresh()
        {
            if (boySelected != null) boySelected.SetActive(hasPicked && picked == PlayerCharacter.Boy);
            if (girlSelected != null) girlSelected.SetActive(hasPicked && picked == PlayerCharacter.Girl);
            if (proceedButton != null) proceedButton.interactable = CanProceed;

            // Nothing can be pressed while the panel is moving.
            bool still = !busy;
            if (proceedGroup != null) proceedGroup.blocksRaycasts = still && proceedGroup.alpha > 0f;
            if (returnGroup != null) returnGroup.blocksRaycasts = still && returnGroup.alpha > 0f;
        }
    }
}
