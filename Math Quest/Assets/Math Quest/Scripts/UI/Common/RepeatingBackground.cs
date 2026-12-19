using UnityEngine;
using UnityEngine.UI;

namespace MathQuest.UI.Common
{
    /// <summary>
    /// Put it on a Raw Image showing a seamless pattern: the pattern repeats across the whole image, can be tilted, and
    /// scrolls forever. The tilt is drawn inside the image, so the image itself stays straight and can fill the screen
    /// exactly (a rotated image would have to be oversized to cover the corners).
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(RawImage))]
    [AddComponentMenu("Math Quest/UI/Repeating Background")]
    public sealed class RepeatingBackground : MonoBehaviour, IMeshModifier
    {
        [Tooltip("Tilts the pattern inside the image, in degrees (counter-clockwise).")]
        [SerializeField] private float patternAngle;

        [Tooltip("Which way the pattern moves along its own tilt, in degrees: 0 is right, 90 up, 180 left, 270 down.")]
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

        private void OnDisable()
        {
            if (image != null)
            {
                image.SetVerticesDirty(); // back to the plain picture
            }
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

        // The texture coordinates are worked out per corner in ModifyMesh; this asks the image to rebuild them.
        private void Apply()
        {
            if (image != null)
            {
                image.SetVerticesDirty();
            }
        }

        public void ModifyMesh(VertexHelper vertices)
        {
            if (!isActiveAndEnabled || rect == null)
            {
                return;
            }

            Vector2 tile = TileSize();
            Vector2 centre = rect.rect.center;
            float radians = -patternAngle * Mathf.Deg2Rad; // a point on screen, seen from the tilted pattern
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);

            UIVertex vertex = default;
            for (int i = 0; i < vertices.currentVertCount; i++)
            {
                vertices.PopulateUIVertex(ref vertex, i);
                Vector2 p = (Vector2)vertex.position - centre;
                Vector2 turned = new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos);

                // The middle of the image shows the middle of a copy of the pattern, shifted by the scroll.
                vertex.uv0 = new Vector4(offset.x + 0.5f + turned.x / tile.x, offset.y + 0.5f + turned.y / tile.y, 0f, 0f);
                vertices.SetUIVertex(vertex, i);
            }
        }

        public void ModifyMesh(Mesh mesh)
        {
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
