using UnityEditor;
using UnityEngine;

namespace DingoPixelObjects.Editor
{
    internal static class PixelObjectEditorGUI
    {
        public static void DrawSection(string label)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField(label, EditorStyles.boldLabel);
        }

        public static void DrawProperty(SerializedProperty property, string label, string tooltip)
        {
            EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip));
        }

        public static void DrawInfoBox(string title, System.Action drawBody)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
                drawBody?.Invoke();
            }
        }

        public static bool DrawPresetButton(SerializedProperty property, int enumValue, string label, string tooltip)
        {
            var selected = !property.hasMultipleDifferentValues && property.enumValueIndex == enumValue;
            var previousColor = GUI.backgroundColor;

            if (selected)
                GUI.backgroundColor = new Color(0.65f, 0.85f, 1f);

            var clicked = GUILayout.Button(new GUIContent(label, tooltip), EditorStyles.miniButton, GUILayout.Height(24f));
            GUI.backgroundColor = previousColor;

            if (!clicked)
                return false;

            property.enumValueIndex = enumValue;
            return true;
        }
    }
}
