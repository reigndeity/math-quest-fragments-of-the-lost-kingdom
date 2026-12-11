using MathQuest.Audio;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.Common
{
    /// <summary>
    /// Put on a Button: clicking it sets a bool on an Animator, for panels whose opening and closing live in an
    /// Animator (for example the About Act panel: AboutOpen on the ActSelectionPanel's Animator).
    /// </summary>
    [RequireComponent(typeof(Button))]
    public sealed class AnimatorBoolButton : MonoBehaviour
    {
        [Tooltip("Optional. Empty: the nearest Animator above this button (so a button inside a prefab finds the scene's one).")]
        [SerializeField] private Animator animator;
        [SerializeField] private string parameter = "AboutOpen";
        [SerializeField] private bool value = true;

        private Button button;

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
            if (animator == null)
            {
                animator = GetComponentInParent<Animator>();
            }

            if (animator != null)
            {
                if (animator.GetBool(parameter) != value)
                {
                    AudioManager.Play(value ? Sfx.SlideIn : Sfx.SlideOut); // opening slides in, closing slides out
                }

                animator.SetBool(parameter, value);
            }
            else
            {
                Debug.LogWarning($"{name} found no Animator to set {parameter} on.", this);
            }
        }
    }
}
