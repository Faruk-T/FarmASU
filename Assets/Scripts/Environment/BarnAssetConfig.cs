using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Barn ("Ambar") prefab under Resources/Environment
    /// so BuildMenuUI, StarterFarmBootstrap, and SaveManager spawn the new Barn prefab seamlessly.
    /// </summary>
    [CreateAssetMenu(fileName = "BarnAssetConfig", menuName = "Valley of Legacy/Environment/Barn Asset Config")]
    public class BarnAssetConfig : ScriptableObject
    {
        public GameObject BarnPrefab;
        public Vector3 WorldSize = new Vector3(7.25f, 6.45f, 11.30f);
    }
}
