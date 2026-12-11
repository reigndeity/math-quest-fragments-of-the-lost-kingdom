using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.Common
{
    /// <summary>
    /// Put it on a Raw Image showing a seamless pattern: the pattern repeats across the whole image and scrolls forever.
    /// The direction is relative to the image itself, so rotating the image (for example 45 degrees) rotates the scroll
    /// with it, and Scroll Angle turns it further. The texture's Wrap Mode must be Repeat.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RawImage))]
    [AddComponentMenu("Math Quest/UI/Repeating Background")]
    public sealed class RepeatingBackground : MonoBehaviour
    {
        [Tooltip("Which way the pattern moves, in degrees: 0 is right, 90 up, 180 left, 270 down. Measured on the image, so the image's own rotation adds to it.")]
        [SerializeField] private float scrollAngle = 90f;

        [Tooltip("How fast the pattern moves, in UI units per second. 0 stands still.")]
        [SerializeField] private float speed = 40f;

        [Tooltip("How big one copy of the pattern is, in UI units. 0 uses the texture's own size in pixels.")]
        [SerializeField] private Vector2 tileSize = Vector2.zero;

        [Tooltip("On: it keeps moving while the game is paused (Time Scale 0).")]
        [SerializeField] private bool useUnscaledTime = true;

        [Tooltip("On: it also scrolls in the Scene view while not playing, to preview the motion.")]
        [SerializeField] private bool previewInEditor;

        private RawImage image;
        private RectTransform rect;
        private Vector2 offset;

        private void OnEnable()
        {
            image = GetComponent<RawImage>();
            rect = (RectTransform)transform;
            Apply();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            image = GetComponent<RawImage>();
            rect = (RectTransform)transform;
            Apply();

            if (image != null && image.texture != null && image.texture.wrapMode != TextureWrapMode.Repeat)
            {
                Debug.LogWarning($"{name}: set {image.texture.name}'s Wrap Mode to Repeat so the pattern can repeat.", this);
            }
        }
#endif

        private void Update()
        {
            if (!Application.isPlaying && !previewInEditor)
            {
                Apply(); // keep the tiling right while the image is resized in the editor
                return;
            }

            float dt = useUnscaledTime || !Application.isPlaying ? Time.unscaledDeltaTime : Time.deltaTime;
            float radians = scrollAngle * Mathf.Deg2Rad;
            Vector2 tile = TileSize();

            // Moving the picture one way means moving where it is sampled from the other way.
            offset -= new Vector2(Mathf.Cos(radians) / tile.x, Mathf.Sin(radians) / tile.y) * (speed * dt);
            offset.x = Mathf.Repeat(offset.x, 1f); // stays small however long it runs
            offset.y = Mathf.Repeat(offset.y, 1f);

            Apply();
        }

        private void Apply()
        {
            if (image == null || rect == null)
            {
                return;
            }

            Vector2 tile = TileSize();
            Vector2 size = rect.rect.size;
            image.uvRect = new Rect(offset.x, offset.y, size.x / tile.x, size.y / tile.y);
        }

        private Vector2 TileSize()
        {
            Vector2 tile = tileSize;
            Texture texture = image != null ? image.texture : null;
            if (tile.x <= 0f)
            {
                tile.x = texture != null ? texture.width : 100f;
            }

            if (tile.y <= 0f)
            {
                tile.y = texture != null ? texture.height : 100f;
            }

            return new Vector2(Mathf.Max(1f, tile.x), Mathf.Max(1f, tile.y));
        }
    }
}
