using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Beehive ("Arı Kovanı") prefab, rigged Honeybee ("Arı") prefab,
    /// and UI icon sprite under Resources/Environment so BuildMenuUI ("HAYVANLAR") places the
    /// exact Blender beehive with an autonomous, animated honeybee colony.
    /// </summary>
    [CreateAssetMenu(fileName = "BeehiveAssetConfig", menuName = "Valley of Legacy/Environment/Beehive Asset Config")]
    public class BeehiveAssetConfig : ScriptableObject
    {
        public GameObject BeehivePrefab;
        public GameObject BeePrefab;
        public Sprite BeehiveIcon;
        public Vector3 WorldSize = new Vector3(0.77f, 1.12f, 0.82f);
    }
}
