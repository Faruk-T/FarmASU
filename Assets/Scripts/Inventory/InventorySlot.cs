using System;
using UnityEngine;

namespace FarmASU.Inventory
{
    /// <summary>
    /// Pure C# data structure representing a single slot within an inventory.
    /// Serializable for Unity inspector and future Save/Load systems.
    /// </summary>
    [Serializable]
    public struct InventorySlot
    {
        [Tooltip("Stable string ID of the item residing in this slot.")]
        [SerializeField] private string _itemId;

        [Tooltip("Current stack quantity in this slot.")]
        [SerializeField] private int _quantity;

        [Tooltip("Remaining uses for breakable tools. 0 means undamaged (full).")]
        [SerializeField] private int _durability;

        public InventorySlot(string itemId, int quantity, int durability = 0)
        {
            if (string.IsNullOrEmpty(itemId) || quantity <= 0)
            {
                _itemId = string.Empty;
                _quantity = 0;
                _durability = 0;
            }
            else
            {
                _itemId = itemId;
                _quantity = quantity;
                _durability = Mathf.Max(0, durability);
            }
        }

        public string ItemId
        {
            get => _itemId;
            set => _itemId = value;
        }

        public int Quantity
        {
            get => _quantity;
            set => _quantity = Mathf.Max(0, value);
        }

        /// <summary>
        /// Remaining uses. 0 means the tool has not been damaged yet (treated as full).
        /// </summary>
        public int Durability
        {
            get => _durability;
            set => _durability = Mathf.Max(0, value);
        }

        /// <summary>
        /// True if no item occupies this slot or quantity is zero.
        /// </summary>
        public bool IsEmpty => string.IsNullOrEmpty(_itemId) || _quantity <= 0;

        /// <summary>
        /// Resets the slot to empty state.
        /// </summary>
        public void Clear()
        {
            _itemId = string.Empty;
            _quantity = 0;
            _durability = 0;
        }

        public override string ToString()
        {
            return IsEmpty ? "[Empty]" : $"{_itemId} x{_quantity}";
        }
    }
}
