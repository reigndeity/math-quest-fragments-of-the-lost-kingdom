using System;
using UnityEngine;

namespace MathQuest.Battle.Characters
{
    /// <summary>Receives animation events from the Animator it sits next to (PlayerModel or EnemyModel).</summary>
    [DisallowMultipleComponent]
    public sealed class CharacterAnimationEvents : MonoBehaviour
    {
        /// <summary>Raised by the PlaySkill animation event.</summary>
        public event Action SkillRequested;

        private Canvas canvas;
        private int defaultSortingOrder;
        private bool sortingChanged;

        private void Awake()
        {
            canvas = GetComponent<Canvas>();
            if (canvas != null)
            {
                defaultSortingOrder = canvas.sortingOrder;
            }
        }

        /// <summary>Animation event with no parameter.</summary>
        public void PlaySkill()
        {
            SkillRequested?.Invoke();
        }

        /// <summary>Animation event with a whole number (Int).</summary>
        public void SetSortingOrder(int order)
        {
            if (canvas == null)
            {
                Debug.LogWarning($"{name} has no Canvas, so SetSortingOrder does nothing. Add one with Override Sorting on.", this);
                return;
            }

            canvas.sortingOrder = order;
            sortingChanged = true;
        }

        /// <summary>Animation event with no parameter.</summary>
        public void ResetSortingOrder()
        {
            if (canvas != null && sortingChanged)
            {
                canvas.sortingOrder = defaultSortingOrder;
                sortingChanged = false;
            }
        }
    }
}
