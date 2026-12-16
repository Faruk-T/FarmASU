using UnityEditor;

namespace FarmASU.Editor
{
    /// <summary>
    /// Ensures the custom 1:1 Apple Tree (elma_agaci.fbx) and Cherry Tree (kiraz_agaci.fbx) models
    /// under Assets/Resources/Models/FruitTrees/ import cleanly with 32-bit index support,
    /// no studio cameras/lights, and crisp URP/Lit materials.
    /// </summary>
    public sealed class FruitTreeModelImporter : AssetPostprocessor
    {
        private const string TargetPrefix = "Assets/Resources/Models/FruitTrees/";

        private void OnPreprocessModel()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith(TargetPrefix)) return;

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null) return;

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.indexFormat = ModelImporterIndexFormat.Auto;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
        }
    }
}
