using UnityEditor;

namespace FarmASU.Editor
{
    /// <summary>
    /// Ensures all 1:1 extracted Village Relations & HUD Shortcut sprites under
    /// Assets/Resources/UI/VillageRelations/ are imported as crisp uncompressed Sprites
    /// with full alpha transparency and no NPOT resizing.
    /// </summary>
    public sealed class VillageRelationsSpriteImporter : AssetPostprocessor
    {
        private const string TargetPrefix = "Assets/Resources/UI/VillageRelations/";

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.StartsWith(TargetPrefix)) return;

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = UnityEngine.FilterMode.Bilinear;
            importer.wrapMode = UnityEngine.TextureWrapMode.Clamp;
        }
    }
}
