using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the custom baked ruined farm pickup truck prefab & icon sprite
    /// (Assets/Resources/Environment/RuinedCarAssetConfig.asset) so LivingWorldNatureSpawner
    /// and RuinedCarRepairUI load it automatically in both Editor Play Mode and builds.
    /// </summary>
    public class RuinedCarAssetConfig : ScriptableObject
    {
        public GameObject CarPrefab;
        public Sprite CarIcon;
        public Vector3 WorldSize = new Vector3(2.12f, 1.98f, 4.78f);

        [Header("Repaired Drivable Truck (tamirliaraba.blend)")]
        public GameObject RepairedCarPrefab;
        public Sprite RepairedCarIcon;
    }
}
