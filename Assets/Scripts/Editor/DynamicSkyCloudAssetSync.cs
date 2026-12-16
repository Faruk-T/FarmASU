#if UNITY_EDITOR
using System.IO;
using FarmASU.Environment;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically syncs Tenkoku's high-res cloud textures (tex_clouds_a_hires, tex_clouds_b_hires),
    /// Tycho starfield (tex_starmapTycho), and the native URP FarmASU_URP_DynamicSkyClouds shader into
    /// Assets/Resources/Environment/DynamicSkyCloudAssetConfig.asset on Editor load.
    /// </summary>
    [InitializeOnLoad]
    public static class DynamicSkyCloudAssetSync
    {
        private const string ConfigPath = "Assets/Resources/Environment/DynamicSkyCloudAssetConfig.asset";
        private const string ShaderPath = "Assets/Shaders/Environment/FarmASU_URP_DynamicSkyClouds.shader";
        private const string CloudsAPath = "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_clouds_a_hires.psd";
        private const string CloudsBPath = "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_clouds_b_hires.psd";
        private const string StarTexPath = "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_starmapTycho.psd";
        private const string MoonTexPath = "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_moonsphere.psd";

        static DynamicSkyCloudAssetSync()
        {
            EditorApplication.delayCall += () => Sync(verbose: false);
        }

        [MenuItem("Valley of Legacy/Environment/Sync Dynamic Sky & Cloud Assets")]
        public static void SyncFromMenu()
        {
            Sync(verbose: true);
        }

        public static void Sync(bool verbose)
        {
            EnsureRepeatWrapMode(CloudsAPath);
            EnsureRepeatWrapMode(CloudsBPath);
            EnsureRepeatWrapMode(StarTexPath);

            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Texture2D cloudsA = AssetDatabase.LoadAssetAtPath<Texture2D>(CloudsAPath);
            Texture2D cloudsB = AssetDatabase.LoadAssetAtPath<Texture2D>(CloudsBPath);
            Texture2D starTex = AssetDatabase.LoadAssetAtPath<Texture2D>(StarTexPath);
            Texture2D moonTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MoonTexPath);

            if (shader == null && cloudsA == null && cloudsB == null)
            {
                if (verbose)
                {
                    Debug.LogWarning("[DynamicSkyCloudAssetSync] Sky shader or Tenkoku cloud textures not found yet.");
                }
                return;
            }

            string dir = Path.GetDirectoryName(ConfigPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            DynamicSkyCloudAssetConfig cfg = AssetDatabase.LoadAssetAtPath<DynamicSkyCloudAssetConfig>(ConfigPath);
            bool created = false;
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<DynamicSkyCloudAssetConfig>();
                AssetDatabase.CreateAsset(cfg, ConfigPath);
                created = true;
            }

            bool dirty = created;
            if (shader != null && cfg.SkyCloudShader != shader) { cfg.SkyCloudShader = shader; dirty = true; }
            if (cloudsA != null && cfg.CloudsTextureA != cloudsA) { cfg.CloudsTextureA = cloudsA; dirty = true; }
            if (cloudsB != null && cfg.CloudsTextureB != cloudsB) { cfg.CloudsTextureB = cloudsB; dirty = true; }
            if (starTex != null && cfg.StarfieldTexture != starTex) { cfg.StarfieldTexture = starTex; dirty = true; }
            if (moonTex != null && cfg.MoonTexture != moonTex) { cfg.MoonTexture = moonTex; dirty = true; }

            if (dirty)
            {
                EditorUtility.SetDirty(cfg);
                AssetDatabase.SaveAssets();
                if (verbose)
                {
                    Debug.Log("[DynamicSkyCloudAssetSync] Synced DynamicSkyCloudAssetConfig with Tenkoku cloud & star textures.");
                }
            }
        }

        private static void EnsureRepeatWrapMode(string assetPath)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
        }
    }
}
#endif
