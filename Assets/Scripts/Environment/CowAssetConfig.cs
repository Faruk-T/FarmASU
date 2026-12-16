using FarmASU.Farming.Animals;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Cow ("İnek") prefab, UI icon sprite, and AnimalDefinition under
    /// Resources/Environment so BuildMenuUI ("HAYVANLAR") and animal pens spawn the exact Blender Holstein cow.
    /// </summary>
    [CreateAssetMenu(fileName = "CowAssetConfig", menuName = "Valley of Legacy/Environment/Cow Asset Config")]
    public class CowAssetConfig : ScriptableObject
    {
        public GameObject CowPrefab;
        public Sprite CowIcon;
        public AnimalDefinition CowDefinition;
        public Vector3 WorldSize = new Vector3(0.82f, 1.52f, 2.65f);
    }
}
