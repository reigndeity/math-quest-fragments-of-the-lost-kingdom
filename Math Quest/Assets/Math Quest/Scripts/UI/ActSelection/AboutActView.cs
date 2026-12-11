using MathQuest.Data;
using TMPro;
using UnityEngine;

namespace MathQuest.UI.ActSelection
{
    /// <summary>
    /// On the AboutActPanel. Fills the panel from the shown act's ActResource (the act selection decides which act is
    /// shown): the area's name on the ribbon, the act's story at the top, and below it what the act teaches, one card
    /// per lesson. All the text is written on the ActResource, so a new act only needs its asset filled in.
    /// </summary>
    public sealed class AboutActView : MonoBehaviour
    {
        [Tooltip("Tells which act is shown. The panel follows it.")]
        [SerializeField] private ActSelectionView selection;

        [Header("Texts")]
        [Tooltip("The ribbon's text: the area's name.")]
        [SerializeField] private TMP_Text title;
        [Tooltip("The act's story, at the top.")]
        [SerializeField] private TMP_Text storyText;

        [Header("Lessons")]
        [Tooltip("The container the lesson cards are spawned in (it lays them out).")]
        [SerializeField] private RectTransform lessonList;
        [Tooltip("A card to copy for every lesson: something called Number and something called Text, anywhere inside it. It is switched off while the panel runs.")]
        [SerializeField] private GameObject lessonCard;

        [Header("Wording")]
        [Tooltip("Shown when the act has no story yet.")]
        [SerializeField, TextArea(1, 3)] private string emptyText = "Nothing is known about this place yet.";

        private void OnEnable()
        {
            if (selection != null)
            {
                selection.ActChanged += OnActChanged;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (selection != null)
            {
                selection.ActChanged -= OnActChanged;
            }
        }

        private void OnActChanged(ActId act)
        {
            Refresh();
        }

        private void Refresh()
        {
            ActResource act = selection != null ? selection.CurrentActResource : null;

            if (title != null)
            {
                title.text = act != null && !string.IsNullOrWhiteSpace(act.areaName) ? act.areaName : string.Empty;
            }

            if (storyText != null)
            {
                storyText.text = act != null && !string.IsNullOrWhiteSpace(act.story) ? act.story : emptyText;
            }

            ShowLessons(act);
        }

        private void ShowLessons(ActResource act)
        {
            if (lessonList == null || lessonCard == null)
            {
                return;
            }

            // Throw away the cards of the act shown before (the template stays).
            for (int i = lessonList.childCount - 1; i >= 0; i--)
            {
                GameObject child = lessonList.GetChild(i).gameObject;
                if (child != lessonCard)
                {
                    Destroy(child);
                }
            }

            lessonCard.SetActive(false);

            if (act == null || act.lessons == null)
            {
                return;
            }

            int number = 0;
            foreach (string lesson in act.lessons)
            {
                if (string.IsNullOrWhiteSpace(lesson))
                {
                    continue;
                }

                number++;
                GameObject card = Instantiate(lessonCard, lessonList, false);
                card.name = "Lesson " + number;
                card.SetActive(true);

                SetText(card.transform, "Number", number.ToString());
                SetText(card.transform, "Text", lesson);
            }
        }

        // The card's pieces can sit anywhere inside it (for example the number inside a badge), so look through all of it.
        private static void SetText(Transform card, string childName, string value)
        {
            Transform child = FindDeep(card, childName);
            if (child != null && child.TryGetComponent(out TMP_Text text))
            {
                text.text = value;
            }
        }

        private static Transform FindDeep(Transform parent, string childName)
        {
            foreach (Transform child in parent)
            {
                if (child.name == childName)
                {
                    return child;
                }

                Transform found = FindDeep(child, childName);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
