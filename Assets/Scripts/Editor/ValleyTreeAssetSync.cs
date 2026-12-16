#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using FarmASU.Environment;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically wires thick-trunk URP prefabs from Assets/Realistic Tree/Prefabs/URP
    /// into Resources/Environment/ValleyTreeAssetConfig.asset so Play Mode and standalone builds
    /// load them with zero manual setup (excludes skinny Birch trees per user request).
    /// </summary>
    public static class ValleyTreeAssetSync
    {
        private const string ConfigFolder = "Assets/Resources/Environment";
        private const string ConfigAssetPath = ConfigFolder + "/ValleyTreeAssetConfig.asset";

        // Curated to 3 cohesive, realistic URP tree species (Chestnut, Ash, Spruce) —
        // excludes stylized Blender trees & droopy Willows so the valley forest feels natural and unified.
        public static readonly string[] ThickValleyPrefabPaths =
        {
            "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 6.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 7.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 8.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 6.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 7.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 8.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 7.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 8.prefab"
        };

        public static readonly string[] HeroPrefabPaths =
        {
            "Assets/Realistic Tree/Prefabs/URP/Ash/The Great Ash Tree.prefab"
        };

        public static readonly string[] SlopePrefabPaths =
        {
            "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 6.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 7.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 8.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 6.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 7.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 8.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Ash/The Great Ash Tree.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 7.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 8.prefab",
            "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 9.prefab"
        };

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.delayCall += () => SyncConfig(logIfUnchanged: false);
        }

        [MenuItem("Valley of Legacy/Setup Realistic Thick Tree Assets")]
        public static void SyncConfigMenu()
        {
            SyncConfig(logIfUnchanged: true);
        }

        public static void SyncConfig(bool logIfUnchanged)
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;

            GameObject[] valley = LoadPrefabs(ThickValleyPrefabPaths);
            GameObject[] hero = LoadPrefabs(HeroPrefabPaths);
            GameObject[] slope = LoadPrefabs(SlopePrefabPaths);
            GameObject[] customBlender = System.Array.Empty<GameObject>();

            if (valley.Length == 0 && hero.Length == 0 && slope.Length == 0 && customBlender.Length == 0)
            {
                if (logIfUnchanged)
                {
                    Debug.LogWarning("[ValleyTrees] Realistic Tree URP prefabs not found under Assets/Realistic Tree/Prefabs/URP.");
                }
                return;
            }

            if (!Directory.Exists(ConfigFolder))
            {
                Directory.CreateDirectory(ConfigFolder);
                AssetDatabase.Refresh();
            }

            ValleyTreeAssetConfig cfg = AssetDatabase.LoadAssetAtPath<ValleyTreeAssetConfig>(ConfigAssetPath);
            bool created = false;
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<ValleyTreeAssetConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                created = true;
            }

            bool dirty = created ||
                         !ArraysEqual(cfg.ThickValleyTreePrefabs, valley) ||
                         !ArraysEqual(cfg.HeroTreePrefabs, hero) ||
                         !ArraysEqual(cfg.SlopeTreePrefabs, slope) ||
                         !ArraysEqual(cfg.CustomBlenderTreePrefabs, customBlender);

            if (dirty)
            {
                cfg.ThickValleyTreePrefabs = valley;
                cfg.HeroTreePrefabs = hero;
                cfg.SlopeTreePrefabs = slope;
                cfg.CustomBlenderTreePrefabs = customBlender;
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
                Debug.Log($"[ValleyTrees] Synced thick URP + custom Blender trees -> {ConfigAssetPath} (Valley: {valley.Length}, Hero: {hero.Length}, Slope: {slope.Length}, Custom: {customBlender.Length}).");
            }
            else if (logIfUnchanged)
            {
                Debug.Log("[ValleyTrees] Realistic thick tree config is already up to date.");
            }
        }

        private static GameObject[] LoadPrefabs(string[] paths)
        {
            List<GameObject> list = new List<GameObject>(paths.Length);
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }

        private static bool ArraysEqual(GameObject[] a, GameObject[] b)
        {
            if (a == null && b == null) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
#endif
