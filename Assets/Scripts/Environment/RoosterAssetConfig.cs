using FarmASU.Farming.Animals;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Rooster ("Horoz") prefab, UI icon sprite, and AnimalDefinition under
    /// Resources/Environment so BuildMenuUI ("HAYVANLAR") spawns the exact Blender rooster.
    /// </summary>
    [CreateAssetMenu(fileName = "RoosterAssetConfig", menuName = "Valley of Legacy/Environment/Rooster Asset Config")]
    public class RoosterAssetConfig : ScriptableObject
    {
        public GameObject RoosterPrefab;
        public Sprite RoosterIcon;
        public AnimalDefinition RoosterDefinition;
        public Vector3 WorldSize = new Vector3(0.36f, 0.67f, 0.76f);
    }
}
