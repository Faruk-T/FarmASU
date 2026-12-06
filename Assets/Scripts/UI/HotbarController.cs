using System;
using FarmASU.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Controls the on-screen 8-slot Hotbar UI.
    /// Bridges InventoryController data to HotbarSlotUI views.
    /// Supports number keys (1-8), mouse scroll wheel, and direct slot clicking.
    /// </summary>
    public class HotbarController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private InventoryController _inventory;
        [SerializeField] private ItemDatabase _itemDatabase;
        [SerializeField] private HotbarSlotUI[] _slotViews;

        [Header("Configuration")]
        [Tooltip("Number of slots displayed on the active hotbar.")]
        [SerializeField] private int _hotbarSize = 8;

        private int _selectedSlotIndex = 0;

        public int SelectedSlotIndex => _selectedSlotIndex;
        public int HotbarSize => _hotbarSize;
        public ItemDatabase ItemDatabase => _itemDatabase;

        /// <summary>
        /// Fired whenever the active selected slot changes. Parameters: (slotIndex, slot, itemDef)
        /// </summary>
        public event Action<int, InventorySlot, ItemDefinition> OnSelectedSlotChanged;

        private void Start()
        {
            if (_inventory == null)
            {
                _inventory = FindAnyObjectByType<InventoryController>();
            }

            if (_itemDatabase == null)
            {
                _itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
            }

            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated += HandleInventoryUpdated;
                _inventory.OnSlotChanged += OnInventorySlotChanged;
            }

            InitializeSlots();
            RefreshAllSlots();
            NotifySelectionChanged();
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= HandleInventoryUpdated;
                _inventory.OnSlotChanged -= OnInventorySlotChanged;
            }

            if (_slotViews != null)
            {
                for (int i = 0; i < _slotViews.Length; i++)
                {
                    if (_slotViews[i] != null)
                    {
                        _slotViews[i].OnSlotClicked -= SelectSlot;
                    }
                }
            }
        }

        private void Update()
        {
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen)
            {
                return;
            }

            HandleSlotSelectionInput();
        }

        private void InitializeSlots()
        {
            if (_slotViews == null) return;

            for (int i = 0; i < _slotViews.Length; i++)
            {
                if (_slotViews[i] != null)
                {
                    _slotViews[i].Initialize(i, (i + 1).ToString());
                    _slotViews[i].OnSlotClicked -= SelectSlot;
                    _slotViews[i].OnSlotClicked += SelectSlot;
                    _slotViews[i].OnHoverChanged -= HandleSlotHover;
                    _slotViews[i].OnHoverChanged += HandleSlotHover;
                }
            }
        }

        private void HandleSlotHover(HotbarSlotUI slot, bool entered)
        {
            ItemHoverTooltip tip = ItemHoverTooltip.Ensure(transform);
            if (tip == null) return;
            if (!entered || slot == null || slot.CurrentItem == null)
            {
                tip.Hide();
                return;
            }

            Vector2 pos = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            tip.Show(slot.CurrentItem, slot.CurrentSlot.Durability, pos);
        }

        private void HandleSlotSelectionInput()
        {
            if (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind) return;

            if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar1)) SelectSlot(0);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar2)) SelectSlot(1);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar3)) SelectSlot(2);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar4)) SelectSlot(3);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar5)) SelectSlot(4);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar6)) SelectSlot(5);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar7)) SelectSlot(6);
            else if (KeybindingsModalUI.WasActionPressedThisFrame(KeybindingsModalUI.BindActionId.Hotbar8)) SelectSlot(7);

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.05f)
                {
                    int prev = (_selectedSlotIndex - 1 + _hotbarSize) % _hotbarSize;
                    SelectSlot(prev);
                }
                else if (scroll < -0.05f)
                {
                    int next = (_selectedSlotIndex + 1) % _hotbarSize;
                    SelectSlot(next);
                }
            }
        }

        public void SelectSlot(int index)
        {
            if (index < 0 || index >= _hotbarSize) return;

            _selectedSlotIndex = index;
            RefreshAllSlots();
            NotifySelectionChanged();
        }

        public void RefreshAllSlots()
        {
            if (_slotViews == null) return;

            for (int i = 0; i < _slotViews.Length; i++)
            {
                UpdateSlotView(i);
            }
        }

        private void HandleInventoryUpdated()
        {
            RefreshAllSlots();
            NotifySelectionChanged();
        }

        private void OnInventorySlotChanged(int index, InventorySlot slot)
        {
            if (index < _hotbarSize)
            {
                UpdateSlotView(index);
                if (index == _selectedSlotIndex)
                {
                    NotifySelectionChanged();
                }
                else
                {
                    InventorySlot currentSlot = (_inventory != null && _selectedSlotIndex < _inventory.SlotCount)
                        ? _inventory.GetSlot(_selectedSlotIndex)
                        : new InventorySlot(string.Empty, 0);

                    if (currentSlot.IsEmpty && !slot.IsEmpty)
                    {
                        SelectSlot(index);
                    }
                }
            }
        }

        private void UpdateSlotView(int index)
        {
            if (index < 0 || _slotViews == null || index >= _slotViews.Length) return;

            HotbarSlotUI slotView = _slotViews[index];
            if (slotView == null) return;

            InventorySlot slot = (_inventory != null && index < _inventory.SlotCount)
                ? _inventory.GetSlot(index)
                : new InventorySlot(string.Empty, 0);

            ItemDefinition itemDef = (!slot.IsEmpty && _itemDatabase != null)
                ? _itemDatabase.GetItem(slot.ItemId)
                : null;

            bool isSelected = (index == _selectedSlotIndex);
            slotView.SetSlot(slot, itemDef, isSelected);
        }

        private void NotifySelectionChanged()
        {
            InventorySlot slot = (_inventory != null && _selectedSlotIndex < _inventory.SlotCount)
                ? _inventory.GetSlot(_selectedSlotIndex)
                : new InventorySlot(string.Empty, 0);

            ItemDefinition itemDef = (!slot.IsEmpty && _itemDatabase != null)
                ? _itemDatabase.GetItem(slot.ItemId)
                : null;

            OnSelectedSlotChanged?.Invoke(_selectedSlotIndex, slot, itemDef);
        }

        public void SetHudVisible(bool visible)
        {
            CanvasGroup group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = visible ? 1f : 0f;
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }

        public (InventorySlot slot, ItemDefinition itemDef) GetSelectedItem()
        {
            InventorySlot slot = (_inventory != null && _selectedSlotIndex < _inventory.SlotCount)
                ? _inventory.GetSlot(_selectedSlotIndex)
                : new InventorySlot(string.Empty, 0);

            ItemDefinition itemDef = (!slot.IsEmpty && _itemDatabase != null)
                ? _itemDatabase.GetItem(slot.ItemId)
                : null;

            return (slot, itemDef);
        }
    }
}
