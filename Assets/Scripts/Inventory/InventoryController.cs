using System;
using UnityEngine;

namespace FarmASU.Inventory
{
    /// <summary>
    /// Player-facing inventory component.
    /// Bridges the pure C# InventoryState model to Unity lifecycle, inspector, UI drag/drop, and events.
    /// </summary>
    public class InventoryController : MonoBehaviour
    {
        [Header("Configuration")]
        [Tooltip("Total number of inventory slots (default 32 = 8x4 grid).")]
        [SerializeField] private int _capacity = InventoryState.DefaultCapacity;

        [Header("Runtime State (Debug Only)")]
        [SerializeField] private InventoryState _state;

        /// <summary>
        /// Fired whenever a specific slot changes. Parameters: (slotIndex, newSlot)
        /// </summary>
        public event Action<int, InventorySlot> OnSlotChanged;

        /// <summary>
        /// Fired whenever any change occurs in the inventory.
        /// </summary>
        public event Action OnInventoryUpdated;

        /// <summary>
        /// Fired when an item is added via TryAddItem. Parameters: (item, addedQuantity, rejectedQuantity)
        /// </summary>
        public event Action<ItemDefinition, int, int> OnItemAddAttempted;

        public int SlotCount => _state != null ? _state.SlotCount : _capacity;

        private void Awake()
        {
            EnsureInitialized();
        }

        public void EnsureCapacity(int minCapacity)
        {
            if (_capacity < minCapacity)
            {
                _capacity = minCapacity;
            }

            if (_state == null)
            {
                _state = new InventoryState(_capacity);
            }
            else
            {
                _state.EnsureCapacity(_capacity);
            }
        }

        private void EnsureInitialized()
        {
            if (_state == null)
            {
                _state = new InventoryState(_capacity);
            }
            else if (_state.SlotCount < _capacity)
            {
                _state.EnsureCapacity(_capacity);
            }
        }

        /// <summary>
        /// Attempts to add an item into the inventory.
        /// Returns remaining unadded count (0 if fully added).
        /// </summary>
        public int TryAddItem(ItemDefinition item, int quantity)
        {
            EnsureInitialized();

            int unadded = _state.TryAddItem(item, quantity);
            int added = Mathf.Max(0, quantity - unadded);

            if (added > 0)
            {
                OnInventoryUpdated?.Invoke();
            }

            OnItemAddAttempted?.Invoke(item, added, unadded);
            return unadded;
        }

        /// <summary>
        /// Removes a quantity of an item from the inventory.
        /// </summary>
        public bool RemoveItem(string itemId, int quantity)
        {
            if (_state == null) return false;

            bool success = _state.RemoveItem(itemId, quantity);
            if (success)
            {
                OnInventoryUpdated?.Invoke();
            }

            return success;
        }

        public int CountItem(string itemId) => _state != null ? _state.CountItem(itemId) : 0;

        public bool HasItem(string itemId, int quantity = 1) => _state != null && _state.HasItem(itemId, quantity);

        public InventorySlot GetSlot(int index)
        {
            EnsureInitialized();
            return _state.GetSlot(index);
        }

        public void SetSlot(int index, InventorySlot slot)
        {
            EnsureInitialized();
            _state.SetSlot(index, slot);
            OnSlotChanged?.Invoke(index, slot);
            OnInventoryUpdated?.Invoke();
        }

        /// <summary>
        /// Swaps two slots, or merges stacks if both hold the same stackable item.
        /// Used by drag-and-drop and click-move in InventoryScreenUI.
        /// </summary>
        public bool SwapOrMergeSlots(int fromIndex, int toIndex, ItemDatabase itemDatabase)
        {
            EnsureInitialized();
            if (fromIndex == toIndex) return false;
            if (fromIndex < 0 || fromIndex >= SlotCount || toIndex < 0 || toIndex >= SlotCount) return false;

            InventorySlot fromSlot = _state.GetSlot(fromIndex);
            InventorySlot toSlot = _state.GetSlot(toIndex);

            if (fromSlot.IsEmpty && toSlot.IsEmpty) return false;

            // Merge stacks if identical item and stackable
            if (!fromSlot.IsEmpty && !toSlot.IsEmpty &&
                string.Equals(fromSlot.ItemId, toSlot.ItemId, StringComparison.OrdinalIgnoreCase))
            {
                int maxStack = 99;
                if (itemDatabase != null)
                {
                    ItemDefinition def = itemDatabase.GetItem(toSlot.ItemId);
                    if (def != null) maxStack = def.MaxStack;
                }

                if (toSlot.Quantity < maxStack)
                {
                    int space = maxStack - toSlot.Quantity;
                    int transfer = Mathf.Min(space, fromSlot.Quantity);
                    toSlot.Quantity += transfer;
                    fromSlot.Quantity -= transfer;
                    if (fromSlot.Quantity <= 0)
                    {
                        fromSlot.Clear();
                    }

                    _state.SetSlot(fromIndex, fromSlot);
                    _state.SetSlot(toIndex, toSlot);
                    OnSlotChanged?.Invoke(fromIndex, fromSlot);
                    OnSlotChanged?.Invoke(toIndex, toSlot);
                    OnInventoryUpdated?.Invoke();
                    return true;
                }
            }

            // Otherwise swap
            _state.SetSlot(fromIndex, toSlot);
            _state.SetSlot(toIndex, fromSlot);
            OnSlotChanged?.Invoke(fromIndex, toSlot);
            OnSlotChanged?.Invoke(toIndex, fromSlot);
            OnInventoryUpdated?.Invoke();
            return true;
        }

        /// <summary>
        /// Splits half of a stack from sourceIndex into the first empty slot (or into targetIndex if empty).
        /// </summary>
        public bool SplitStack(int sourceIndex, int targetIndex = -1)
        {
            EnsureInitialized();
            if (sourceIndex < 0 || sourceIndex >= SlotCount) return false;

            InventorySlot src = _state.GetSlot(sourceIndex);
            if (src.IsEmpty || src.Quantity <= 1) return false;

            int destIndex = targetIndex;
            if (destIndex < 0 || destIndex >= SlotCount || !_state.GetSlot(destIndex).IsEmpty)
            {
                destIndex = -1;
                for (int i = 0; i < SlotCount; i++)
                {
                    if (_state.GetSlot(i).IsEmpty)
                    {
                        destIndex = i;
                        break;
                    }
                }
            }

            if (destIndex < 0) return false;

            int splitAmount = src.Quantity / 2;
            src.Quantity -= splitAmount;
            InventorySlot dst = new InventorySlot(src.ItemId, splitAmount, src.Durability);

            _state.SetSlot(sourceIndex, src);
            _state.SetSlot(destIndex, dst);
            OnSlotChanged?.Invoke(sourceIndex, src);
            OnSlotChanged?.Invoke(destIndex, dst);
            OnInventoryUpdated?.Invoke();
            return true;
        }

        /// <summary>
        /// Shift+Click quick transfer between Hotbar range [0..hotbarSize-1] and Backpack range [hotbarSize..SlotCount-1].
        /// </summary>
        public bool QuickTransferSlot(int sourceIndex, int hotbarSize, ItemDatabase itemDatabase)
        {
            EnsureInitialized();
            if (sourceIndex < 0 || sourceIndex >= SlotCount) return false;

            InventorySlot src = _state.GetSlot(sourceIndex);
            if (src.IsEmpty) return false;

            int destStart = sourceIndex < hotbarSize ? hotbarSize : 0;
            int destEnd = sourceIndex < hotbarSize ? SlotCount : Mathf.Min(hotbarSize, SlotCount);

            int maxStack = 99;
            if (itemDatabase != null)
            {
                ItemDefinition def = itemDatabase.GetItem(src.ItemId);
                if (def != null) maxStack = def.MaxStack;
            }

            bool changed = false;

            // Pass 1: Merge into matching partial stacks in target range
            for (int i = destStart; i < destEnd && src.Quantity > 0; i++)
            {
                InventorySlot dst = _state.GetSlot(i);
                if (!dst.IsEmpty && string.Equals(dst.ItemId, src.ItemId, StringComparison.OrdinalIgnoreCase) && dst.Quantity < maxStack)
                {
                    int space = maxStack - dst.Quantity;
                    int move = Mathf.Min(space, src.Quantity);
                    dst.Quantity += move;
                    src.Quantity -= move;
                    _state.SetSlot(i, dst);
                    OnSlotChanged?.Invoke(i, dst);
                    changed = true;
                }
            }

            // Pass 2: Place remaining into first empty slot in target range
            for (int i = destStart; i < destEnd && src.Quantity > 0; i++)
            {
                InventorySlot dst = _state.GetSlot(i);
                if (dst.IsEmpty)
                {
                    int move = Mathf.Min(maxStack, src.Quantity);
                    dst = new InventorySlot(src.ItemId, move, src.Durability);
                    src.Quantity -= move;
                    _state.SetSlot(i, dst);
                    OnSlotChanged?.Invoke(i, dst);
                    changed = true;
                }
            }

            if (changed)
            {
                if (src.Quantity <= 0) src.Clear();
                _state.SetSlot(sourceIndex, src);
                OnSlotChanged?.Invoke(sourceIndex, src);
                OnInventoryUpdated?.Invoke();
            }

            return changed;
        }

        /// <summary>
        /// Returns an isolated snapshot of the active inventory state.
        /// </summary>
        public InventoryState GetStateCopy()
        {
            EnsureInitialized();
            return _state.Clone();
        }

        /// <summary>
        /// Restores inventory state from a saved or cloned state.
        /// </summary>
        public void LoadState(InventoryState newState)
        {
            if (newState == null) return;
            _state = newState.Clone();
            _state.EnsureCapacity(_capacity);
            OnInventoryUpdated?.Invoke();
        }

        /// <summary>
        /// Clears all inventory contents.
        /// </summary>
        public void Clear()
        {
            if (_state == null) return;
            _state.Clear();
            OnInventoryUpdated?.Invoke();
        }

        /// <summary>
        /// Removes quantity from a slot without spawning a world pickup (player discard from UI).
        /// </summary>
        public bool DiscardFromSlot(int slotIndex, int quantity = 1)
        {
            EnsureInitialized();
            if (slotIndex < 0 || slotIndex >= SlotCount || quantity <= 0)
            {
                return false;
            }

            InventorySlot slot = _state.GetSlot(slotIndex);
            if (slot.IsEmpty)
            {
                return false;
            }

            int removeCount = Mathf.Min(quantity, slot.Quantity);
            slot.Quantity -= removeCount;
            if (slot.Quantity <= 0)
            {
                slot.Clear();
            }

            SetSlot(slotIndex, slot);
            return true;
        }

        /// <summary>
        /// Spends one use of a breakable tool in the given slot.
        /// Returns true when the item is a breakable tool. brokenName is set when it is removed.
        /// </summary>
        public bool TryWearTool(int slotIndex, out string brokenName)
        {
            brokenName = null;
            EnsureInitialized();
            if (slotIndex < 0 || slotIndex >= SlotCount) return false;

            InventorySlot slot = _state.GetSlot(slotIndex);
            if (slot.IsEmpty) return false;

            int max = ToolDurability.MaxUses(slot.ItemId);
            if (max <= 0) return false;

            int left = slot.Durability <= 0 ? max : slot.Durability;
            left -= 1;
            if (left <= 0)
            {
                brokenName = slot.ItemId;
                slot.Clear();
                SetSlot(slotIndex, slot);
                return true;
            }

            slot.Durability = left;
            SetSlot(slotIndex, slot);
            return true;
        }
    }
}
