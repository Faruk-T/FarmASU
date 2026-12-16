#if UNITY_EDITOR
using System.IO;
using FarmASU.Environment;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically wires Nyxis_GrassInteractionSystem assets (Grass_Patch mesh, URP_Grass shader,
    /// material, and Grass01 texture) into Resources/Environment/InteractiveGrassAssetConfig.asset
    /// so Play Mode and standalone builds load them with zero manual setup.
    /// </summary>
    public static class InteractiveGrassAssetSync
    {
        private const string ConfigFolder = "Assets/Resources/Environment";
        private const string ConfigAssetPath = ConfigFolder + "/InteractiveGrassAssetConfig.asset";

        private const string NyxisPrefabPath = "Assets/Nyxis_GrassInteractionSystem/Prefab/Grass_Patch.prefab";
        private const string NyxisMaterialPath = "Assets/Nyxis_GrassInteractionSystem/Mat/Custom_URP_Genshin_Grass_Unity6.mat";
        private const string NyxisShaderPath = "Assets/Nyxis_GrassInteractionSystem/Shader/URP_Grass.shader";
        private const string NyxisTexturePath = "Assets/Nyxis_GrassInteractionSystem/Texture/Grass01.png";

        [InitializeOnLoadMethod]
        private static void AutoSyncOnEditorLoad()
        {
            EditorApplication.delayCall += () => SyncConfig(logIfUnchanged: false);
        }

        [MenuItem("Valley of Legacy/Setup Interactive Grass Assets (Nyxis)")]
        public static void SyncConfigMenu()
        {
            SyncConfig(logIfUnchanged: true);
        }

        public static void SyncConfig(bool logIfUnchanged)
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NyxisPrefabPath);
            Mesh patchMesh = null;
            if (prefab != null)
            {
                MeshFilter mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf != null) patchMesh = mf.sharedMesh;
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(NyxisMaterialPath);
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(NyxisShaderPath);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(NyxisTexturePath);

            if (patchMesh == null && mat == null && shader == null)
            {
                if (logIfUnchanged)
                {
                    Debug.LogWarning("[InteractiveGrass] Nyxis_GrassInteractionSystem assets not found at expected paths.");
                }
                return;
            }

            if (!Directory.Exists(ConfigFolder))
            {
                Directory.CreateDirectory(ConfigFolder);
                AssetDatabase.Refresh();
            }

            InteractiveGrassAssetConfig cfg = AssetDatabase.LoadAssetAtPath<InteractiveGrassAssetConfig>(ConfigAssetPath);
            bool created = false;
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<InteractiveGrassAssetConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigAssetPath);
                created = true;
            }

            bool dirty = created;
            if (cfg.GrassPatchMesh != patchMesh) { cfg.GrassPatchMesh = patchMesh; dirty = true; }
            if (cfg.BaseGrassMaterial != mat) { cfg.BaseGrassMaterial = mat; dirty = true; }
            if (cfg.GrassShader != shader) { cfg.GrassShader = shader; dirty = true; }
            if (cfg.GrassBladeTexture != tex) { cfg.GrassBladeTexture = tex; dirty = true; }

            if (dirty)
            {
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
                Debug.Log($"[InteractiveGrass] Synced Nyxis grass config -> {ConfigAssetPath} (Mesh: {(patchMesh != null ? patchMesh.name : "fallback")}, Shader: {(shader != null ? shader.name : "none")}).");
            }
            else if (logIfUnchanged)
            {
                Debug.Log("[InteractiveGrass] Nyxis grass config is already up to date.");
            }
        }
    }
}
#endif
