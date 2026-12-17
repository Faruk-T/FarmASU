using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared 3D Order Board ("Sipariş Panosu") prefab under Resources/Environment
    /// so StarterFarmBootstrap spawns the custom modeled prefab in Play Mode and standalone builds.
    /// </summary>
    [CreateAssetMenu(fileName = "OrderBoardAssetConfig", menuName = "Valley of Legacy/Environment/Order Board Asset Config")]
    public class OrderBoardAssetConfig : ScriptableObject
    {
        public GameObject OrderBoardPrefab;
    }
}
