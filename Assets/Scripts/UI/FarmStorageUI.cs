using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Farm Storage Modal for physical 3D Silo & Barn (Ambar) buildings.
    /// Opened exclusively by walking to the physical Silo or Barn in the world and pressing [E].
    /// Supports viewing stored items, depositing from backpack, withdrawing to backpack,
    /// and upgrading capacity (+25) using BOTH Upgrade Materials AND Gold.
    /// </summary>
    public class FarmStorageUI : MonoBehaviour, IModalUI
    {
        public static FarmStorageUI Instance { get; private set; }

        private FarmStorageKind _activeKind = FarmStorageKind.Silo;
        private GameObject _windowRoot;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _capacityText;
        private Image _capacityFillImage;
        private Transform _itemListContainer;
        private TextMeshProUGUI _emptyMessageText;
        private TextMeshProUGUI _upgradeTitleText;
        private TextMeshProUGUI _upgradeCostText;
        private Button _upgradeButton;
        private Button _depositAllButton;
        private TMP_FontAsset _cachedFont;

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
            if (_windowRoot != null) _windowRoot.SetActive(true);
            RefreshAll();
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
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
            int level = _storage.GetLevel(_activeKind);
            int used = _storage.GetUsedCapacity(_activeKind);
            int cap = _storage.GetCapacity(_activeKind);
            float fill = cap > 0 ? Mathf.Clamp01((float)used / cap) : 0f;

            if (_titleText != null)
            {
                _titleText.text = isSilo ? "SİLO — Ekin & Tohum Deposu" : "AMBAR — Malzeme & Ürün Deposu";
            }

            if (_capacityText != null)
            {
                _capacityText.text = $"Seviye {level}   •   Kapasite: {used} / {cap}";
            }

            if (_capacityFillImage != null)
            {
                _capacityFillImage.rectTransform.anchorMax = new Vector2(fill, 1f);
                _capacityFillImage.color = fill >= 0.9f ? UITheme.WarningRed : UITheme.ToastForestGreen;
            }

            RebuildItemRows(isSilo);
            RefreshUpgradeSection(isSilo, cap);
        }

        private void RebuildItemRows(bool isSilo)
        {
            if (_itemListContainer == null) return;

            for (int i = _itemListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_itemListContainer.GetChild(i).gameObject);
            }

            IReadOnlyDictionary<string, int> items = _storage.GetAllItems(_activeKind);
            int rowCount = 0;

            foreach (var kv in items)
            {
                if (kv.Value <= 0) continue;
                ItemDefinition def = _itemDatabase != null ? _itemDatabase.GetItem(kv.Key) : null;
                CreateStoredItemRow(kv.Key, def, kv.Value);
                rowCount++;
            }

            if (_emptyMessageText != null)
            {
                _emptyMessageText.gameObject.SetActive(rowCount == 0);
                _emptyMessageText.text = isSilo
                    ? "Silo şu an boş.\nÇantandaki ekin ve tohumları 'Tümünü Depola' ile buraya aktarabilirsin."
                    : "Ambar şu an boş.\nYükseltme malzemeleri, hayvansal ve işlenmiş ürünleri burada saklayabilirsin.";
            }
        }

        private void CreateStoredItemRow(string itemId, ItemDefinition def, int qty)
        {
            GameObject row = new GameObject($"Row_{itemId}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            row.transform.SetParent(_itemListContainer, false);

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = 52f;
            le.minHeight = 52f;

            Image bg = row.GetComponent<Image>();
            bg.color = new Color32(236, 222, 194, 255);

            // Icon
            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(row.transform, false);
            RectTransform iconRt = iconObj.GetComponent<RectTransform>();
            iconRt.anchorMin = new Vector2(0f, 0.5f);
            iconRt.anchorMax = new Vector2(0f, 0.5f);
            iconRt.pivot = new Vector2(0f, 0.5f);
            iconRt.anchoredPosition = new Vector2(12f, 0f);
            iconRt.sizeDelta = new Vector2(36f, 36f);
            Image iconImg = iconObj.GetComponent<Image>();
            if (def != null && def.Icon != null)
            {
                iconImg.sprite = def.Icon;
                iconImg.preserveAspect = true;
            }
            else
            {
                iconImg.color = UITheme.HarvestGold;
            }

            // Label
            string displayName = def != null ? def.DisplayName : itemId;
            TextMeshProUGUI nameTxt = CreateText("Name", row.transform, $"{displayName}   x{qty}", 18f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
            RectTransform nameRt = nameTxt.rectTransform;
            nameRt.anchorMin = new Vector2(0f, 0f);
            nameRt.anchorMax = new Vector2(1f, 1f);
            nameRt.offsetMin = new Vector2(58f, 4f);
            nameRt.offsetMax = new Vector2(-220f, -4f);

            // Withdraw 1 button
            Button btnOne = CreateButton("TakeOne", row.transform, "1 Al", new Color32(92, 134, 72, 255), () => WithdrawToBackpack(itemId, 1));
            RectTransform oneRt = btnOne.GetComponent<RectTransform>();
            oneRt.anchorMin = new Vector2(1f, 0.5f);
            oneRt.anchorMax = new Vector2(1f, 0.5f);
            oneRt.pivot = new Vector2(1f, 0.5f);
            oneRt.anchoredPosition = new Vector2(-118f, 0f);
            oneRt.sizeDelta = new Vector2(86f, 36f);

            // Withdraw All button
            Button btnAll = CreateButton("TakeAll", row.transform, "Hepsini Al", new Color32(158, 108, 52, 255), () => WithdrawToBackpack(itemId, qty));
            RectTransform allRt = btnAll.GetComponent<RectTransform>();
            allRt.anchorMin = new Vector2(1f, 0.5f);
            allRt.anchorMax = new Vector2(1f, 0.5f);
            allRt.pivot = new Vector2(1f, 0.5f);
            allRt.anchoredPosition = new Vector2(-12f, 0f);
            allRt.sizeDelta = new Vector2(98f, 36f);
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

            int moved = _storage.DepositAllFromInventory(_activeKind, _inventory, _itemDatabase);
            string storageName = _activeKind == FarmStorageKind.Silo ? "Silo" : "Ambar";

            if (moved > 0)
            {
                ToastNotificationUI.Show($"{moved} adet eşya {storageName}'a depolandı!", ToastType.Success);
            }
            else if (_storage.GetFreeCapacity(_activeKind) <= 0)
            {
                ToastNotificationUI.Show($"{storageName} tamamen dolu! Kapasiteyi yükseltmelisin.", ToastType.Warning);
            }
            else
            {
                string expected = _activeKind == FarmStorageKind.Silo ? "ekin veya tohum" : "malzeme veya ürün";
                ToastNotificationUI.Show($"Çantanda depolanacak {expected} bulunamadı.", ToastType.Info);
            }
        }

        private void RefreshUpgradeSection(bool isSilo, int currentCap)
        {
            int nextCap = currentCap + FarmStorageManager.CapacityStepPerUpgrade;
            int goldCost = _storage.GetUpgradeGoldCost(_activeKind);
            int playerGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            if (_upgradeTitleText != null)
            {
                string label = isSilo ? "Silo" : "Ambar";
                _upgradeTitleText.text = $"{label} Kapasitesini Yükselt:  {currentCap} -> {nextCap} (+{FarmStorageManager.CapacityStepPerUpgrade})";
            }

            if (_upgradeCostText != null)
            {
                StorageUpgradeRequirement[] reqs = _storage.GetUpgradeRequirements(_activeKind);
                List<string> parts = new List<string>(reqs.Length + 1);
                for (int i = 0; i < reqs.Length; i++)
                {
                    int have = _storage.GetAvailableMaterialCount(reqs[i].ItemId, _inventory);
                    string hex = have >= reqs[i].RequiredCount ? "#2F7D32" : "#B73A2F";
                    parts.Add($"<color={hex}>{reqs[i].DisplayName}: {have}/{reqs[i].RequiredCount}</color>");
                }

                string goldHex = (GameTestMode.UnlimitedResources || playerGold >= goldCost) ? "#8A5A00" : "#B73A2F";
                parts.Add($"<color={goldHex}>Altın: {goldCost}g</color>");
                _upgradeCostText.text = string.Join("   |   ", parts);
            }

            if (_upgradeButton != null)
            {
                bool canUpgrade = _storage.CanUpgrade(_activeKind, _inventory, playerGold);
                _upgradeButton.interactable = canUpgrade;
                Image btnImg = _upgradeButton.GetComponent<Image>();
                if (btnImg != null)
                {
                    btnImg.color = canUpgrade ? new Color32(62, 138, 68, 255) : new Color32(130, 122, 112, 220);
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
                    $"{label} Seviye {_storage.GetLevel(_activeKind)} oldu! Yeni kapasite: {_storage.GetCapacity(_activeKind)}",
                    ToastType.Success);
                RefreshAll();
            }
            else if (!string.IsNullOrEmpty(reason))
            {
                ToastNotificationUI.Show(reason, ToastType.Warning);
            }
        }

        private void BuildRuntimeUI()
        {
            FindCachedFont();

            // Dim backdrop
            _windowRoot = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
            _windowRoot.transform.SetParent(transform, false);
            RectTransform backdropRt = _windowRoot.GetComponent<RectTransform>();
            backdropRt.anchorMin = Vector2.zero;
            backdropRt.anchorMax = Vector2.one;
            backdropRt.offsetMin = Vector2.zero;
            backdropRt.offsetMax = Vector2.zero;
            _windowRoot.GetComponent<Image>().color = new Color32(18, 13, 9, 175);

            // Main Rustic Panel
            GameObject panel = new GameObject("StoragePanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_windowRoot.transform, false);
            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(720f, 540f);
            panel.GetComponent<Image>().color = new Color32(84, 56, 36, 255);

            // Inner parchment frame
            GameObject inner = new GameObject("ParchmentInner", typeof(RectTransform), typeof(Image));
            inner.transform.SetParent(panel.transform, false);
            RectTransform innerRt = inner.GetComponent<RectTransform>();
            innerRt.anchorMin = Vector2.zero;
            innerRt.anchorMax = Vector2.one;
            innerRt.offsetMin = new Vector2(10f, 10f);
            innerRt.offsetMax = new Vector2(-10f, -10f);
            inner.GetComponent<Image>().color = new Color32(246, 236, 214, 255);

            // Header Bar
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(inner.transform, false);
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.sizeDelta = new Vector2(0f, 58f);
            header.GetComponent<Image>().color = new Color32(72, 47, 29, 255);

            _titleText = CreateText("Title", header.transform, "SİLO", 24f, FontStyles.Bold, UITheme.TextOnDark, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = _titleText.rectTransform;
            titleRt.anchorMin = Vector2.zero;
            titleRt.anchorMax = Vector2.one;
            titleRt.offsetMin = new Vector2(20f, 0f);
            titleRt.offsetMax = new Vector2(-68f, 0f);

            Button closeBtn = CreateButton("CloseButton", header.transform, "X", new Color32(168, 58, 48, 255), RequestClose);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-12f, 0f);
            closeRt.sizeDelta = new Vector2(38f, 38f);

            // Capacity bar + Deposit All row
            GameObject capRow = new GameObject("CapacityRow", typeof(RectTransform));
            capRow.transform.SetParent(inner.transform, false);
            RectTransform capRowRt = capRow.GetComponent<RectTransform>();
            capRowRt.anchorMin = new Vector2(0f, 1f);
            capRowRt.anchorMax = new Vector2(1f, 1f);
            capRowRt.pivot = new Vector2(0.5f, 1f);
            capRowRt.anchoredPosition = new Vector2(0f, -68f);
            capRowRt.sizeDelta = new Vector2(-28f, 44f);

            GameObject barBg = new GameObject("CapBarBg", typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(capRow.transform, false);
            RectTransform barBgRt = barBg.GetComponent<RectTransform>();
            barBgRt.anchorMin = new Vector2(0f, 0.5f);
            barBgRt.anchorMax = new Vector2(1f, 0.5f);
            barBgRt.offsetMin = new Vector2(0f, -16f);
            barBgRt.offsetMax = new Vector2(-204f, 16f);
            barBg.GetComponent<Image>().color = new Color32(55, 39, 26, 230);

            GameObject barFill = new GameObject("CapBarFill", typeof(RectTransform), typeof(Image));
            barFill.transform.SetParent(barBg.transform, false);
            RectTransform barFillRt = barFill.GetComponent<RectTransform>();
            barFillRt.anchorMin = new Vector2(0f, 0f);
            barFillRt.anchorMax = new Vector2(0f, 1f);
            barFillRt.offsetMin = new Vector2(2f, 2f);
            barFillRt.offsetMax = new Vector2(-2f, -2f);
            _capacityFillImage = barFill.GetComponent<Image>();
            _capacityFillImage.color = UITheme.ToastForestGreen;

            _capacityText = CreateText("CapText", barBg.transform, "Seviye 1 • 0 / 50", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform capTxtRt = _capacityText.rectTransform;
            capTxtRt.anchorMin = Vector2.zero;
            capTxtRt.anchorMax = Vector2.one;
            capTxtRt.offsetMin = Vector2.zero;
            capTxtRt.offsetMax = Vector2.zero;

            _depositAllButton = CreateButton("DepositAllBtn", capRow.transform, "Tümünü Depola", new Color32(58, 122, 168, 255), HandleDepositAllClicked);
            RectTransform depRt = _depositAllButton.GetComponent<RectTransform>();
            depRt.anchorMin = new Vector2(1f, 0.5f);
            depRt.anchorMax = new Vector2(1f, 0.5f);
            depRt.pivot = new Vector2(1f, 0.5f);
            depRt.anchoredPosition = Vector2.zero;
            depRt.sizeDelta = new Vector2(190f, 36f);

            // Scrollable Items Area
            GameObject scrollObj = new GameObject("ItemsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollObj.transform.SetParent(inner.transform, false);
            RectTransform scrollRt = scrollObj.GetComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0f, 0f);
            scrollRt.anchorMax = new Vector2(1f, 1f);
            scrollRt.offsetMin = new Vector2(14f, 124f);
            scrollRt.offsetMax = new Vector2(-14f, -122f);
            scrollObj.GetComponent<Image>().color = new Color32(224, 210, 182, 220);

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollObj.transform, false);
            RectTransform vpRt = viewport.GetComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero;
            vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(6f, 6f);
            vpRt.offsetMax = new Vector2(-6f, -6f);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            RectTransform contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.sizeDelta = Vector2.zero;

            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollObj.GetComponent<ScrollRect>();
            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 25f;

            _itemListContainer = content.transform;

            _emptyMessageText = CreateText("EmptyMsg", scrollObj.transform, "", 17f, FontStyles.Italic, new Color32(105, 86, 66, 255), TextAlignmentOptions.Center);
            RectTransform empRt = _emptyMessageText.rectTransform;
            empRt.anchorMin = Vector2.zero;
            empRt.anchorMax = Vector2.one;
            empRt.offsetMin = new Vector2(24f, 16f);
            empRt.offsetMax = new Vector2(-24f, -16f);

            // Bottom Upgrade Card (Material + Gold)
            GameObject upgCard = new GameObject("UpgradeCard", typeof(RectTransform), typeof(Image));
            upgCard.transform.SetParent(inner.transform, false);
            RectTransform upgRt = upgCard.GetComponent<RectTransform>();
            upgRt.anchorMin = new Vector2(0f, 0f);
            upgRt.anchorMax = new Vector2(1f, 0f);
            upgRt.pivot = new Vector2(0.5f, 0f);
            upgRt.anchoredPosition = new Vector2(0f, 12f);
            upgRt.sizeDelta = new Vector2(-28f, 100f);
            upgCard.GetComponent<Image>().color = new Color32(232, 217, 186, 255);

            _upgradeTitleText = CreateText("UpgradeTitle", upgCard.transform, "Kapasiteyi Yükselt", 18f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
            RectTransform utRt = _upgradeTitleText.rectTransform;
            utRt.anchorMin = new Vector2(0f, 0.5f);
            utRt.anchorMax = new Vector2(1f, 1f);
            utRt.offsetMin = new Vector2(16f, 0f);
            utRt.offsetMax = new Vector2(-180f, -6f);

            _upgradeCostText = CreateText("UpgradeCost", upgCard.transform, "", 15f, FontStyles.Bold, UITheme.TextOnParchment, TextAlignmentOptions.MidlineLeft);
            _upgradeCostText.richText = true;
            _upgradeCostText.enableAutoSizing = true;
            _upgradeCostText.fontSizeMin = 11f;
            _upgradeCostText.fontSizeMax = 15f;
            RectTransform ucRt = _upgradeCostText.rectTransform;
            ucRt.anchorMin = new Vector2(0f, 0f);
            ucRt.anchorMax = new Vector2(1f, 0.5f);
            ucRt.offsetMin = new Vector2(16f, 8f);
            ucRt.offsetMax = new Vector2(-180f, 0f);

            _upgradeButton = CreateButton("UpgradeBtn", upgCard.transform, "YÜKSELT (+25)", new Color32(62, 138, 68, 255), HandleUpgradeClicked);
            RectTransform ubRt = _upgradeButton.GetComponent<RectTransform>();
            ubRt.anchorMin = new Vector2(1f, 0.5f);
            ubRt.anchorMax = new Vector2(1f, 0.5f);
            ubRt.pivot = new Vector2(1f, 0.5f);
            ubRt.anchoredPosition = new Vector2(-14f, 0f);
            ubRt.sizeDelta = new Vector2(154f, 52f);

            _windowRoot.SetActive(false);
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

            TextMeshProUGUI txt = CreateText("Label", go.transform, label, 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            txt.enableAutoSizing = true;
            txt.fontSizeMin = 11f;
            txt.fontSizeMax = 15f;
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
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay && canvases[i].isRootCanvas)
                {
                    return canvases[i];
                }
            }
            return canvases.Length > 0 ? canvases[0] : null;
        }
    }
}
