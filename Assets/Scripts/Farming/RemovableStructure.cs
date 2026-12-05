using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Attached to every player-placed structure (from BuildMenuUI) so it can be cleanly
    /// highlighted and removed in Build Remove Mode ([X]) with a 100% full refund.
    /// </summary>
    public class RemovableStructure : MonoBehaviour
    {
        [SerializeField] private string _structureId;
        [SerializeField] private string _displayName;
        [SerializeField] private int _woodCost;
        [SerializeField] private int _stoneCost;
        [SerializeField] private int _wheatCost;
        [SerializeField] private int _goldCost;
        [SerializeField] private string _inventoryItemId;
        [SerializeField] private int _inventoryItemCost;

        public string StructureId => _structureId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? gameObject.name : _displayName;

        public void ConfigureRefund(
            string structureId,
            string displayName,
            int woodCost,
            int stoneCost,
            int wheatCost,
            int goldCost,
            string inventoryItemId,
            int inventoryItemCost)
        {
            _structureId = structureId;
            _displayName = displayName;
            _woodCost = Mathf.Max(0, woodCost);
            _stoneCost = Mathf.Max(0, stoneCost);
            _wheatCost = Mathf.Max(0, wheatCost);
            _goldCost = Mathf.Max(0, goldCost);
            _inventoryItemId = inventoryItemId;
            _inventoryItemCost = Mathf.Max(0, inventoryItemCost);
        }

        /// <summary>
        /// Refunds 100% of the resources & gold spent to place this structure and returns a summary string.
        /// </summary>
        public string GrantFullRefund(InventoryController inv, ItemDatabase db, ClockAndGoldHUD goldHud)
        {
            if (db == null) db = Resources.Load<ItemDatabase>("ItemDatabase");

            var parts = new System.Collections.Generic.List<string>();

            if (!GameTestMode.FreeBuildAndCraftMaterials)
            {
                if (_goldCost > 0 && goldHud != null)
                {
                    goldHud.AddGold(_goldCost);
                    parts.Add($"+{_goldCost}g");
                }

                RefundInventoryItem(inv, db, "wood", _woodCost, "Odun", parts);
                RefundInventoryItem(inv, db, "stone", _stoneCost, "Taş", parts);
                RefundInventoryItem(inv, db, "wheat", _wheatCost, "Buğday", parts);
            }

            // Inventory items consumed per placement (e.g. soil_untilled) are ALWAYS refunded 100%
            if (!string.IsNullOrEmpty(_inventoryItemId) && _inventoryItemCost > 0)
            {
                ItemDefinition def = db != null ? db.GetItem(_inventoryItemId) : null;
                string label = def != null ? def.DisplayName : _inventoryItemId;
                RefundInventoryItem(inv, db, _inventoryItemId, _inventoryItemCost, label, parts);
            }

            return parts.Count > 0 ? $" ({string.Join(", ", parts)} iade)" : " (%100 iade)";
        }

        private static void RefundInventoryItem(
            InventoryController inv,
            ItemDatabase db,
            string itemId,
            int qty,
            string fallbackLabel,
            System.Collections.Generic.List<string> parts)
        {
            if (qty <= 0 || inv == null || db == null) return;
            ItemDefinition def = db.GetItem(itemId);
            if (def == null) return;

            int unadded = inv.TryAddItem(def, qty);
            if (unadded > 0)
            {
                FarmStorageManager storage = FarmStorageManager.Instance;
                if (storage != null)
                {
                    FarmStorageKind kind = FarmStorageManager.GetPreferredStorage(def);
                    storage.TryDeposit(kind, def.Id, unadded);
                }
            }

            parts.Add($"+{qty} {def.DisplayName ?? fallbackLabel}");
        }
    }
}
