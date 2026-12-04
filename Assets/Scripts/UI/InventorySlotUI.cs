using System;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Interactive slot widget used inside InventoryScreenUI ("ÇANTA") for both the 32-slot grid
    /// and the bottom "Hızlı Erişim" quick-access bar.
    /// Supports Click, Shift+Click, Right-Click split, Hover, and full Drag & Drop!
    /// </summary>
    public class InventorySlotUI : MonoBehaviour,
        IPointerClickHandler,
        IPointerEnterHandler,
        IPointerExitHandler,
        IBeginDragHandler,
        IDragHandler,
        IEndDragHandler,
        IDropHandler
    {
        [Header("UI References")]
        [SerializeField] private Image _slotBackground;
        [SerializeField] private Image _selectionBorder;
        [SerializeField] private Image _itemIcon;
        [SerializeField] private TextMeshProUGUI _quantityText;
        [SerializeField] private CanvasGroup _contentCanvasGroup;

        private int _inventoryIndex;
        private bool _isQuickAccessSlot;
        private bool _isSelected;
        private bool _isHovered;
        private InventorySlot _currentSlot;
        private ItemDefinition _currentItem;

        public int InventoryIndex => _inventoryIndex;
        public bool IsQuickAccessSlot => _isQuickAccessSlot;
        public InventorySlot CurrentSlot => _currentSlot;
        public ItemDefinition CurrentItem => _currentItem;

        public event Action<InventorySlotUI, PointerEventData> OnClicked;
        public event Action<InventorySlotUI> OnHovered;
        public event Action<InventorySlotUI, PointerEventData> OnDragStarted;
        public event Action<PointerEventData> OnDragging;
        public event Action<InventorySlotUI, PointerEventData> OnDragEnded;
        public event Action<InventorySlotUI, PointerEventData> OnDroppedOn;

        public void Initialize(int inventoryIndex, bool isQuickAccessSlot)
        {
            _inventoryIndex = inventoryIndex;
            _isQuickAccessSlot = isQuickAccessSlot;
        }

        public void Bind(InventorySlot slot, ItemDefinition itemDef, bool isSelected, bool dimmedByFilter = false)
        {
            _currentSlot = slot;
            _currentItem = itemDef;
            _isSelected = isSelected;

            if (_quantityText != null)
            {
                InventoryDetailTypography.ApplyQuantityStyle(_quantityText);
            }

            if (_selectionBorder != null)
            {
                _selectionBorder.gameObject.SetActive(isSelected);
                if (isSelected)
                {
                    _selectionBorder.color = UITheme.SlotSelectedGold;
                }
            }

            if (_contentCanvasGroup != null)
            {
                _contentCanvasGroup.alpha = dimmedByFilter ? 0.28f : 1.0f;
            }

            RefreshBackground();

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
                return;
            }

            if (_itemIcon != null)
            {
                _itemIcon.gameObject.SetActive(true);
                _itemIcon.sprite = itemDef.Icon;
                _itemIcon.color = Color.white;
            }

            if (_quantityText != null)
            {
                if (slot.Quantity > 1)
                {
                    _quantityText.gameObject.SetActive(true);
                    _quantityText.text = $"x{slot.Quantity}";
                }
                else
                {
                    _quantityText.gameObject.SetActive(false);
                    _quantityText.text = string.Empty;
                }
            }
        }

        public void SetDraggingVisual(bool dragging)
        {
            if (_contentCanvasGroup != null)
            {
                _contentCanvasGroup.alpha = dragging ? 0.35f : 1.0f;
            }
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            OnClicked?.Invoke(this, eventData);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isHovered = true;
            RefreshBackground();
            OnHovered?.Invoke(this);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isHovered = false;
            RefreshBackground();
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (_currentSlot.IsEmpty || _currentItem == null) return;
            OnDragStarted?.Invoke(this, eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            OnDragging?.Invoke(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            OnDragEnded?.Invoke(this, eventData);
        }

        public void OnDrop(PointerEventData eventData)
        {
            OnDroppedOn?.Invoke(this, eventData);
        }

        private void RefreshBackground()
        {
            if (_slotBackground == null) return;

            if (_isSelected)
            {
                _slotBackground.color = UITheme.SlotSelectedBg;
            }
            else if (_isHovered)
            {
                _slotBackground.color = UITheme.SlotHoverBg;
            }
            else
            {
                _slotBackground.color = UITheme.SlotNormalBg;
            }
        }
    }
}
