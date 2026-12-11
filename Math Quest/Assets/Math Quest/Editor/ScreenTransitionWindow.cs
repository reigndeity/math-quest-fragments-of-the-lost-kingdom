using System.Collections.Generic;
using MathQuest.Battle.Answers;
using MathQuest.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MathQuest.Editor
{
    /// <summary>
    /// Math Quest > Screen Transition. One place to choose the game's loading transition and its colors and timing, to
    /// play it, and to switch it on or off for every place that can use it in the open scenes.
    /// </summary>
    public sealed class ScreenTransitionWindow : EditorWindow
    {
        private const string PrefabPath = "Assets/Math Quest/Resources/ScreenTransition.prefab";

        private GameObject prefab;
        private ScreenTransition transition;
        private Vector2 scroll;
        private bool showPlaces = true;
        private string filter = string.Empty;
        private readonly Dictionary<string, bool> foldouts = new();

        [MenuItem("Math Quest/Screen Transition")]
        public static void Open()
        {
            ScreenTransitionWindow window = GetWindow<ScreenTransitionWindow>("Screen Transition");
            window.minSize = new Vector2(380f, 420f);
        }

        private void OnEnable() => Load();

        private void Load()
        {
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            transition = prefab != null ? prefab.GetComponent<ScreenTransition>() : null;
        }

        private void OnGUI()
        {
            if (transition == null)
            {
                Load();
                EditorGUILayout.HelpBox("The transition prefab was not found at " + PrefabPath + ".", MessageType.Warning);
                return;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);

            DrawStyle();
            EditorGUILayout.Space(8);
            DrawPreview();
            EditorGUILayout.Space(8);
            DrawPlaces();

            EditorGUILayout.EndScrollView();
        }

        // ------------------------------------------------------------------ style
        private void DrawStyle()
        {
            EditorGUILayout.LabelField("Look", EditorStyles.boldLabel);

            var serialized = new SerializedObject(transition);
            serialized.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(serialized.FindProperty("defaultStyle"),
                new GUIContent("Default style", "Used by every transition that does not ask for another look."));
            if (EditorGUI.EndChangeCheck())
            {
                serialized.ApplyModifiedProperties();
                EditorUtility.SetDirty(transition);
                AssetDatabase.SaveAssets();
            }

            EditorGUILayout.HelpBox(
                "Colors, the number of squares and the timing are on a Screen Wipe component. Add one to the transition prefab to change them. " +
                "The Transition Showcase scene lets you try every style.", MessageType.None);
        }

        // --------------------------------------------------------------- preview
        private void DrawPreview()
        {
            EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                if (GUILayout.Button("Play transition", GUILayout.Height(26f)))
                {
                    ScreenTransition.Run(() => { });
                }
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("The preview plays in Play mode (the Game view).", MessageType.None);
            }
        }

        // ----------------------------------------------------------------- places
        private void DrawPlaces()
        {
            showPlaces = EditorGUILayout.Foldout(showPlaces, "Where it plays (open scenes)", true, EditorStyles.foldoutHeader);
            if (!showPlaces)
            {
                return;
            }

            EditorGUILayout.HelpBox(
                "Every button, panel or script in the open scenes that has a Use Transition tickbox. Tick the ones that should play the circle.",
                MessageType.None);
            filter = EditorGUILayout.TextField("Search", filter);

            // Group the places by the kind of component they are.
            var groups = new SortedDictionary<string, List<SerializedObject>>();
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour == null || behaviour.gameObject.scene.rootCount == 0 || EditorUtility.IsPersistent(behaviour))
                {
                    continue;
                }

                var so = new SerializedObject(behaviour);
                if (so.FindProperty("useTransition") == null)
                {
                    continue;
                }

                string path = PathOf(behaviour.transform);
                if (!string.IsNullOrEmpty(filter) && path.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0
                    && behaviour.GetType().Name.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                string key = behaviour.GetType().Name;
                if (!groups.TryGetValue(key, out List<SerializedObject> list))
                {
                    groups[key] = list = new List<SerializedObject>();
                }

                list.Add(so);
            }

            if (groups.Count == 0)
            {
                EditorGUILayout.LabelField("Nothing found. Open the Menu or Battle scene.");
                return;
            }

            foreach (KeyValuePair<string, List<SerializedObject>> group in groups)
            {
                int on = 0;
                foreach (SerializedObject so in group.Value)
                {
                    if (so.FindProperty("useTransition").boolValue)
                    {
                        on++;
                    }
                }

                foldouts.TryGetValue(group.Key, out bool open);
                using (new EditorGUILayout.HorizontalScope())
                {
                    open = EditorGUILayout.Foldout(open, group.Key + "  (" + on + " of " + group.Value.Count + " on)", true);
                    if (GUILayout.Button("All on", GUILayout.Width(60f)))
                    {
                        SetAll(group.Value, true);
                    }

                    if (GUILayout.Button("All off", GUILayout.Width(60f)))
                    {
                        SetAll(group.Value, false);
                    }
                }
                foldouts[group.Key] = open;

                if (!open)
                {
                    continue;
                }

                EditorGUI.indentLevel++;
                foreach (SerializedObject so in group.Value)
                {
                    so.Update();
                    SerializedProperty flag = so.FindProperty("useTransition");
                    var component = (MonoBehaviour)so.targetObject;

                    EditorGUI.BeginChangeCheck();
                    bool value = EditorGUILayout.ToggleLeft(PathOf(component.transform) + DescribeAction(so), flag.boolValue);
                    if (EditorGUI.EndChangeCheck())
                    {
                        flag.boolValue = value;
                        so.ApplyModifiedProperties();
                        EditorSceneManager.MarkSceneDirty(component.gameObject.scene);
                    }
                }
                EditorGUI.indentLevel--;
            }
        }

        // Panel Toggle Buttons: say whether the button shows or hides which panel.
        private static string DescribeAction(SerializedObject so)
        {
            SerializedProperty target = so.FindProperty("target");
            SerializedProperty action = so.FindProperty("action");
            if (target == null || action == null || target.objectReferenceValue == null)
            {
                return string.Empty;
            }

            return "   [" + action.enumDisplayNames[action.enumValueIndex] + " " + target.objectReferenceValue.name + "]";
        }

        private static void SetAll(List<SerializedObject> list, bool value)
        {
            foreach (SerializedObject so in list)
            {
                so.Update();
                so.FindProperty("useTransition").boolValue = value;
                so.ApplyModifiedProperties();
                EditorSceneManager.MarkSceneDirty(((MonoBehaviour)so.targetObject).gameObject.scene);
            }
        }

        private static string PathOf(Transform t)
        {
            string path = t.name;
            int depth = 0;
            while (t.parent != null && depth++ < 3)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }

        private static void Save(params Object[] changed)
        {
            foreach (Object obj in changed)
            {
                EditorUtility.SetDirty(obj);
            }

            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>Adds a button to the transition prefab's Inspector that opens the window.</summary>
    [CustomEditor(typeof(ScreenTransition))]
    public sealed class ScreenTransitionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            if (GUILayout.Button("Open the Screen Transition window", GUILayout.Height(28f)))
            {
                ScreenTransitionWindow.Open();
            }

            EditorGUILayout.Space(4);
            DrawDefaultInspector();
        }
    }
}
