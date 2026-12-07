using System;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Visual and interactive component for a single slot in the Hotbar UI.
    /// Displays item icon, quantity badge ("x5"), hotkey number ("1"-"8"), and golden selection border.
    /// Supports direct mouse click selection and hover highlight.
    /// </summary>
    public class HotbarSlotUI : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Header("UI References")]
        [SerializeField] private Image _slotBackground;
        [SerializeField] private Image _itemIcon;
        [SerializeField] private TextMeshProUGUI _quantityText;
        [SerializeField] private TextMeshProUGUI _keyNumberText;
        [SerializeField] private Image _selectionHighlight;

        [Header("Colors & Styling")]
        [SerializeField] private Color _normalBgColor = new Color32(188, 162, 126, 255);
        [SerializeField] private Color _hoverBgColor = new Color32(204, 179, 142, 255);
        [SerializeField] private Color _selectedBgColor = new Color32(214, 186, 137, 255);
        [SerializeField] private Color _selectedHighlightColor = new Color32(255, 216, 84, 255);

        private int _slotIndex;
        private bool _isSelected;
        private bool _isHovered;
        private ItemDefinition _currentItem;
        private InventorySlot _currentSlot;

        public int SlotIndex => _slotIndex;
        public ItemDefinition CurrentItem => _currentItem;
        public InventorySlot CurrentSlot => _currentSlot;
        public event Action<int> OnSlotClicked;
        public event Action<HotbarSlotUI, bool> OnHoverChanged;

        public void Initialize(int slotIndex, string keyLabel)
        {
            _slotIndex = slotIndex;
            if (_keyNumberText != null)
            {
                _keyNumberText.text = keyLabel;
            }
        }

        public void SetSlot(InventorySlot slot, ItemDefinition itemDef, bool isSelected)
        {
            _currentSlot = slot;
            _currentItem = itemDef;
            _isSelected = isSelected;

            if (_selectionHighlight != null)
            {
                _selectionHighlight.gameObject.SetActive(isSelected);
                if (isSelected)
                {
                    _selectionHighlight.color = _selectedHighlightColor;
                }
            }

            RefreshBackgroundTint();

            if (slot.IsEmpty || itemDef == null)
            {
                if (_itemIcon != null)
                {
                    _itemIcon.gameObject.SetActive(false);
                    _itemIcon.sprite = null;
                }

                if (_quantityText != null)
                {
                    _quantityText.gameObject.SetActive(false);
                    _quantityText.text = string.Empty;
                }

                ToolDurability.ApplyBar(transform, null, 0);
                return;
            }

            if (_itemIcon != null)
            {
                _itemIcon.gameObject.SetActive(true);
                _itemIcon.sprite = itemDef.Icon;
                _itemIcon.color = itemDef.Icon != null ? Color.white : new Color(0.8f, 0.65f, 0.45f, 0.85f);
            }

            if (_quantityText != null)
            {
                _quantityText.gameObject.SetActive(true);
                _quantityText.text = slot.Quantity > 1 ? $"x{slot.Quantity}" : slot.Quantity.ToString();
            }

            ToolDurability.ApplyBar(transform, itemDef != null ? itemDef.Id : null, slot.Durability);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                OnSlotClicked?.Invoke(_slotIndex);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            RefreshBackgroundTint();
            OnHoverChanged?.Invoke(this, true);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            RefreshBackgroundTint();
            OnHoverChanged?.Invoke(this, false);
        }

        private void OnDisable()
        {
            if (_isHovered)
            {
                _isHovered = false;
                RefreshBackgroundTint();
                OnHoverChanged?.Invoke(this, false);
            }
            if (ItemHoverTooltip.Instance != null) ItemHoverTooltip.Instance.Hide();
        }

        private void RefreshBackgroundTint()
        {
            if (_slotBackground == null) return;

            if (_isSelected)
            {
                _slotBackground.color = _selectedBgColor;
            }
            else if (_isHovered)
            {
                _slotBackground.color = _hoverBgColor;
            }
            else
            {
                _slotBackground.color = _normalBgColor;
            }
        }
    }
}
