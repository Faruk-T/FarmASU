using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores a shared custom 3D Production Building prefab (Mandıra / Fırın), its studio UI icon sprite,
    /// and exact WorldSize under Resources/Environment so BuildMenuUI ("YAPILAR") and ProductionMachineCatalog
    /// spawn the exact Blender building seamlessly.
    /// </summary>
    [CreateAssetMenu(fileName = "ProductionBuildingAssetConfig", menuName = "Valley of Legacy/Environment/Production Building Asset Config")]
    public class ProductionBuildingAssetConfig : ScriptableObject
    {
        public GameObject BuildingPrefab;
        public Sprite BuildingIcon;
        public Vector3 WorldSize = new Vector3(4.0f, 3.0f, 4.0f);
    }
}
