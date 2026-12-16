#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.Editor
{
    /// <summary>
    /// Creates or opens Mustafa's personal UI sandbox scene under Assets/Scenes/Test/
    /// with a 1920x1080 CanvasScaler (Match 0.5) and InputSystem EventSystem ready.
    /// </summary>
    public static class UIDevSceneUtility
    {
        private const string TestScenesFolder = "Assets/Scenes/Test";
        private const string DevScenePath = "Assets/Scenes/Test/Mustafa_UI_Dev.unity";

        [MenuItem("Valley of Legacy/UI/Open UI Dev Scene (Mustafa)")]
        public static void OpenOrCreateUIDevScene()
        {
            if (!Directory.Exists(TestScenesFolder))
            {
                Directory.CreateDirectory(TestScenesFolder);
                AssetDatabase.Refresh();
            }

            if (File.Exists(DevScenePath))
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                EditorSceneManager.OpenScene(DevScenePath, OpenSceneMode.Single);
                Debug.Log($"[UIDevScene] Opened existing UI dev scene: {DevScenePath}");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            EnsureEventSystem();
            GameObject canvasObj = EnsureDevCanvas();

            EditorSceneManager.SaveScene(scene, DevScenePath);
            AssetDatabase.Refresh();

            Selection.activeGameObject = canvasObj;
            Debug.Log($"[UIDevScene] Created and opened new UI dev scene: {DevScenePath}");
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = Object.FindAnyObjectByType<EventSystem>();
            if (existing != null)
            {
                if (existing.GetComponent<InputSystemUIInputModule>() == null)
                {
                    existing.gameObject.AddComponent<InputSystemUIInputModule>();
                }
                return;
            }

            GameObject eventSystemObj = new GameObject("EventSystem");
            eventSystemObj.AddComponent<EventSystem>();
            eventSystemObj.AddComponent<InputSystemUIInputModule>();
        }

        private static GameObject EnsureDevCanvas()
        {
            GameObject canvasObj = new GameObject("Canvas_UI_Dev");

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasObj.AddComponent<GraphicRaycaster>();
            return canvasObj;
        }
    }
}
#endif
