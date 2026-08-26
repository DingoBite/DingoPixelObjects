using UnityEditor;
using UnityEngine;

namespace DingoPixelObjects.Editor
{
    internal static class PixelObjectCreationMenu
    {
        private const string ROOT = "GameObject/Dingo/Pixel Objects/";

        [MenuItem(ROOT + "Pixel Object", false, 10)]
        private static void CreatePixelObject(MenuCommand menuCommand)
        {
            var gameObject = new GameObject("Pixel Object");
            GameObjectUtility.SetParentAndAlign(gameObject, menuCommand.context as GameObject);

            var spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
            var pixelObject = gameObject.AddComponent<PixelObject>();
            pixelObject.SetSpriteRenderer(spriteRenderer);
            pixelObject.SetupPixelPerfectCamera(PixelObjectEditorUtility.FindScenePixelCamera());
            pixelObject.RefreshNow();

            Undo.RegisterCreatedObjectUndo(gameObject, "Create Pixel Object");
            PixelObjectEditorUtility.SelectAndPing(gameObject);
        }

        [MenuItem(ROOT + "Pixel Frame", false, 11)]
        private static void CreatePixelFrame(MenuCommand menuCommand)
        {
            var gameObject = new GameObject("Pixel Frame");
            GameObjectUtility.SetParentAndAlign(gameObject, menuCommand.context as GameObject);

            var pixelObject = gameObject.AddComponent<PixelObject>();
            pixelObject.SetupPixelPerfectCamera(PixelObjectEditorUtility.FindScenePixelCamera());
            pixelObject.RefreshNow();

            Undo.RegisterCreatedObjectUndo(gameObject, "Create Pixel Frame");
            PixelObjectEditorUtility.SelectAndPing(gameObject);
        }

        [MenuItem(ROOT + "Camera Binder", false, 12)]
        private static void CreateCameraBinder(MenuCommand menuCommand)
        {
            var gameObject = new GameObject("Pixel Camera Binder");
            GameObjectUtility.SetParentAndAlign(gameObject, menuCommand.context as GameObject);

            var binder = gameObject.AddComponent<PixelPerfectCameraBinder>();
            binder.Camera = PixelObjectEditorUtility.FindScenePixelCamera();

            Undo.RegisterCreatedObjectUndo(gameObject, "Create Pixel Camera Binder");
            PixelObjectEditorUtility.SelectAndPing(gameObject);
        }
    }
}
