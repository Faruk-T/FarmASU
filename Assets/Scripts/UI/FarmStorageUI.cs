using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Carved Wooden 7x5 Grid Storage Modal for physical 3D Barn (Ambar) & Silo buildings:
    /// - Barn ("STORAGE"): top carved plaque with Capacity bar, 7x5 (35) recessed wooden slots (max 25 per slot),
    ///   accepting ONLY hay/feed, bagged/processed goods, and general inventory (no raw crops/seeds/tools).
    /// - Silo ("SILO MANAGEMENT"): top carved plaque + "GRAIN LEVEL" golden bar, 7x5 (35) recessed slots
    ///   (max 25 per slot), and bottom "ACTIONS" bar (DEPOSIT / WITHDRAW / UPGRADE / CLOSE),
    ///   accepting ONLY raw crops (ItemCategory.Crop).
    /// </summary>
    public class FarmStorageUI : MonoBehaviour, IModalUI
    {
        public static FarmStorageUI Instance { get; private set; }

        public const int GridColumns = 7;
        public const int GridRows = 5;
        public const int TotalGridSlots = GridColumns * GridRows; // 35 slots
        public const int MaxStackPerSlot = 25;

        private class StorageSlotView
        {
            public Button Button;
            public Image FrameImage;
            public Image IconImage;
            public TextMeshProUGUI FallbackLabel;
            public TextMeshProUGUI CountText;
            public string ItemId;
            public int Quantity;
        }

        private FarmStorageKind _activeKind = FarmStorageKind.Barn;
        private GameObject _windowRoot;
        private RectTransform _outerFrameRt;

        // Barn Header Plaque ("STORAGE" + Capacity bar inside plaque)
        private GameObject _barnPlaqueRoot;
        private Image _barnCapacityFillImage;
        private TextMeshProUGUI _barnCapacityValueText;

        // Silo Header Plaque ("SILO MANAGEMENT") + "GRAIN LEVEL" sub-banner
        private GameObject _siloPlaqueRoot;
        private GameObject _siloGrainBannerRoot;
        private Image _siloGrainFillImage;
        private TextMeshProUGUI _siloGrainValueText;

        // Shared 7x5 Grid
        private RectTransform _gridRt;
        private readonly List<StorageSlotView> _gridSlots = new List<StorageSlotView>(TotalGridSlots);
        private int _selectedSlotIndex = -1;

        // Barn Footer (backpack deposit strip + Tümünü Ekle + Yükselt)
        private GameObject _barnFooterRoot;
        private Transform _barnDepositStrip;
        private ScrollRect _barnDepositScrollRect;
        private Button _barnScrollLeftBtn;
        private Button _barnScrollRightBtn;
        private TextMeshProUGUI _barnEmptyHint;
        private Button _barnUpgradeButton;
        private TextMeshProUGUI _barnUpgradeCostText;

        // Silo Footer (backpack raw-crop strip + ACTIONS: DEPOSIT / WITHDRAW / UPGRADE / CLOSE)
        private GameObject _siloFooterRoot;
        private Transform _siloDepositStrip;
        private ScrollRect _siloDepositScrollRect;
        private Button _siloScrollLeftBtn;
        private Button _siloScrollRightBtn;
        private TextMeshProUGUI _siloEmptyHint;
        private Button _siloWithdrawButton;
        private Button _siloUpgradeButton;
        private TextMeshProUGUI _siloUpgradeCostText;

        private TMP_FontAsset _cachedFont;

        private static Sprite s_woodBoardSprite;
        private static Sprite s_woodFrameSprite;
        private static Sprite s_woodPlaqueSprite;
        private static Sprite s_woodSlotSprite;
        private static Sprite s_woodButtonSprite;
        private static Sprite s_amberBarSprite;

        private InventoryController _inventory;
        private ItemDatabase _itemDatabase;
        private FarmStorageManager _storage;

        public string WindowId => _activeKind == FarmStorageKind.Silo ? "FarmSilo" : "FarmBarn";
        public bool IsOpen => _windowRoot != null && _windowRoot.activeSelf;

        public static FarmStorageUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            FarmStorageUI existing = FindAnyObjectByType<FarmStorageUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = FindBestHudCanvas();
            if (hostCanvas == null)
            {
                Debug.LogWarning("[FarmStorageUI] Could not find an active UI Canvas.");
                return null;
            }

            GameObject root = new GameObject("FarmStorageUI", typeof(RectTransform));
            root.transform.SetParent(hostCanvas.transform, false);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            FarmStorageUI ui = root.AddComponent<FarmStorageUI>();
            ui.BuildRuntimeUI();
            return ui;
        }

        /// <summary>
        /// UI-level strict storage rules:
        /// - Silo: ONLY raw crops (ItemCategory.Crop).
        /// - Barn (Ambar): ONLY hay/feed, bagged/processed goods, and general inventory (NO raw crops, seeds, or tools).
        /// </summary>
        public static bool IsItemAllowedInUI(ItemDefinition def, FarmStorageKind kind)
        {
            // Keep UI storage rules 100% consistent with FarmStorageManager.CanStoreIn
            // (Silo: Crop + Seed; Barn: Resource, Feed, AnimalProduct, ProcessedGood, UpgradeMaterial; Tools disallowed).
            return FarmStorageManager.CanStoreIn(def, kind);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_storage != null) _storage.OnStorageChanged -= HandleStorageChanged;
            if (_inventory != null) _inventory.OnInventoryUpdated -= HandleInventoryUpdated;
        }

        public void OpenFor(FarmStorageKind kind)
        {
            _activeKind = kind;
            _selectedSlotIndex = -1;
            if (_windowRoot == null)
            {
                BuildRuntimeUI();
            }

            ResolveReferences();
            BindEvents();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(this);
            }
            else
            {
                Open();
            }
        }

        public void Open()
        {
            EnsureActiveHostCanvas();
            if (_windowRoot != null)
            {
                transform.SetAsLastSibling();
                _windowRoot.SetActive(true);
            }
            RefreshAll();
        }

        private void EnsureActiveHostCanvas()
        {
            Canvas currentCanvas = GetComponentInParent<Canvas>(true);
            if (currentCanvas != null && currentCanvas.gameObject.activeInHierarchy && currentCanvas.enabled)
            {
                return;
            }

            Canvas activeHud = FindBestHudCanvas();
            if (activeHud != null && activeHud != currentCanvas)
            {
                transform.SetParent(activeHud.transform, false);
                RectTransform rt = GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchorMin = Vector2.zero;
                    rt.anchorMax = Vector2.one;
                    rt.offsetMin = Vector2.zero;
                    rt.offsetMax = Vector2.zero;
                }
            }
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
            _selectedSlotIndex = -1;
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

        private void ResolveReferences()
        {
            if (_storage == null) _storage = FarmStorageManager.EnsureInstance();
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryController>();
            if (_itemDatabase == null)
            {
                _itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
                if (_itemDatabase == null)
                {
                    HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
                    if (hb != null) _itemDatabase = hb.ItemDatabase;
                }
            }
        }

        private void BindEvents()
        {
            if (_storage != null)
            {
                _storage.OnStorageChanged -= HandleStorageChanged;
                _storage.OnStorageChanged += HandleStorageChanged;
            }

            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= HandleInventoryUpdated;
                _inventory.OnInventoryUpdated += HandleInventoryUpdated;
            }
        }

        private void HandleStorageChanged(FarmStorageKind kind)
        {
            if (IsOpen) RefreshAll();
        }

        private void HandleInventoryUpdated()
        {
            if (IsOpen) RefreshAll();
        }

        private void RefreshAll()
        {
            ResolveReferences();
            if (_storage == null) return;

            bool isSilo = _activeKind == FarmStorageKind.Silo;

            // Toggle Barn ("STORAGE") vs Silo ("SILO MANAGEMENT" + "GRAIN LEVEL" + "ACTIONS") visual chrome
            if (_barnPlaqueRoot != null) _barnPlaqueRoot.SetActive(!isSilo);
            if (_barnFooterRoot != null) _barnFooterRoot.SetActive(!isSilo);
            if (_siloPlaqueRoot != null) _siloPlaqueRoot.SetActive(isSilo);
            if (_siloGrainBannerRoot != null) _siloGrainBannerRoot.SetActive(isSilo);
            if (_siloFooterRoot != null) _siloFooterRoot.SetActive(isSilo);

            if (_outerFrameRt != null)
            {
                _outerFrameRt.sizeDelta = isSilo ? new Vector2(746f, 680f) : new Vector2(736f, 610f);
            }

            if (_gridRt != null)
            {
                _gridRt.anchoredPosition = isSilo ? new Vector2(0f, -96f) : new Vector2(0f, -46f);
            }

            int used = _storage.GetUsedCapacity(_activeKind);
            int cap = _storage.GetCapacity(_activeKind);
            float fill = cap > 0 ? Mathf.Clamp01((float)used / cap) : 0f;

            if (!isSilo)
            {
                if (_barnCapacityValueText != null) _barnCapacityValueText.text = $"{used} / {cap}";
                if (_barnCapacityFillImage != null)
                {
                    _barnCapacityFillImage.rectTransform.anchorMax = new Vector2(fill, 1f);
                    _barnCapacityFillImage.color = fill >= 0.92f ? new Color32(235, 92, 58, 255) : Color.white;
                }
            }
            else
            {
                if (_siloGrainValueText != null) _siloGrainValueText.text = $"{used} / {cap} Ekin";
                if (_siloGrainFillImage != null)
                {
                    _siloGrainFillImage.rectTransform.anchorMax = new Vector2(fill, 1f);
                    _siloGrainFillImage.color = fill >= 0.92f ? new Color32(235, 92, 58, 255) : Color.white;
                }
            }

            RefreshGridSlots();
            RefreshDepositStrip(isSilo);
            RefreshUpgradeSection(isSilo);
        }

        private void RefreshGridSlots()
        {
            // Expand stored items into max-25-per-slot chunks across the 35 wooden slots
            IReadOnlyDictionary<string, int> items = _storage.GetAllItems(_activeKind);
            List<(string itemId, int qty)> slotChunks = new List<(string, int)>(TotalGridSlots);

            foreach (var kv in items)
            {
                int remaining = kv.Value;
                while (remaining > 0 && slotChunks.Count < TotalGridSlots)
                {
                    int stack = Mathf.Min(remaining, MaxStackPerSlot);
                    slotChunks.Add((kv.Key, stack));
                    remaining -= stack;
                }
            }

            if (_selectedSlotIndex >= slotChunks.Count)
            {
                _selectedSlotIndex = slotChunks.Count > 0 ? slotChunks.Count - 1 : -1;
            }

            int unlocked = _storage.GetUnlockedSlotCount(_activeKind);
            int openSlots = Mathf.Max(unlocked, slotChunks.Count);
            string nextCost = BuildNextSlotCostLabel();

            for (int i = 0; i < _gridSlots.Count; i++)
            {
                StorageSlotView slot = _gridSlots[i];
                if (i < slotChunks.Count)
                {
                    string itemId = slotChunks[i].itemId;
                    int qty = slotChunks[i].qty;
                    ItemDefinition def = _itemDatabase != null ? _itemDatabase.GetItem(itemId) : null;

                    slot.ItemId = itemId;
                    slot.Quantity = qty;
                    slot.Button.interactable = true;

                    bool selected = (i == _selectedSlotIndex);
                    slot.FrameImage.color = selected ? new Color32(255, 224, 156, 255) : Color.white;

                    bool hasIcon = def != null && def.Icon != null;
                    slot.IconImage.enabled = hasIcon;
                    if (hasIcon)
                    {
                        slot.IconImage.sprite = def.Icon;
                        slot.IconImage.color = Color.white;
                    }

                    slot.FallbackLabel.enabled = !hasIcon;
                    if (!hasIcon)
                    {
                        string label = def != null ? def.DisplayName : itemId;
                        slot.FallbackLabel.text = label.Length > 7 ? label.Substring(0, 7) : label;
                    }

                    slot.CountText.enabled = true;
                    slot.CountText.text = qty.ToString();
                }
                else if (i < openSlots)
                {
                    slot.ItemId = null;
                    slot.Quantity = 0;
                    slot.Button.interactable = false;
                    slot.FrameImage.color = Color.white;
                    slot.IconImage.enabled = false;
                    slot.FallbackLabel.enabled = false;
                    slot.CountText.enabled = false;
                }
                else
                {
                    bool isNext = i == openSlots;
                    slot.ItemId = null;
                    slot.Quantity = 0;
                    slot.Button.interactable = isNext;
                    slot.FrameImage.color = isNext
                        ? new Color32(186, 142, 78, 255)
                        : new Color32(92, 74, 56, 255);
                    slot.IconImage.enabled = false;
                    slot.FallbackLabel.enabled = true;
                    slot.FallbackLabel.fontSize = isNext ? 11f : 13f;
                    slot.FallbackLabel.textWrappingMode = TextWrappingModes.Normal;
                    slot.FallbackLabel.text = isNext ? nextCost : "Kilitli";
                    slot.CountText.enabled = false;
                }
            }

            if (_siloWithdrawButton != null)
            {
                _siloWithdrawButton.interactable = slotChunks.Count > 0;
            }
        }

        private int CalculateMaxDepositableIntoSlots(string itemId)
        {
            if (_storage == null || string.IsNullOrEmpty(itemId)) return 0;

            int freeCap = _storage.GetFreeCapacity(_activeKind);
            if (freeCap <= 0) return 0;

            IReadOnlyDictionary<string, int> items = _storage.GetAllItems(_activeKind);
            int usedSlots = 0;
            int existingCount = 0;
            foreach (var kv in items)
            {
                if (kv.Value <= 0) continue;
                usedSlots += Mathf.CeilToInt((float)kv.Value / MaxStackPerSlot);
                if (string.Equals(kv.Key, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    existingCount = kv.Value;
                }
            }

            int partialSpace = (existingCount > 0 && (existingCount % MaxStackPerSlot) != 0)
                ? (MaxStackPerSlot - (existingCount % MaxStackPerSlot))
                : 0;
            int emptySlots = Mathf.Max(0, TotalGridSlots - usedSlots);
            int slotSpace = partialSpace + emptySlots * MaxStackPerSlot;

            return Mathf.Min(freeCap, slotSpace);
        }

        private void RefreshDepositStrip(bool isSilo)
        {
            Transform strip = isSilo ? _siloDepositStrip : _barnDepositStrip;
            ScrollRect scrollRect = isSilo ? _siloDepositScrollRect : _barnDepositScrollRect;
            Button leftBtn = isSilo ? _siloScrollLeftBtn : _barnScrollLeftBtn;
            Button rightBtn = isSilo ? _siloScrollRightBtn : _barnScrollRightBtn;
            TextMeshProUGUI hint = isSilo ? _siloEmptyHint : _barnEmptyHint;
            if (strip == null) return;

            float previousScrollX = 0f;
            RectTransform stripRt = strip as RectTransform;
            if (stripRt != null)
            {
                previousScrollX = stripRt.anchoredPosition.x;
            }

            for (int i = strip.childCount - 1; i >= 0; i--)
            {
                Destroy(strip.GetChild(i).gameObject);
            }

            if (_inventory == null || _itemDatabase == null)
            {
                if (hint != null) hint.gameObject.SetActive(true);
                UpdateDepositScrollBounds(scrollRect, stripRt, 0, previousScrollX, leftBtn, rightBtn);
                return;
            }

            Dictionary<string, int> backpackCounts = new Dictionary<string, int>();
            int slotCount = _inventory.SlotCount;
            // Iterate backward because InventoryState.RemoveItem consumes from the end of the slot array
            for (int i = slotCount - 1; i >= 0; i--)
            {
                InventorySlot invSlot = _inventory.GetSlot(i);
                if (invSlot.IsEmpty) continue;

                ItemDefinition def = _itemDatabase.GetItem(invSlot.ItemId);
                if (!IsItemAllowedInUI(def, _activeKind)) continue;

                backpackCounts[invSlot.ItemId] = (backpackCounts.TryGetValue(invSlot.ItemId, out int cur) ? cur : 0) + invSlot.Quantity;
            }

            if (hint != null)
            {
                hint.gameObject.SetActive(backpackCounts.Count == 0);
            }

            foreach (var kv in backpackCounts)
            {
                string capturedId = kv.Key;
                int qty = kv.Value;
                ItemDefinition def = _itemDatabase.GetItem(capturedId);
                CreateBackpackDepositChip(strip, capturedId, def, qty);
            }

            UpdateDepositScrollBounds(scrollRect, stripRt, backpackCounts.Count, previousScrollX, leftBtn, rightBtn);
        }

        private static void UpdateDepositScrollBounds(
            ScrollRect scrollRect,
            RectTransform contentRt,
            int itemCount,
            float previousScrollX,
            Button leftBtn,
            Button rightBtn)
        {
            const float chipWidth = 52f;
            const float chipSpacing = 6f;
            const float horizontalPad = 4f;

            if (contentRt != null)
            {
                float contentWidth = itemCount > 0
                    ? horizontalPad + itemCount * chipWidth + (itemCount - 1) * chipSpacing
                    : 0f;
                contentRt.sizeDelta = new Vector2(contentWidth, 50f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);

                if (scrollRect != null && scrollRect.viewport != null && scrollRect.viewport.rect.width <= 1f)
                {
                    Canvas.ForceUpdateCanvases();
                }

                float viewportWidth = (scrollRect != null && scrollRect.viewport != null)
                    ? scrollRect.viewport.rect.width
                    : 0f;
                float maxScroll = Mathf.Max(0f, contentWidth - viewportWidth);
                float clampedX = maxScroll > 0.5f ? Mathf.Clamp(previousScrollX, -maxScroll, 0f) : 0f;
                contentRt.anchoredPosition = new Vector2(clampedX, 0f);

                bool canScroll = maxScroll > 1f;
                if (leftBtn != null) leftBtn.interactable = canScroll;
                if (rightBtn != null) rightBtn.interactable = canScroll;
            }
        }

        private static void NudgeDepositScroll(ScrollRect scrollRect, float deltaPixels)
        {
            if (scrollRect == null || scrollRect.content == null || scrollRect.viewport == null) return;

            float contentWidth = scrollRect.content.rect.width;
            float viewportWidth = scrollRect.viewport.rect.width;
            float maxScroll = Mathf.Max(0f, contentWidth - viewportWidth);
            if (maxScroll <= 0.5f) return;

            Vector2 pos = scrollRect.content.anchoredPosition;
            pos.x = Mathf.Clamp(pos.x - deltaPixels, -maxScroll, 0f);
            scrollRect.content.anchoredPosition = pos;
            scrollRect.velocity = Vector2.zero;
        }

        private void CreateBackpackDepositChip(Transform parent, string itemId, ItemDefinition def, int qty)
        {
            GameObject chip = new GameObject($"Dep_{itemId}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            chip.transform.SetParent(parent, false);

            RectTransform chipRt = chip.GetComponent<RectTransform>();
            chipRt.sizeDelta = new Vector2(52f, 50f);

            LayoutElement le = chip.GetComponent<LayoutElement>();
            le.preferredWidth = 52f;
            le.preferredHeight = 50f;
            le.minWidth = 52f;
            le.minHeight = 50f;
            le.flexibleWidth = 0f;
            le.flexibleHeight = 0f;

            Image bg = chip.GetComponent<Image>();
            bg.sprite = s_woodSlotSprite;
            bg.type = Image.Type.Sliced;
            bg.color = new Color32(232, 198, 158, 255);

            Button btn = chip.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => DepositFromBackpack(itemId, IsShiftHeld() ? Mathf.Min(qty, MaxStackPerSlot) : 1));

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(chip.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.14f, 0.16f);
            iconRt.anchorMax = new Vector2(0.86f, 0.88f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;

            if (def != null && def.Icon != null)
            {
                iconImg.sprite = def.Icon;
                iconImg.enabled = true;
            }
            else
            {
                iconImg.enabled = false;
                string shortName = def != null ? def.DisplayName : itemId;
                if (shortName.Length > 5) shortName = shortName.Substring(0, 5);
                TextMeshProUGUI lbl = CreateText("Lbl", chip.transform, shortName, 11f, FontStyles.Bold, new Color32(246, 224, 188, 255), TextAlignmentOptions.Center);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = new Vector2(2f, 10f);
                lbl.rectTransform.offsetMax = new Vector2(-2f, -2f);
            }

            TextMeshProUGUI cnt = CreateText("Qty", chip.transform, $"+{qty}", 11f, FontStyles.Bold, new Color32(255, 232, 168, 255), TextAlignmentOptions.BottomRight);
            cnt.rectTransform.anchorMin = Vector2.zero;
            cnt.rectTransform.anchorMax = Vector2.one;
            cnt.rectTransform.offsetMin = new Vector2(2f, 2f);
            cnt.rectTransform.offsetMax = new Vector2(-4f, -2f);
        }

        private string BuildNextSlotCostLabel()
        {
            if (_storage == null) return "Yukselt";
            StorageUpgradeRequirement[] reqs = _storage.GetUpgradeRequirements(_activeKind);
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            for (int i = 0; i < reqs.Length; i++)
            {
                if (i > 0) sb.Append('\n');
                sb.Append(reqs[i].DisplayName);
                sb.Append(' ');
                sb.Append(reqs[i].RequiredCount);
            }
            int gold = _storage.GetUpgradeGoldCost(_activeKind);
            if (gold > 0)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(gold);
                sb.Append('g');
            }
            return sb.ToString();
        }

        private void OnGridSlotClicked(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _gridSlots.Count) return;
            StorageSlotView slot = _gridSlots[slotIndex];
            if (string.IsNullOrEmpty(slot.ItemId) || slot.Quantity <= 0)
            {
                if (_storage != null && slot.Button != null && slot.Button.interactable)
                {
                    HandleUpgradeClicked();
                }
                return;
            }

            _selectedSlotIndex = slotIndex;
            int amount = IsShiftHeld() ? slot.Quantity : 1;
            WithdrawToBackpack(slot.ItemId, amount);
        }

        private void HandleSiloWithdrawActionClicked()
        {
            if (_selectedSlotIndex >= 0 && _selectedSlotIndex < _gridSlots.Count &&
                !string.IsNullOrEmpty(_gridSlots[_selectedSlotIndex].ItemId))
            {
                StorageSlotView sel = _gridSlots[_selectedSlotIndex];
                WithdrawToBackpack(sel.ItemId, IsShiftHeld() ? sel.Quantity : 1);
                return;
            }

            for (int i = 0; i < _gridSlots.Count; i++)
            {
                if (!string.IsNullOrEmpty(_gridSlots[i].ItemId) && _gridSlots[i].Quantity > 0)
                {
                    WithdrawToBackpack(_gridSlots[i].ItemId, IsShiftHeld() ? _gridSlots[i].Quantity : 1);
                    return;
                }
            }

            ToastNotificationUI.Show("Siloda geri alınacak ham ekin yok.", ToastType.Info);
        }

        private void DepositFromBackpack(string itemId, int amount)
        {
            ResolveReferences();
            if (_storage == null || _inventory == null || _itemDatabase == null) return;

            ItemDefinition def = _itemDatabase.GetItem(itemId);
            if (!IsItemAllowedInUI(def, _activeKind))
            {
                string msg = _activeKind == FarmStorageKind.Silo
                    ? "Silo'ya sadece ham ekinler depolanabilir!"
                    : "Ambar'a sadece saman, çuvallanmış ürünler ve genel envanter depolanabilir!";
                ToastNotificationUI.Show(msg, ToastType.Warning);
                return;
            }

            int maxAddable = CalculateMaxDepositableIntoSlots(itemId);
            if (maxAddable <= 0)
            {
                string storageName = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";
                ToastNotificationUI.Show($"{storageName} tamamen dolu! (Her slot en fazla {MaxStackPerSlot} eşya alır)", ToastType.Warning);
                return;
            }

            int have = _inventory.CountItem(itemId);
            int toMove = Mathf.Min(have, amount, maxAddable);
            if (toMove <= 0) return;

            if (_inventory.RemoveItem(itemId, toMove))
            {
                _storage.TryDeposit(_activeKind, itemId, toMove);
                string storageName = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";
                ToastNotificationUI.Show($"{storageName}'a eklendi: +{toMove} {def.DisplayName}", ToastType.Success, def.Icon);
            }
        }

        private void WithdrawToBackpack(string itemId, int amount)
        {
            ResolveReferences();
            if (_storage == null || _inventory == null || _itemDatabase == null) return;

            ItemDefinition def = _itemDatabase.GetItem(itemId);
            if (def == null) return;

            int available = _storage.GetItemCount(_activeKind, itemId);
            int toWithdraw = Mathf.Min(available, amount);
            if (toWithdraw <= 0) return;

            int unadded = _inventory.TryAddItem(def, toWithdraw);
            int actuallyAdded = toWithdraw - unadded;
            if (actuallyAdded <= 0)
            {
                ToastNotificationUI.Show("Çanta dolu! Önce yer açmalısın.", ToastType.Warning);
                return;
            }

            _storage.TryWithdraw(_activeKind, itemId, actuallyAdded);
            ToastNotificationUI.Show($"Çantaya alındı: +{actuallyAdded} {def.DisplayName}", ToastType.Info, def.Icon);
        }

        private void HandleDepositAllClicked()
        {
            ResolveReferences();
            if (_storage == null || _inventory == null || _itemDatabase == null) return;

            int moved = 0;
            int slotCount = _inventory.SlotCount;
            // Iterate backward because InventoryState.RemoveItem consumes from the end of the slot array
            for (int i = slotCount - 1; i >= 0; i--)
            {
                InventorySlot invSlot = _inventory.GetSlot(i);
                if (invSlot.IsEmpty) continue;

                ItemDefinition def = _itemDatabase.GetItem(invSlot.ItemId);
                if (!IsItemAllowedInUI(def, _activeKind)) continue;

                int maxAddable = CalculateMaxDepositableIntoSlots(invSlot.ItemId);
                if (maxAddable <= 0) continue;

                int moveQty = Mathf.Min(invSlot.Quantity, maxAddable);
                if (moveQty > 0 && _inventory.RemoveItem(invSlot.ItemId, moveQty))
                {
                    _storage.TryDeposit(_activeKind, invSlot.ItemId, moveQty);
                    moved += moveQty;
                }
            }

            string storageName = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";
            if (moved > 0)
            {
                ToastNotificationUI.Show($"{moved} adet eşya {storageName}'a eklendi!", ToastType.Success);
            }
            else if (_storage.GetFreeCapacity(_activeKind) <= 0)
            {
                ToastNotificationUI.Show($"{storageName} tamamen dolu! Kapasiteyi yükseltmelisin.", ToastType.Warning);
            }
            else
            {
                string expected = _activeKind == FarmStorageKind.Silo
                    ? "ham ekin"
                    : "saman, çuvallanmış ürün veya genel envanter eşyası";
                ToastNotificationUI.Show($"Çantanda {storageName}'a eklenecek {expected} bulunamadı.", ToastType.Info);
            }
        }

        private void RefreshUpgradeSection(bool isSilo)
        {
            int goldCost = _storage.GetUpgradeGoldCost(_activeKind);
            int playerGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            StorageUpgradeRequirement[] reqs = _storage.GetUpgradeRequirements(_activeKind);
            List<string> parts = new List<string>(reqs.Length + 1);
            for (int i = 0; i < reqs.Length; i++)
            {
                int have = _storage.GetAvailableMaterialCount(reqs[i].ItemId, _inventory);
                string hex = have >= reqs[i].RequiredCount ? "#A8E68C" : "#FF9C8A";
                parts.Add($"<color={hex}>{reqs[i].DisplayName} {have}/{reqs[i].RequiredCount}</color>");
            }

            string goldHex = (GameTestMode.UnlimitedResources || playerGold >= goldCost) ? "#FFD77A" : "#FF9C8A";
            parts.Add($"<color={goldHex}>{goldCost}g</color>");
            string costSummary = string.Join(" • ", parts);

            bool canUpgrade = _storage.CanUpgrade(_activeKind, _inventory, playerGold);

            if (!isSilo)
            {
                if (_barnUpgradeCostText != null) _barnUpgradeCostText.text = costSummary;
                if (_barnUpgradeButton != null)
                {
                    _barnUpgradeButton.interactable = canUpgrade;
                    Image img = _barnUpgradeButton.GetComponent<Image>();
                    if (img != null) img.color = canUpgrade ? new Color32(78, 138, 62, 255) : new Color32(92, 74, 58, 220);
                }
            }
            else
            {
                if (_siloUpgradeCostText != null) _siloUpgradeCostText.text = costSummary;
                if (_siloUpgradeButton != null)
                {
                    _siloUpgradeButton.interactable = canUpgrade;
                    Image img = _siloUpgradeButton.GetComponent<Image>();
                    if (img != null) img.color = canUpgrade ? new Color32(198, 146, 86, 255) : new Color32(115, 86, 62, 220);
                }
            }
        }

        private void HandleUpgradeClicked()
        {
            ResolveReferences();
            if (_storage == null) return;

            if (_storage.TryUpgradeStorage(_activeKind, _inventory, ClockAndGoldHUD.Instance, out string reason))
            {
                string label = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";
                ToastNotificationUI.Show(
                    $"{label} yuvası açıldı! Seviye {_storage.GetLevel(_activeKind)} · kapasite {_storage.GetCapacity(_activeKind)}",
                    ToastType.Success);
                RefreshAll();
            }
            else if (!string.IsNullOrEmpty(reason))
            {
                ToastNotificationUI.Show(reason, ToastType.Warning);
            }
        }

        private static bool IsShiftHeld()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        }

        private void BuildRuntimeUI()
        {
            FindCachedFont();
            EnsureProceduralWoodSprites();

            // Warm dark vignette backdrop
            _windowRoot = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            _windowRoot.transform.SetParent(transform, false);
            RectTransform backdropRt = _windowRoot.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _windowRoot.GetComponent<Image>().color = new Color32(16, 10, 6, 185);

            // Outer Carved Wood Frame
            GameObject outerFrame = new GameObject("StorageWoodFrame", typeof(RectTransform), typeof(Image));
            outerFrame.transform.SetParent(_windowRoot.transform, false);
            _outerFrameRt = outerFrame.GetComponent<RectTransform>();
            _outerFrameRt.anchorMin = new Vector2(0.5f, 0.5f);
            _outerFrameRt.anchorMax = new Vector2(0.5f, 0.5f);
            _outerFrameRt.anchoredPosition = new Vector2(0f, -12f);
            _outerFrameRt.sizeDelta = new Vector2(736f, 610f);
            Image outerImg = outerFrame.GetComponent<Image>();
            outerImg.sprite = s_woodFrameSprite;
            outerImg.type = Image.Type.Sliced;
            outerImg.color = Color.white;

            // Inner Dark Wood Plank Backing Board
            GameObject innerBoard = new GameObject("WoodBoardInner", typeof(RectTransform), typeof(Image));
            innerBoard.transform.SetParent(outerFrame.transform, false);
            RectTransform boardRt = innerBoard.GetComponent<RectTransform>();
            boardRt.anchorMin = Vector2.zero;
            boardRt.anchorMax = Vector2.one;
            boardRt.offsetMin = new Vector2(18f, 18f);
            boardRt.offsetMax = new Vector2(-18f, -18f);
            Image boardImg = innerBoard.GetComponent<Image>();
            boardImg.sprite = s_woodBoardSprite;
            boardImg.type = Image.Type.Sliced;
            boardImg.color = Color.white;

            // ---------------------------------------------------------
            // BARN HEADER PLAQUE ("STORAGE" + Capacity amber bar)
            // ---------------------------------------------------------
            _barnPlaqueRoot = new GameObject("BarnHeaderPlaque", typeof(RectTransform), typeof(Image));
            _barnPlaqueRoot.transform.SetParent(outerFrame.transform, false);
            RectTransform bpRt = _barnPlaqueRoot.GetComponent<RectTransform>();
            bpRt.anchorMin = new Vector2(0.5f, 1f);
            bpRt.anchorMax = new Vector2(0.5f, 1f);
            bpRt.pivot = new Vector2(0.5f, 0.5f);
            bpRt.anchoredPosition = new Vector2(0f, 6f);
            bpRt.sizeDelta = new Vector2(436f, 94f);
            Image bpImg = _barnPlaqueRoot.GetComponent<Image>();
            bpImg.sprite = s_woodPlaqueSprite;
            bpImg.type = Image.Type.Sliced;

            TextMeshProUGUI barnTitle = CreateText("BarnTitle", _barnPlaqueRoot.transform, "STORAGE", 30f, FontStyles.Bold, new Color32(52, 27, 12, 255), TextAlignmentOptions.Center);
            barnTitle.rectTransform.anchorMin = new Vector2(0f, 0.48f);
            barnTitle.rectTransform.anchorMax = new Vector2(1f, 0.94f);
            barnTitle.rectTransform.offsetMin = new Vector2(16f, 0f);
            barnTitle.rectTransform.offsetMax = new Vector2(-16f, 0f);

            TextMeshProUGUI capLbl = CreateText("CapacityLabel", _barnPlaqueRoot.transform, "Capacity", 16f, FontStyles.Bold, new Color32(248, 224, 184, 255), TextAlignmentOptions.MidlineLeft);
            capLbl.rectTransform.anchorMin = new Vector2(0f, 0.12f);
            capLbl.rectTransform.anchorMax = new Vector2(0f, 0.44f);
            capLbl.rectTransform.offsetMin = new Vector2(28f, 0f);
            capLbl.rectTransform.offsetMax = new Vector2(114f, 0f);

            GameObject barnBarBg = new GameObject("BarnCapBarBg", typeof(RectTransform), typeof(Image));
            barnBarBg.transform.SetParent(_barnPlaqueRoot.transform, false);
            RectTransform bbgRt = barnBarBg.GetComponent<RectTransform>();
            bbgRt.anchorMin = new Vector2(0f, 0.16f);
            bbgRt.anchorMax = new Vector2(1f, 0.42f);
            bbgRt.offsetMin = new Vector2(116f, 0f);
            bbgRt.offsetMax = new Vector2(-28f, 0f);
            barnBarBg.GetComponent<Image>().color = new Color32(62, 32, 14, 255);

            GameObject barnBarFill = new GameObject("BarnCapBarFill", typeof(RectTransform), typeof(Image));
            barnBarFill.transform.SetParent(barnBarBg.transform, false);
            RectTransform bbfRt = barnBarFill.GetComponent<RectTransform>();
            bbfRt.anchorMin = Vector2.zero;
            bbfRt.anchorMax = new Vector2(0f, 1f);
            bbfRt.offsetMin = new Vector2(2f, 2f);
            bbfRt.offsetMax = new Vector2(-2f, -2f);
            _barnCapacityFillImage = barnBarFill.GetComponent<Image>();
            _barnCapacityFillImage.sprite = s_amberBarSprite;
            _barnCapacityFillImage.type = Image.Type.Sliced;

            _barnCapacityValueText = CreateText("BarnCapValue", barnBarBg.transform, "0 / 50", 13f, FontStyles.Bold, new Color32(255, 245, 224, 255), TextAlignmentOptions.Center);
            _barnCapacityValueText.rectTransform.anchorMin = Vector2.zero;
            _barnCapacityValueText.rectTransform.anchorMax = Vector2.one;
            _barnCapacityValueText.rectTransform.offsetMin = Vector2.zero;
            _barnCapacityValueText.rectTransform.offsetMax = Vector2.zero;

            // ---------------------------------------------------------
            // SILO HEADER PLAQUE ("SILO MANAGEMENT") + "GRAIN LEVEL" BAR
            // ---------------------------------------------------------
            _siloPlaqueRoot = new GameObject("SiloHeaderPlaque", typeof(RectTransform), typeof(Image));
            _siloPlaqueRoot.transform.SetParent(outerFrame.transform, false);
            RectTransform spRt = _siloPlaqueRoot.GetComponent<RectTransform>();
            spRt.anchorMin = new Vector2(0.5f, 1f);
            spRt.anchorMax = new Vector2(0.5f, 1f);
            spRt.pivot = new Vector2(0.5f, 0.5f);
            spRt.anchoredPosition = new Vector2(0f, 4f);
            spRt.sizeDelta = new Vector2(450f, 68f);
            Image spImg = _siloPlaqueRoot.GetComponent<Image>();
            spImg.sprite = s_woodPlaqueSprite;
            spImg.type = Image.Type.Sliced;
            spImg.color = new Color32(215, 175, 138, 255);

            TextMeshProUGUI siloTitle = CreateText("SiloTitle", _siloPlaqueRoot.transform, "SILO MANAGEMENT", 28f, FontStyles.Bold, new Color32(246, 224, 186, 255), TextAlignmentOptions.Center);
            siloTitle.outlineWidth = 0.22f;
            siloTitle.outlineColor = new Color32(42, 20, 8, 255);
            siloTitle.rectTransform.anchorMin = Vector2.zero;
            siloTitle.rectTransform.anchorMax = Vector2.one;
            siloTitle.rectTransform.offsetMin = new Vector2(18f, 4f);
            siloTitle.rectTransform.offsetMax = new Vector2(-18f, -4f);

            // "GRAIN LEVEL" recessed bar directly below header plaque
            _siloGrainBannerRoot = new GameObject("GrainLevelBanner", typeof(RectTransform), typeof(Image));
            _siloGrainBannerRoot.transform.SetParent(innerBoard.transform, false);
            RectTransform gbRt = _siloGrainBannerRoot.GetComponent<RectTransform>();
            gbRt.anchorMin = new Vector2(0.5f, 1f);
            gbRt.anchorMax = new Vector2(0.5f, 1f);
            gbRt.pivot = new Vector2(0.5f, 1f);
            gbRt.anchoredPosition = new Vector2(0f, -34f);
            gbRt.sizeDelta = new Vector2(520f, 54f);
            Image gbImg = _siloGrainBannerRoot.GetComponent<Image>();
            gbImg.sprite = s_woodSlotSprite;
            gbImg.type = Image.Type.Sliced;

            TextMeshProUGUI grainLbl = CreateText("GrainLevelLabel", _siloGrainBannerRoot.transform, "GRAIN LEVEL", 14f, FontStyles.Bold, new Color32(246, 220, 176, 255), TextAlignmentOptions.Center);
            grainLbl.rectTransform.anchorMin = new Vector2(0f, 0.56f);
            grainLbl.rectTransform.anchorMax = new Vector2(1f, 0.96f);
            grainLbl.rectTransform.offsetMin = Vector2.zero;
            grainLbl.rectTransform.offsetMax = Vector2.zero;

            GameObject siloBarBg = new GameObject("SiloGrainBarBg", typeof(RectTransform), typeof(Image));
            siloBarBg.transform.SetParent(_siloGrainBannerRoot.transform, false);
            RectTransform sbgRt = siloBarBg.GetComponent<RectTransform>();
            sbgRt.anchorMin = new Vector2(0f, 0.12f);
            sbgRt.anchorMax = new Vector2(1f, 0.54f);
            sbgRt.offsetMin = new Vector2(16f, 0f);
            sbgRt.offsetMax = new Vector2(-16f, 0f);
            siloBarBg.GetComponent<Image>().color = new Color32(46, 24, 10, 255);

            GameObject siloBarFill = new GameObject("SiloGrainBarFill", typeof(RectTransform), typeof(Image));
            siloBarFill.transform.SetParent(siloBarBg.transform, false);
            RectTransform sbfRt = siloBarFill.GetComponent<RectTransform>();
            sbfRt.anchorMin = Vector2.zero;
            sbfRt.anchorMax = new Vector2(0f, 1f);
            sbfRt.offsetMin = new Vector2(2f, 2f);
            sbfRt.offsetMax = new Vector2(-2f, -2f);
            _siloGrainFillImage = siloBarFill.GetComponent<Image>();
            _siloGrainFillImage.sprite = s_amberBarSprite;
            _siloGrainFillImage.type = Image.Type.Sliced;

            _siloGrainValueText = CreateText("SiloGrainValue", siloBarBg.transform, "0 / 50 Ekin", 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            _siloGrainValueText.outlineWidth = 0.22f;
            _siloGrainValueText.outlineColor = new Color32(34, 16, 6, 255);
            _siloGrainValueText.rectTransform.anchorMin = Vector2.zero;
            _siloGrainValueText.rectTransform.anchorMax = Vector2.one;
            _siloGrainValueText.rectTransform.offsetMin = Vector2.zero;
            _siloGrainValueText.rectTransform.offsetMax = Vector2.zero;

            // Close button tucked cleanly at top-right of wooden frame
            Button closeBtn = CreateButton("CloseButton", outerFrame.transform, "X", new Color32(138, 52, 36, 255), RequestClose);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -12f);
            closeRt.sizeDelta = new Vector2(34f, 34f);

            // ---------------------------------------------------------
            // SHARED 7 x 5 WOODEN RECESSED SLOT GRID (35 SLOTS, MAX 25 EACH)
            // ---------------------------------------------------------
            GameObject gridObj = new GameObject("StorageGrid_7x5", typeof(RectTransform), typeof(GridLayoutGroup));
            gridObj.transform.SetParent(innerBoard.transform, false);
            _gridRt = gridObj.GetComponent<RectTransform>();
            _gridRt.anchorMin = new Vector2(0.5f, 1f);
            _gridRt.anchorMax = new Vector2(0.5f, 1f);
            _gridRt.pivot = new Vector2(0.5f, 1f);
            _gridRt.anchoredPosition = new Vector2(0f, -46f);
            _gridRt.sizeDelta = new Vector2(656f, 444f);

            GridLayoutGroup grid = gridObj.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            grid.cellSize = new Vector2(84f, 78f);
            grid.spacing = new Vector2(11f, 10f);
            grid.childAlignment = TextAnchor.UpperCenter;

            _gridSlots.Clear();
            for (int i = 0; i < TotalGridSlots; i++)
            {
                int capturedIdx = i;
                GameObject slotGo = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotGo.transform.SetParent(gridObj.transform, false);

                Image slotBg = slotGo.GetComponent<Image>();
                slotBg.sprite = s_woodSlotSprite;
                slotBg.type = Image.Type.Sliced;
                slotBg.color = Color.white;

                Button slotBtn = slotGo.GetComponent<Button>();
                slotBtn.targetGraphic = slotBg;
                slotBtn.interactable = false;
                slotBtn.onClick.AddListener(() => OnGridSlotClicked(capturedIdx));

                GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(slotGo.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.14f, 0.16f);
                iconRt.anchorMax = new Vector2(0.86f, 0.88f);
                iconRt.offsetMin = Vector2.zero;
                iconRt.offsetMax = Vector2.zero;
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.enabled = false;

                TextMeshProUGUI fallbackLbl = CreateText("Fallback", slotGo.transform, "", 13f, FontStyles.Bold, new Color32(236, 208, 165, 255), TextAlignmentOptions.Center);
                fallbackLbl.rectTransform.anchorMin = Vector2.zero;
                fallbackLbl.rectTransform.anchorMax = Vector2.one;
                fallbackLbl.rectTransform.offsetMin = new Vector2(4f, 14f);
                fallbackLbl.rectTransform.offsetMax = new Vector2(-4f, -4f);
                fallbackLbl.enabled = false;

                TextMeshProUGUI countTxt = CreateText("Count", slotGo.transform, "", 16f, FontStyles.Bold, new Color32(252, 242, 224, 255), TextAlignmentOptions.BottomRight);
                countTxt.rectTransform.anchorMin = Vector2.zero;
                countTxt.rectTransform.anchorMax = Vector2.one;
                countTxt.rectTransform.offsetMin = new Vector2(4f, 4f);
                countTxt.rectTransform.offsetMax = new Vector2(-7f, -4f);
                countTxt.outlineWidth = 0.25f;
                countTxt.outlineColor = new Color32(20, 10, 4, 255);
                countTxt.enabled = false;

                _gridSlots.Add(new StorageSlotView
                {
                    Button = slotBtn,
                    FrameImage = slotBg,
                    IconImage = iconImg,
                    FallbackLabel = fallbackLbl,
                    CountText = countTxt
                });
            }

            // ---------------------------------------------------------
            // BARN FOOTER BAR
            // ---------------------------------------------------------
            _barnFooterRoot = new GameObject("BarnFooterBar", typeof(RectTransform), typeof(Image));
            _barnFooterRoot.transform.SetParent(innerBoard.transform, false);
            RectTransform bfRt = _barnFooterRoot.GetComponent<RectTransform>();
            bfRt.anchorMin = new Vector2(0f, 0f);
            bfRt.anchorMax = new Vector2(1f, 0f);
            bfRt.pivot = new Vector2(0.5f, 0f);
            bfRt.anchoredPosition = new Vector2(0f, 6f);
            bfRt.sizeDelta = new Vector2(-24f, 68f);
            _barnFooterRoot.GetComponent<Image>().color = new Color32(42, 24, 13, 235);

            BuildDepositStrip(
                _barnFooterRoot.transform,
                -286f,
                "Ambar: Saman, çuvallanmış ürün ve genel envanter (max 25/slot)",
                out _barnDepositStrip,
                out _barnDepositScrollRect,
                out _barnScrollLeftBtn,
                out _barnScrollRightBtn,
                out _barnEmptyHint);

            Button barnDepositAll = CreateButton("BarnDepositAllBtn", _barnFooterRoot.transform, "Tümünü Ekle", new Color32(178, 108, 38, 255), HandleDepositAllClicked);
            RectTransform bdaRt = barnDepositAll.GetComponent<RectTransform>();
            bdaRt.anchorMin = new Vector2(1f, 0.5f);
            bdaRt.anchorMax = new Vector2(1f, 0.5f);
            bdaRt.pivot = new Vector2(1f, 0.5f);
            bdaRt.anchoredPosition = new Vector2(-150f, 10f);
            bdaRt.sizeDelta = new Vector2(126f, 34f);

            _barnUpgradeButton = CreateButton("BarnUpgradeBtn", _barnFooterRoot.transform, "Yükselt +25", new Color32(78, 138, 62, 255), HandleUpgradeClicked);
            RectTransform bubRt = _barnUpgradeButton.GetComponent<RectTransform>();
            bubRt.anchorMin = new Vector2(1f, 0.5f);
            bubRt.anchorMax = new Vector2(1f, 0.5f);
            bubRt.pivot = new Vector2(1f, 0.5f);
            bubRt.anchoredPosition = new Vector2(-10f, 10f);
            bubRt.sizeDelta = new Vector2(130f, 34f);

            _barnUpgradeCostText = CreateText("BarnUpgradeCost", _barnFooterRoot.transform, "", 11f, FontStyles.Bold, new Color32(236, 214, 176, 255), TextAlignmentOptions.MidlineRight);
            _barnUpgradeCostText.richText = true;
            _barnUpgradeCostText.rectTransform.anchorMin = new Vector2(1f, 0f);
            _barnUpgradeCostText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _barnUpgradeCostText.rectTransform.pivot = new Vector2(1f, 0f);
            _barnUpgradeCostText.rectTransform.anchoredPosition = new Vector2(-10f, 3f);
            _barnUpgradeCostText.rectTransform.sizeDelta = new Vector2(270f, 18f);

            // ---------------------------------------------------------
            // SILO FOOTER ("ACTIONS": DEPOSIT / WITHDRAW / UPGRADE / CLOSE)
            // ---------------------------------------------------------
            _siloFooterRoot = new GameObject("SiloFooterBar", typeof(RectTransform));
            _siloFooterRoot.transform.SetParent(innerBoard.transform, false);
            RectTransform sfRt = _siloFooterRoot.GetComponent<RectTransform>();
            sfRt.anchorMin = new Vector2(0f, 0f);
            sfRt.anchorMax = new Vector2(1f, 0f);
            sfRt.pivot = new Vector2(0.5f, 0f);
            sfRt.anchoredPosition = new Vector2(0f, 6f);
            sfRt.sizeDelta = new Vector2(-24f, 118f);

            // Top mini-row: clickable raw crops in backpack
            GameObject siloStripPanel = new GameObject("SiloBackpackRow", typeof(RectTransform), typeof(Image));
            siloStripPanel.transform.SetParent(_siloFooterRoot.transform, false);
            RectTransform sspRt = siloStripPanel.GetComponent<RectTransform>();
            sspRt.anchorMin = new Vector2(0f, 1f);
            sspRt.anchorMax = new Vector2(1f, 1f);
            sspRt.pivot = new Vector2(0.5f, 1f);
            sspRt.anchoredPosition = Vector2.zero;
            sspRt.sizeDelta = new Vector2(0f, 56f);
            siloStripPanel.GetComponent<Image>().color = new Color32(42, 24, 13, 210);
            BuildDepositStrip(
                siloStripPanel.transform,
                -8f,
                "Silo: Sadece ham ekinler ve tohumlar depolanır (max 25/slot) — Çantada uygun eşya yok",
                out _siloDepositStrip,
                out _siloDepositScrollRect,
                out _siloScrollLeftBtn,
                out _siloScrollRightBtn,
                out _siloEmptyHint);

            // "ACTIONS" label
            TextMeshProUGUI actionsLbl = CreateText("ActionsLabel", _siloFooterRoot.transform, "ACTIONS", 13f, FontStyles.Bold, new Color32(238, 212, 174, 255), TextAlignmentOptions.Center);
            actionsLbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            actionsLbl.rectTransform.anchorMax = new Vector2(1f, 0f);
            actionsLbl.rectTransform.pivot = new Vector2(0.5f, 0f);
            actionsLbl.rectTransform.anchoredPosition = new Vector2(0f, 44f);
            actionsLbl.rectTransform.sizeDelta = new Vector2(0f, 18f);

            // 4 carved wooden action buttons row
            GameObject btnRow = new GameObject("SiloActionButtons", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            btnRow.transform.SetParent(_siloFooterRoot.transform, false);
            RectTransform brRt = btnRow.GetComponent<RectTransform>();
            brRt.anchorMin = new Vector2(0.5f, 0f);
            brRt.anchorMax = new Vector2(0.5f, 0f);
            brRt.pivot = new Vector2(0.5f, 0f);
            brRt.anchoredPosition = new Vector2(0f, 4f);
            brRt.sizeDelta = new Vector2(616f, 38f);
            HorizontalLayoutGroup bHlg = btnRow.GetComponent<HorizontalLayoutGroup>();
            bHlg.spacing = 14f;
            bHlg.childControlWidth = true;
            bHlg.childControlHeight = true;
            bHlg.childForceExpandWidth = true;
            bHlg.childForceExpandHeight = true;

            CreateCarvedWoodButton("DepositActionBtn", btnRow.transform, "DEPOSIT", HandleDepositAllClicked);
            _siloWithdrawButton = CreateCarvedWoodButton("WithdrawActionBtn", btnRow.transform, "WITHDRAW", HandleSiloWithdrawActionClicked);
            _siloUpgradeButton = CreateCarvedWoodButton("UpgradeActionBtn", btnRow.transform, "UPGRADE +25", HandleUpgradeClicked);
            CreateCarvedWoodButton("CloseActionBtn", btnRow.transform, "CLOSE", RequestClose);

            _siloUpgradeCostText = CreateText("SiloUpgradeCost", _siloFooterRoot.transform, "", 10f, FontStyles.Bold, new Color32(236, 214, 176, 255), TextAlignmentOptions.MidlineRight);
            _siloUpgradeCostText.richText = true;
            _siloUpgradeCostText.rectTransform.anchorMin = new Vector2(1f, 0f);
            _siloUpgradeCostText.rectTransform.anchorMax = new Vector2(1f, 0f);
            _siloUpgradeCostText.rectTransform.pivot = new Vector2(1f, 0f);
            _siloUpgradeCostText.rectTransform.anchoredPosition = new Vector2(-4f, 44f);
            _siloUpgradeCostText.rectTransform.sizeDelta = new Vector2(235f, 16f);

            _windowRoot.SetActive(false);
        }

        private void BuildDepositStrip(
            Transform parent,
            float rightOffset,
            string emptyHintMessage,
            out Transform stripContainer,
            out ScrollRect scrollRect,
            out Button leftScrollBtn,
            out Button rightScrollBtn,
            out TextMeshProUGUI emptyHint)
        {
            GameObject host = new GameObject("BackpackDepositStripHost", typeof(RectTransform));
            host.transform.SetParent(parent, false);
            RectTransform hostRt = host.GetComponent<RectTransform>();
            hostRt.anchorMin = Vector2.zero;
            hostRt.anchorMax = Vector2.one;
            hostRt.offsetMin = new Vector2(6f, 3f);
            hostRt.offsetMax = new Vector2(rightOffset, -3f);

            const float arrowWidth = 24f;

            // Scrollable Viewport centered between < and > buttons
            GameObject viewportGo = new GameObject(
                "BackpackDepositViewport",
                typeof(RectTransform),
                typeof(Image),
                typeof(RectMask2D),
                typeof(ScrollRect));
            viewportGo.transform.SetParent(host.transform, false);
            RectTransform viewportRt = viewportGo.GetComponent<RectTransform>();
            viewportRt.anchorMin = Vector2.zero;
            viewportRt.anchorMax = Vector2.one;
            viewportRt.offsetMin = new Vector2(arrowWidth + 4f, 0f);
            viewportRt.offsetMax = new Vector2(-(arrowWidth + 4f), 0f);

            // Nearly invisible graphic so drag & mouse-wheel scrolling register anywhere inside the strip
            Image vpImg = viewportGo.GetComponent<Image>();
            vpImg.color = new Color32(0, 0, 0, 1);
            vpImg.raycastTarget = true;

            GameObject stripContent = new GameObject(
                "StripContent",
                typeof(RectTransform),
                typeof(HorizontalLayoutGroup),
                typeof(ContentSizeFitter));
            stripContent.transform.SetParent(viewportGo.transform, false);
            RectTransform scRt = stripContent.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0.5f);
            scRt.anchorMax = new Vector2(0f, 0.5f);
            scRt.pivot = new Vector2(0f, 0.5f);
            scRt.anchoredPosition = Vector2.zero;
            scRt.sizeDelta = new Vector2(0f, 50f);

            HorizontalLayoutGroup hlg = stripContent.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(2, 2, 0, 0);
            hlg.spacing = 6f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            ContentSizeFitter csf = stripContent.GetComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

            ScrollRect sr = viewportGo.GetComponent<ScrollRect>();
            sr.viewport = viewportRt;
            sr.content = scRt;
            sr.horizontal = true;
            sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.inertia = true;
            sr.decelerationRate = 0.12f;
            sr.scrollSensitivity = 36f;

            HorizontalWheelScrollBridge wheelBridge = viewportGo.AddComponent<HorizontalWheelScrollBridge>();
            wheelBridge.TargetScrollRect = sr;

            // Left / Right wooden nudge buttons
            leftScrollBtn = CreateStripScrollArrowButton("ScrollLeftBtn", host.transform, "<", true, arrowWidth, () => NudgeDepositScroll(sr, -174f));
            rightScrollBtn = CreateStripScrollArrowButton("ScrollRightBtn", host.transform, ">", false, arrowWidth, () => NudgeDepositScroll(sr, 174f));

            stripContainer = stripContent.transform;
            scrollRect = sr;

            emptyHint = CreateText("EmptyBackpackHint", viewportGo.transform, emptyHintMessage, 12f, FontStyles.Italic, new Color32(204, 174, 138, 220), TextAlignmentOptions.MidlineLeft);
            emptyHint.rectTransform.anchorMin = Vector2.zero;
            emptyHint.rectTransform.anchorMax = Vector2.one;
            emptyHint.rectTransform.offsetMin = new Vector2(4f, 0f);
            emptyHint.rectTransform.offsetMax = new Vector2(-4f, 0f);
        }

        private Button CreateStripScrollArrowButton(
            string name,
            Transform parent,
            string glyph,
            bool isLeft,
            float width,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = isLeft ? new Vector2(0f, 0f) : new Vector2(1f, 0f);
            rt.anchorMax = isLeft ? new Vector2(0f, 1f) : new Vector2(1f, 1f);
            rt.pivot = isLeft ? new Vector2(0f, 0.5f) : new Vector2(1f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(width, 0f);

            Image img = go.GetComponent<Image>();
            img.sprite = s_woodButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color32(236, 198, 152, 255);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 232, 185, 255);
            cb.pressedColor = new Color32(180, 140, 96, 255);
            cb.disabledColor = new Color32(120, 96, 74, 145);
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            TextMeshProUGUI txt = CreateText("Glyph", go.transform, glyph, 15f, FontStyles.Bold, new Color32(255, 236, 196, 255), TextAlignmentOptions.Center);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = Vector2.zero;
            txt.rectTransform.offsetMax = Vector2.zero;
            return btn;
        }

        /// <summary>
        /// Converts vertical mouse-wheel scrolling over the horizontal deposit strip into smooth horizontal scrolling.
        /// </summary>
        private sealed class HorizontalWheelScrollBridge : MonoBehaviour, IScrollHandler
        {
            public ScrollRect TargetScrollRect;

            public void OnScroll(PointerEventData eventData)
            {
                if (TargetScrollRect == null || eventData == null) return;
                // ScrollRect handles horizontal trackpad swipes natively; bridge vertical mouse wheel to horizontal scroll.
                if (Mathf.Abs(eventData.scrollDelta.x) > 0.01f) return;
                float deltaY = -eventData.scrollDelta.y;
                if (Mathf.Abs(deltaY) < 0.001f) return;

                NudgeDepositScroll(TargetScrollRect, deltaY * 64f);
            }
        }

        private Button CreateCarvedWoodButton(string name, Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.sprite = s_woodButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = Color.white;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            TextMeshProUGUI txt = CreateText("Label", go.transform, label, 14f, FontStyles.Bold, new Color32(248, 228, 192, 255), TextAlignmentOptions.Center);
            txt.outlineWidth = 0.20f;
            txt.outlineColor = new Color32(34, 16, 6, 255);
            txt.rectTransform.anchorMin = Vector2.zero;
            txt.rectTransform.anchorMax = Vector2.one;
            txt.rectTransform.offsetMin = new Vector2(6f, 2f);
            txt.rectTransform.offsetMax = new Vector2(-6f, -2f);
            return btn;
        }

        private static void EnsureProceduralWoodSprites()
        {
            if (s_woodFrameSprite != null) return;

            s_woodFrameSprite = CreateBeveledWoodSprite(
                64, 64, 8,
                outerDark: new Color32(34, 19, 10, 255),
                highlight: new Color32(148, 96, 56, 255),
                baseColor: new Color32(106, 65, 36, 255),
                innerDark: new Color32(46, 26, 13, 255),
                grainStrength: 10);

            s_woodBoardSprite = CreateBeveledWoodSprite(
                64, 64, 4,
                outerDark: new Color32(28, 16, 8, 255),
                highlight: new Color32(76, 46, 26, 255),
                baseColor: new Color32(60, 36, 20, 255),
                innerDark: new Color32(44, 25, 13, 255),
                grainStrength: 8);

            s_woodPlaqueSprite = CreateBeveledWoodSprite(
                64, 64, 7,
                outerDark: new Color32(38, 20, 10, 255),
                highlight: new Color32(194, 138, 86, 255),
                baseColor: new Color32(154, 102, 58, 255),
                innerDark: new Color32(94, 58, 30, 255),
                grainStrength: 7);

            s_woodSlotSprite = CreateBeveledWoodSprite(
                48, 48, 6,
                outerDark: new Color32(36, 20, 10, 255),
                highlight: new Color32(138, 90, 52, 255),
                baseColor: new Color32(58, 34, 18, 255),
                innerDark: new Color32(34, 19, 10, 255),
                grainStrength: 5);

            s_woodButtonSprite = CreateBeveledWoodSprite(
                48, 36, 5,
                outerDark: new Color32(28, 14, 6, 255),
                highlight: new Color32(156, 104, 62, 255),
                baseColor: new Color32(92, 54, 28, 255),
                innerDark: new Color32(46, 24, 12, 255),
                grainStrength: 6);

            s_amberBarSprite = CreateAmberBarSprite(32, 16);
        }

        private static Sprite CreateBeveledWoodSprite(int w, int h, int border, Color32 outerDark, Color32 highlight, Color32 baseColor, Color32 innerDark, int grainStrength)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                int plankShade = ((y % 12) == 0) ? -grainStrength : (((y * 7) % 5) - 2) * (grainStrength / 3);
                for (int x = 0; x < w; x++)
                {
                    int distEdge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                    Color32 c;
                    if (distEdge < 2)
                    {
                        c = outerDark;
                    }
                    else if (distEdge < border - 1)
                    {
                        bool isTopOrLeft = (y >= h - border) || (x < border);
                        c = isTopOrLeft ? highlight : innerDark;
                    }
                    else if (distEdge < border)
                    {
                        c = innerDark;
                    }
                    else
                    {
                        int r = Mathf.Clamp(baseColor.r + plankShade, 0, 255);
                        int g = Mathf.Clamp(baseColor.g + plankShade, 0, 255);
                        int b = Mathf.Clamp(baseColor.b + plankShade, 0, 255);
                        c = new Color32((byte)r, (byte)g, (byte)b, 255);
                    }
                    pixels[y * w + x] = c;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateAmberBarSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float t = (float)y / Mathf.Max(1, h - 1);
                Color col = Color.Lerp(new Color(0.84f, 0.42f, 0.12f, 1f), new Color(1.0f, 0.78f, 0.36f, 1f), Mathf.SmoothStep(0f, 1f, t));
                Color32 c32 = col;
                for (int x = 0; x < w; x++)
                {
                    pixels[y * w + x] = c32;
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
        }

        private TextMeshProUGUI CreateText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (_cachedFont != null) tmp.font = _cachedFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private Button CreateButton(string name, Transform parent, string label, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Image img = go.GetComponent<Image>();
            img.color = bgColor;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            TextMeshProUGUI txt = CreateText("Label", go.transform, label, 14f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 10f;
            txt.fontSizeMax = 14f;
            RectTransform rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(6f, 2f);
            rt.offsetMax = new Vector2(-6f, -2f);

            return btn;
        }

        private void FindCachedFont()
        {
            if (_cachedFont != null) return;
            TextMeshProUGUI anyTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (anyTmp != null && anyTmp.font != null)
            {
                _cachedFont = anyTmp.font;
            }
        }

        private static Canvas FindBestHudCanvas()
        {
            if (ClockAndGoldHUD.Instance != null)
            {
                Canvas hudCanvas = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
                if (hudCanvas != null && hudCanvas.gameObject.activeInHierarchy && hudCanvas.enabled && hudCanvas.renderMode != RenderMode.WorldSpace)
                {
                    return hudCanvas;
                }
            }

            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c == null || !c.isRootCanvas || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (c.name.Contains("Cinematic") || c.name.Contains("Intro")) continue;
                return c;
            }

            GameObject canvasGo = new GameObject("FarmStorageCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas created = canvasGo.GetComponent<Canvas>();
            created.renderMode = RenderMode.ScreenSpaceOverlay;
            created.sortingOrder = 140;
            CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;
            return created;
        }
    }
}
