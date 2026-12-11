using UnityEngine;

namespace MathQuest.Battle.Characters
{
    /// <summary>
    /// Put on PlayerModel and EnemyModel, next to the Animator. Lets an attack animation move the character toward
    /// the other one without knowing how far away it is, so changing the battle area's size never breaks an attack.
    ///
    /// In the attack clip, key Toward Opponent X and Y instead of Anchored Position:
    ///   0 = at home, 1 = arrived next to the opponent (Stop Distance away from it).
    /// For example 0, 1, 1, 0 on both is a dash in, a hold and a dash back.
    ///
    /// The clip can still key Anchored Position for moves of its own (a hop, a jump off the top of the screen);
    /// the dash is added on top of it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AttackLunge : MonoBehaviour
    {
        [Tooltip("The other side's holder: EnemyModel on PlayerModel, PlayerModel on EnemyModel.")]
        [SerializeField] private RectTransform opponent;

        [Tooltip("How far from the opponent the dash stops at Toward Opponent = 1, in UI units. 0 lands right on top of it.")]
        [SerializeField, Min(0f)] private float stopDistance = 150f;

        [Tooltip("Keyed by the attack animations: how far across the dash is sideways. 0 = home, 1 = next to the opponent. Leave at 0 here.")]
        public float towardOpponentX;

        [Tooltip("Keyed by the attack animations: how far across the dash is up or down. 0 = home, 1 = next to the opponent. "
                 + "Usually keyed the same as X; keyed apart it can, for example, move sideways while off screen and drop down later.")]
        public float towardOpponentY;

        private RectTransform rect;
        private Vector2 appliedOffset;
        private Vector2 lastWritten;

        private void Awake()
        {
            rect = (RectTransform)transform;
        }

        private void OnDisable()
        {
            // Never leave the character stranded mid-dash.
            if (rect != null && appliedOffset != Vector2.zero)
            {
                rect.anchoredPosition -= appliedOffset;
                appliedOffset = Vector2.zero;
            }
        }

        // After the Animator has written this frame's pose.
        private void LateUpdate()
        {
            if (opponent == null)
            {
                return;
            }

            // Where the character is without the dash. Checked per axis, because a clip may key only X or only Y:
            // an axis the Animator wrote this frame is already clean; any other still holds last frame's dash.
            Vector2 current = rect.anchoredPosition;
            Vector2 home = new(
                Mathf.Approximately(current.x, lastWritten.x) ? current.x - appliedOffset.x : current.x,
                Mathf.Approximately(current.y, lastWritten.y) ? current.y - appliedOffset.y : current.y);

            Vector2 offset = Vector2.zero;
            if ((towardOpponentX != 0f || towardOpponentY != 0f) && rect.parent != null)
            {
                // The gap to the opponent in this holder's parent space, the same units as Anchored Position.
                Vector3 homeLocal = rect.localPosition - (Vector3)(current - home);
                Vector2 gap = rect.parent.InverseTransformPoint(opponent.position) - homeLocal;
                float length = gap.magnitude;
                if (length > 0.001f)
                {
                    Vector2 full = gap / length * Mathf.Max(0f, length - stopDistance);
                    offset = new Vector2(full.x * towardOpponentX, full.y * towardOpponentY);
                }
            }

            appliedOffset = offset;
            lastWritten = home + offset;
            rect.anchoredPosition = lastWritten;
        }
    }
}
