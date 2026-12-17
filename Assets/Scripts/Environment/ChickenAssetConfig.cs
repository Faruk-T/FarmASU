using FarmASU.Farming.Animals;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Chicken ("Tavuk") prefab, UI icon sprite, and AnimalDefinition under
    /// Resources/Environment so BuildMenuUI ("HAYVANLAR") and chicken coops spawn the exact rigged Blender chicken.
    /// </summary>
    [CreateAssetMenu(fileName = "ChickenAssetConfig", menuName = "Valley of Legacy/Environment/Chicken Asset Config")]
    public class ChickenAssetConfig : ScriptableObject
    {
        public GameObject ChickenPrefab;
        public Sprite ChickenIcon;
        public AnimalDefinition ChickenDefinition;
        public Vector3 WorldSize = new Vector3(0.32f, 0.58f, 0.56f);
    }
}
