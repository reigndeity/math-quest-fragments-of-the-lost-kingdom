using MathQuest.Data;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI
{
    /// <summary>
    /// On the CharacterCreationPanel. The player picks the boy or the girl and types a name on the same panel.
    /// The picked character shows its Selected marker. Proceed only works once a character is picked and a
    /// name (something other than spaces) is typed. Pressing it remembers both and starts the new save.
    /// Which panel opens next is set up with Panel Toggle Buttons on the Proceed button.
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

        [Header("Proceed")]
        [Tooltip("Can only be pressed once a character is picked and a name is typed.")]
        [SerializeField] private Button proceedButton;

        private bool hasPicked;
        private PlayerCharacter picked = PlayerCharacter.Boy;

        public PlayerCharacter Picked => picked;

        /// <summary>The typed name without leading or trailing spaces.</summary>
        public string EnteredName => nameInput != null ? nameInput.text.Trim() : string.Empty;

        private bool CanProceed => hasPicked && EnteredName.Length > 0;

        private void Awake()
        {
            if (boyButton != null) boyButton.onClick.AddListener(PickBoy);
            if (girlButton != null) girlButton.onClick.AddListener(PickGirl);
            if (nameInput != null) nameInput.onValueChanged.AddListener(OnNameChanged);
            if (proceedButton != null) proceedButton.onClick.AddListener(Proceed);
        }

        private void OnDestroy()
        {
            if (boyButton != null) boyButton.onClick.RemoveListener(PickBoy);
            if (girlButton != null) girlButton.onClick.RemoveListener(PickGirl);
            if (nameInput != null) nameInput.onValueChanged.RemoveListener(OnNameChanged);
            if (proceedButton != null) proceedButton.onClick.RemoveListener(Proceed);
        }

        private void OnEnable() => Refresh();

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
            if (!CanProceed) return;

            // A character and a name are both chosen now, so this is where the game is first saved.
            PlayerProfile.Character = picked;
            PlayerProfile.PlayerName = EnteredName;
            SaveSystem.StartNewGame(picked, EnteredName);
        }

        private void Refresh()
        {
            if (boySelected != null) boySelected.SetActive(hasPicked && picked == PlayerCharacter.Boy);
            if (girlSelected != null) girlSelected.SetActive(hasPicked && picked == PlayerCharacter.Girl);
            if (proceedButton != null) proceedButton.interactable = CanProceed;
        }
    }
}
