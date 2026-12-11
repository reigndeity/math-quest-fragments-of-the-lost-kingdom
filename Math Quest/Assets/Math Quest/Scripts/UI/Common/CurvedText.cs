using TMPro;
using UnityEngine;

namespace MathQuest.UI.Common
{
    /// <summary>Put it next to a TextMeshPro text: the letters are laid along an arc instead of a straight line.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(TMP_Text))]
    [AddComponentMenu("Math Quest/UI/Curved Text")]
    public sealed class CurvedText : MonoBehaviour
    {
        [Tooltip("How much of a circle the text covers, in degrees. 0 is straight, 180 is a half circle.")]
        [SerializeField, Range(0f, 360f)] private float arcDegrees = 180f;

        [Tooltip("On: the text bends down at the ends, like a rainbow.")]
        [SerializeField] private bool curveUp = true;

        private TMP_Text text;
        private bool settingsChanged;

        private void OnEnable()
        {
            text = GetComponent<TMP_Text>();
            TMPro_EventManager.TEXT_CHANGED_EVENT.Add(OnTextRebuilt);
            settingsChanged = true; // bend it on the next frame, once the text is ready
        }

        private void OnDisable()
        {
            TMPro_EventManager.TEXT_CHANGED_EVENT.Remove(OnTextRebuilt);

            if (text != null && text.isActiveAndEnabled)
            {
                text.ForceMeshUpdate();
            }
        }

#if UNITY_EDITOR
        private void OnValidate() => settingsChanged = true;
#endif

        private void LateUpdate()
        {
            if (!settingsChanged || text == null)
            {
                return;
            }

            settingsChanged = false;
            text.ForceMeshUpdate(); // rebuilds straight, and the rebuild event bends it
        }

        private void OnTextRebuilt(Object rebuilt)
        {
            if (rebuilt == text)
            {
                Bend();
            }
        }

        private void Bend()
        {
            TMP_TextInfo info = text.textInfo;
            if (info == null || info.characterCount == 0)
            {
                return;
            }

            float arc = arcDegrees * Mathf.Deg2Rad;
            float width = text.textBounds.size.x;
            if (arc < 0.0001f || width <= 0f)
            {
                return;
            }

            float centerX = text.textBounds.center.x;
            float radius = width / arc; // the text keeps its length along the curve
            float side = curveUp ? 1f : -1f;

            for (int i = 0; i < info.characterCount; i++)
            {
                TMP_CharacterInfo character = info.characterInfo[i];
                if (!character.isVisible)
                {
                    continue;
                }

                Vector3[] vertices = info.meshInfo[character.materialReferenceIndex].vertices;
                int v = character.vertexIndex;

                var pivot = new Vector3((vertices[v].x + vertices[v + 2].x) * 0.5f, character.baseLine, 0f);
                float angle = (pivot.x - centerX) / width * arc;

                var placed = new Vector3(
                    centerX + Mathf.Sin(angle) * radius,
                    pivot.y + side * (Mathf.Cos(angle) - 1f) * radius,
                    0f);
                Quaternion turn = Quaternion.Euler(0f, 0f, -side * angle * Mathf.Rad2Deg);

                for (int j = 0; j < 4; j++)
                {
                    vertices[v + j] = placed + turn * (vertices[v + j] - pivot);
                }
            }

            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }
    }
}
