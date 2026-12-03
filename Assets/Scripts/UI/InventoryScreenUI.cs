using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Full-featured Cozy Rustic Farm Inventory & Equipment Modal ("ÇANTA") implementing IModalUI.
    /// Features:
    /// - "Envanter" & "Ekipman" interactive tabs
    /// - 32-slot (8x4) parchment backpack grid + synced 6-slot "Hızlı Erişim" dock
    /// - Drag-and-drop swap/merge, Shift+Click quick transfer, Right-Click stack split
    /// - Dual right-hand parchment detail cards: Top = Equipped Tool, Bottom = Inspected Item + Sell Price pill
    /// </summary>
    public class InventoryScreenUI : MonoBehaviour, IModalUI
    {
        public enum ActiveTab
        {
            Inventory,
            Equipment
        }

        [Header("Core References")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private InventoryController _inventory;
        [SerializeField] private HotbarController _hotbar;
        [SerializeField] private ItemDatabase _itemDatabase;

        [Header("Header & Tabs")]
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _inventoryTabButton;
        [SerializeField] private Image _inventoryTabBg;
        [SerializeField] private Image _inventoryTabBorder;
        [SerializeField] private TextMeshProUGUI _inventoryTabText;

        [SerializeField] private Button _equipmentTabButton;
        [SerializeField] private Image _equipmentTabBg;
        [SerializeField] private Image _equipmentTabBorder;
        [SerializeField] private TextMeshProUGUI _equipmentTabText;

        [Header("Slot Views")]
        [SerializeField] private InventorySlotUI[] _gridSlots;
        [SerializeField] private InventorySlotUI[] _quickAccessSlots;

        [Header("Right Card — Top (Equipped Tool)")]
        [SerializeField] private Image _equippedIcon;
        [SerializeField] private TextMeshProUGUI _equippedNameText;
        [SerializeField] private Image _equippedCategoryPill;
        [SerializeField] private TextMeshProUGUI _equippedCategoryText;
        [SerializeField] private TextMeshProUGUI _equippedDescText;

        [Header("Right Card — Bottom (Inspected Item)")]
        [SerializeField] private GameObject _inspectedSectionRoot;
        [SerializeField] private Image _inspectedIcon;
        [SerializeField] private TextMeshProUGUI _inspectedNameText;
        [SerializeField] private Image _inspectedCategoryPill;
        [SerializeField] private TextMeshProUGUI _inspectedCategoryText;
        [SerializeField] private TextMeshProUGUI _inspectedDescText;
        [SerializeField] private GameObject _sellValueBox;
        [SerializeField] private Button _sellValueButton;
        [SerializeField] private TextMeshProUGUI _sellValueText;

        [Header("Drag Ghost")]
        [SerializeField] private RectTransform _dragGhostRect;
        [SerializeField] private Image _dragGhostIcon;

        private ActiveTab _activeTab = ActiveTab.Inventory;
        private int _inspectedSlotIndex = -1;
        private InventorySlotUI _draggingSourceSlot;
        private Canvas _rootCanvas;
        private bool _isInitialized;

        public string WindowId => "Inventory";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;

        private void Awake()
        {
            InitializeIfNeeded();
        }

        private void Start()
        {
            InitializeIfNeeded();
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= RefreshAll;
            }

            if (_hotbar != null)
            {
                _hotbar.OnSelectedSlotChanged -= HandleHotbarSelectionChanged;
            }
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            _rootCanvas = GetComponentInParent<Canvas>();

            if (_inventory == null)
            {
                _inventory = FindAnyObjectByType<InventoryController>();
            }

            if (_hotbar == null)
            {
                _hotbar = FindAnyObjectByType<HotbarController>();
            }

            if (_itemDatabase == null)
            {
                if (_hotbar != null && _hotbar.ItemDatabase != null)
                {
                    _itemDatabase = _hotbar.ItemDatabase;
                }
                else
                {
                    _itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
                }
            }

            if (_inventory != null)
            {
                _inventory.EnsureCapacity(32);
                _inventory.OnInventoryUpdated -= RefreshAll;
                _inventory.OnInventoryUpdated += RefreshAll;
            }

            if (_hotbar != null)
            {
                _hotbar.OnSelectedSlotChanged -= HandleHotbarSelectionChanged;
                _hotbar.OnSelectedSlotChanged += HandleHotbarSelectionChanged;
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(RequestClose);
            }

            if (_inventoryTabButton != null)
            {
                _inventoryTabButton.onClick.RemoveAllListeners();
                _inventoryTabButton.onClick.AddListener(() => SetTab(ActiveTab.Inventory));
            }

            if (_equipmentTabButton != null)
            {
                _equipmentTabButton.onClick.RemoveAllListeners();
                _equipmentTabButton.onClick.AddListener(() => SetTab(ActiveTab.Equipment));
            }

            if (_sellValueButton != null)
            {
                _sellValueButton.onClick.RemoveAllListeners();
                _sellValueButton.onClick.AddListener(SellOneInspectedItem);
            }

            WireSlotEvents(_gridSlots, isQuickAccess: false);
            WireSlotEvents(_quickAccessSlots, isQuickAccess: true);

            if (_dragGhostRect != null)
            {
                _dragGhostRect.gameObject.SetActive(false);
            }
        }

        private void WireSlotEvents(InventorySlotUI[] slots, bool isQuickAccess)
        {
            if (slots == null) return;

            for (int i = 0; i < slots.Length; i++)
            {
                InventorySlotUI slotUI = slots[i];
                if (slotUI == null) continue;

                slotUI.Initialize(i, isQuickAccess);
                slotUI.OnClicked -= HandleSlotClicked;
                slotUI.OnClicked += HandleSlotClicked;

                slotUI.OnDragStarted -= HandleDragStarted;
                slotUI.OnDragStarted += HandleDragStarted;

                slotUI.OnDragging -= HandleDragging;
                slotUI.OnDragging += HandleDragging;

                slotUI.OnDragEnded -= HandleDragEnded;
                slotUI.OnDragEnded += HandleDragEnded;

                slotUI.OnDroppedOn -= HandleDroppedOn;
                slotUI.OnDroppedOn += HandleDroppedOn;
            }
        }

        public void Open()
        {
            InitializeIfNeeded();

            if (_windowRoot != null)
            {
                _windowRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            EnsureDefaultInspectedSlot();
            RefreshTabVisuals();
            RefreshAll();
        }

        public void Close()
        {
            CancelActiveDrag();

            if (_windowRoot != null)
            {
                _windowRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void RequestClose()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }
        }

        public void SetTab(ActiveTab tab)
        {
            _activeTab = tab;
            RefreshTabVisuals();
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (_inventory == null) return;

            int equippedIndex = _hotbar != null ? _hotbar.SelectedSlotIndex : 0;

            if (_gridSlots != null)
            {
                for (int i = 0; i < _gridSlots.Length; i++)
                {
                    InventorySlotUI ui = _gridSlots[i];
                    if (ui == null) continue;

                    InventorySlot slot = _inventory.GetSlot(i);
                    ItemDefinition def = ResolveItem(slot.ItemId);
                    bool isSelected = (i == _inspectedSlotIndex) || (_inspectedSlotIndex < 0 && i == equippedIndex);
                    bool dimmed = _activeTab == ActiveTab.Equipment && def != null && def.Category != ItemCategory.Tool;

                    ui.Bind(slot, def, isSelected, dimmed);
                }
            }

            if (_quickAccessSlots != null)
            {
                for (int i = 0; i < _quickAccessSlots.Length; i++)
                {
                    InventorySlotUI ui = _quickAccessSlots[i];
                    if (ui == null) continue;

                    InventorySlot slot = _inventory.GetSlot(i);
                    ItemDefinition def = ResolveItem(slot.ItemId);
                    bool isEquipped = (i == equippedIndex);
                    ui.Bind(slot, def, isEquipped, dimmedByFilter: false);
                }
            }

            RefreshDetailCards();
        }

        private void RefreshTabVisuals()
        {
            bool invActive = _activeTab == ActiveTab.Inventory;

            if (_inventoryTabBg != null)
            {
                _inventoryTabBg.color = invActive ? UITheme.ParchmentBg : UITheme.WoodPlankMid;
            }
            if (_inventoryTabBorder != null)
            {
                _inventoryTabBorder.gameObject.SetActive(invActive);
            }
            if (_inventoryTabText != null)
            {
                _inventoryTabText.color = invActive ? UITheme.TextOnParchment : UITheme.TextOnDark;
            }

            if (_equipmentTabBg != null)
            {
                _equipmentTabBg.color = !invActive ? UITheme.ParchmentBg : UITheme.WoodPlankMid;
            }
            if (_equipmentTabBorder != null)
            {
                _equipmentTabBorder.gameObject.SetActive(!invActive);
            }
            if (_equipmentTabText != null)
            {
                _equipmentTabText.color = !invActive ? UITheme.TextOnParchment : UITheme.TextOnDark;
            }
        }

        private void EnsureDefaultInspectedSlot()
        {
            if (_inventory == null) return;

            if (_inspectedSlotIndex >= 0 && !_inventory.GetSlot(_inspectedSlotIndex).IsEmpty)
            {
                return;
            }

            // Prefer selecting the first non-tool crop/seed in backpack so right panel shows both Tool + Crop like mockup!
            for (int i = 8; i < _inventory.SlotCount; i++)
            {
                InventorySlot slot = _inventory.GetSlot(i);
                if (!slot.IsEmpty)
                {
                    ItemDefinition def = ResolveItem(slot.ItemId);
                    if (def != null && def.Category == ItemCategory.Crop)
                    {
                        _inspectedSlotIndex = i;
                        return;
                    }
                }
            }

            for (int i = 0; i < _inventory.SlotCount; i++)
            {
                if (!_inventory.GetSlot(i).IsEmpty)
                {
                    _inspectedSlotIndex = i;
                    return;
                }
            }
        }

        private void RefreshDetailCards()
        {
            if (_inventory == null) return;

            // Top Card: Equipped Tool (from active Hotbar slot)
            int equippedIdx = _hotbar != null ? _hotbar.SelectedSlotIndex : 0;
            InventorySlot equippedSlot = _inventory.GetSlot(equippedIdx);
            ItemDefinition equippedDef = !equippedSlot.IsEmpty ? ResolveItem(equippedSlot.ItemId) : null;

            PopulateCard(
                equippedDef,
                _equippedIcon,
                _equippedNameText,
                _equippedCategoryPill,
                _equippedCategoryText,
                _equippedDescText,
                emptyTitle: "BOŞ EL",
                emptyCategory: "Alet",
                emptyDesc: "Hızlı erişim çubuğundan bir alet veya eşya seçin.");

            // Bottom Card: Inspected Grid Item
            EnsureDefaultInspectedSlot();
            InventorySlot inspectedSlot = _inspectedSlotIndex >= 0 ? _inventory.GetSlot(_inspectedSlotIndex) : new InventorySlot(string.Empty, 0);
            ItemDefinition inspectedDef = !inspectedSlot.IsEmpty ? ResolveItem(inspectedSlot.ItemId) : null;

            PopulateCard(
                inspectedDef,
                _inspectedIcon,
                _inspectedNameText,
                _inspectedCategoryPill,
                _inspectedCategoryText,
                _inspectedDescText,
                emptyTitle: "EŞYA SEÇİLMEDİ",
                emptyCategory: "Bilgi",
                emptyDesc: "Detaylarını görmek için çantadaki bir eşyaya tıklayın.");

            if (_sellValueBox != null && _sellValueText != null)
            {
                if (inspectedDef != null && inspectedDef.SellPrice > 0)
                {
                    _sellValueBox.SetActive(true);
                    _sellValueText.text = $"{inspectedDef.SellPrice}g";
                }
                else if (inspectedDef != null)
                {
                    _sellValueBox.SetActive(true);
                    _sellValueText.text = "Satılamaz";
                }
                else
                {
                    _sellValueBox.SetActive(false);
                }
            }
        }

        private static void PopulateCard(
            ItemDefinition def,
            Image iconImg,
            TextMeshProUGUI nameTxt,
            Image categoryPill,
            TextMeshProUGUI categoryTxt,
            TextMeshProUGUI descTxt,
            string emptyTitle,
            string emptyCategory,
            string emptyDesc)
        {
            if (def == null)
            {
                if (iconImg != null)
                {
                    iconImg.enabled = false;
                }
                if (nameTxt != null) nameTxt.text = emptyTitle;
                if (categoryPill != null) categoryPill.color = UITheme.CategoryResourceBg;
                if (categoryTxt != null) categoryTxt.text = emptyCategory;
                if (descTxt != null) descTxt.text = emptyDesc;
                return;
            }

            if (iconImg != null)
            {
                iconImg.enabled = def.Icon != null;
                iconImg.sprite = def.Icon;
                iconImg.color = Color.white;
            }

            if (nameTxt != null)
            {
                nameTxt.text = def.DisplayName.ToUpper(new System.Globalization.CultureInfo("tr-TR"));
            }

            if (categoryPill != null)
            {
                categoryPill.color = UITheme.GetCategoryColor(def.Category);
            }

            if (categoryTxt != null)
            {
                categoryTxt.text = def.CategoryDisplayName;
            }

            if (descTxt != null)
            {
                descTxt.text = string.IsNullOrEmpty(def.Description)
                    ? $"{def.DisplayName} ({def.CategoryDisplayName})"
                    : def.Description;
            }
        }

        private void HandleSlotClicked(InventorySlotUI slotUI, PointerEventData eventData)
        {
            if (_inventory == null || slotUI == null) return;

            Keyboard kb = Keyboard.current;
            bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);

            if (eventData.button == PointerEventData.InputButton.Left)
            {
                if (shiftHeld)
                {
                    int hotbarSize = _hotbar != null ? _hotbar.HotbarSize : 8;
                    _inventory.QuickTransferSlot(slotUI.InventoryIndex, hotbarSize, _itemDatabase);
                    return;
                }

                if (slotUI.IsQuickAccessSlot)
                {
                    if (_hotbar != null)
                    {
                        _hotbar.SelectSlot(slotUI.InventoryIndex);
                    }
                    if (!slotUI.CurrentSlot.IsEmpty)
                    {
                        _inspectedSlotIndex = slotUI.InventoryIndex;
                    }
                    RefreshAll();
                }
                else
                {
                    _inspectedSlotIndex = slotUI.InventoryIndex;
                    if (slotUI.InventoryIndex < (_hotbar != null ? _hotbar.HotbarSize : 8) && _hotbar != null && !slotUI.CurrentSlot.IsEmpty)
                    {
                        _hotbar.SelectSlot(slotUI.InventoryIndex);
                    }
                    RefreshAll();
                }
            }
            else if (eventData.button == PointerEventData.InputButton.Right)
            {
                _inventory.SplitStack(slotUI.InventoryIndex);
            }
        }

        private void HandleDragStarted(InventorySlotUI slotUI, PointerEventData eventData)
        {
            if (slotUI == null || slotUI.CurrentItem == null) return;

            _draggingSourceSlot = slotUI;
            slotUI.SetDraggingVisual(true);

            if (_dragGhostRect != null && _dragGhostIcon != null)
            {
                _dragGhostIcon.sprite = slotUI.CurrentItem.Icon;
                _dragGhostIcon.color = Color.white;
                _dragGhostRect.gameObject.SetActive(true);
                _dragGhostRect.SetAsLastSibling();
                UpdateDragGhostPosition(eventData);
            }
        }

        private void HandleDragging(PointerEventData eventData)
        {
            if (_draggingSourceSlot == null) return;
            UpdateDragGhostPosition(eventData);
        }

        private void HandleDragEnded(InventorySlotUI slotUI, PointerEventData eventData)
        {
            CancelActiveDrag();
            RefreshAll();
        }

        private void HandleDroppedOn(InventorySlotUI targetSlotUI, PointerEventData eventData)
        {
            if (_draggingSourceSlot == null || targetSlotUI == null || _inventory == null) return;

            int fromIdx = _draggingSourceSlot.InventoryIndex;
            int toIdx = targetSlotUI.InventoryIndex;

            if (fromIdx != toIdx)
            {
                _inventory.SwapOrMergeSlots(fromIdx, toIdx, _itemDatabase);
                _inspectedSlotIndex = toIdx;

                if (targetSlotUI.IsQuickAccessSlot && _hotbar != null)
                {
                    _hotbar.SelectSlot(toIdx);
                }
            }

            CancelActiveDrag();
            RefreshAll();
        }

        private void UpdateDragGhostPosition(PointerEventData eventData)
        {
            if (_dragGhostRect == null) return;

            if (_rootCanvas != null && _rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay && _rootCanvas.worldCamera != null)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    _rootCanvas.transform as RectTransform,
                    eventData.position,
                    _rootCanvas.worldCamera,
                    out Vector2 localPt);
                _dragGhostRect.localPosition = localPt;
            }
            else
            {
                _dragGhostRect.position = eventData.position;
            }
        }

        private void CancelActiveDrag()
        {
            if (_draggingSourceSlot != null)
            {
                _draggingSourceSlot.SetDraggingVisual(false);
                _draggingSourceSlot = null;
            }

            if (_dragGhostRect != null)
            {
                _dragGhostRect.gameObject.SetActive(false);
            }
        }

        private void SellOneInspectedItem()
        {
            if (_inventory == null || _inspectedSlotIndex < 0) return;

            InventorySlot slot = _inventory.GetSlot(_inspectedSlotIndex);
            if (slot.IsEmpty) return;

            ItemDefinition def = ResolveItem(slot.ItemId);
            if (def == null || def.SellPrice <= 0) return;

            slot.Quantity -= 1;
            if (slot.Quantity <= 0)
            {
                slot.Clear();
            }

            _inventory.SetSlot(_inspectedSlotIndex, slot);

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.AddGold(def.SellPrice);
            }

            ToastNotificationUI.Show($"+{def.SellPrice}g ({def.DisplayName} Satıldı)", ToastType.Gold);
        }

        private void HandleHotbarSelectionChanged(int slotIndex, InventorySlot slot, ItemDefinition itemDef)
        {
            if (IsOpen)
            {
                RefreshAll();
            }
        }

        private ItemDefinition ResolveItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId) || _itemDatabase == null) return null;
            return _itemDatabase.GetItem(itemId);
        }
    }
}
