using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Attached to every player-placed structure (from BuildMenuUI) so it can be:
    /// 1) Highlighted and picked up in Remove Mode ([X]) as a placeable item directly into the player's hand/inventory!
    /// 2) Persisted and restored cleanly by SaveManager across play sessions.
    /// </summary>
    public class RemovableStructure : MonoBehaviour
    {
        [SerializeField] private string _structureId;
        [SerializeField] private string _displayName;

        public string StructureId => _structureId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? gameObject.name : _displayName;

        public void Configure(string structureId, string displayName)
        {
            _structureId = structureId;
            _displayName = displayName;
        }

        /// <summary>
        /// Packs this structure into a placeable ItemDefinition ('packed_<id>') and adds 1 to the player's inventory/hotbar.
        /// Returns true if successfully packed into inventory or Barn.
        /// </summary>
        public bool PackIntoInventory(BuildMenuUI buildMenu, InventoryController inv, out ItemDefinition packedItem)
        {
            packedItem = buildMenu != null
                ? buildMenu.GetOrCreatePackedStructureItem(_structureId, _displayName)
                : null;

            if (packedItem == null || inv == null) return false;

            int unadded = inv.TryAddItem(packedItem, 1);
            if (unadded > 0)
            {
                FarmStorageManager storage = FarmStorageManager.Instance;
                if (storage != null)
                {
                    unadded = storage.TryDeposit(FarmStorageKind.Barn, packedItem.Id, unadded);
                }
            }

            return unadded == 0;
        }
    }
}
