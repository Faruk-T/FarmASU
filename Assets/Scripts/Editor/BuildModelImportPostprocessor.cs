#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically configures OBJ models, PBR textures, and UI thumbnail icons
    /// placed under Assets/Resources/BuildModels/ so they work immediately in URP.
    /// </summary>
    public class BuildModelImportPostprocessor : AssetPostprocessor
    {
        private const string BuildModelsPrefix = "Assets/Resources/BuildModels/";

        [InitializeOnLoadMethod]
        private static void EnsureExistingBuildModelsConfigured()
        {
            EditorApplication.delayCall += () =>
            {
                string[] guids = AssetDatabase.FindAssets("", new[] { "Assets/Resources/BuildModels" });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (path.EndsWith("/icon.png"))
                    {
                        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
                        if (ti != null && ti.textureType != TextureImporterType.Sprite)
                        {
                            ti.textureType = TextureImporterType.Sprite;
                            ti.spriteImportMode = SpriteImportMode.Single;
                            ti.alphaIsTransparency = true;
                            ti.mipmapEnabled = false;
                            ti.SaveAndReimport();
                        }
                    }
                    else if (path.EndsWith(".obj"))
                    {
                        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
                        if (mi != null && mi.importNormals != ModelImporterNormals.Calculate)
                        {
                            mi.importNormals = ModelImporterNormals.Calculate;
                            mi.normalSmoothingAngle = 42f;
                            mi.isReadable = true;
                            mi.SaveAndReimport();
                        }
                    }
                }
            };
        }

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(BuildModelsPrefix)) return;

            TextureImporter ti = (TextureImporter)assetImporter;
            if (assetPath.EndsWith("/icon.png"))
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
            }
            else if (assetPath.EndsWith(".png"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Repeat;
            }
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(BuildModelsPrefix) || !assetPath.EndsWith(".obj")) return;

            ModelImporter mi = (ModelImporter)assetImporter;
            mi.importNormals = ModelImporterNormals.Calculate;
            mi.normalSmoothingAngle = 42f;
            mi.isReadable = true;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        }
    }
}
#endif
