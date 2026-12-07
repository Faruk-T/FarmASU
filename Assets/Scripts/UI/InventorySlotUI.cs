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

        private bool _useParchmentColors;
        private Color _parchmentNormal;
        private Color _parchmentHover;
        private Color _parchmentSelected;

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
        public event Action<InventorySlotUI> OnUnhovered;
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

                ToolDurability.ApplyBar(transform, null, 0);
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
                _quantityText.gameObject.SetActive(true);
                _quantityText.text = slot.Quantity > 1 ? $"x{slot.Quantity}" : slot.Quantity.ToString();
            }

            ToolDurability.ApplyBar(transform, itemDef.Id, slot.Durability);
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
            OnUnhovered?.Invoke(this);
        }

        private void OnDisable()
        {
            if (_isHovered)
            {
                _isHovered = false;
                RefreshBackground();
                OnUnhovered?.Invoke(this);
            }
            if (ItemHoverTooltip.Instance != null) ItemHoverTooltip.Instance.Hide();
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

        public void ApplyParchmentColors(Color normal, Color hover, Color selected)
        {
            _useParchmentColors = true;
            _parchmentNormal = normal;
            _parchmentHover = hover;
            _parchmentSelected = selected;
            RefreshBackground();
        }

        public void PrepareBoardHit(Color normal, Color hover, Color selected)
        {
            if (_slotBackground != null)
            {
                _slotBackground.sprite = null;
                _slotBackground.type = Image.Type.Simple;
            }

            ApplyParchmentColors(normal, hover, selected);
        }

        private void RefreshBackground()
        {
            if (_slotBackground == null) return;

            Color normal = _useParchmentColors ? _parchmentNormal : UITheme.SlotNormalBg;
            Color hover = _useParchmentColors ? _parchmentHover : UITheme.SlotHoverBg;
            Color selected = _useParchmentColors ? _parchmentSelected : UITheme.SlotSelectedBg;

            if (_isSelected) _slotBackground.color = selected;
            else if (_isHovered) _slotBackground.color = hover;
            else _slotBackground.color = normal;
        }
    }
}
