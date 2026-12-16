#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace FarmASU.Editor
{
    /// <summary>
    /// Master one-click setup utility that builds all Cozy Rustic Farm UI prefabs
    /// and organizes the entire UI system under a single "UI_System" root in the Hierarchy.
    /// </summary>
    public static class MasterUISetupUtility
    {
        [MenuItem("Valley of Legacy/UI/Setup ALL UI & Prefabs (Tek Tıkla Tümünü Kur)", priority = 0)]
        public static void SetupAllUIUnderSingleRoot()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[MasterUISetup] Lütfen önce Play modundan çıkın.");
                return;
            }

            // 1. Build & instantiate all UI prefabs
            CoreHUDSetupUtility.SetupCoreHUDAndPrefabs();
            SettingsSetupUtility.SetupSettingsMenuAndPrefab();
            PauseMenuSetupUtility.SetupPauseButtonAndMenu();
            SleepSummarySetupUtility.SetupSleepSummaryAndPrefab();
            CraftingSetupUtility.SetupCraftingMenuAndPrefab();
            BuildMenuSetupUtility.SetupBuildMenuAndPrefab();
            ShopSetupUtility.SetupShopAndPrefab();

            // 2. Gather everything under a single "UI_System" Hierarchy root
            GameObject uiRoot = GameObject.Find("UI_System");
            if (uiRoot == null)
            {
                uiRoot = new GameObject("UI_System");
                Undo.RegisterCreatedObjectUndo(uiRoot, "Create UI_System Root");
            }

            MoveUnderRoot("UIManager", uiRoot.transform);
            MoveEventSystemUnderRoot(uiRoot.transform);

            Canvas mainCanvas = FindMainOverlayCanvas();
            if (mainCanvas != null)
            {
                mainCanvas.gameObject.name = "Canvas_UI";
                Undo.SetTransformParent(mainCanvas.transform, uiRoot.transform, "Group Canvas_UI");

                // Clean render order: HUD elements first, then modals on top (PC UX: no mobile PauseButtonHUD)
                Transform legacyPauseBtn = mainCanvas.transform.Find("PauseButtonHUD");
                if (legacyPauseBtn != null)
                {
                    Object.DestroyImmediate(legacyPauseBtn.gameObject);
                }

                string[] orderedChildren =
                {
                    "ClockAndGoldHUD",
                    "ToastNotificationUI",
                    "ControlsHintHUD",
                    "HotbarHUD",
                    "BuildMenuUI",
                    "InteractionPromptUI",
                    "InventoryScreenUI",
                    "CraftingUI",
                    "ShopUI",
                    "PauseMenuUI",
                    "SettingsUI",
                    "KeybindingsModalUI",
                    "SleepSummaryUI"
                };

                foreach (string childName in orderedChildren)
                {
                    Transform child = mainCanvas.transform.Find(childName);
                    if (child != null)
                    {
                        child.SetAsLastSibling();
                    }
                }
            }

            MoveUnderRoot("CropTooltipUI", uiRoot.transform);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeGameObject = uiRoot;
            Debug.Log("[MasterUISetup] Tüm UI bileşenleri 'UI_System' başlığı altında toplandı ve tüm prefablar güncellendi!");
        }

        private static void MoveUnderRoot(string objectName, Transform root)
        {
            GameObject go = GameObject.Find(objectName);
            if (go != null && go.transform.parent != root)
            {
                Undo.SetTransformParent(go.transform, root, $"Group {objectName}");
            }
        }

        private static void MoveEventSystemUnderRoot(Transform root)
        {
            EventSystem es = Object.FindAnyObjectByType<EventSystem>();
            if (es != null && es.transform.parent != root)
            {
                Undo.SetTransformParent(es.transform, root, "Group EventSystem");
            }
        }

        private static Canvas FindMainOverlayCanvas()
        {
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c != null && c.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    return c;
                }
            }
            return null;
        }
    }
}
#endif
