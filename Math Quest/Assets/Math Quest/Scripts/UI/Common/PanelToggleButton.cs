using MathQuest.Core;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.Common
{
    /// <summary>
    /// Put on a Button: clicking it shows, hides or toggles the target object.
    /// Used to open and close panels without any menu logic.
    /// </summary>
    [RequireComponent(typeof(Button))]
    public class PanelToggleButton : MonoBehaviour
    {
        public enum PanelAction { Show, Hide, Toggle }

        [SerializeField] private GameObject target;
        [SerializeField] private PanelAction action = PanelAction.Show;

        [Tooltip("On: the loading transition (the circle) plays while the panel changes. If a button has several of these, tick it on all of them so they share one transition.")]
        [SerializeField] private bool useTransition;

        private Button button;

        /// <summary>The object this button shows, hides or toggles.</summary>
        public GameObject Target => target;

        public PanelAction Action => action;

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
            // Switched off by a script (the Character Creation steps do this): the click does nothing.
            if (!enabled || target == null)
            {
                return;
            }

            if (useTransition)
            {
                ScreenTransition.Run(Apply);
            }
            else
            {
                Apply();
            }
        }

        /// <summary>Opens, closes or toggles the target now, without the button (and without a transition).</summary>
        public void ApplyNow() => Apply();

        private void Apply()
        {
            if (target == null)
            {
                return;
            }

            switch (action)
            {
                case PanelAction.Show: target.SetActive(true); break;
                case PanelAction.Hide: target.SetActive(false); break;
                default: target.SetActive(!target.activeSelf); break;
            }
        }
    }
}
