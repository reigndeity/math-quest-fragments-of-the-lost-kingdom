using UnityEngine;

namespace MathQuest.Battle.Vfx
{
    /// <summary>Keeps attack effects the same size next to the characters on every screen shape.</summary>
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
