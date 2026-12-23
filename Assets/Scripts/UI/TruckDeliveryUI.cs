using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Dual-Panel Farm Truck Cargo & Shipping Depot Export Modal ("Kamyonet Kasası & Sevkiyat"):
    /// - Left Panel: Loaded Truck Cargo Bed (X/40), dynamic seasonal value + +35% Bulk Bonus, Unload & Deliver buttons.
    /// - Right Panel: All sellable farm products across Inventory + Silo + Barn with seasonal trend badges & quick load.
    /// </summary>
    public class TruckDeliveryUI : MonoBehaviour, IModalUI
    {
        public static TruckDeliveryUI Instance { get; private set; }

        private static readonly Color32 WoodDarkBg    = new Color32(58, 34, 18, 250);
        private static readonly Color32 WoodHeaderBg  = new Color32(42, 24, 12, 255);
        private static readonly Color32 ParchmentBg   = new Color32(238, 222, 188, 255);
        private static readonly Color32 CardBg        = new Color32(248, 238, 214, 255);
        private static readonly Color32 GoldBorder    = new Color32(214, 166, 78, 255);
        private static readonly Color32 InkDark       = new Color32(42, 24, 12, 255);
        private static readonly Color32 BtnGreen      = new Color32(46, 132, 58, 255);
        private static readonly Color32 BtnAmber      = new Color32(182, 114, 34, 255);
        private static readonly Color32 BtnMuted      = new Color32(126, 114, 98, 230);
        private static readonly Color32 BtnRed        = new Color32(154, 46, 36, 255);

        private GameObject _root;
        private bool _isAtDepot;
        private TMP_FontAsset _font;

        private TextMeshProUGUI _tickerText;
        private TextMeshProUGUI _cargoHeaderText;
        private TextMeshProUGUI _payoutSummaryText;
        private Button _deliverAllBtn;
        private Image _deliverAllBg;
        private TextMeshProUGUI _deliverAllLabel;

        private RectTransform _cargoListContent;
        private RectTransform _stockListContent;

        public string WindowId => "TruckDeliveryUI";
        public bool IsOpen => _root != null && _root.activeSelf;

        public static TruckDeliveryUI EnsureCreated()
        {
            if (Instance != null) return Instance;
            TruckDeliveryUI existing = FindAnyObjectByType<TruckDeliveryUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ClockAndGoldHUD.Instance != null
                ? ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>()
                : FindAnyObjectByType<Canvas>();
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("TruckDeliveryUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Stretch(go.GetComponent<RectTransform>());

            Instance = go.AddComponent<TruckDeliveryUI>();
            Instance.BuildUI();
            go.SetActive(false);
            return Instance;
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
        }

        public void SetDepotContext(bool atDepot)
        {
            _isAtDepot = atDepot;
        }

        public void Open()
        {
            MarketEconomyManager.EnsureInstance();
            TruckCargoDeliveryController.EnsureInstance();
            if (_root == null) BuildUI();
            if (_root != null)
            {
                _root.SetActive(true);
                _root.transform.SetAsLastSibling();
            }
            RefreshUI();
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        private void BuildUI()
        {
            _root = gameObject;
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            _font = refTmp != null ? refTmp.font : null;

            _root.AddComponent<Image>().color = new Color32(16, 12, 8, 178);

            GameObject frame = CreateUI("TruckCargoFrame", _root.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(1060f, 648f);
            frame.AddComponent<Image>().color = WoodDarkBg;
            Outline fOut = frame.AddComponent<Outline>();
            fOut.effectColor = GoldBorder;
            fOut.effectDistance = new Vector2(3f, -3f);

            // Header
            GameObject header = CreateUI("Header", frame.transform);
            SetAnchorOffset(header.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -68f), Vector2.zero);
            header.AddComponent<Image>().color = WoodHeaderBg;

            TextMeshProUGUI title = CreateTMP("Title", header.transform, "KAMYONET KASASI & VADİ SEVKİYAT İSKELESİ", 21f, FontStyles.Bold, new Color32(252, 224, 152, 255), TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.75f, 1f), new Vector2(22f, 0f), Vector2.zero);

            GameObject closeGo = CreateUI("CloseBtn", header.transform);
            SetAnchorOffset(closeGo.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-144f, -21f), new Vector2(-16f, 21f));
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = BtnRed;
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });
            TextMeshProUGUI cLbl = CreateTMP("CloseLbl", closeGo.transform, "Kapat [Esc]", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(cLbl.rectTransform);

            // Live Market Ticker Strip
            GameObject ticker = CreateUI("MarketTicker", frame.transform);
            SetAnchorOffset(ticker.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(16f, -106f), new Vector2(-16f, -74f));
            ticker.AddComponent<Image>().color = new Color32(34, 62, 42, 240);
            _tickerText = CreateTMP("TickerText", ticker.transform, "Pazar Borsası yükleniyor...", 14.5f, FontStyles.Bold, new Color32(236, 252, 224, 255), TextAlignmentOptions.Center);
            Stretch(_tickerText.rectTransform);

            // LEFT PANEL: Loaded Truck Cargo + Deliver Button
            GameObject leftPanel = CreateUI("LeftCargoPanel", frame.transform);
            SetAnchorOffset(leftPanel.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(0.49f, 1f), new Vector2(16f, 16f), new Vector2(-6f, -116f));
            leftPanel.AddComponent<Image>().color = ParchmentBg;

            _cargoHeaderText = CreateTMP("CargoHeader", leftPanel.transform, "KAMYONET KASASI (0/40)", 17f, FontStyles.Bold, InkDark, TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(_cargoHeaderText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -40f), new Vector2(-14f, -6f));

            _cargoListContent = CreateScrollList("CargoScroll", leftPanel.transform, topInset: 44f, bottomInset: 118f);

            // Bottom delivery summary + deliver button
            GameObject footer = CreateUI("DeliveryFooter", leftPanel.transform);
            SetAnchorOffset(footer.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(10f, 10f), new Vector2(-10f, 110f));
            footer.AddComponent<Image>().color = new Color32(66, 42, 22, 235);

            _payoutSummaryText = CreateTMP("PayoutSummary", footer.transform, "", 14.5f, FontStyles.Bold, new Color32(252, 232, 178, 255), TextAlignmentOptions.Center);
            SetAnchorOffset(_payoutSummaryText.rectTransform, new Vector2(0f, 0.50f), new Vector2(1f, 1f), new Vector2(8f, 0f), new Vector2(-8f, -4f));

            GameObject delGo = CreateUI("DeliverAllBtn", footer.transform);
            SetAnchorOffset(delGo.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(1f, 0.50f), new Vector2(12f, 8f), new Vector2(-12f, -4f));
            _deliverAllBg = delGo.AddComponent<Image>();
            _deliverAllBg.color = BtnGreen;
            _deliverAllBtn = delGo.AddComponent<Button>();
            _deliverAllBtn.targetGraphic = _deliverAllBg;
            _deliverAllBtn.onClick.AddListener(OnClickDeliverAll);
            _deliverAllLabel = CreateTMP("DeliverLbl", delGo.transform, "TÜM KASAYI TESLİM ET (+%35 BONUS)", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(_deliverAllLabel.rectTransform);

            // RIGHT PANEL: Player Stock (Inventory + Silo + Barn) -> Quick Load into Truck
            GameObject rightPanel = CreateUI("RightStockPanel", frame.transform);
            SetAnchorOffset(rightPanel.GetComponent<RectTransform>(), new Vector2(0.51f, 0f), new Vector2(1f, 1f), new Vector2(6f, 16f), new Vector2(-16f, -116f));
            rightPanel.AddComponent<Image>().color = ParchmentBg;

            TextMeshProUGUI rHeader = CreateTMP("StockHeader", rightPanel.transform, "ÇANTA & DEPOLAR — KASAYA YÜKLE", 17f, FontStyles.Bold, InkDark, TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(rHeader.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(14f, -40f), new Vector2(-14f, -6f));

            _stockListContent = CreateScrollList("StockScroll", rightPanel.transform, topInset: 44f, bottomInset: 12f);
        }

        private void OnClickDeliverAll()
        {
            TruckCargoDeliveryController ctrl = TruckCargoDeliveryController.EnsureInstance();
            if (ctrl == null) return;
            if (ctrl.TryDeliverAllCargoAtDepot(out _, out _, out _))
            {
                RefreshUI();
            }
        }

        private void RefreshUI()
        {
            TruckCargoDeliveryController ctrl = TruckCargoDeliveryController.EnsureInstance();
            MarketEconomyManager market = MarketEconomyManager.EnsureInstance();
            ItemDatabase db = FruitTreeCatalog.ResolveItemDatabase();

            if (_tickerText != null && market != null)
            {
                _tickerText.text = $"{market.GetDailyHotSummaryText()}   •   Kamyonetle Sevkiyat İskelesine götürürsen ekstra +%35 Bonus!";
            }

            int totalCargo = ctrl != null ? ctrl.TotalCargoCount : 0;
            if (_cargoHeaderText != null)
            {
                _cargoHeaderText.text = $"KAMYONET KASASI ({totalCargo}/{TruckCargoDeliveryController.MaxCargoItems})";
            }

            // Rebuild Left Cargo List
            ClearChildren(_cargoListContent);
            if (ctrl != null && db != null)
            {
                foreach (var kv in ctrl.CargoItems)
                {
                    if (kv.Value <= 0) continue;
                    ItemDefinition def = db.GetItem(kv.Key);
                    if (def == null) continue;
                    int unitP = MarketEconomyManager.GetDynamicSellPrice(def);
                    int bonusTotal = Mathf.RoundToInt(unitP * kv.Value * TruckCargoDeliveryController.BulkDeliveryBonusMultiplier);
                    BuildCargoRow(_cargoListContent, def, kv.Value, bonusTotal);
                }
            }

            // Rebuild Right Sellable Stock List (Inventory + Silo + Barn)
            ClearChildren(_stockListContent);
            Dictionary<string, int> combinedStock = CollectAllSellableGoods(db);
            foreach (var kv in combinedStock)
            {
                ItemDefinition def = db.GetItem(kv.Key);
                if (def == null) continue;
                int unitP = MarketEconomyManager.GetDynamicSellPrice(def);
                BuildStockRow(_stockListContent, def, kv.Value, unitP);
            }

            // Update Delivery Payout & Button State
            int marketBase = 0;
            int exportTotal = ctrl != null ? ctrl.CalculateCargoExportTotalGold(out marketBase) : 0;
            bool truckAtDepot = ctrl != null && ctrl.IsTruckAtDepot();
            bool hasCargo = totalCargo > 0;

            if (_payoutSummaryText != null)
            {
                if (!hasCargo)
                {
                    _payoutSummaryText.text = "Sağdaki listeden ürün seçip Kamyonet Kasasına yükle.";
                }
                else
                {
                    int bonusExtra = exportTotal - marketBase;
                    _payoutSummaryText.text = $"Pazar Değeri: {marketBase}$  +  Sevkiyat Bonusu: +{bonusExtra}$  =  <color=#FFE47A>{exportTotal}$</color>";
                }
            }

            if (_deliverAllBtn != null)
            {
                bool canDeliver = hasCargo && (truckAtDepot || GameTestMode.UnlimitedResources);
                _deliverAllBtn.interactable = canDeliver;
                _deliverAllBg.color = canDeliver ? BtnGreen : BtnMuted;
                if (!hasCargo)
                {
                    _deliverAllLabel.text = "KASA BOŞ";
                }
                else if (canDeliver)
                {
                    _deliverAllLabel.text = $"TÜM KASAYI TESLİM ET (+{exportTotal}$)";
                }
                else
                {
                    _deliverAllLabel.text = _isAtDepot
                        ? "KAMYONETİ İSKELE ALANINA PARK ET"
                        : "GÜNEYDOĞU SEVKİYAT İSKELESİNE SÜR (+%35)";
                }
            }
        }

        private void BuildCargoRow(Transform parent, ItemDefinition def, int qty, int bonusTotal)
        {
            GameObject row = CreateUI($"Cargo_{def.Id}", parent);
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 52f;
            row.AddComponent<Image>().color = CardBg;

            TextMeshProUGUI lbl = CreateTMP("Info", row.transform,
                $"<b>{def.DisplayName}</b> ×{qty}  <color=#1D6E2A>({bonusTotal}$)</color>",
                14.5f, FontStyles.Normal, InkDark, TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.72f, 1f), new Vector2(12f, 0f), Vector2.zero);

            string id = def.Id;
            CreateMiniBtn(row.transform, "Boşalt", new Vector2(0.74f, 0.14f), new Vector2(0.98f, 0.86f), BtnAmber, () =>
            {
                TruckCargoDeliveryController.EnsureInstance()?.TryUnloadToPlayer(id, qty);
                RefreshUI();
            });
        }

        private void BuildStockRow(Transform parent, ItemDefinition def, int owned, int unitPrice)
        {
            GameObject row = CreateUI($"Stock_{def.Id}", parent);
            LayoutElement le = row.AddComponent<LayoutElement>();
            le.preferredHeight = 54f;
            row.AddComponent<Image>().color = CardBg;

            string trend = MarketEconomyManager.FormatTrendSuffixRich(def.Id);
            TextMeshProUGUI lbl = CreateTMP("Info", row.transform,
                $"<b>{def.DisplayName}</b> (Stok: {owned})\n<size=12>{unitPrice}$/adet{trend}</size>",
                14f, FontStyles.Normal, InkDark, TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(lbl.rectTransform, new Vector2(0f, 0f), new Vector2(0.62f, 1f), new Vector2(12f, 0f), Vector2.zero);

            string id = def.Id;
            CreateMiniBtn(row.transform, "+1", new Vector2(0.63f, 0.16f), new Vector2(0.74f, 0.84f), BtnGreen, () =>
            {
                TruckCargoDeliveryController.EnsureInstance()?.TryLoadFromPlayerSources(id, 1, out _);
                RefreshUI();
            });
            CreateMiniBtn(row.transform, "+5", new Vector2(0.75f, 0.16f), new Vector2(0.86f, 0.84f), BtnGreen, () =>
            {
                TruckCargoDeliveryController.EnsureInstance()?.TryLoadFromPlayerSources(id, 5, out _);
                RefreshUI();
            });
            CreateMiniBtn(row.transform, "Tümü", new Vector2(0.87f, 0.16f), new Vector2(0.98f, 0.84f), BtnAmber, () =>
            {
                TruckCargoDeliveryController.EnsureInstance()?.TryLoadFromPlayerSources(id, owned, out _);
                RefreshUI();
            });
        }

        private static Dictionary<string, int> CollectAllSellableGoods(ItemDatabase db)
        {
            Dictionary<string, int> totals = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (db == null) return totals;

            void AddIfSellable(string id, int qty)
            {
                if (string.IsNullOrEmpty(id) || qty <= 0) return;
                ItemDefinition def = db.GetItem(id);
                if (def == null || def.SellPrice <= 0 || def.Category == ItemCategory.Tool || def.Category == ItemCategory.Seed) return;
                totals[def.Id] = (totals.TryGetValue(def.Id, out int cur) ? cur : 0) + qty;
            }

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            if (inv != null)
            {
                for (int i = 0; i < inv.SlotCount; i++)
                {
                    InventorySlot s = inv.GetSlot(i);
                    if (!s.IsEmpty) AddIfSellable(s.ItemId, s.Quantity);
                }
            }
            FarmStorageManager storage = FarmStorageManager.Instance;
            if (storage != null)
            {
                foreach (var kv in storage.GetAllItems(FarmStorageKind.Silo)) AddIfSellable(kv.Key, kv.Value);
                foreach (var kv in storage.GetAllItems(FarmStorageKind.Barn)) AddIfSellable(kv.Key, kv.Value);
            }
            return totals;
        }

        private RectTransform CreateScrollList(string name, Transform parent, float topInset, float bottomInset)
        {
            GameObject scrollGo = CreateUI(name, parent);
            SetAnchorOffset(scrollGo.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(10f, bottomInset), new Vector2(-10f, -topInset));
            scrollGo.AddComponent<Image>().color = new Color32(218, 200, 166, 200);
            scrollGo.AddComponent<RectMask2D>();
            ScrollRect sr = scrollGo.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            GameObject contentGo = CreateUI("Content", scrollGo.transform);
            RectTransform cRt = contentGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(0.5f, 1f);
            cRt.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = contentGo.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(6, 6, 6, 6);
            vlg.spacing = 6f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            sr.content = cRt;
            return cRt;
        }

        private void CreateMiniBtn(Transform parent, string text, Vector2 minA, Vector2 maxA, Color32 bgCol, Action onClick)
        {
            GameObject go = CreateUI($"Btn_{text}", parent);
            SetAnchorOffset(go.GetComponent<RectTransform>(), minA, maxA, Vector2.zero, Vector2.zero);
            Image img = go.AddComponent<Image>();
            img.color = bgCol;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            TextMeshProUGUI lbl = CreateTMP("Lbl", go.transform, text, 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(lbl.rectTransform);
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--) Destroy(parent.GetChild(i).gameObject);
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUI(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchorOffset(RectTransform rt, Vector2 minA, Vector2 maxA, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = minA;
            rt.anchorMax = maxA;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }
    }
}
