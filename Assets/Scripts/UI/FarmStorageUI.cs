using System;
using System.Collections;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// 3D Sculpted Side-by-Side Dual-Panel Storage Modal for physical Barn (Ambar) & Silo buildings:
    /// - LEFT PANEL ("AMBAR DEPOSU" / "SİLO — EKİN DEPOSU"):
    ///     3D carved header plaque + glossy capacity bar, 7x5 (35) recessed 3D wooden slots (max 25/slot)
    ///     with item icon, name micro-label, and 3D quantity pill, plus capacity upgrade bar at the bottom.
    /// - RIGHT PANEL ("ÇANTAM (ENVANTERİM)"):
    ///     Full-height matching 3D wooden panel showing the player's own backpack items as large, clear
    ///     3D clickable cards (eligible items highlighted at top with "← Depoya Koy", other bag items
    ///     softly labeled below so nothing in the bag is hidden or confusing), plus a "Tüm Uygun Eşyaları Aktar" button.
    /// </summary>
    public class FarmStorageUI : MonoBehaviour, IModalUI
    {
        public static FarmStorageUI Instance { get; private set; }

        public const int GridColumns = 7;
        public const int GridRows = 5;
        public const int TotalGridSlots = GridColumns * GridRows; // 35 slots
        public const int MaxStackPerSlot = 25;

        private sealed class StorageSlotView
        {
            public RectTransform RootRt;
            public Button Button;
            public Image FrameImage;
            public Image HighlightRim;
            public Image IconImage;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI FallbackLabel;
            public GameObject CountBadge;
            public TextMeshProUGUI CountText;
            public string ItemId;
            public int Quantity;
        }

        private FarmStorageKind _activeKind = FarmStorageKind.Barn;
        private GameObject _windowRoot;
        private RectTransform _dualContainerRt;

        // Left Panel (Storage)
        private TextMeshProUGUI _leftHeaderTitleText;
        private TextMeshProUGUI _leftSubtitleText;
        private Image _capacityFillImage;
        private RectTransform _capacityBarRt;
        private TextMeshProUGUI _capacityValueText;
        private readonly List<StorageSlotView> _gridSlots = new List<StorageSlotView>(TotalGridSlots);
        private int _selectedSlotIndex = -1;
        private Button _upgradeButton;
        private TextMeshProUGUI _upgradeButtonLabel;
        private TextMeshProUGUI _upgradeCostText;

        // Right Panel (Player Backpack / Envanterim)
        private TextMeshProUGUI _rightHeaderSubtitleText;
        private Transform _backpackGridContent;
        private TextMeshProUGUI _backpackEmptyHintText;
        private Button _depositAllButton;
        private TextMeshProUGUI _depositAllLabel;

        private TMP_FontAsset _cachedFont;

        private static Sprite s_woodOuterFrameSprite;
        private static Sprite s_woodRecessedWellSprite;
        private static Sprite s_woodPlaqueSprite;
        private static Sprite s_woodSlotRecessedSprite;
        private static Sprite s_woodCardRaisedSprite;
        private static Sprite s_woodButtonSprite;
        private static Sprite s_amberBarSprite;

        private InventoryController _inventory;
        private ItemDatabase _itemDatabase;
        private FarmStorageManager _storage;
        private Coroutine _pulseRoutine;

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

        public static bool IsItemAllowedInUI(ItemDefinition def, FarmStorageKind kind)
        {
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
            TriggerPulse(_dualContainerRt, 1.025f, 0.14f);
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
            string storageTitle = isSilo ? "SİLO — EKİN & TOHUM DEPOSU" : "AMBAR — MALZEME & ÜRÜN DEPOSU";

            if (_leftHeaderTitleText != null)
            {
                _leftHeaderTitleText.text = storageTitle;
            }
            if (_leftSubtitleText != null)
            {
                _leftSubtitleText.text = isSilo
                    ? "Silodaki Ekinler  •  Tıkla: Çantaya Al (+1)  •  Shift+Tıkla: Tüm Yığını Al"
                    : "Ambardaki Ürünler  •  Tıkla: Çantaya Al (+1)  •  Shift+Tıkla: Tüm Yığını Al";
            }
            if (_depositAllLabel != null)
            {
                _depositAllLabel.text = isSilo
                    ? "← TÜM UYGUN EKİNLERİ SİLOYA AKTAR"
                    : "← TÜM UYGUN EŞYALARI AMBARA AKTAR";
            }

            int used = _storage.GetUsedCapacity(_activeKind);
            int cap = _storage.GetCapacity(_activeKind);
            float fill = cap > 0 ? Mathf.Clamp01((float)used / cap) : 0f;

            if (_capacityValueText != null)
            {
                _capacityValueText.text = isSilo
                    ? $"Doluluk: {used} / {cap} Ekin"
                    : $"Doluluk: {used} / {cap} Eşya";
            }
            if (_capacityFillImage != null)
            {
                _capacityFillImage.rectTransform.anchorMax = new Vector2(fill, 1f);
                _capacityFillImage.color = fill >= 0.92f
                    ? new Color32(238, 86, 54, 255)
                    : Color.white;
            }

            RefreshStorageGridSlots();
            RefreshBackpackPanel(isSilo);
            RefreshUpgradeSection();
        }

        private void RefreshStorageGridSlots()
        {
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
                    Sprite icon = def != null ? def.Icon : ItemIconFallbackRegistry.Resolve(itemId, ItemCategory.Resource);
                    string dispName = def != null ? def.DisplayName : itemId;

                    slot.ItemId = itemId;
                    slot.Quantity = qty;
                    slot.Button.interactable = true;

                    bool selected = i == _selectedSlotIndex;
                    slot.FrameImage.sprite = s_woodCardRaisedSprite;
                    slot.FrameImage.color = selected
                        ? new Color32(255, 232, 166, 255)
                        : new Color32(236, 206, 166, 255);
                    if (slot.HighlightRim != null) slot.HighlightRim.enabled = true;

                    slot.IconImage.enabled = icon != null;
                    slot.IconImage.sprite = icon;
                    slot.IconImage.color = Color.white;

                    slot.NameText.enabled = true;
                    slot.NameText.text = dispName;

                    slot.FallbackLabel.enabled = false;
                    slot.CountBadge.SetActive(true);
                    slot.CountText.text = $"×{qty}";
                }
                else if (i < openSlots)
                {
                    slot.ItemId = null;
                    slot.Quantity = 0;
                    slot.Button.interactable = false;
                    slot.FrameImage.sprite = s_woodSlotRecessedSprite;
                    slot.FrameImage.color = Color.white;
                    if (slot.HighlightRim != null) slot.HighlightRim.enabled = false;
                    slot.IconImage.enabled = false;
                    slot.NameText.enabled = false;
                    slot.FallbackLabel.enabled = false;
                    slot.CountBadge.SetActive(false);
                }
                else
                {
                    bool isNext = i == openSlots;
                    slot.ItemId = null;
                    slot.Quantity = 0;
                    slot.Button.interactable = isNext;
                    slot.FrameImage.sprite = s_woodSlotRecessedSprite;
                    slot.FrameImage.color = isNext
                        ? new Color32(194, 148, 84, 255)
                        : new Color32(94, 74, 56, 230);
                    if (slot.HighlightRim != null) slot.HighlightRim.enabled = isNext;
                    slot.IconImage.enabled = false;
                    slot.NameText.enabled = false;
                    slot.FallbackLabel.enabled = true;
                    slot.FallbackLabel.fontSize = isNext ? 10.5f : 12.5f;
                    slot.FallbackLabel.textWrappingMode = TextWrappingModes.Normal;
                    slot.FallbackLabel.text = isNext ? $"+ Aç\n{nextCost}" : "Kilitli";
                    slot.CountBadge.SetActive(false);
                }
            }
        }

        private void RefreshBackpackPanel(bool isSilo)
        {
            if (_backpackGridContent == null) return;

            for (int i = _backpackGridContent.childCount - 1; i >= 0; i--)
            {
                Destroy(_backpackGridContent.GetChild(i).gameObject);
            }

            if (_inventory == null || _itemDatabase == null)
            {
                if (_backpackEmptyHintText != null) _backpackEmptyHintText.gameObject.SetActive(true);
                return;
            }

            // Group backpack items: 1) Eligible for active storage (bright, clickable), 2) Other non-tool items (dimmed info)
            Dictionary<string, int> eligibleCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<string> eligibleOrder = new List<string>();
            Dictionary<string, int> otherCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            List<string> otherOrder = new List<string>();

            int slotCount = _inventory.SlotCount;
            for (int i = 0; i < slotCount; i++)
            {
                InventorySlot invSlot = _inventory.GetSlot(i);
                if (invSlot.IsEmpty) continue;

                ItemDefinition def = _itemDatabase.GetItem(invSlot.ItemId);
                if (def != null && def.Category == ItemCategory.Tool) continue; // Keep tools out of storage transfer grid

                if (IsItemAllowedInUI(def, _activeKind))
                {
                    if (!eligibleCounts.ContainsKey(invSlot.ItemId))
                    {
                        eligibleCounts[invSlot.ItemId] = 0;
                        eligibleOrder.Add(invSlot.ItemId);
                    }
                    eligibleCounts[invSlot.ItemId] += invSlot.Quantity;
                }
                else
                {
                    if (!otherCounts.ContainsKey(invSlot.ItemId))
                    {
                        otherCounts[invSlot.ItemId] = 0;
                        otherOrder.Add(invSlot.ItemId);
                    }
                    otherCounts[invSlot.ItemId] += invSlot.Quantity;
                }
            }

            int totalEligibleStacks = eligibleOrder.Count;
            if (_rightHeaderSubtitleText != null)
            {
                string destWord = isSilo ? "Siloya" : "Ambara";
                _rightHeaderSubtitleText.text = totalEligibleStacks > 0
                    ? $"{totalEligibleStacks} uygun eşya var  •  Tıkla: {destWord} Koy (+1)  •  Shift+Tıkla: Tümü"
                    : $"Çantandaki Eşyalar  •  ({destWord} uygun yeni eşya yok)";
            }

            if (_depositAllButton != null)
            {
                _depositAllButton.interactable = totalEligibleStacks > 0;
            }

            for (int i = 0; i < eligibleOrder.Count; i++)
            {
                string id = eligibleOrder[i];
                ItemDefinition def = _itemDatabase.GetItem(id);
                CreateBackpackItemCard(_backpackGridContent, id, def, eligibleCounts[id], eligible: true, isSilo: isSilo);
            }

            for (int i = 0; i < otherOrder.Count; i++)
            {
                string id = otherOrder[i];
                ItemDefinition def = _itemDatabase.GetItem(id);
                CreateBackpackItemCard(_backpackGridContent, id, def, otherCounts[id], eligible: false, isSilo: isSilo);
            }

            bool nothingAtAll = eligibleOrder.Count == 0 && otherOrder.Count == 0;
            if (_backpackEmptyHintText != null)
            {
                _backpackEmptyHintText.gameObject.SetActive(nothingAtAll);
                if (nothingAtAll)
                {
                    _backpackEmptyHintText.text = isSilo
                        ? "Çantanda şu an depolanacak ekin veya tohum yok.\n\nHasat ettiğin buğday, mısır, meyve ve tohumları sağdaki çantandan buraya tek tıkla aktarabilirsin."
                        : "Çantanda şu an depolanacak malzeme veya ürün yok.\n\nKalas, Cıvata, Ekmek, Yem, Yumurta, Süt ve işlenmiş ürünleri çantandan buraya tek tıkla aktarabilirsin.";
                }
            }
        }

        private void CreateBackpackItemCard(Transform parent, string itemId, ItemDefinition def, int qty, bool eligible, bool isSilo)
        {
            GameObject card = new GameObject($"BagCard_{itemId}", typeof(RectTransform), typeof(Image), typeof(Button));
            card.transform.SetParent(parent, false);
            RectTransform cardRt = card.GetComponent<RectTransform>();

            Image bg = card.GetComponent<Image>();
            bg.sprite = s_woodCardRaisedSprite;
            bg.type = Image.Type.Sliced;
            bg.color = eligible
                ? new Color32(246, 224, 186, 255)
                : new Color32(138, 118, 98, 175);

            Shadow drop = card.AddComponent<Shadow>();
            drop.effectColor = new Color32(18, 9, 4, 170);
            drop.effectDistance = new Vector2(0f, -3f);

            Outline rim = card.AddComponent<Outline>();
            rim.effectColor = eligible
                ? new Color32(94, 168, 78, 235)
                : new Color32(76, 54, 36, 160);
            rim.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = card.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.interactable = eligible;
            if (eligible)
            {
                btn.onClick.AddListener(() =>
                {
                    DepositFromBackpack(itemId, IsShiftHeld() ? Mathf.Min(qty, MaxStackPerSlot) : 1);
                    TriggerPulse(_capacityBarRt, 1.07f, 0.15f);
                });
            }

            // Top item name label
            string dispName = def != null ? def.DisplayName : itemId;
            TextMeshProUGUI nameLbl = CreateText("Name", card.transform, dispName, 12f, FontStyles.Bold,
                eligible ? new Color32(48, 24, 10, 255) : new Color32(226, 210, 188, 210),
                TextAlignmentOptions.Top);
            nameLbl.enableAutoSizing = true;
            nameLbl.fontSizeMin = 9.5f;
            nameLbl.fontSizeMax = 12f;
            nameLbl.textWrappingMode = TextWrappingModes.NoWrap;
            nameLbl.overflowMode = TextOverflowModes.Ellipsis;
            nameLbl.rectTransform.anchorMin = new Vector2(0f, 1f);
            nameLbl.rectTransform.anchorMax = new Vector2(1f, 1f);
            nameLbl.rectTransform.pivot = new Vector2(0.5f, 1f);
            nameLbl.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            nameLbl.rectTransform.sizeDelta = new Vector2(-10f, 18f);

            // Center icon
            Sprite icon = def != null ? def.Icon : ItemIconFallbackRegistry.Resolve(itemId, ItemCategory.Resource);
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(card.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0.20f, 0.24f);
            iconRt.anchorMax = new Vector2(0.80f, 0.78f);
            iconRt.offsetMin = Vector2.zero;
            iconRt.offsetMax = Vector2.zero;
            Image iconImg = iconObj.GetComponent<Image>();
            iconImg.sprite = icon;
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            iconImg.color = eligible ? Color.white : new Color(1f, 1f, 1f, 0.55f);

            // Bottom action tag ("← Ekle" or "Silo'ya Ait" / "Ambar'a Ait")
            GameObject tagGo = new GameObject("ActionPill", typeof(RectTransform), typeof(Image));
            tagGo.transform.SetParent(card.transform, false);
            RectTransform tagRt = tagGo.GetComponent<RectTransform>();
            tagRt.anchorMin = new Vector2(0f, 0f);
            tagRt.anchorMax = new Vector2(1f, 0f);
            tagRt.pivot = new Vector2(0.5f, 0f);
            tagRt.anchoredPosition = new Vector2(0f, 4f);
            tagRt.sizeDelta = new Vector2(-10f, 20f);
            tagGo.GetComponent<Image>().color = eligible
                ? new Color32(54, 126, 62, 235)
                : new Color32(58, 42, 28, 195);

            string actionLabel = eligible
                ? (isSilo ? "← Siloya Koy" : "← Ambara Koy")
                : (isSilo ? "Ambar Ürünü" : "Silo Ürünü");
            TextMeshProUGUI tagTxt = CreateText("TagTxt", tagGo.transform, actionLabel, 10.5f, FontStyles.Bold,
                eligible ? new Color32(248, 255, 240, 255) : new Color32(214, 194, 168, 215),
                TextAlignmentOptions.Center);
            StretchFull(tagTxt.rectTransform);

            // Top-right 3D dark-oak quantity badge
            GameObject qtyBadge = new GameObject("QtyBadge", typeof(RectTransform), typeof(Image));
            qtyBadge.transform.SetParent(card.transform, false);
            RectTransform qbRt = qtyBadge.GetComponent<RectTransform>();
            qbRt.anchorMin = new Vector2(1f, 0f);
            qbRt.anchorMax = new Vector2(1f, 0f);
            qbRt.pivot = new Vector2(1f, 0f);
            qbRt.anchoredPosition = new Vector2(-5f, 26f);
            qbRt.sizeDelta = new Vector2(36f, 20f);
            qtyBadge.GetComponent<Image>().color = new Color32(38, 20, 9, 235);

            TextMeshProUGUI cnt = CreateText("Qty", qtyBadge.transform, $"×{qty}", 11.5f, FontStyles.Bold,
                new Color32(255, 234, 174, 255), TextAlignmentOptions.Center);
            StretchFull(cnt.rectTransform);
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

        private string BuildNextSlotCostLabel()
        {
            if (_storage == null) return "Yükselt";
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
                sb.Append('$');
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
            TriggerPulse(slot.RootRt, 1.12f, 0.14f);
        }

        private void DepositFromBackpack(string itemId, int amount)
        {
            ResolveReferences();
            if (_storage == null || _inventory == null || _itemDatabase == null) return;

            ItemDefinition def = _itemDatabase.GetItem(itemId);
            if (!IsItemAllowedInUI(def, _activeKind))
            {
                string msg = _activeKind == FarmStorageKind.Silo
                    ? "Silo'ya sadece ham ekinler ve tohumlar depolanabilir!"
                    : "Ambar'a kalas, cıvata, yem, hayvansal ve işlenmiş ürünler depolanabilir!";
                ToastNotificationUI.Show(msg, ToastType.Warning);
                return;
            }

            int maxAddable = CalculateMaxDepositableIntoSlots(itemId);
            if (maxAddable <= 0)
            {
                string storageName = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";
                ToastNotificationUI.Show($"{storageName} tamamen dolu! Kapasiteyi yükseltmelisin.", ToastType.Warning);
                return;
            }

            int have = _inventory.CountItem(itemId);
            int toMove = Mathf.Min(have, amount, maxAddable);
            if (toMove <= 0) return;

            if (_inventory.RemoveItem(itemId, toMove))
            {
                _storage.TryDeposit(_activeKind, itemId, toMove);
                string storageName = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";
                ToastNotificationUI.Show($"{storageName}'a aktarıldı: +{toMove} {def.DisplayName}", ToastType.Success, def.Icon);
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
                ToastNotificationUI.Show("Çantan dolu! Önce çantanda yer açmalısın.", ToastType.Warning);
                return;
            }

            _storage.TryWithdraw(_activeKind, itemId, actuallyAdded);
            ToastNotificationUI.Show($"Çantana alındı: +{actuallyAdded} {def.DisplayName}", ToastType.Info, def.Icon);
        }

        private void HandleDepositAllClicked()
        {
            ResolveReferences();
            if (_storage == null || _inventory == null || _itemDatabase == null) return;

            int moved = 0;
            int slotCount = _inventory.SlotCount;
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
                TriggerPulse(_capacityBarRt, 1.09f, 0.16f);
                ToastNotificationUI.Show($"{moved} adet eşya çantandan {storageName}'a aktarıldı!", ToastType.Success);
            }
            else if (_storage.GetFreeCapacity(_activeKind) <= 0)
            {
                ToastNotificationUI.Show($"{storageName} tamamen dolu! Kapasiteyi yükseltmelisin.", ToastType.Warning);
            }
            else
            {
                ToastNotificationUI.Show($"Çantanda {storageName}'a aktarılacak uygun eşya yok.", ToastType.Info);
            }
        }

        private void RefreshUpgradeSection()
        {
            int goldCost = _storage.GetUpgradeGoldCost(_activeKind);
            int playerGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            StorageUpgradeRequirement[] reqs = _storage.GetUpgradeRequirements(_activeKind);
            List<string> parts = new List<string>(reqs.Length + 1);
            for (int i = 0; i < reqs.Length; i++)
            {
                int have = _storage.GetAvailableMaterialCount(reqs[i].ItemId, _inventory);
                string hex = have >= reqs[i].RequiredCount ? "#A8F08E" : "#FF9C8A";
                parts.Add($"<color={hex}>{reqs[i].DisplayName} {have}/{reqs[i].RequiredCount}</color>");
            }

            string goldHex = (GameTestMode.UnlimitedResources || playerGold >= goldCost) ? "#FFE082" : "#FF9C8A";
            parts.Add($"<color={goldHex}>{goldCost}$</color>");
            string costSummary = "Gerekli: " + string.Join("  •  ", parts);

            bool canUpgrade = _storage.CanUpgrade(_activeKind, _inventory, playerGold);
            if (_upgradeCostText != null) _upgradeCostText.text = costSummary;
            if (_upgradeButtonLabel != null) _upgradeButtonLabel.text = $"KAPASİTEYİ YÜKSELT (+25)";
            if (_upgradeButton != null)
            {
                _upgradeButton.interactable = canUpgrade;
                Image img = _upgradeButton.GetComponent<Image>();
                if (img != null)
                {
                    img.color = canUpgrade
                        ? new Color32(74, 148, 66, 255)
                        : new Color32(104, 84, 66, 225);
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
                    $"{label} kapasitesi yükseltildi! Seviye {_storage.GetLevel(_activeKind)} · Yeni Kapasite: {_storage.GetCapacity(_activeKind)}",
                    ToastType.Success);
                RefreshAll();
                TriggerPulse(_capacityBarRt, 1.12f, 0.18f);
            }
            else if (!string.IsNullOrEmpty(reason))
            {
                ToastNotificationUI.Show(reason, ToastType.Warning);
            }
        }

        private void TriggerPulse(RectTransform target, float peakScale, float duration)
        {
            if (target == null || !isActiveAndEnabled) return;
            if (_pulseRoutine != null) StopCoroutine(_pulseRoutine);
            _pulseRoutine = StartCoroutine(PulseRoutine(target, peakScale, duration));
        }

        private static IEnumerator PulseRoutine(RectTransform target, float peak, float dur)
        {
            if (target == null) yield break;
            target.localScale = Vector3.one;
            float half = Mathf.Max(0.03f, dur * 0.5f);
            float t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(1f, peak, t / half);
                if (target != null) target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            t = 0f;
            while (t < half)
            {
                t += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(peak, 1f, t / half);
                if (target != null) target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            if (target != null) target.localScale = Vector3.one;
        }

        private static bool IsShiftHeld()
        {
            Keyboard kb = Keyboard.current;
            return kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        }

        // =========================================================================
        // 3D DUAL-PANEL UI CONSTRUCTION (LEFT = STORAGE, RIGHT = PLAYER BACKPACK)
        // =========================================================================
        private void BuildRuntimeUI()
        {
            FindCachedFont();
            EnsureProceduralWoodSprites();

            // Dark vignette backdrop
            _windowRoot = new GameObject("StorageModalBackdrop", typeof(RectTransform), typeof(Image));
            _windowRoot.transform.SetParent(transform, false);
            StretchFull(_windowRoot.GetComponent<RectTransform>());
            _windowRoot.GetComponent<Image>().color = new Color32(14, 9, 5, 198);

            // Centered container holding Left Panel + Center Badge + Right Panel
            GameObject dualHost = new GameObject("DualPanelsContainer", typeof(RectTransform));
            dualHost.transform.SetParent(_windowRoot.transform, false);
            _dualContainerRt = dualHost.GetComponent<RectTransform>();
            _dualContainerRt.anchorMin = new Vector2(0.5f, 0.5f);
            _dualContainerRt.anchorMax = new Vector2(0.5f, 0.5f);
            _dualContainerRt.pivot = new Vector2(0.5f, 0.5f);
            _dualContainerRt.anchoredPosition = new Vector2(0f, -10f);
            _dualContainerRt.sizeDelta = new Vector2(1264f, 664f);

            // -----------------------------------------------------------------
            // LEFT PANEL (708 x 652): AMBAR DEPOSU / SİLO DEPOSU
            // -----------------------------------------------------------------
            RectTransform leftBoard = Create3DWoodenPanel(
                dualHost.transform,
                "LeftStoragePanel",
                anchor: new Vector2(0f, 0.5f),
                pivot: new Vector2(0f, 0.5f),
                pos: new Vector2(0f, 0f),
                size: new Vector2(708f, 652f),
                headerTitle: "AMBAR DEPOSU",
                out _leftHeaderTitleText);

            // Capacity bar card right below header plaque
            GameObject capWell = new GameObject("CapacityWell", typeof(RectTransform), typeof(Image));
            capWell.transform.SetParent(leftBoard, false);
            _capacityBarRt = capWell.GetComponent<RectTransform>();
            _capacityBarRt.anchorMin = new Vector2(0.5f, 1f);
            _capacityBarRt.anchorMax = new Vector2(0.5f, 1f);
            _capacityBarRt.pivot = new Vector2(0.5f, 1f);
            _capacityBarRt.anchoredPosition = new Vector2(0f, -26f);
            _capacityBarRt.sizeDelta = new Vector2(648f, 36f);
            Image capWellImg = capWell.GetComponent<Image>();
            capWellImg.sprite = s_woodSlotRecessedSprite;
            capWellImg.type = Image.Type.Sliced;

            GameObject capFillGo = new GameObject("CapacityFill", typeof(RectTransform), typeof(Image));
            capFillGo.transform.SetParent(capWell.transform, false);
            RectTransform cfRt = capFillGo.GetComponent<RectTransform>();
            cfRt.anchorMin = Vector2.zero;
            cfRt.anchorMax = new Vector2(0f, 1f);
            cfRt.offsetMin = new Vector2(4f, 4f);
            cfRt.offsetMax = new Vector2(-4f, -4f);
            _capacityFillImage = capFillGo.GetComponent<Image>();
            _capacityFillImage.sprite = s_amberBarSprite;
            _capacityFillImage.type = Image.Type.Sliced;

            _capacityValueText = CreateText("CapacityValueText", capWell.transform, "Doluluk: 0 / 50", 15.5f, FontStyles.Bold, new Color32(255, 248, 232, 255), TextAlignmentOptions.Center);
            _capacityValueText.outlineWidth = 0.24f;
            _capacityValueText.outlineColor = new Color32(28, 14, 5, 255);
            StretchFull(_capacityValueText.rectTransform);

            _leftSubtitleText = CreateText("LeftSubHint", leftBoard, "Ambardaki Ürünler  •  Tıkla: Çantaya Al (+1)  •  Shift+Tıkla: Tüm Yığını Al",
                13f, FontStyles.Bold, new Color32(236, 206, 162, 255), TextAlignmentOptions.Center);
            _leftSubtitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _leftSubtitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _leftSubtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _leftSubtitleText.rectTransform.anchoredPosition = new Vector2(0f, -66f);
            _leftSubtitleText.rectTransform.sizeDelta = new Vector2(-24f, 22f);

            // 7x5 Recessed 3D Slot Grid
            GameObject gridWell = new GameObject("StorageSlotsWell", typeof(RectTransform), typeof(Image));
            gridWell.transform.SetParent(leftBoard, false);
            RectTransform gwRt = gridWell.GetComponent<RectTransform>();
            gwRt.anchorMin = new Vector2(0.5f, 1f);
            gwRt.anchorMax = new Vector2(0.5f, 1f);
            gwRt.pivot = new Vector2(0.5f, 1f);
            gwRt.anchoredPosition = new Vector2(0f, -92f);
            gwRt.sizeDelta = new Vector2(656f, 444f);
            Image gwImg = gridWell.GetComponent<Image>();
            gwImg.color = new Color32(34, 19, 10, 180);
            Outline gwOut = gridWell.AddComponent<Outline>();
            gwOut.effectColor = new Color32(168, 122, 68, 130);
            gwOut.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject gridObj = new GameObject("StorageGrid_7x5", typeof(RectTransform), typeof(GridLayoutGroup));
            gridObj.transform.SetParent(gridWell.transform, false);
            StretchFull(gridObj.GetComponent<RectTransform>(), 8f, 8f, 8f, 8f);

            GridLayoutGroup grid = gridObj.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = GridColumns;
            grid.cellSize = new Vector2(83f, 78f);
            grid.spacing = new Vector2(9.5f, 8.5f);
            grid.childAlignment = TextAnchor.UpperCenter;

            _gridSlots.Clear();
            for (int i = 0; i < TotalGridSlots; i++)
            {
                int capturedIdx = i;
                GameObject slotGo = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotGo.transform.SetParent(gridObj.transform, false);
                RectTransform slotRt = slotGo.GetComponent<RectTransform>();

                Image slotBg = slotGo.GetComponent<Image>();
                slotBg.sprite = s_woodSlotRecessedSprite;
                slotBg.type = Image.Type.Sliced;

                Shadow slotSh = slotGo.AddComponent<Shadow>();
                slotSh.effectColor = new Color32(14, 7, 3, 180);
                slotSh.effectDistance = new Vector2(0f, -2.5f);

                // Subtle golden rim when occupied
                GameObject rimGo = new GameObject("GoldRim", typeof(RectTransform), typeof(Image));
                rimGo.transform.SetParent(slotGo.transform, false);
                StretchFull(rimGo.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);
                Image rimImg = rimGo.GetComponent<Image>();
                rimImg.color = new Color32(0, 0, 0, 0);
                rimImg.raycastTarget = false;
                Outline rimOut = rimGo.AddComponent<Outline>();
                rimOut.effectColor = new Color32(218, 174, 88, 180);
                rimOut.effectDistance = new Vector2(1.2f, -1.2f);
                rimImg.enabled = false;

                Button slotBtn = slotGo.GetComponent<Button>();
                slotBtn.targetGraphic = slotBg;
                slotBtn.interactable = false;
                slotBtn.onClick.AddListener(() => OnGridSlotClicked(capturedIdx));

                TextMeshProUGUI nameTxt = CreateText("ItemName", slotGo.transform, "", 9.5f, FontStyles.Bold, new Color32(48, 24, 10, 255), TextAlignmentOptions.Top);
                nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
                nameTxt.overflowMode = TextOverflowModes.Ellipsis;
                nameTxt.rectTransform.anchorMin = new Vector2(0f, 1f);
                nameTxt.rectTransform.anchorMax = new Vector2(1f, 1f);
                nameTxt.rectTransform.pivot = new Vector2(0.5f, 1f);
                nameTxt.rectTransform.anchoredPosition = new Vector2(0f, -3f);
                nameTxt.rectTransform.sizeDelta = new Vector2(-8f, 14f);
                nameTxt.enabled = false;

                GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(slotGo.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.16f, 0.14f);
                iconRt.anchorMax = new Vector2(0.84f, 0.80f);
                iconRt.offsetMin = Vector2.zero;
                iconRt.offsetMax = Vector2.zero;
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                iconImg.enabled = false;

                TextMeshProUGUI fallbackLbl = CreateText("Fallback", slotGo.transform, "", 11f, FontStyles.Bold, new Color32(236, 208, 165, 255), TextAlignmentOptions.Center);
                StretchFull(fallbackLbl.rectTransform, 4f, 4f, 4f, 4f);
                fallbackLbl.enabled = false;

                GameObject countBadge = new GameObject("CountBadge", typeof(RectTransform), typeof(Image));
                countBadge.transform.SetParent(slotGo.transform, false);
                RectTransform cbRt = countBadge.GetComponent<RectTransform>();
                cbRt.anchorMin = new Vector2(1f, 0f);
                cbRt.anchorMax = new Vector2(1f, 0f);
                cbRt.pivot = new Vector2(1f, 0f);
                cbRt.anchoredPosition = new Vector2(-4f, 4f);
                cbRt.sizeDelta = new Vector2(34f, 19f);
                countBadge.GetComponent<Image>().color = new Color32(36, 19, 8, 235);
                countBadge.SetActive(false);

                TextMeshProUGUI countTxt = CreateText("Count", countBadge.transform, "", 11.5f, FontStyles.Bold, new Color32(255, 236, 178, 255), TextAlignmentOptions.Center);
                StretchFull(countTxt.rectTransform);

                _gridSlots.Add(new StorageSlotView
                {
                    RootRt = slotRt,
                    Button = slotBtn,
                    FrameImage = slotBg,
                    HighlightRim = rimImg,
                    IconImage = iconImg,
                    NameText = nameTxt,
                    FallbackLabel = fallbackLbl,
                    CountBadge = countBadge,
                    CountText = countTxt
                });
            }

            // Left Footer: Upgrade Bar
            GameObject upgFooter = new GameObject("LeftUpgradeFooter", typeof(RectTransform), typeof(Image));
            upgFooter.transform.SetParent(leftBoard, false);
            RectTransform ufRt = upgFooter.GetComponent<RectTransform>();
            ufRt.anchorMin = new Vector2(0.5f, 0f);
            ufRt.anchorMax = new Vector2(0.5f, 0f);
            ufRt.pivot = new Vector2(0.5f, 0f);
            ufRt.anchoredPosition = new Vector2(0f, 10f);
            ufRt.sizeDelta = new Vector2(656f, 64f);
            upgFooter.GetComponent<Image>().color = new Color32(38, 21, 11, 230);
            Outline ufOut = upgFooter.AddComponent<Outline>();
            ufOut.effectColor = new Color32(168, 122, 68, 140);
            ufOut.effectDistance = new Vector2(1.5f, -1.5f);

            _upgradeCostText = CreateText("UpgradeCostSummary", upgFooter.transform, "", 13.5f, FontStyles.Bold, new Color32(244, 224, 186, 255), TextAlignmentOptions.MidlineLeft);
            _upgradeCostText.richText = true;
            _upgradeCostText.rectTransform.anchorMin = new Vector2(0f, 0f);
            _upgradeCostText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _upgradeCostText.rectTransform.offsetMin = new Vector2(16f, 6f);
            _upgradeCostText.rectTransform.offsetMax = new Vector2(-236f, -6f);

            _upgradeButton = Create3DBeveledButton("UpgradeCapacityBtn", upgFooter.transform, "KAPASİTEYİ YÜKSELT (+25)", new Color32(74, 148, 66, 255), HandleUpgradeClicked, out _upgradeButtonLabel);
            RectTransform ubRt = _upgradeButton.GetComponent<RectTransform>();
            ubRt.anchorMin = new Vector2(1f, 0.5f);
            ubRt.anchorMax = new Vector2(1f, 0.5f);
            ubRt.pivot = new Vector2(1f, 0.5f);
            ubRt.anchoredPosition = new Vector2(-12f, 0f);
            ubRt.sizeDelta = new Vector2(214f, 44f);

            // -----------------------------------------------------------------
            // CENTER 3D TRANSFER EMBLEM ("⇄")
            // -----------------------------------------------------------------
            GameObject centerMedallion = new GameObject("TransferMedallion", typeof(RectTransform), typeof(Image));
            centerMedallion.transform.SetParent(dualHost.transform, false);
            RectTransform cmRt = centerMedallion.GetComponent<RectTransform>();
            cmRt.anchorMin = new Vector2(0f, 0.5f);
            cmRt.anchorMax = new Vector2(0f, 0.5f);
            cmRt.pivot = new Vector2(0.5f, 0.5f);
            cmRt.anchoredPosition = new Vector2(726f, 0f);
            cmRt.sizeDelta = new Vector2(46f, 64f);
            Image cmImg = centerMedallion.GetComponent<Image>();
            cmImg.sprite = s_woodPlaqueSprite;
            cmImg.type = Image.Type.Sliced;
            Shadow cmSh = centerMedallion.AddComponent<Shadow>();
            cmSh.effectColor = new Color32(12, 6, 2, 200);
            cmSh.effectDistance = new Vector2(0f, -4f);

            TextMeshProUGUI cmTxt = CreateText("Arrows", centerMedallion.transform, "⇄", 28f, FontStyles.Bold, new Color32(255, 224, 132, 255), TextAlignmentOptions.Center);
            cmTxt.outlineWidth = 0.24f;
            cmTxt.outlineColor = new Color32(36, 16, 6, 255);
            StretchFull(cmTxt.rectTransform);

            // -----------------------------------------------------------------
            // RIGHT PANEL (520 x 652): ÇANTAM (ENVANTERİM)
            // -----------------------------------------------------------------
            RectTransform rightBoard = Create3DWoodenPanel(
                dualHost.transform,
                "RightBackpackPanel",
                anchor: new Vector2(1f, 0.5f),
                pivot: new Vector2(1f, 0.5f),
                pos: new Vector2(0f, 0f),
                size: new Vector2(520f, 652f),
                headerTitle: "ÇANTAM (ENVANTERİM)",
                out _);

            // Top-right red close button on Right Panel
            Button closeBtn = Create3DBeveledButton("CloseModalBtn", rightBoard.parent, "✕", new Color32(168, 52, 42, 255), RequestClose, out _);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-10f, -10f);
            closeRt.sizeDelta = new Vector2(40f, 40f);

            _rightHeaderSubtitleText = CreateText("RightSubHint", rightBoard, "Tıkla: Depoya Koy (+1)  •  Shift+Tıkla: Tümü",
                13f, FontStyles.Bold, new Color32(236, 206, 162, 255), TextAlignmentOptions.Center);
            _rightHeaderSubtitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _rightHeaderSubtitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _rightHeaderSubtitleText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _rightHeaderSubtitleText.rectTransform.anchoredPosition = new Vector2(0f, -28f);
            _rightHeaderSubtitleText.rectTransform.sizeDelta = new Vector2(-24f, 24f);

            // Recessed Scrollable 4-Column Backpack Grid Well
            GameObject bagWell = new GameObject("BackpackGridWell", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            bagWell.transform.SetParent(rightBoard, false);
            RectTransform bwRt = bagWell.GetComponent<RectTransform>();
            bwRt.anchorMin = new Vector2(0.5f, 1f);
            bwRt.anchorMax = new Vector2(0.5f, 1f);
            bwRt.pivot = new Vector2(0.5f, 1f);
            bwRt.anchoredPosition = new Vector2(0f, -58f);
            bwRt.sizeDelta = new Vector2(472f, 478f);
            Image bwImg = bagWell.GetComponent<Image>();
            bwImg.color = new Color32(34, 19, 10, 185);
            Outline bwOut = bagWell.AddComponent<Outline>();
            bwOut.effectColor = new Color32(168, 122, 68, 130);
            bwOut.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject bagContent = new GameObject("BackpackGridContent", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            bagContent.transform.SetParent(bagWell.transform, false);
            RectTransform bcRt = bagContent.GetComponent<RectTransform>();
            bcRt.anchorMin = new Vector2(0f, 1f);
            bcRt.anchorMax = new Vector2(1f, 1f);
            bcRt.pivot = new Vector2(0.5f, 1f);
            bcRt.anchoredPosition = Vector2.zero;
            bcRt.sizeDelta = Vector2.zero;

            GridLayoutGroup bagGrid = bagContent.GetComponent<GridLayoutGroup>();
            bagGrid.padding = new RectOffset(11, 11, 11, 11);
            bagGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            bagGrid.constraintCount = 4;
            bagGrid.cellSize = new Vector2(105f, 104f);
            bagGrid.spacing = new Vector2(10f, 10f);
            bagGrid.childAlignment = TextAnchor.UpperLeft;

            ContentSizeFitter bagCsf = bagContent.GetComponent<ContentSizeFitter>();
            bagCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            bagCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect bagSr = bagWell.GetComponent<ScrollRect>();
            bagSr.viewport = bwRt;
            bagSr.content = bcRt;
            bagSr.horizontal = false;
            bagSr.vertical = true;
            bagSr.movementType = ScrollRect.MovementType.Clamped;
            bagSr.scrollSensitivity = 32f;

            _backpackGridContent = bagContent.transform;

            _backpackEmptyHintText = CreateText("EmptyBackpackMessage", bagWell.transform, "", 14.5f, FontStyles.Bold, new Color32(226, 198, 160, 230), TextAlignmentOptions.Center);
            _backpackEmptyHintText.textWrappingMode = TextWrappingModes.Normal;
            StretchFull(_backpackEmptyHintText.rectTransform, 28f, 28f, 28f, 28f);
            _backpackEmptyHintText.gameObject.SetActive(false);

            // Right Footer: Big "TÜM UYGUN EŞYALARI AKTAR" Button
            GameObject bagFooter = new GameObject("RightBackpackFooter", typeof(RectTransform));
            bagFooter.transform.SetParent(rightBoard, false);
            RectTransform rfRt = bagFooter.GetComponent<RectTransform>();
            rfRt.anchorMin = new Vector2(0.5f, 0f);
            rfRt.anchorMax = new Vector2(0.5f, 0f);
            rfRt.pivot = new Vector2(0.5f, 0f);
            rfRt.anchoredPosition = new Vector2(0f, 10f);
            rfRt.sizeDelta = new Vector2(472f, 64f);

            _depositAllButton = Create3DBeveledButton("DepositAllEligibleBtn", bagFooter.transform, "← TÜM UYGUN EŞYALARI AMBARA AKTAR",
                new Color32(56, 136, 66, 255), HandleDepositAllClicked, out _depositAllLabel);
            RectTransform daRt = _depositAllButton.GetComponent<RectTransform>();
            daRt.anchorMin = new Vector2(0f, 0.5f);
            daRt.anchorMax = new Vector2(1f, 0.5f);
            daRt.pivot = new Vector2(0.5f, 0.5f);
            daRt.anchoredPosition = Vector2.zero;
            daRt.sizeDelta = new Vector2(0f, 48f);

            // Restore central medallion on top of both frames so it bridges them in 3D!
            centerMedallion.transform.SetAsLastSibling();

            _windowRoot.SetActive(false);
        }

        private RectTransform Create3DWoodenPanel(
            Transform parent,
            string name,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 pos,
            Vector2 size,
            string headerTitle,
            out TextMeshProUGUI headerTextOut)
        {
            GameObject outer = new GameObject(name, typeof(RectTransform), typeof(Image));
            outer.transform.SetParent(parent, false);
            RectTransform outerRt = outer.GetComponent<RectTransform>();
            outerRt.anchorMin = anchor;
            outerRt.anchorMax = anchor;
            outerRt.pivot = pivot;
            outerRt.anchoredPosition = pos;
            outerRt.sizeDelta = size;

            Image outerImg = outer.GetComponent<Image>();
            outerImg.sprite = s_woodOuterFrameSprite;
            outerImg.type = Image.Type.Sliced;

            Shadow outerShadow = outer.AddComponent<Shadow>();
            outerShadow.effectColor = new Color32(8, 4, 1, 210);
            outerShadow.effectDistance = new Vector2(0f, -8f);

            // Inner Dark-Oak Backing Board
            GameObject inner = new GameObject("InnerBoard", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(outer.transform, false);
            RectTransform innerRt = inner.GetComponent<RectTransform>();
            StretchFull(innerRt, 16f, 16f, 16f, 16f);
            Image innerImg = inner.GetComponent<Image>();
            innerImg.sprite = s_woodRecessedWellSprite;
            innerImg.type = Image.Type.Sliced;

            // 4 Brass Corner Rivets for 3D rustic detail
            CreateBrassCornerBracket(outer.transform, new Vector2(0f, 1f), new Vector2(11f, -11f));
            CreateBrassCornerBracket(outer.transform, new Vector2(1f, 1f), new Vector2(-11f, -11f));
            CreateBrassCornerBracket(outer.transform, new Vector2(0f, 0f), new Vector2(11f, 11f));
            CreateBrassCornerBracket(outer.transform, new Vector2(1f, 0f), new Vector2(-11f, 11f));

            // Raised 3D Header Plaque perched at top edge
            GameObject plaque = new GameObject("HeaderPlaque", typeof(RectTransform), typeof(Image));
            plaque.transform.SetParent(outer.transform, false);
            RectTransform pRt = plaque.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 1f);
            pRt.anchorMax = new Vector2(0.5f, 1f);
            pRt.pivot = new Vector2(0.5f, 0.5f);
            pRt.anchoredPosition = new Vector2(0f, 4f);
            pRt.sizeDelta = new Vector2(Mathf.Min(size.x - 90f, 468f), 58f);
            Image pImg = plaque.GetComponent<Image>();
            pImg.sprite = s_woodPlaqueSprite;
            pImg.type = Image.Type.Sliced;

            Shadow pSh = plaque.AddComponent<Shadow>();
            pSh.effectColor = new Color32(14, 7, 2, 195);
            pSh.effectDistance = new Vector2(0f, -4f);

            Outline pOut = plaque.AddComponent<Outline>();
            pOut.effectColor = new Color32(218, 174, 88, 210);
            pOut.effectDistance = new Vector2(1.5f, -1.5f);

            headerTextOut = CreateText("HeaderTitle", plaque.transform, headerTitle, 22f, FontStyles.Bold, new Color32(255, 236, 186, 255), TextAlignmentOptions.Center);
            headerTextOut.enableAutoSizing = true;
            headerTextOut.fontSizeMin = 16f;
            headerTextOut.fontSizeMax = 23f;
            headerTextOut.outlineWidth = 0.24f;
            headerTextOut.outlineColor = new Color32(36, 16, 6, 255);
            StretchFull(headerTextOut.rectTransform, 16f, 4f, 16f, 4f);

            return innerRt;
        }

        private static void CreateBrassCornerBracket(Transform parent, Vector2 anchor, Vector2 anchoredPos)
        {
            GameObject br = new GameObject("BrassRivet", typeof(RectTransform), typeof(Image));
            br.transform.SetParent(parent, false);
            RectTransform rt = br.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(12f, 12f);
            Image img = br.GetComponent<Image>();
            img.color = new Color32(218, 176, 88, 255);
            img.raycastTarget = false;
            Shadow sh = br.AddComponent<Shadow>();
            sh.effectColor = new Color32(24, 12, 4, 200);
            sh.effectDistance = new Vector2(1f, -1.5f);
        }

        private Button Create3DBeveledButton(
            string name,
            Transform parent,
            string label,
            Color32 tint,
            UnityEngine.Events.UnityAction onClick,
            out TextMeshProUGUI labelOut)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);

            Image img = go.GetComponent<Image>();
            img.sprite = s_woodButtonSprite;
            img.type = Image.Type.Sliced;
            img.color = tint;

            Outline rim = go.AddComponent<Outline>();
            rim.effectColor = new Color32(224, 184, 102, 210);
            rim.effectDistance = new Vector2(1.5f, -1.5f);

            Shadow drop = go.AddComponent<Shadow>();
            drop.effectColor = new Color32(14, 7, 2, 195);
            drop.effectDistance = new Vector2(0f, -3.5f);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 248, 224, 255);
            cb.pressedColor = new Color32(198, 186, 168, 255);
            cb.disabledColor = new Color32(150, 138, 124, 175);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
            btn.onClick.AddListener(onClick);

            labelOut = CreateText("Label", go.transform, label, 15f, FontStyles.Bold, new Color32(255, 248, 234, 255), TextAlignmentOptions.Center);
            labelOut.enableAutoSizing = true;
            labelOut.fontSizeMin = 11f;
            labelOut.fontSizeMax = 16f;
            labelOut.outlineWidth = 0.22f;
            labelOut.outlineColor = new Color32(24, 12, 4, 255);
            StretchFull(labelOut.rectTransform, 10f, 3f, 10f, 3f);

            return btn;
        }

        private static void StretchFull(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static void EnsureProceduralWoodSprites()
        {
            if (s_woodOuterFrameSprite != null) return;

            s_woodOuterFrameSprite = CreateBeveledWoodSprite(
                64, 64, 9,
                outerDark: new Color32(30, 16, 8, 255),
                highlight: new Color32(162, 108, 62, 255),
                baseColor: new Color32(112, 68, 38, 255),
                innerDark: new Color32(44, 24, 12, 255),
                grainStrength: 10);

            s_woodRecessedWellSprite = CreateBeveledWoodSprite(
                64, 64, 5,
                outerDark: new Color32(26, 14, 7, 255),
                highlight: new Color32(82, 50, 28, 255),
                baseColor: new Color32(62, 37, 20, 255),
                innerDark: new Color32(42, 24, 12, 255),
                grainStrength: 8);

            s_woodPlaqueSprite = CreateBeveledWoodSprite(
                64, 64, 7,
                outerDark: new Color32(34, 18, 9, 255),
                highlight: new Color32(188, 132, 78, 255),
                baseColor: new Color32(126, 78, 42, 255),
                innerDark: new Color32(68, 38, 18, 255),
                grainStrength: 7);

            s_woodSlotRecessedSprite = CreateBeveledWoodSprite(
                48, 48, 6,
                outerDark: new Color32(32, 18, 9, 255),
                highlight: new Color32(124, 80, 46, 255),
                baseColor: new Color32(54, 31, 16, 255),
                innerDark: new Color32(30, 16, 8, 255),
                grainStrength: 5);

            s_woodCardRaisedSprite = CreateBeveledWoodSprite(
                48, 48, 6,
                outerDark: new Color32(58, 34, 16, 255),
                highlight: new Color32(255, 244, 216, 255),
                baseColor: new Color32(236, 212, 172, 255),
                innerDark: new Color32(168, 132, 88, 255),
                grainStrength: 4);

            s_woodButtonSprite = CreateBeveledWoodSprite(
                48, 36, 5,
                outerDark: new Color32(28, 14, 6, 255),
                highlight: new Color32(235, 235, 235, 255),
                baseColor: new Color32(210, 210, 210, 255),
                innerDark: new Color32(130, 130, 130, 255),
                grainStrength: 4);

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
                Color col = Color.Lerp(new Color(0.84f, 0.42f, 0.12f, 1f), new Color(1.0f, 0.80f, 0.36f, 1f), Mathf.SmoothStep(0f, 1f, t));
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

        private void FindCachedFont()
        {
            if (_cachedFont != null) return;
            if (TMP_Settings.defaultFontAsset != null)
            {
                _cachedFont = TMP_Settings.defaultFontAsset;
                return;
            }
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
