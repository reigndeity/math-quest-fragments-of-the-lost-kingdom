using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace MathQuest.UI.LevelMap
{
    /// <summary>
    /// Makes a star holder tappable. A tap on any picture inside the holder (the star, its background) reaches it, so
    /// the holder itself needs no button. The LevelInfoPanel adds this to its star holders by itself.
    /// </summary>
    public sealed class LevelStarTap : MonoBehaviour, IPointerClickHandler
    {
        public event Action Tapped;

        public void OnPointerClick(PointerEventData eventData)
        {
            Tapped?.Invoke();
        }
    }
}
