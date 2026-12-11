using MathQuest.Audio;
using MathQuest.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.Menu
{
    /// <summary>
    /// Put on a Button (the About panel's Watch Intro): plays the intro cutscene again, exactly as after naming a
    /// character (the pixel transition in, the Skip button, the fade to black at the end), then the pixel transition
    /// brings the player back where they were, with the panel below closed and the menu music playing again.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class WatchIntroButton : MonoBehaviour
    {
        [Tooltip("The menu's IntroCutscene.")]
        [SerializeField] private IntroCutscene cutscene;

        [Tooltip("Closed while the transition back covers the screen, so the player lands on the main menu (the About "
                 + "panel). Empty: nothing is closed.")]
        [SerializeField] private GameObject closeOnReturn;

        private Button button;
        private bool busy;

        private void Awake()
        {
            button = GetComponent<Button>();
            button.onClick.AddListener(OnClick);
        }

        private void OnDestroy()
        {
            if (button != null)
            {
                button.onClick.RemoveListener(OnClick);
            }
        }

        private void OnClick()
        {
            if (busy || cutscene == null || cutscene.IsPlaying || ScreenTransition.IsRunning)
            {
                return;
            }

            busy = true;
            cutscene.Play(() => ScreenTransition.Run(() =>
            {
                cutscene.Hide();
                if (closeOnReturn != null)
                {
                    closeOnReturn.SetActive(false);
                }

                AudioManager.PlayTitleMusic(); // the cutscene faded the menu music out
                busy = false;
            }));
        }
    }
}
