using System;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Scene/Asset catalog mapping seed ItemDefinition IDs to their corresponding CropDefinition.
    /// </summary>
    [CreateAssetMenu(fileName = "CropDatabase", menuName = "Valley of Legacy/Farming/Crop Database")]
    public class CropDatabase : ScriptableObject
    {
        [SerializeField] private CropDefinition[] _crops = Array.Empty<CropDefinition>();

        public CropDefinition[] Crops => _crops;

        public CropDefinition FindBySeedId(string seedItemId)
        {
            if (string.IsNullOrEmpty(seedItemId) || _crops == null) return null;

            for (int i = 0; i < _crops.Length; i++)
            {
                CropDefinition crop = _crops[i];
                if (crop != null && crop.SeedItem != null &&
                    string.Equals(crop.SeedItem.Id, seedItemId, StringComparison.OrdinalIgnoreCase))
                {
                    return crop;
                }
            }
            return null;
        }

        /// <summary>
        /// Finds a crop definition matching either its dedicated SeedItem ID (e.g. "tomato_seed")
        /// or its harvested crop ItemDefinition ID (e.g. "tomato", "wheat", "barley", "corn", "sugarcane"),
        /// allowing players to replant harvested crops directly after withdrawing them from the Silo.
        /// </summary>
        public CropDefinition FindBySeedOrHarvestItemId(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || _crops == null) return null;

            CropDefinition bySeed = FindBySeedId(itemId);
            if (bySeed != null) return bySeed;

            for (int i = 0; i < _crops.Length; i++)
            {
                CropDefinition crop = _crops[i];
                if (crop != null && crop.HarvestItem != null &&
                    string.Equals(crop.HarvestItem.Id, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    return crop;
                }
            }
            return null;
        }

        public CropDefinition FindByCropId(string cropId)
        {
            if (string.IsNullOrEmpty(cropId) || _crops == null) return null;

            for (int i = 0; i < _crops.Length; i++)
            {
                CropDefinition crop = _crops[i];
                if (crop != null && string.Equals(crop.CropId, cropId, StringComparison.OrdinalIgnoreCase))
                {
                    return crop;
                }
            }
            return null;
        }

        public void SetCrops(CropDefinition[] crops)
        {
            _crops = crops ?? Array.Empty<CropDefinition>();
        }
    }
}
