using FarmASU.Farming.Animals;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores the shared custom 3D Sheep ("Koyun") prefab, UI icon sprite, and AnimalDefinition under
    /// Resources/Environment so BuildMenuUI ("HAYVANLAR") and animal pens spawn the exact Blender sheep.
    /// </summary>
    [CreateAssetMenu(fileName = "SheepAssetConfig", menuName = "Valley of Legacy/Environment/Sheep Asset Config")]
    public class SheepAssetConfig : ScriptableObject
    {
        public GameObject SheepPrefab;
        public Sprite SheepIcon;
        public AnimalDefinition SheepDefinition;
        public Vector3 WorldSize = new Vector3(0.57f, 1.07f, 1.41f);
    }
}
