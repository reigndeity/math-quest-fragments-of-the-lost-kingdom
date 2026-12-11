using UnityEngine;

namespace MathQuest.Battle.Vfx
{
    /// <summary>
    /// Keeps attack effects the same size next to the characters on every screen shape.
    ///
    /// The characters and backgrounds are on BattleCanvas (Screen Space - Camera), which always fills the camera's view;
    /// the attack effects are in the world, sized by this camera. With the canvas in Expand mode, a taller-than-designed
    /// screen (a tall phone) gives the canvas extra UI units of height, so the characters would shrink while the effects
    /// stayed the same. This grows the camera's view by the same amount, so one UI unit is always the same size in the
    /// world as on the design screen (the Pixel 5). On the design screen and on wider screens (tablets) nothing changes.
    ///
    /// Put this on the battle's camera. It only runs in play mode, so the camera's saved size stays the design size.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BattleCameraFit : MonoBehaviour
    {
        [Tooltip("The BattleCanvas: the canvas the characters are on.")]
        [SerializeField] private RectTransform battleCanvas;
        [Tooltip("The canvas height, in UI units, the battle was designed for (the Canvas Scaler's reference height).")]
        [SerializeField, Min(1f)] private float designHeight = 2119.6313f;
        [Tooltip("The camera's Orthographic Size on the design screen.")]
        [SerializeField, Min(0.01f)] private float designSize = 5f;

        private Camera cam;

        private void OnEnable()
        {
            cam = GetComponent<Camera>();
            Fit();
        }

        private void LateUpdate() => Fit();

        private void Fit()
        {
            if (cam == null || battleCanvas == null)
            {
                return;
            }

            float height = battleCanvas.rect.height;
            if (height <= 0f)
            {
                return;
            }

            // Never smaller than designed: a screen that is wider than designed already shows the full design height.
            float size = designSize * Mathf.Max(1f, height / designHeight);
            if (!Mathf.Approximately(cam.orthographicSize, size))
            {
                cam.orthographicSize = size;
            }
        }
    }
}
