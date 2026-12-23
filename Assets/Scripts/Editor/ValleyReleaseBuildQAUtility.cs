using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Phase 5 Pre-Build Release QA Utility ("Yayın & Build Sağlık Kontrolü"):
    /// One-click menu audit verifying Build Settings scenes, required Resources assets,
    /// shader guards, and zero missing script references across prefabs before creating an .exe build.
    /// </summary>
    public static class ValleyReleaseBuildQAUtility
    {
        private static readonly string[] RequiredResources =
        {
            "ItemDatabase",
            "CropDatabase",
            "Environment/VillageBeautificationAssetConfig",
            "Environment/InteractiveGrassAssetConfig",
            "Environment/BarnAssetConfig",
            "Environment/OrderBoardAssetConfig",
            "Environment/RuinedCarAssetConfig",
            "Shaders/LockedLandBoundary"
        };

        [MenuItem("Valley of Legacy/QA/Run Pre-Build Release Health Check")]
        public static void RunPreBuildHealthCheck()
        {
            List<string> errors = new List<string>();
            List<string> warnings = new List<string>();

            // 1. Verify Build Settings scenes
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            bool hasMainMenu = false;
            bool hasMainScene = false;
            for (int i = 0; i < scenes.Length; i++)
            {
                if (!scenes[i].enabled) continue;
                if (scenes[i].path.EndsWith("MainMenu.unity")) hasMainMenu = true;
                if (scenes[i].path.EndsWith("MainScene.unity")) hasMainScene = true;
            }
            if (!hasMainMenu) warnings.Add("Build Settings'de MainMenu.unity etkin değil.");
            if (!hasMainScene) errors.Add("Build Settings'de MainScene.unity eksik veya devre dışı!");

            // 2. Verify required runtime Resources configs
            for (int i = 0; i < RequiredResources.Length; i++)
            {
                UnityEngine.Object asset = Resources.Load(RequiredResources[i]);
                if (asset == null)
                {
                    errors.Add($"Resources/{RequiredResources[i]} yüklenemedi!");
                }
            }

            // 3. Scan Assets/Prefabs for missing MonoBehaviour scripts
            string[] prefabGuids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" });
            int checkedPrefabs = 0;
            for (int i = 0; i < prefabGuids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(prefabGuids[i]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                checkedPrefabs++;

                Component[] comps = prefab.GetComponentsInChildren<Component>(true);
                for (int c = 0; c < comps.Length; c++)
                {
                    if (comps[c] == null)
                    {
                        errors.Add($"Eksik script bileşeni (Missing Script): {path}");
                        break;
                    }
                }
            }

            if (errors.Count == 0)
            {
                string warnSummary = warnings.Count > 0 ? $"\nUyarılar:\n- {string.Join("\n- ", warnings)}" : "";
                string msg = $"Valley of Legacy Build QA BAŞARILI!\n• {checkedPrefabs} prefab tarandı (0 eksik script)\n• Tüm Resources konfigürasyonları doğrulandı.{warnSummary}";
                Debug.Log($"[ReleaseQA] {msg}");
                EditorUtility.DisplayDialog("Valley of Legacy — Build QA", msg, "Harika");
            }
            else
            {
                string errText = string.Join("\n- ", errors);
                Debug.LogError($"[ReleaseQA] {errors.Count} hata bulundu:\n- {errText}");
                EditorUtility.DisplayDialog("Valley of Legacy — Build QA Hataları", $"Düzeltilmesi gereken {errors.Count} sorun bulundu:\n\n- {errText}", "Tamam");
            }
        }
    }
}
