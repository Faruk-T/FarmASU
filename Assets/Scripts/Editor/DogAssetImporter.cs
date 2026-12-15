using UnityEditor;

namespace FarmASU.Editor
{
    /// <summary>
    /// Ensures the 1:1 Doghouse (kopek_kulubesi.fbx) and rigged Kangal Shepherd Dog (coban_kopegi.fbx)
    /// under Assets/Resources/Models/Dog/ import with proper Generic rigging, crisp baked textures,
    /// and no unwanted Blender studio cameras/lights.
    /// </summary>
    public sealed class DogAssetImporter : AssetPostprocessor
    {
        private const string TargetPrefix = "Assets/Resources/Models/Dog/";

        private void OnPreprocessModel()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith(TargetPrefix)) return;

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null) return;

            bool isRiggedDog = normalized.ToLowerInvariant().Contains("coban_kopegi");
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = isRiggedDog ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith(TargetPrefix)) return;

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.filterMode = UnityEngine.FilterMode.Bilinear;
        }
    }
}
