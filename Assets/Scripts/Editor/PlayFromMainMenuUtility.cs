#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmASU.EditorTools
{
    /// <summary>
    /// Unity Editor Play uses the currently open scene, not Build Settings index 0.
    /// This utility optionally boots Play Mode from MainMenu.unity so DEVAM ET / YENİ OYUN flow is testable.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMainMenuUtility
    {
        private const string MainMenuScenePath = "Assets/Scenes/Main/MainMenu.unity";
        private const string PrefKey = "FarmASU_PlayFromMainMenu";

        static PlayFromMainMenuUtility()
        {
            ApplyPlayModeStartScene();
        }

        [MenuItem("Valley of Legacy/Play Mode/Use MainMenu As Play Start ✓", false, 10)]
        private static void EnablePlayFromMainMenu()
        {
            EditorPrefs.SetBool(PrefKey, true);
            ApplyPlayModeStartScene();
            Debug.Log("[Valley of Legacy] Play Mode will start from MainMenu.unity (then YENİ OYUN → MainScene).");
        }

        [MenuItem("Valley of Legacy/Play Mode/Use MainMenu As Play Start ✓", true)]
        private static bool EnablePlayFromMainMenuValidate()
        {
            Menu.SetChecked("Valley of Legacy/Play Mode/Use MainMenu As Play Start ✓", EditorPrefs.GetBool(PrefKey, true));
            return true;
        }

        [MenuItem("Valley of Legacy/Play Mode/Use Currently Open Scene Instead", false, 11)]
        private static void DisablePlayFromMainMenu()
        {
            EditorPrefs.SetBool(PrefKey, false);
            EditorSceneManager.playModeStartScene = null;
            Debug.Log("[Valley of Legacy] Play Mode will use whichever scene is open in the Editor (e.g. MainScene for level work).");
        }

        [MenuItem("Valley of Legacy/Play Mode/Use Currently Open Scene Instead", true)]
        private static bool DisablePlayFromMainMenuValidate()
        {
            Menu.SetChecked("Valley of Legacy/Play Mode/Use Currently Open Scene Instead", !EditorPrefs.GetBool(PrefKey, true));
            return true;
        }

        [MenuItem("Valley of Legacy/Open Main Menu Scene", false, 0)]
        private static void OpenMainMenuScene()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(MainMenuScenePath);
            }
        }

        private static void ApplyPlayModeStartScene()
        {
            if (!EditorPrefs.GetBool(PrefKey, true))
            {
                EditorSceneManager.playModeStartScene = null;
                return;
            }

            SceneAsset menuScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuScenePath);
            if (menuScene != null)
            {
                EditorSceneManager.playModeStartScene = menuScene;
            }
            else
            {
                Debug.LogWarning($"[Valley of Legacy] Main menu scene not found at {MainMenuScenePath}");
            }
        }
    }
}
#endif