#if UNITY_EDITOR
using System;
using FarmASU.Farming;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
        private const string TerrainDataAssetPath = "Assets/Art/Valley/FarmValleyTerrainData.asset";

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

        [MenuItem("FarmASU/Dunya/Dunyayi Duzlestir ve Temiz Baslangic Kur", false, -20)]
        public static void FlattenWorldAndCleanStarterScene()
        {
            FlattenTerrainOnly();
            RemoveExtraSceneClutterKeepStarterCottage();
            SnapStarterObjectsToFlatGround();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[FlatWorld] === DUNYA DUZLESTIRILDI (Y=0) VE SADECE BASLANGIC EVI + KUYU + MASA BIRAKILDI! ===");
        }

        [MenuItem("FarmASU/Dunya/Sadece Dunyayi Duzlestir (Y = 0)", false, -19)]
        public static void FlattenTerrainOnly()
        {
            Terrain terrain = Terrain.activeTerrain != null
                ? Terrain.activeTerrain
                : UnityEngine.Object.FindAnyObjectByType<Terrain>();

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

            int res = td.heightmapResolution;
            float[,] flatHeights = new float[res, res];
            td.SetHeights(0, 0, flatHeights);
            EditorUtility.SetDirty(td);

            if (terrain != null)
            {
                Vector3 pos = terrain.transform.position;
                terrain.transform.position = new Vector3(pos.x, 0f, pos.z);
                terrain.Flush();
                EditorUtility.SetDirty(terrain);
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log($"[FlatWorld] Terrain '{td.name}' completely flattened to Y = 0 ({res}x{res} heightmap).");
        }

        private static void RemoveExtraSceneClutterKeepStarterCottage()
        {
            int removed = 0;

            for (int i = 0; i < ExtraSceneObjectNamesToRemove.Length; i++)
            {
                GameObject obj = GameObject.Find(ExtraSceneObjectNamesToRemove[i]);
                while (obj != null)
                {
                    UnityEngine.Object.DestroyImmediate(obj);
                    removed++;
                    obj = GameObject.Find(ExtraSceneObjectNamesToRemove[i]);
                }
            }

            // Also remove any previously built runtime/test structures or loose soil plots in Edit Mode
            GameObject[] roots = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                GameObject r = roots[i];
                if (r == null) continue;
                if (r.name.StartsWith("Built_", StringComparison.OrdinalIgnoreCase) ||
                    r.name.StartsWith("FarmSoilPlot_", StringComparison.OrdinalIgnoreCase) ||
                    r.name.StartsWith("Pickup_", StringComparison.OrdinalIgnoreCase))
                {
                    UnityEngine.Object.DestroyImmediate(r);
                    removed++;
                }
            }

            Debug.Log($"[FlatWorld] Cleaned {removed} extra world objects. Kept starter [Farmstead] cottage, well & table props intact.");
        }

        private static void SnapStarterObjectsToFlatGround()
        {
            GameObject player = GameObject.Find("Player") ?? GameObject.FindWithTag("Player");
            if (player != null)
            {
                Vector3 grounded = SoilPlotPlacer.SampleGroundHeight(player.transform.position);
                player.transform.position = new Vector3(grounded.x, grounded.y + 0.05f, grounded.z);
            }

            string[] snapRoots =
            {
                "[Farmstead]",
                "Merchant_Cart_Shop",
                "Pickup_Wood",
                "Pickup_Stone",
                "Cottage_SleepDoor_Trigger"
            };

            for (int i = 0; i < snapRoots.Length; i++)
            {
                GameObject obj = GameObject.Find(snapRoots[i]);
                if (obj == null) continue;
                Vector3 p = obj.transform.position;
                Vector3 g = SoilPlotPlacer.SampleGroundHeight(p);
                obj.transform.position = new Vector3(p.x, g.y, p.z);
            }
        }
    }
}
#endif
