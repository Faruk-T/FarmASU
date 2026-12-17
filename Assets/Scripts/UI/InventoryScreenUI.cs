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
        [SerializeField] private Button _discardButton;
        [SerializeField] private TextMeshProUGUI _discardButtonText;

        [Header("Drag Ghost")]
        [SerializeField] private RectTransform _dragGhostRect;
        [SerializeField] private Image _dragGhostIcon;

        private ActiveTab _activeTab = ActiveTab.Inventory;
        private int _inspectedSlotIndex = -1;
        private int _backpackPage;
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

        private void Update()
        {
            if (!IsOpen || _inventory == null) return;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.deleteKey.wasPressedThisFrame || keyboard.backspaceKey.wasPressedThisFrame)
            {
                DiscardInspectedItem();
            }
            else if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame)
            {
                ToggleBackpackPage();
            }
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

            EnsureDiscardButton();
            ConfigureDetailTypography();
            EnsureFullHotbarRow();
            InventoryScreenLayout.Apply(transform, _backpackPage);

            WireSlotEvents(_gridSlots, isQuickAccess: false);
            WireSlotEvents(_quickAccessSlots, isQuickAccess: true);

            if (_dragGhostRect != null)
            {
                _dragGhostRect.gameObject.SetActive(false);
            }
        }

        private void EnsureFullHotbarRow()
        {
            if (_quickAccessSlots == null || _quickAccessSlots.Length == 0 || _quickAccessSlots.Length >= 8) return;

            InventorySlotUI template = _quickAccessSlots[_quickAccessSlots.Length - 1];
            if (template == null) return;

            var slots = new System.Collections.Generic.List<InventorySlotUI>(_quickAccessSlots);
            Transform parent = template.transform.parent;
            while (slots.Count < 8)
            {
                InventorySlotUI copy = Instantiate(template, parent);
                copy.name = "QuickSlot_0" + slots.Count;
                copy.gameObject.SetActive(true);
                slots.Add(copy);
            }

            _quickAccessSlots = slots.ToArray();
        }

        private static void SetWorldHotbarVisible(bool visible)
        {
            HotbarController bar = FindAnyObjectByType<HotbarController>();
            if (bar != null) bar.SetHudVisible(visible);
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

                slotUI.OnHovered -= HandleSlotHovered;
                slotUI.OnHovered += HandleSlotHovered;
                slotUI.OnUnhovered -= HandleSlotUnhovered;
                slotUI.OnUnhovered += HandleSlotUnhovered;
            }
        }

        private void HandleSlotHovered(InventorySlotUI slot)
        {
            if (slot == null || slot.CurrentItem == null) return;
            ItemHoverTooltip tip = ItemHoverTooltip.Ensure(transform);
            if (tip == null) return;
            Vector2 pos = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
            tip.Show(slot.CurrentItem, slot.CurrentSlot.Durability, pos);
        }

        private void HandleSlotUnhovered(InventorySlotUI slot)
        {
            if (ItemHoverTooltip.Instance != null) ItemHoverTooltip.Instance.Hide();
        }

        public void Open()
        {
            InitializeIfNeeded();
            if (ItemHoverTooltip.Instance != null) ItemHoverTooltip.Instance.Hide();

            if (_windowRoot != null)
            {
                _windowRoot.SetActive(true);
            }
            else
            {
                gameObject.SetActive(true);
            }

            EnsureDefaultInspectedSlot();
            _backpackPage = 0;
            InventoryScreenLayout.Apply(transform, _backpackPage);
            SetWorldHotbarVisible(false);
            RefreshTabVisuals();
            RefreshAll();
        }

        public void Close()
        {
            CancelActiveDrag();
            if (ItemHoverTooltip.Instance != null) ItemHoverTooltip.Instance.Hide();
            SetWorldHotbarVisible(true);

            if (_windowRoot != null)
            {
                _windowRoot.SetActive(false);
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        public void ToggleBackpackPage()
        {
            _backpackPage = 1 - _backpackPage;
            InventoryScreenLayout.SetBackpackPage(transform, _backpackPage);
            RefreshBackpackPageIndicator();
        }

        private void RefreshBackpackPageIndicator()
        {
            if (_inventory == null) return;
            int page1Used = 0;
            int page2Used = 0;
            int count = _inventory.SlotCount;
            for (int i = 8; i < Mathf.Min(20, count); i++)
            {
                if (!_inventory.GetSlot(i).IsEmpty) page1Used++;
            }
            for (int i = 20; i < Mathf.Min(32, count); i++)
            {
                if (!_inventory.GetSlot(i).IsEmpty) page2Used++;
            }
            InventoryScreenLayout.UpdatePageIndicator(transform, _backpackPage, page1Used, page2Used);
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
            RefreshBackpackPageIndicator();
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

            int equippedTotal = equippedDef != null ? _inventory.CountItem(equippedDef.Id) : 0;
            PopulateCard(
                equippedDef,
                _equippedIcon,
                _equippedNameText,
                _equippedCategoryPill,
                _equippedCategoryText,
                _equippedDescText,
                emptyTitle: "BOŞ EL",
                emptyCategory: "Alet",
                emptyDesc: "Hızlı erişim çubuğundan bir alet veya eşya seçin.",
                descriptionCharacterLimit: 72,
                slotQuantity: equippedSlot.Quantity,
                totalOwned: equippedTotal);

            // Bottom Card: Inspected Grid Item
            EnsureDefaultInspectedSlot();
            InventorySlot inspectedSlot = _inspectedSlotIndex >= 0 ? _inventory.GetSlot(_inspectedSlotIndex) : new InventorySlot(string.Empty, 0);
            ItemDefinition inspectedDef = !inspectedSlot.IsEmpty ? ResolveItem(inspectedSlot.ItemId) : null;

            int inspectedTotal = inspectedDef != null ? _inventory.CountItem(inspectedDef.Id) : 0;
            PopulateCard(
                inspectedDef,
                _inspectedIcon,
                _inspectedNameText,
                _inspectedCategoryPill,
                _inspectedCategoryText,
                _inspectedDescText,
                emptyTitle: "EŞYA SEÇİLMEDİ",
                emptyCategory: "Bilgi",
                emptyDesc: "Detaylarını görmek için çantadaki bir eşyaya tıklayın.",
                descriptionCharacterLimit: 140,
                slotQuantity: inspectedSlot.Quantity,
                totalOwned: inspectedTotal);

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

            RefreshDiscardButton(inspectedSlot, inspectedDef);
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
            string emptyDesc,
            int descriptionCharacterLimit = 120,
            int slotQuantity = 0,
            int totalOwned = 0)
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
                string raw = string.IsNullOrEmpty(def.Description)
                    ? $"{def.DisplayName} ({def.CategoryDisplayName})"
                    : def.Description;
                string ownership = BuildOwnershipLine(slotQuantity, totalOwned);
                string merged = string.IsNullOrEmpty(ownership) ? raw : $"{ownership}\n{raw}";
                descTxt.text = InventoryDetailTypography.TrimDescription(merged, descriptionCharacterLimit + 40);
            }
        }

        private static string BuildOwnershipLine(int slotQuantity, int totalOwned)
        {
            if (totalOwned <= 0 && slotQuantity <= 0)
            {
                return string.Empty;
            }

            if (slotQuantity > 0 && totalOwned > 0)
            {
                return slotQuantity == totalOwned
                    ? $"Çantada toplam: {totalOwned} adet"
                    : $"Bu yığında: {slotQuantity} · Çantada toplam: {totalOwned} adet";
            }

            return totalOwned > 0 ? $"Çantada toplam: {totalOwned} adet" : $"Bu yığında: {slotQuantity} adet";
        }

        private void ConfigureDetailTypography()
        {
            InventoryDetailTypography.ApplyTitleStyle(_equippedNameText);
            InventoryDetailTypography.ApplyTitleStyle(_inspectedNameText);
            InventoryDetailTypography.ApplyDescriptionStyle(_equippedDescText, compact: true);
            InventoryDetailTypography.ApplyDescriptionStyle(_inspectedDescText, compact: false);
        }

        private void EnsureDiscardButton()
        {
            if (_discardButton != null)
            {
                _discardButton.onClick.RemoveAllListeners();
                _discardButton.onClick.AddListener(DiscardInspectedItem);
                return;
            }

            if (_sellValueButton == null) return;

            GameObject clone = Instantiate(_sellValueButton.gameObject, _sellValueButton.transform.parent);
            clone.name = "DiscardButton";
            _discardButton = clone.GetComponent<Button>();
            _discardButtonText = clone.GetComponentInChildren<TextMeshProUGUI>();

            if (_discardButton != null)
            {
                _discardButton.onClick.RemoveAllListeners();
                _discardButton.onClick.AddListener(DiscardInspectedItem);
            }

            if (_discardButtonText != null)
            {
                _discardButtonText.text = "At";
            }

        }

        private void RefreshDiscardButton(InventorySlot inspectedSlot, ItemDefinition inspectedDef)
        {
            if (_discardButton == null) return;

            bool canDiscard = inspectedDef != null && !inspectedSlot.IsEmpty;
            _discardButton.gameObject.SetActive(canDiscard);
            if (!canDiscard || _discardButtonText == null) return;

            bool shiftHeld = Keyboard.current != null &&
                             (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            if (shiftHeld && inspectedSlot.Quantity > 1)
            {
                _discardButtonText.text = $"Hepsini At ({inspectedSlot.Quantity})";
            }
            else if (inspectedSlot.Quantity > 1)
            {
                _discardButtonText.text = "1 Adet At";
            }
            else
            {
                _discardButtonText.text = "At";
            }
        }

        private void DiscardInspectedItem()
        {
            if (_inventory == null || _inspectedSlotIndex < 0) return;

            InventorySlot slot = _inventory.GetSlot(_inspectedSlotIndex);
            if (slot.IsEmpty) return;

            ItemDefinition def = ResolveItem(slot.ItemId);
            if (def == null) return;

            Keyboard keyboard = Keyboard.current;
            bool discardAll = keyboard != null &&
                              (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
            int quantity = discardAll ? slot.Quantity : 1;

            if (!_inventory.DiscardFromSlot(_inspectedSlotIndex, quantity))
            {
                return;
            }

            string suffix = quantity > 1 ? $" x{quantity}" : string.Empty;
            ToastNotificationUI.Show($"{def.DisplayName}{suffix} çantadan atıldı.", ToastType.Info);
            RefreshAll();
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
