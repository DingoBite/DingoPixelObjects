using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DingoPixelObjects.Editor
{
    [CustomEditor(typeof(PixelPerfectCameraBinder))]
    [CanEditMultipleObjects]
    public class PixelPerfectCameraBinderEditor : UnityEditor.Editor
    {
        private SerializedProperty _pixelCamera;
        private SerializedProperty _bindOnEnable;
        private SerializedProperty _includeInactiveObjects;

        private void OnEnable()
        {
            _pixelCamera = serializedObject.FindProperty("_pixelCamera");
            _bindOnEnable = serializedObject.FindProperty("_bindOnEnable");
            _includeInactiveObjects = serializedObject.FindProperty("_includeInactiveObjects");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawSummary();

            EditorGUI.BeginChangeCheck();
            PixelObjectEditorGUI.DrawSection("Camera Binding");
            PixelObjectEditorGUI.DrawProperty(_pixelCamera, "Pixel Camera", "Camera with PixelPerfectCamera that will be pushed into child pixel objects.");
            PixelObjectEditorGUI.DrawProperty(_bindOnEnable, "Bind On Enable", "Bind child pixel objects automatically when this component is enabled.");
            PixelObjectEditorGUI.DrawProperty(_includeInactiveObjects, "Include Inactive Objects", "Also bind disabled child GameObjects.");
            var changed = EditorGUI.EndChangeCheck();

            serializedObject.ApplyModifiedProperties();

            if (changed)
                MarkTargetsDirty();
        }

        private void DrawSummary()
        {
            var binder = target as PixelPerfectCameraBinder;
            var camera = _pixelCamera.objectReferenceValue as Camera;
            var hasPixelCamera = camera != null && camera.GetComponent<PixelPerfectCamera>() != null;

            PixelObjectEditorGUI.DrawInfoBox("Pixel Camera Binder", () =>
            {
                if (camera == null)
                    EditorGUILayout.HelpBox("No Camera is assigned. Runtime binding is explicit.", MessageType.Warning);
                else if (!hasPixelCamera)
                    EditorGUILayout.HelpBox($"{camera.name} does not have PixelPerfectCamera.", MessageType.Warning);
                else
                    EditorGUILayout.LabelField("Camera", camera.name);

                if (binder != null)
                {
                    var behaviours = binder
                        .GetComponentsInChildren<MonoBehaviour>(_includeInactiveObjects.boolValue)
                        .Count(behaviour => behaviour is IPixelPerfectCameraDepend);

                    EditorGUILayout.LabelField("Bindable Children", behaviours.ToString());
                }
            });
        }

        private void MarkTargetsDirty()
        {
            foreach (var targetObject in targets)
            {
                if (targetObject is PixelPerfectCameraBinder binder)
                    binder.BindChildren();

                EditorUtility.SetDirty(targetObject);
            }
        }
    }
}
