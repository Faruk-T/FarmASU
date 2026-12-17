using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Animal Barn ("Hayvan Ahırı") prefab under Resources/Environment
    /// so BuildMenuUI, FarmAnimalsAndFeedMillSetupUtility, and SaveManager spawn the new Animal Barn seamlessly.
    /// </summary>
    [CreateAssetMenu(fileName = "AnimalBarnAssetConfig", menuName = "Valley of Legacy/Environment/Animal Barn Asset Config")]
    public class AnimalBarnAssetConfig : ScriptableObject
    {
        public GameObject AnimalBarnPrefab;
        public Vector3 WorldSize = new Vector3(10.35f, 7.05f, 10.95f);
    }
}
