using System;
using TexDrawLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.Battle.Answers
{
    /// <summary>One answer button on the OptionChoice prefab.</summary>
    [DisallowMultipleComponent]
    public sealed class OptionChoiceView : MonoBehaviour
    {
        [SerializeField] private Button button;
        [SerializeField] private TMP_Text label;
        [Tooltip("Used for options written with $...$ (fractions, exponents).")]
        [SerializeField] private TEXDraw mathLabel;
        [Tooltip("Size of the math text when the math label is created automatically.")]
        [SerializeField, Min(1f)] private float mathSize = 50f;
        [Tooltip("Material for the automatically created math label.")]
        [SerializeField] private Material mathMaterial;
        [Tooltip("Shown while this option is the selected one.")]
        [SerializeField] private GameObject selectedMarker;

        private CanvasGroup group;
        private Animator animator;

        private void Awake()
        {
            group = GetComponent<CanvasGroup>();
            animator = GetComponent<Animator>();

            if (selectedMarker == null)
            {
                Transform found = transform.Find("Selected");
                if (found != null)
                {
                    selectedMarker = found.gameObject;
                }
            }

            if (selectedMarker != null)
            {
                // The marker is only a picture. If it caught clicks, it would sit on top of this option and keep it
                // from being tapped.
                foreach (Graphic graphic in selectedMarker.GetComponentsInChildren<Graphic>(true))
                {
                    graphic.raycastTarget = false;
                }

                selectedMarker.SetActive(false);
            }
        }

        public void Bind(string text, Action clicked)
        {
            bool isMath = !string.IsNullOrEmpty(text) && text.Contains("$");
            if (isMath)
            {
                EnsureMathLabel();
            }

            if (isMath && mathLabel != null)
            {
                mathLabel.text = text;
                mathLabel.gameObject.SetActive(true);
                label.gameObject.SetActive(false);
            }
            else
            {
                label.text = text;
                label.gameObject.SetActive(true);
                if (mathLabel != null)
                {
                    mathLabel.gameObject.SetActive(false);
                }
            }

            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => clicked?.Invoke());
        }

        private void EnsureMathLabel()
        {
            if (mathLabel != null)
            {
                return;
            }

            RectTransform source = label.rectTransform;
            GameObject created = new("MathLabel", typeof(RectTransform));
            RectTransform rect = (RectTransform)created.transform;
            rect.SetParent(source.parent, false);
            rect.SetSiblingIndex(source.GetSiblingIndex() + 1);
            rect.anchorMin = source.anchorMin;
            rect.anchorMax = source.anchorMax;
            rect.pivot = source.pivot;
            rect.anchoredPosition = source.anchoredPosition;
            rect.sizeDelta = source.sizeDelta;

            mathLabel = created.AddComponent<TEXDraw>();
            mathLabel.alignment = new Vector2(0.5f, 0.5f);
            mathLabel.size = mathSize;
            mathLabel.overflow = TexDrawLib.Core.Overflow.DownScale;
            mathLabel.color = label.color;
            if (mathMaterial != null)
            {
                mathLabel.material = mathMaterial;
            }

            mathLabel.raycastTarget = false;
        }

        /// <summary>
        /// Hides the option without taking it out of the layout: scale 0 (what its pop animation starts from), animator
        /// off, not clickable.
        /// </summary>
        public void Conceal()
        {
            if (animator != null)
            {
                animator.enabled = false;
            }

            transform.localScale = Vector3.zero;

            if (group != null)
            {
                group.interactable = false;
                group.blocksRaycasts = false;
            }
        }

        /// <summary>Makes the option clickable and plays its animation (or just shows it if it has none).</summary>
        public void Reveal()
        {
            if (group != null)
            {
                group.interactable = true;
                group.blocksRaycasts = true;
            }

            if (animator != null)
            {
                animator.enabled = true;
            }
            else
            {
                transform.localScale = Vector3.one;
            }
        }

        public void SetSelected(bool selected)
        {
            if (selectedMarker != null)
            {
                selectedMarker.SetActive(selected);
            }
        }

        public void SetInteractable(bool interactable)
        {
            button.interactable = interactable;
        }
    }
}
