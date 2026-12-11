using MathQuest.Data;
using UnityEditor;

namespace MathQuest.Editor
{
    /// <summary>
    /// The inspector of a character. Draws the usual fields, but only the ones the character's role uses:
    /// the player has no defeat dissolve or asker picture (only enemies are dissolved and ask questions),
    /// and an enemy has no girl prefab or max hearts (each level sets its enemy's hearts).
    /// Selecting characters of both roles at once shows everything.
    /// </summary>
    [CanEditMultipleObjects]
    [CustomEditor(typeof(CharacterResource))]
    public sealed class CharacterResourceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            SerializedProperty role = serializedObject.FindProperty("role");
            bool mixed = role.hasMultipleDifferentValues;
            bool showPlayerFields = mixed || role.enumValueIndex == (int)CharacterRole.Player;
            bool showEnemyFields = mixed || role.enumValueIndex == (int)CharacterRole.Enemy;

            SerializedProperty property = serializedObject.GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (property.propertyPath == "m_Script")
                {
                    using (new EditorGUI.DisabledScope(true))
                    {
                        EditorGUILayout.PropertyField(property);
                    }

                    continue;
                }

                switch (property.propertyPath)
                {
                    case "girlPrefab" when !showPlayerFields:
                    case "maxHearts" when !showPlayerFields:
                    case "defeatDissolve" when !showEnemyFields:
                    case "askerSprite" when !showEnemyFields:
                        continue;
                }

                EditorGUILayout.PropertyField(property, true);

                if (property.propertyPath == "displayName" && !showPlayerFields)
                {
                    EditorGUILayout.HelpBox("An enemy's hearts are set per level: Enemy Hearts in the Level Resource.", MessageType.None);
                }
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
}
