using System;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Stores direct prefab references to the thick-trunk URP trees from Assets/Realistic Tree/Prefabs/URP
    /// inside Resources/Environment/ValleyTreeAssetConfig so both Editor Play Mode and standalone builds
    /// spawn the realistic thick Chestnut, Ash, Great Ash, Willow, and mature Spruce trees automatically.
    /// </summary>
    public class ValleyTreeAssetConfig : ScriptableObject
    {
        [Tooltip("Primary thick-trunk choppable trees (Chestnut 5-8, Ash 5-8, Weeping Willow 5 & 8).")]
        public GameObject[] ThickValleyTreePrefabs = Array.Empty<GameObject>();

        [Tooltip("Majestic ancient landmark trees (The Great Ash Tree) placed on outer corners & hills.")]
        public GameObject[] HeroTreePrefabs = Array.Empty<GameObject>();

        [Tooltip("Outer foothill & mountain slope trees (thick Chestnut, Ash, Great Ash & mature Spruce).")]
        public GameObject[] SlopeTreePrefabs = Array.Empty<GameObject>();

        [Tooltip("Custom 1:1 Blender tree prefabs (Akasya, Meşe, Ladin) randomly distributed across the valley & hills.")]
        public GameObject[] CustomBlenderTreePrefabs = Array.Empty<GameObject>();
    }
}
