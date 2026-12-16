#if UNITY_EDITOR
using System;
using System.IO;
using FarmASU.Environment;
using FarmASU.Farming;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmASU.Editor
{
    /// <summary>
    /// Central Integration Hub World Utility:
    /// - Flattens the entire FarmValley terrain to Y = 0.
    /// - Removes ALL extra pre-placed farm buildings/clutter from the scene, keeping ONLY the starter
    ///   [Farmstead] cottage + well + table props, Player, cameras, lights, UI, and [GameRoot].
    ///   (The player builds Silo, Barn, Coops, Bakery, Dairy, Sugar Mill, Feed Mill freely from [B] and saves!)
    /// </summary>
    public static class FlatWorldAndIntegrationUtility
    {
        private const string MainSceneAssetPath = "Assets/Scenes/Main/MainScene.unity";
        private const string TerrainDataAssetPath = "Assets/Art/Environment/FarmValleyTerrainData.asset";

        private static readonly string[] ExtraSceneObjectNamesToRemove =
        {
            "Farm_Ambar_Station",
            "Farm_Silo_Station",
            "Farm_FeedMill_Machine",
            "Farm_ChickenCoop_Pen",
            "Farm_CowPasture_Pen",
            "Farm_SheepPasture_Pen",
            "Farm_Bakery_Machine",
            "Farm_Dairy_Machine",
            "Farm_SugarMill_Machine",
            "Merchant_Cart_Shop",
            "Pickup_Wood",
            "Pickup_Stone",
            "[FarmPlots]"
        };

        [InitializeOnLoadMethod]
        private static void AutoFixFloatingMainSceneOnLoad()
        {
            EditorApplication.delayCall += TryAutoFixFloatingMainScene;
            EditorApplication.delayCall += TryRestoreOuterValleyMountainsOnLoad;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private static void TryRestoreOuterValleyMountainsOnLoad()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            TerrainData td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataAssetPath);
            if (td == null) return;

            if (LivingWorldNatureSpawner.EnsureSurroundingValleyMountains(Terrain.activeTerrain, td, forceRebuild: false))
            {
                EditorUtility.SetDirty(td);
                AssetDatabase.SaveAssets();
                Debug.Log("[FlatWorld] Restored 360-degree surrounding valley mountains while keeping central 130m farmyard flat (Y = 0).");
            }
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += TryAutoFixFloatingMainScene;
            }
        }

        private static void TryAutoFixFloatingMainScene()
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!File.Exists(MainSceneAssetPath)) return;

            // Fast text check so already-fixed MainScene.unity incurs zero scene-loading overhead
            string sceneText = File.ReadAllText(MainSceneAssetPath);
            bool hasFloatingClutter = sceneText.Contains("m_Name: Farm_ChickenCoop_Pen") ||
                                      sceneText.Contains("y: 6.502105") ||
                                      sceneText.Contains("y: 6.4594517");
            if (!hasFloatingClutter) return;

            Scene activeScene = EditorSceneManager.GetActiveScene();
            bool isMainOpen = activeScene.IsValid() && string.Equals(activeScene.path, MainSceneAssetPath, StringComparison.OrdinalIgnoreCase);

            if (isMainOpen)
            {
                FlattenSceneInternal(activeScene);
                AssetDatabase.SaveAssets();
                EditorSceneManager.SaveScene(activeScene);
                Debug.Log("[FlatWorld] Auto-fixed floating objects in open MainScene.unity and saved.");
            }
            else
            {
                Scene loadedMain = EditorSceneManager.OpenScene(MainSceneAssetPath, OpenSceneMode.Additive);
                if (loadedMain.IsValid())
                {
                    FlattenSceneInternal(loadedMain);
                    AssetDatabase.SaveAssets();
                    EditorSceneManager.SaveScene(loadedMain);
                    EditorSceneManager.CloseScene(loadedMain, true);
                    Debug.Log("[FlatWorld] Auto-fixed floating objects in MainScene.unity (additive) and saved.");
                }
            }
        }

        [MenuItem("Valley of Legacy/Dunya/Dunyayi Duzlestir ve Temiz Baslangic Kur", false, -20)]
        public static void FlattenWorldAndCleanStarterScene()
        {
            Scene activeScene = EditorSceneManager.GetActiveScene();
            FlattenSceneInternal(activeScene);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("[FlatWorld] === DUNYA DUZLESTIRILDI (Y=0) VE SADECE BASLANGIC EVI + KUYU + MASA BIRAKILDI! ===");
        }

        private static void FlattenSceneInternal(Scene targetScene)
        {
            FlattenTerrainOnly(targetScene);
            RemoveExtraSceneClutterKeepStarterCottage(targetScene);
            SnapStarterObjectsToFlatGround(targetScene);
        }

        [MenuItem("Valley of Legacy/Dunya/Sadece Dunyayi Duzlestir (Y = 0)", false, -19)]
        public static void FlattenTerrainOnly()
        {
            Scene activeScene = EditorSceneManager.GetActiveScene();
            FlattenTerrainOnly(activeScene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
        }

        private static void FlattenTerrainOnly(Scene targetScene)
        {
            Terrain terrain = FindComponentInScene<Terrain>(targetScene);
            TerrainData td = terrain != null ? terrain.terrainData : null;
            if (td == null)
            {
                td = AssetDatabase.LoadAssetAtPath<TerrainData>(TerrainDataAssetPath);
            }

            if (td == null)
            {
                Debug.LogWarning("[FlatWorld] Active TerrainData not found.");
                return;
            }

            if (LivingWorldNatureSpawner.EnsureSurroundingValleyMountains(terrain, td, forceRebuild: true))
            {
                EditorUtility.SetDirty(td);
                if (terrain != null) EditorUtility.SetDirty(terrain);
                Debug.Log($"[FlatWorld] Terrain '{td.name}' flat inner farmyard (Y = 0, radius 65m) + 360° surrounding valley mountains restored!");
            }
        }

        private static void RemoveExtraSceneClutterKeepStarterCottage(Scene targetScene)
        {
            if (!targetScene.IsValid()) return;
            int removed = 0;

            GameObject[] roots = targetScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject r = roots[i];
                if (r == null) continue;

                bool shouldRemove = r.name.StartsWith("Built_", StringComparison.OrdinalIgnoreCase) ||
                                    r.name.StartsWith("FarmSoilPlot_", StringComparison.OrdinalIgnoreCase) ||
                                    r.name.StartsWith("Pickup_", StringComparison.OrdinalIgnoreCase);

                if (!shouldRemove)
                {
                    for (int n = 0; n < ExtraSceneObjectNamesToRemove.Length; n++)
                    {
                        if (string.Equals(r.name, ExtraSceneObjectNamesToRemove[n], StringComparison.Ordinal))
                        {
                            shouldRemove = true;
                            break;
                        }
                    }
                }

                if (shouldRemove)
                {
                    UnityEngine.Object.DestroyImmediate(r);
                    removed++;
                }
            }

            Debug.Log($"[FlatWorld] Cleaned {removed} extra world objects. Kept starter [Farmstead] cottage, well & table props intact.");
        }

        private static void SnapStarterObjectsToFlatGround(Scene targetScene)
        {
            if (!targetScene.IsValid()) return;
            GameObject[] roots = targetScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject r = roots[i];
                if (r == null) continue;

                if (r.name == "Player" || r.CompareTag("Player"))
                {
                    Vector3 grounded = SoilPlotPlacer.SampleGroundHeight(r.transform.position);
                    r.transform.position = new Vector3(grounded.x, grounded.y + 0.05f, grounded.z);
                    EditorUtility.SetDirty(r.transform);
                }
                else if (r.name == "[Farmstead]" || r.name == "Cottage_SleepDoor_Trigger" ||
                         r.name == "Merchant_Cart_Shop" || r.name == "Pickup_Wood" || r.name == "Pickup_Stone")
                {
                    Vector3 p = r.transform.position;
                    Vector3 g = SoilPlotPlacer.SampleGroundHeight(p);
                    r.transform.position = new Vector3(p.x, g.y, p.z);
                    EditorUtility.SetDirty(r.transform);
                }
                else if (r.name == "Main Camera" || r.name == "CinemachineCamera_ThirdPerson")
                {
                    Vector3 c = r.transform.position;
                    if (c.y > 5f)
                    {
                        r.transform.position = new Vector3(c.x, c.y - 6.5f, c.z);
                        EditorUtility.SetDirty(r.transform);
                    }
                }
            }
        }

        private static T FindComponentInScene<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid()) return null;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] == null) continue;
                T comp = roots[i].GetComponentInChildren<T>(true);
                if (comp != null) return comp;
            }
            return null;
        }
    }
}
#endif
