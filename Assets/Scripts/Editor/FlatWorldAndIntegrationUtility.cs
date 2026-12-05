#if UNITY_EDITOR
using FarmASU.Farming;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Central Integration Hub Utility:
    /// 1) Flattens the entire FarmValley terrain to Y = 0 so building, soil placement,
    ///    and testing new team 3D models is effortless while terrain sculpting is deferred.
    /// 2) Re-grounds Player, Farmstead, FarmPlots, and pickups cleanly onto Y = 0.
    /// 3) Integrates all shared team building prefabs (Mustafa's Silo, Barn, Chicken Coop, Animal Barn)
    ///    and Faz 2-4 farming stations cleanly onto the flat world.
    /// </summary>
    public static class FlatWorldAndIntegrationUtility
    {
        private const string TerrainDataAssetPath = "Assets/Art/Valley/FarmValleyTerrainData.asset";

        [MenuItem("FarmASU/Dunya/Dunyayi Duzlestir ve Tum Yapilari Entegre Et", false, -20)]
        public static void FlattenWorldAndIntegrateAllBuildings()
        {
            FlattenTerrainOnly();
            SnapExistingSceneObjectsToFlatGround();

            // Re-run Phases 2, 3, and 4 setup utilities so all shared 3D building prefabs
            // (Silo, Barn, Chicken Coop, Animal Barn, Feed Mill, Bakery, Dairy, Sugar Mill)
            // sit flush on Y = 0 with clean non-overlapping spacing!
            FarmStorageSetupUtility.SetupSiloAndBarnInActiveScene();
            FarmAnimalsAndFeedMillSetupUtility.SetupFeedMillAndAnimalsInActiveScene();
            FarmProductionPhase4SetupUtility.SetupPhase4ProductionInActiveScene();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            Debug.Log("[FlatWorldIntegration] === DUNYA TAMAMEN DUZLESTIRILDI (Y=0) VE TUM YENI 3D YAPILAR ENTEGRE EDILDI! ===");
        }

        [MenuItem("FarmASU/Dunya/Sadece Dunyayi Duzlestir (Y = 0)", false, -19)]
        public static void FlattenTerrainOnly()
        {
            Terrain terrain = Terrain.activeTerrain != null
                ? Terrain.activeTerrain
                : Object.FindAnyObjectByType<Terrain>();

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
            float[,] flatHeights = new float[res, res]; // All zeros -> perfectly flat Y = 0!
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

        private static void SnapExistingSceneObjectsToFlatGround()
        {
            // 1. Player
            GameObject player = GameObject.Find("Player") ?? GameObject.FindWithTag("Player");
            if (player != null)
            {
                Vector3 p = player.transform.position;
                player.transform.position = new Vector3(p.x, 0.05f, p.z);
            }

            // 2. Farmstead root
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null)
            {
                Vector3 f = farmstead.transform.position;
                farmstead.transform.position = new Vector3(f.x, 0f, f.z);
            }

            // 3. Any placed FarmSoilPlot instances
            FarmSoilPlot[] plots = Object.FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Include);
            for (int i = 0; i < plots.Length; i++)
            {
                if (plots[i] == null) continue;
                Vector3 pp = plots[i].transform.position;
                plots[i].transform.position = new Vector3(pp.x, 0f, pp.z);
                plots[i].transform.rotation = Quaternion.identity;
            }

            // 4. World pickups
            GameObject[] rootObjs = EditorSceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < rootObjs.Length; i++)
            {
                if (rootObjs[i].name.StartsWith("Pickup_"))
                {
                    Vector3 pos = rootObjs[i].transform.position;
                    rootObjs[i].transform.position = new Vector3(pos.x, 0.35f, pos.z);
                }
            }
        }
    }
}
#endif
