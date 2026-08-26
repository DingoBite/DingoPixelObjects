using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DingoPixelObjects.Editor
{
    internal static class PixelObjectEditorUtility
    {
        public static Camera FindScenePixelCamera()
        {
            var mainCamera = Camera.main;
            if (mainCamera != null && mainCamera.GetComponent<PixelPerfectCamera>() != null)
                return mainCamera;

            var pixelCamera = Object.FindAnyObjectByType<PixelPerfectCamera>();
            return pixelCamera != null ? pixelCamera.GetComponent<Camera>() : null;
        }

        public static void SelectAndPing(GameObject gameObject)
        {
            Selection.activeGameObject = gameObject;
            EditorGUIUtility.PingObject(gameObject);
        }
    }
}
