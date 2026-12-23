using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Farm Merchant Shop Modal ("TÜCCAR") implementing IModalUI.
    /// Features "SATIN AL" (Buy) & "SAT" (Sell) tabs, live Gold pill, per-row quantity Slider + [-]/[+],
    /// unit & total price readouts, and full InventoryController + ClockAndGoldHUD integration.
    /// </summary>
    public class ShopUI : MonoBehaviour, IModalUI
    {
        public static ShopUI Instance { get; private set; }

        public enum ShopTab
        {
            Buy = 0,
            Sell = 1
        }

        [Serializable]
        public class ShopCatalogItem
        {
            public ItemDefinition Item;
            public int BuyPrice = 20;
        }

        [Serializable]
        public class ShopRowRefs
        {
            public GameObject Root;
            public Image ItemIcon;
            public TextMeshProUGUI ItemNameText;
            public TextMeshProUGUI UnitPriceText;
            public TextMeshProUGUI TotalPriceText;
            public Button DecrementButton;
            public Button IncrementButton;
            public Slider QuantitySlider;
            public TextMeshProUGUI MinQtyText;
            public TextMeshProUGUI MaxQtyText;
            public Button ActionButton;
            public TextMeshProUGUI ActionButtonText;

            [HideInInspector] public ItemDefinition BoundItem;
            [HideInInspector] public int UnitPrice;
            [HideInInspector] public int SelectedQty = 1;
            [HideInInspector] public int MaxQty = 999;
        }

        [Header("Window Chrome")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private Button _closeButton;
        [SerializeField] private TextMeshProUGUI _playerGoldText;

        [Header("Tabs")]
        [SerializeField] private Sprite _activeTabSprite;
        [SerializeField] private Sprite _inactiveTabSprite;
        [SerializeField] private Button _buyTabButton;
        [SerializeField] private Image _buyTabImage;
        [SerializeField] private RectTransform _buyTabRect;
        [SerializeField] private Button _sellTabButton;
        [SerializeField] private Image _sellTabImage;
        [SerializeField] private RectTransform _sellTabRect;

        [Header("Catalog & Row Pool")]
        [SerializeField] private ShopCatalogItem[] _buyCatalog;
        [SerializeField] private ShopRowRefs[] _rowPool;
        [SerializeField] private GameObject _emptySellMessage;
        [SerializeField] private ScrollRect _shopScrollRect;
        [SerializeField] private RectTransform _shopScrollContent;

        [Header("System References")]
        [SerializeField] private InventoryController _inventory;
        [SerializeField] private ItemDatabase _itemDatabase;

        private ShopTab _activeTab = ShopTab.Buy;
        private bool _isInitialized;

        public string WindowId => "Shop";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            InitializeIfNeeded();
        }

        private void Start()
        {
            InitializeIfNeeded();
            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated += HandleExternalChange;
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.OnGoldChanged += HandleGoldChanged;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= HandleExternalChange;
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.OnGoldChanged -= HandleGoldChanged;
            }
        }

        // Remote [V] hotkey intentionally disabled: players must visit the Merchant shop
        // in the world (WorldStationInteractable) and press [E] to open the shop.
        // Closing is handled via the Close button or [ESC] through UIManager.

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            if (_inventory == null)
            {
                _inventory = FindAnyObjectByType<InventoryController>();
            }

            if (_itemDatabase == null)
            _itemDatabase = FarmASU.Farming.FruitTreeCatalog.ResolveItemDatabase(_itemDatabase);
            if (_itemDatabase == null)
            {
                HotbarController hb = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
                if (hb != null) _itemDatabase = hb.ItemDatabase;
            }

            EnsureFarmingBuyCatalog();
            EnsureShopScrollSetup();

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(RequestClose);
            }

            if (_buyTabButton != null)
            {
                _buyTabButton.onClick.RemoveAllListeners();
                _buyTabButton.onClick.AddListener(() => SelectTab(ShopTab.Buy));
            }

            if (_sellTabButton != null)
            {
                _sellTabButton.onClick.RemoveAllListeners();
                _sellTabButton.onClick.AddListener(() => SelectTab(ShopTab.Sell));
            }

            if (_rowPool != null)
            {
                for (int i = 0; i < _rowPool.Length; i++)
                {
                    WireRowListeners(i);
                }
            }
        }

        public void OpenShop()
        {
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
            InitializeIfNeeded();

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            transform.SetAsLastSibling();
            RefreshShopScrollLayout();
            SelectTab(_activeTab);
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
            else gameObject.SetActive(false);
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

        public void SelectTab(ShopTab tab)
        {
            _activeTab = tab;

            UpdateTabVisual(_buyTabImage, _buyTabRect, tab == ShopTab.Buy);
            UpdateTabVisual(_sellTabImage, _sellTabRect, tab == ShopTab.Sell);

            RefreshShop();
        }

        private void UpdateTabVisual(Image img, RectTransform rt, bool active)
        {
            if (img != null)
            {
                img.sprite = active ? _activeTabSprite : _inactiveTabSprite;
                img.color = Color.white;
            }

            if (rt != null)
            {
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, active ? 52f : 44f);
            }
        }

        public void RefreshShop()
        {
            RefreshGoldHeader();

            if (_activeTab == ShopTab.Buy)
            {
                PopulateBuyRows();
            }
            else
            {
                PopulateSellRows();
            }

            RefreshShopScrollLayout();
        }

        private void RefreshGoldHeader()
        {
            int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            if (_playerGoldText != null)
            {
                _playerGoldText.text = $"{gold}$";
            }
        }

        private void PopulateBuyRows()
        {
            if (_emptySellMessage != null) _emptySellMessage.SetActive(false);
            if (_rowPool == null) return;

            List<ShopCatalogItem> sorted = new List<ShopCatalogItem>();
            if (_buyCatalog != null)
            {
                for (int i = 0; i < _buyCatalog.Length; i++)
                {
                    if (_buyCatalog[i] != null && _buyCatalog[i].Item != null)
                    {
                        sorted.Add(_buyCatalog[i]);
                    }
                }
            }

            // Story progression order: unlocked essentials first, then upcoming locked seeds/tools sorted by UnlockLevel
            sorted.Sort((a, b) =>
            {
                int aLvl = FarmStoryProgression.GetShopItemUnlockLevel(a.Item.Id);
                int bLvl = FarmStoryProgression.GetShopItemUnlockLevel(b.Item.Id);
                bool aLocked = !FarmStoryProgression.IsUnlocked(aLvl);
                bool bLocked = !FarmStoryProgression.IsUnlocked(bLvl);
                int lockCmp = aLocked.CompareTo(bLocked);
                if (lockCmp != 0) return lockCmp;
                return aLvl.CompareTo(bLvl);
            });

            int count = sorted.Count;
            EnsureRowPoolCapacity(count);
            for (int i = 0; i < _rowPool.Length; i++)
            {
                ShopRowRefs row = _rowPool[i];
                if (row == null || row.Root == null) continue;

                if (i >= count)
                {
                    row.Root.SetActive(false);
                    continue;
                }

                ShopCatalogItem entry = sorted[i];
                int reqLvl = FarmStoryProgression.GetShopItemUnlockLevel(entry.Item.Id);
                bool unlocked = FarmStoryProgression.IsUnlocked(reqLvl);
                string label = unlocked ? "SATIN AL" : $"KİLİTLİ · Sv.{reqLvl}";
                int maxBuyQty = GetMaxBuyQuantity(entry.Item);
                float shopMult = 1f;
                if (VillageRelationshipManager.Instance != null) shopMult *= VillageRelationshipManager.Instance.GetShopPriceMultiplier();
                if (VillageEventManager.Instance != null) shopMult *= VillageEventManager.Instance.GetEventShopPriceMultiplier();
                int effectiveBuyPrice = Mathf.Max(1, Mathf.RoundToInt(entry.BuyPrice * shopMult));
                BindRow(row, entry.Item, effectiveBuyPrice, maxQty: maxBuyQty, actionLabel: label, isLocked: !unlocked, requiredLevel: reqLvl);
            }
        }

        private void WireRowListeners(int idx)
        {
            if (_rowPool == null || idx < 0 || idx >= _rowPool.Length) return;
            ShopRowRefs row = _rowPool[idx];
            if (row == null) return;

            if (row.DecrementButton != null)
            {
                row.DecrementButton.onClick.RemoveAllListeners();
                row.DecrementButton.onClick.AddListener(() => StepRowQuantity(idx, -1));
            }

            if (row.IncrementButton != null)
            {
                row.IncrementButton.onClick.RemoveAllListeners();
                row.IncrementButton.onClick.AddListener(() => StepRowQuantity(idx, 1));
            }

            if (row.QuantitySlider != null)
            {
                row.QuantitySlider.wholeNumbers = true;
                row.QuantitySlider.onValueChanged.RemoveAllListeners();
                row.QuantitySlider.onValueChanged.AddListener(val => SetRowQuantity(idx, Mathf.RoundToInt(val)));

                UIScrollRelay relay = row.QuantitySlider.GetComponent<UIScrollRelay>();
                if (relay == null) relay = row.QuantitySlider.gameObject.AddComponent<UIScrollRelay>();
                relay.SetTarget(_shopScrollRect);
            }

            if (row.Root != null && _shopScrollRect != null)
            {
                UIScrollRelay rowRelay = row.Root.GetComponent<UIScrollRelay>();
                if (rowRelay == null) rowRelay = row.Root.AddComponent<UIScrollRelay>();
                rowRelay.SetTarget(_shopScrollRect);
            }

            if (row.ActionButton != null)
            {
                row.ActionButton.onClick.RemoveAllListeners();
                row.ActionButton.onClick.AddListener(() => ExecuteRowTransaction(idx));
            }
        }

        private void EnsureRowPoolCapacity(int needed)
        {
            if (_rowPool == null || _rowPool.Length == 0 || needed <= _rowPool.Length) return;

            ShopRowRefs template = null;
            for (int i = _rowPool.Length - 1; i >= 0; i--)
            {
                if (_rowPool[i] != null && _rowPool[i].Root != null)
                {
                    template = _rowPool[i];
                    break;
                }
            }
            if (template == null || template.Root == null) return;

            Transform parent = template.Root.transform.parent;
            int oldLen = _rowPool.Length;
            Array.Resize(ref _rowPool, needed);

            for (int i = oldLen; i < needed; i++)
            {
                GameObject cloneGo = Instantiate(template.Root, parent, false);
                cloneGo.name = $"ShopRow_{i}";
                cloneGo.SetActive(false);

                Transform srcRoot = template.Root.transform;
                Transform dstRoot = cloneGo.transform;
                _rowPool[i] = new ShopRowRefs
                {
                    Root = cloneGo,
                    ItemIcon = MapClonedComponent(srcRoot, dstRoot, template.ItemIcon),
                    ItemNameText = MapClonedComponent(srcRoot, dstRoot, template.ItemNameText),
                    UnitPriceText = MapClonedComponent(srcRoot, dstRoot, template.UnitPriceText),
                    TotalPriceText = MapClonedComponent(srcRoot, dstRoot, template.TotalPriceText),
                    DecrementButton = MapClonedComponent(srcRoot, dstRoot, template.DecrementButton),
                    IncrementButton = MapClonedComponent(srcRoot, dstRoot, template.IncrementButton),
                    QuantitySlider = MapClonedComponent(srcRoot, dstRoot, template.QuantitySlider),
                    MinQtyText = MapClonedComponent(srcRoot, dstRoot, template.MinQtyText),
                    MaxQtyText = MapClonedComponent(srcRoot, dstRoot, template.MaxQtyText),
                    ActionButton = MapClonedComponent(srcRoot, dstRoot, template.ActionButton),
                    ActionButtonText = MapClonedComponent(srcRoot, dstRoot, template.ActionButtonText)
                };
                WireRowListeners(i);
            }
        }

        private static T MapClonedComponent<T>(Transform srcRoot, Transform dstRoot, T srcComp) where T : Component
        {
            if (srcComp == null) return null;
            if (srcComp.transform == srcRoot) return dstRoot.GetComponent<T>();

            var pathStack = new Stack<string>();
            Transform cur = srcComp.transform;
            while (cur != null && cur != srcRoot)
            {
                pathStack.Push(cur.name);
                cur = cur.parent;
            }
            if (cur != srcRoot) return null;

            Transform target = dstRoot;
            while (pathStack.Count > 0 && target != null)
            {
                target = target.Find(pathStack.Pop());
            }
            return target != null ? target.GetComponent<T>() : null;
        }

        private static int GetMaxBuyQuantity(ItemDefinition item)
        {
            if (item == null) return 1;
            if (item.Category == ItemCategory.Tool || item.MaxStack <= 1) return 1;
            if (string.Equals(item.Id, "soil_untilled", StringComparison.OrdinalIgnoreCase)) return 20;
            return Mathf.Clamp(item.MaxStack, 1, 25);
        }

        private void PopulateSellRows()
        {
            if (_rowPool == null) return;

            List<(ItemDefinition item, int count)> sellables = CollectSellableInventoryItems();
            if (_emptySellMessage != null)
            {
                _emptySellMessage.SetActive(sellables.Count == 0);
            }

            EnsureRowPoolCapacity(sellables.Count);
            for (int i = 0; i < _rowPool.Length; i++)
            {
                ShopRowRefs row = _rowPool[i];
                if (row == null || row.Root == null) continue;

                if (i >= sellables.Count)
                {
                    row.Root.SetActive(false);
                    continue;
                }

                (ItemDefinition item, int owned) = sellables[i];
                int dynSell = MarketEconomyManager.GetDynamicSellPrice(item);
                string trend = MarketEconomyManager.FormatTrendSuffixRich(item.Id);
                BindRow(row, item, Mathf.Max(1, dynSell), maxQty: Mathf.Max(1, owned), actionLabel: "SAT", priceSuffixRich: trend);
            }
        }

        private List<(ItemDefinition item, int count)> CollectSellableInventoryItems()
        {
            var result = new List<(ItemDefinition, int)>();
            if (_inventory == null || _itemDatabase == null) return result;

            var totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var defs = new Dictionary<string, ItemDefinition>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < _inventory.SlotCount; i++)
            {
                InventorySlot slot = _inventory.GetSlot(i);
                if (slot.IsEmpty || string.IsNullOrEmpty(slot.ItemId)) continue;

                ItemDefinition def = _itemDatabase.GetItem(slot.ItemId);
                if (def == null || def.SellPrice <= 0) continue;

                defs[def.Id] = def;
                totals[def.Id] = (totals.TryGetValue(def.Id, out int cur) ? cur : 0) + slot.Quantity;
            }

            foreach (KeyValuePair<string, int> kv in totals)
            {
                result.Add((defs[kv.Key], kv.Value));
            }

            return result;
        }

        private static void BindRow(ShopRowRefs row, ItemDefinition item, int unitPrice, int maxQty, string actionLabel, bool isLocked = false, int requiredLevel = 1, string priceSuffixRich = "")
        {
            row.Root.SetActive(true);
            row.BoundItem = item;
            row.UnitPrice = unitPrice;
            row.MaxQty = Mathf.Max(1, maxQty);
            row.SelectedQty = Mathf.Clamp(row.SelectedQty, 1, row.MaxQty);

            if (row.ItemIcon != null)
            {
                row.ItemIcon.enabled = item.Icon != null;
                row.ItemIcon.sprite = item.Icon;
                row.ItemIcon.color = isLocked ? new Color32(138, 132, 124, 190) : Color.white;
            }

            if (row.ItemNameText != null)
            {
                row.ItemNameText.text = isLocked ? $"{item.DisplayName} (Sv.{requiredLevel})" : item.DisplayName;
            }
            if (row.UnitPriceText != null) row.UnitPriceText.text = string.IsNullOrEmpty(priceSuffixRich) ? $"{unitPrice}$" : $"{unitPrice}${priceSuffixRich}";
            if (row.MaxQtyText != null) row.MaxQtyText.text = row.MaxQty.ToString();
            if (row.ActionButtonText != null) row.ActionButtonText.text = actionLabel;

            bool canAdjustQty = !isLocked && row.MaxQty > 1;
            if (row.QuantitySlider != null)
            {
                row.QuantitySlider.minValue = 1;
                row.QuantitySlider.maxValue = row.MaxQty;
                row.QuantitySlider.interactable = canAdjustQty;
                row.QuantitySlider.SetValueWithoutNotify(row.SelectedQty);
            }
            if (row.DecrementButton != null) row.DecrementButton.interactable = canAdjustQty;
            if (row.IncrementButton != null) row.IncrementButton.interactable = canAdjustQty;

            UpdateRowQuantityUi(row);
        }

        private void StepRowQuantity(int rowIdx, int delta)
        {
            if (_rowPool == null || rowIdx < 0 || rowIdx >= _rowPool.Length) return;
            ShopRowRefs row = _rowPool[rowIdx];
            if (row == null) return;

            SetRowQuantity(rowIdx, row.SelectedQty + delta);
        }

        private void SetRowQuantity(int rowIdx, int newQty)
        {
            if (_rowPool == null || rowIdx < 0 || rowIdx >= _rowPool.Length) return;
            ShopRowRefs row = _rowPool[rowIdx];
            if (row == null) return;

            row.SelectedQty = Mathf.Clamp(newQty, 1, Mathf.Max(1, row.MaxQty));
            if (row.QuantitySlider != null)
            {
                row.QuantitySlider.SetValueWithoutNotify(row.SelectedQty);
            }

            UpdateRowQuantityUi(row);
        }

        private static void UpdateRowQuantityUi(ShopRowRefs row)
        {
            if (row.MinQtyText != null)
            {
                row.MinQtyText.text = row.SelectedQty.ToString();
            }

            if (row.TotalPriceText != null)
            {
                int total = row.UnitPrice * row.SelectedQty;
                row.TotalPriceText.text = $"{total}$";
            }
        }

        private void EnsureShopScrollSetup()
        {
            if (_shopScrollRect == null)
            {
                _shopScrollRect = GetComponentInChildren<ScrollRect>(true);
            }

            if (_shopScrollRect != null && _shopScrollContent == null)
            {
                _shopScrollContent = _shopScrollRect.content;
            }

            if (_shopScrollRect != null)
            {
                _shopScrollRect.scrollSensitivity = 28f;
            }
        }

        private void RefreshShopScrollLayout()
        {
            EnsureShopScrollSetup();
            if (_shopScrollContent == null)
            {
                return;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_shopScrollContent);
            if (_shopScrollRect != null)
            {
                _shopScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void ExecuteRowTransaction(int rowIdx)
        {
            if (_rowPool == null || rowIdx < 0 || rowIdx >= _rowPool.Length) return;
            ShopRowRefs row = _rowPool[rowIdx];
            if (row == null || row.BoundItem == null) return;

            int qty = Mathf.Clamp(row.SelectedQty, 1, row.MaxQty);
            int total = row.UnitPrice * qty;

            if (_activeTab == ShopTab.Buy)
            {
                int reqLvl = FarmStoryProgression.GetShopItemUnlockLevel(row.BoundItem.Id);
                if (!FarmStoryProgression.IsUnlocked(reqLvl))
                {
                    ToastNotificationUI.Show(FarmStoryProgression.FormatLockedToast(row.BoundItem.DisplayName, reqLvl), ToastType.Warning);
                    return;
                }

                int playerGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
                if (!GameTestMode.UnlimitedResources && playerGold < total)
                {
                    ToastNotificationUI.Show("Yetersiz Altın!", ToastType.Warning);
                    return;
                }

                if (_inventory != null)
                {
                    int unadded = _inventory.TryAddItem(row.BoundItem, qty);
                    int actuallyAdded = qty - unadded;
                    if (actuallyAdded <= 0)
                    {
                        return;
                    }

                    int paid = actuallyAdded * row.UnitPrice;
                    if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
                    {
                        ClockAndGoldHUD.Instance.AddGold(-paid);
                    }
                    StarterQuestManager.Instance?.NotifyItemPurchased(row.BoundItem.Id);
                }
            }
            else
            {
                if (_inventory == null || !_inventory.RemoveItem(row.BoundItem.Id, qty))
                {
                    ToastNotificationUI.Show("Yetersiz Eşya!", ToastType.Warning);
                    return;
                }

                if (ClockAndGoldHUD.Instance != null)
                {
                    ClockAndGoldHUD.Instance.AddGold(total);
                }
                FarmJournalAndAchievementsManager.Instance?.RecordGoldEarned(total);

                ToastNotificationUI.Show($"+{total}$ ({row.BoundItem.DisplayName} x{qty})", ToastType.Gold);
            }

            StarterQuestManager.Instance?.NotifyMerchantTrade();
            row.SelectedQty = 1;
            RefreshShop();
        }

        private void HandleExternalChange()
        {
            if (IsOpen) RefreshShop();
        }

        private void HandleGoldChanged(int _)
        {
            if (IsOpen) RefreshGoldHeader();
        }

        /// <summary>
        /// Older ShopUI prefabs only had demo goods (wool/milk). Merge in farming essentials from ItemDatabase when missing.
        /// </summary>
        private void EnsureFarmingBuyCatalog()
        {
            if (ShopCatalogDefaults.CatalogHasFarmingEssentials(_buyCatalog))
            {
                return;
            }

            if (_itemDatabase == null)
            {
                return;
            }

            ShopUI.ShopCatalogItem[] merged = ShopCatalogDefaults.BuildFromDatabase(_itemDatabase);
            if (merged.Length > 0)
            {
                _buyCatalog = merged;
            }
        }
    }
}
