using UnityEngine;

namespace MathQuest.Battle.Answers
{
    /// <summary>
    /// What a tile or slot view needs from whatever owns it, so the same views work for the original builder input and
    /// the new ExpressionBuilderPanel.
    /// </summary>
    public interface IExpressionDragHost
    {
        bool BeginTileDrag(string tileId, Vector2 screenPoint, Camera eventCamera);

        bool BeginSlotDrag(int slotIndex, Vector2 screenPoint, Camera eventCamera);

        void UpdateDrag(Vector2 screenPoint, Camera eventCamera);

        void EndDrag(Vector2 screenPoint, Camera eventCamera);
    }
}
