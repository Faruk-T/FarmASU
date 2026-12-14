using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Discounted Faraway Festival Market Shop UI ("Festival Pazarı Tezgahı"):
    /// - Offers 6 logical, deeply discounted deals (~40% off normal prices + rare Kalas/Civata/Yem/Fruit packs)
    /// - Stock resets fresh on every new festival day
    /// - Delivers seeds directly into Inventory and bulk resources/feed/fruit directly into Barn/Silo!
    /// </summary>
    public class FestivalMarketShopUI : MonoBehaviour, IModalUI
    {
        public static FestivalMarketShopUI Instance { get; private set; }

        public string WindowId => "FestivalMarketShop";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private enum DealDeliveryKind
        {
            InventorySeed,
            BarnStorage,
            SiloStorage,
            BarnNailAndScrewPack,
            BarnPlankAndBoltPack
        }

        private class FestivalDeal
        {
            public string Title;
            public string Subtitle;
            public string BadgeText;
            public Color32 BadgeColor;
            public string ItemId;
            public int Quantity;
            public int NormalPrice;
            public int DiscountPrice;
            public int RemainingStock;
            public int MaxStock;
            public DealDeliveryKind Delivery;
        }

        private static readonly Color32 InkEspresso = new Color32(46, 24, 10, 255);
        private static readonly Color32 InkWarm = new Color32(94, 58, 28, 255);

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TMP_FontAsset _font;

        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _goldDisplayText;
        private Transform _dealsGridRoot;

        private readonly List<FestivalDeal> _activeDeals = new List<FestivalDeal>();
        private readonly List<GameObject> _dealCards = new List<GameObject>();

        public static FestivalMarketShopUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            FestivalMarketShopUI existing = FindAnyObjectByType<FestivalMarketShopUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FestivalMarketShopUI]");
            Instance = go.AddComponent<FestivalMarketShopUI>();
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
            ResolveFont();
            BuildShopCanvas();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void ResetStockForNewFestival(VillageFestivalKind kind)
        {
            _activeDeals.Clear();

            // 4 Core Discounted Village Bazaar Deals (available at every festival)
            _activeDeals.Add(new FestivalDeal
            {
                Title = "İndirimli Buğday & Arpa Paketi",
                Subtitle = "5× Buğday Tohumu (Çantaya eklenir)",
                BadgeText = "-%40 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "wheat_seed_bag",
                Quantity = 5,
                NormalPrice = 50,
                DiscountPrice = 28,
                RemainingStock = 4,
                MaxStock = 4,
                Delivery = DealDeliveryKind.InventorySeed
            });

            _activeDeals.Add(new FestivalDeal
            {
                Title = "Bereketli Mısır Tohumu Paketi",
                Subtitle = "5× Mısır Tohumu (Çantaya eklenir)",
                BadgeText = "-%40 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "corn_seed",
                Quantity = 5,
                NormalPrice = 75,
                DiscountPrice = 44,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.InventorySeed
            });

            _activeDeals.Add(new FestivalDeal
            {
                Title = "Marangoz Kalas Paketi",
                Subtitle = "2× Kalas (Doğrudan Ambara gider)",
                BadgeText = "NADİR MALZEME",
                BadgeColor = new Color32(168, 96, 36, 255),
                ItemId = FarmStorageManager.PlankItemId,
                Quantity = 2,
                NormalPrice = 85,
                DiscountPrice = 48,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnStorage
            });

            _activeDeals.Add(new FestivalDeal
            {
                Title = "Demirci Civata Paketi",
                Subtitle = "2× Civata (Doğrudan Ambara gider)",
                BadgeText = "NADİR MALZEME",
                BadgeColor = new Color32(168, 96, 36, 255),
                ItemId = FarmStorageManager.BoltItemId,
                Quantity = 2,
                NormalPrice = 95,
                DiscountPrice = 54,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnStorage
            });

            // 2 Festival-Exclusive Special Deals!
            switch (kind)
            {
                case VillageFestivalKind.KoyPazari:
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Pazar Özel: Domates Tohumu",
                        Subtitle = "5× Domates Tohumu (Çantaya eklenir)",
                        BadgeText = "PAZAR ÖZEL",
                        BadgeColor = new Color32(204, 72, 42, 255),
                        ItemId = "tomato_seed",
                        Quantity = 5,
                        NormalPrice = 90,
                        DiscountPrice = 48,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.InventorySeed
                    });
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Pazar Özel: Şeker Kamışı",
                        Subtitle = "5× Şeker Kamışı Tohumu (Çantaya eklenir)",
                        BadgeText = "PAZAR ÖZEL",
                        BadgeColor = new Color32(204, 72, 42, 255),
                        ItemId = "sugarcane_seed",
                        Quantity = 5,
                        NormalPrice = 85,
                        DiscountPrice = 44,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.InventorySeed
                    });
                    break;

                case VillageFestivalKind.FirinSenligi:
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Şenlik Özel: Taze Elma Kasası",
                        Subtitle = "4× Elma — Elmalı Turta için (Siloya gider)",
                        BadgeText = "FIRIN ŞENLİĞİ",
                        BadgeColor = new Color32(198, 86, 38, 255),
                        ItemId = "apple",
                        Quantity = 4,
                        NormalPrice = 88,
                        DiscountPrice = 46,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.SiloStorage
                    });
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Şenlik Özel: Tavuk Yemi Çuvalı",
                        Subtitle = "4× Tavuk Yemi (Doğrudan Ambara gider)",
                        BadgeText = "FIRIN ŞENLİĞİ",
                        BadgeColor = new Color32(198, 86, 38, 255),
                        ItemId = "feed_chicken",
                        Quantity = 4,
                        NormalPrice = 64,
                        DiscountPrice = 34,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.BarnStorage
                    });
                    break;

                case VillageFestivalKind.MandiraBayrami:
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Bayram Özel: İnek Yemi Çuvalı",
                        Subtitle = "4× İnek Yemi (Doğrudan Ambara gider)",
                        BadgeText = "MANDIRA ÖZEL",
                        BadgeColor = new Color32(58, 136, 174, 255),
                        ItemId = "feed_cow",
                        Quantity = 4,
                        NormalPrice = 84,
                        DiscountPrice = 44,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.BarnStorage
                    });
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Depo Büyütme: Çivi & Vida",
                        Subtitle = "2× Çivi + 2× Vida (Doğrudan Ambara gider)",
                        BadgeText = "MANDIRA ÖZEL",
                        BadgeColor = new Color32(58, 136, 174, 255),
                        ItemId = FarmStorageManager.NailItemId,
                        Quantity = 2,
                        NormalPrice = 110,
                        DiscountPrice = 58,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.BarnNailAndScrewPack
                    });
                    break;

                default: // Büyük Hasat Panayırı
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Panayır Özel: Taze Kiraz Kasası",
                        Subtitle = "4× Kiraz — Kiraz Reçeli için (Siloya gider)",
                        BadgeText = "PANAYIR ÖZEL",
                        BadgeColor = new Color32(168, 46, 62, 255),
                        ItemId = "cherry",
                        Quantity = 4,
                        NormalPrice = 120,
                        DiscountPrice = 64,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.SiloStorage
                    });
                    _activeDeals.Add(new FestivalDeal
                    {
                        Title = "Panayır Özel: Usta Tamir Seti",
                        Subtitle = "2× Kalas + 2× Civata (Doğrudan Ambara)",
                        BadgeText = "PANAYIR ÖZEL",
                        BadgeColor = new Color32(168, 46, 62, 255),
                        ItemId = FarmStorageManager.PlankItemId,
                        Quantity = 2,
                        NormalPrice = 150,
                        DiscountPrice = 78,
                        RemainingStock = 3,
                        MaxStock = 3,
                        Delivery = DealDeliveryKind.BarnPlankAndBoltPack
                    });
                    break;
            }

            if (IsOpen) RefreshDealsUI();
        }

        public void Open()
        {
            if (_panelRoot == null) return;
            if (_activeDeals.Count == 0 && VillageEventManager.Instance != null)
            {
                ResetStockForNewFestival(VillageEventManager.Instance.ActiveFestival);
            }
            _panelRoot.SetActive(true);
            RefreshDealsUI();
        }

        public void Close()
        {
            if (_panelRoot != null) _panelRoot.SetActive(false);
        }

        private void CloseViaManager()
        {
            if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
            else Close();
        }

        private void TryBuyDeal(FestivalDeal deal)
        {
            if (deal == null || deal.RemainingStock <= 0) return;

            int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            if (!GameTestMode.UnlimitedResources && gold < deal.DiscountPrice)
            {
                ToastNotificationUI.Show($"Yetersiz altın! {deal.DiscountPrice}g gerekli.", ToastType.Warning);
                return;
            }

            if (!DeliverDealItems(deal))
            {
                ToastNotificationUI.Show("Çanta veya Silo/Ambar kapasitesi dolu!", ToastType.Warning);
                return;
            }

            if (!GameTestMode.UnlimitedResources && ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.AddGold(-deal.DiscountPrice);
            }

            deal.RemainingStock--;
            FarmAudioAndVfxFeedback.PlayCoinReward();
            ToastNotificationUI.Show($"{deal.Title} satın alındı! (-{deal.DiscountPrice}g)", ToastType.Success);
            RefreshDealsUI();
        }

        private static bool DeliverDealItems(FestivalDeal deal)
        {
            switch (deal.Delivery)
            {
                case DealDeliveryKind.InventorySeed:
                {
                    InventoryController inv = FindAnyObjectByType<InventoryController>(FindObjectsInactive.Include);
                    ItemDatabase db = Resources.Load<ItemDatabase>("ItemDatabase");
                    if (db == null)
                    {
                        ItemDatabase[] dbs = Resources.FindObjectsOfTypeAll<ItemDatabase>();
                        if (dbs != null && dbs.Length > 0) db = dbs[0];
                    }
                    ItemDefinition def = db != null ? db.GetItem(deal.ItemId) : null;
                    if (inv == null || def == null) return false;
                    int unadded = inv.TryAddItem(def, deal.Quantity);
                    return unadded < deal.Quantity;
                }

                case DealDeliveryKind.BarnStorage:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    return st.TryDeposit(FarmStorageKind.Barn, deal.ItemId, deal.Quantity) > 0;
                }

                case DealDeliveryKind.SiloStorage:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    return st.TryDeposit(FarmStorageKind.Silo, deal.ItemId, deal.Quantity) > 0;
                }

                case DealDeliveryKind.BarnNailAndScrewPack:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    int a = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.NailItemId, deal.Quantity);
                    int b = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.ScrewItemId, deal.Quantity);
                    return (a + b) > 0;
                }

                case DealDeliveryKind.BarnPlankAndBoltPack:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    int a = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.PlankItemId, deal.Quantity);
                    int b = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.BoltItemId, deal.Quantity);
                    return (a + b) > 0;
                }
            }
            return false;
        }

        // =========================================================================
        // UI CONSTRUCTION & REFRESH
        // =========================================================================

        private void BuildShopCanvas()
        {
            GameObject canvasGo = new GameObject("FestivalMarketShopCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 230;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _panelRoot = CreateUI("FestivalShopBackdrop", canvasGo.transform);
            StretchFull(_panelRoot.GetComponent<RectTransform>());
            _panelRoot.AddComponent<Image>().color = new Color(0.05f, 0.03f, 0.02f, 0.78f);

            GameObject frame = CreateUI("WoodFrame", _panelRoot.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(1060f, 710f);
            frame.AddComponent<Image>().color = new Color32(78, 48, 24, 255);
            Outline fo = frame.AddComponent<Outline>();
            fo.effectColor = new Color32(236, 186, 78, 240);
            fo.effectDistance = new Vector2(3f, -3f);

            _headerTitleText = CreateTMP("HeaderTitle", frame.transform, "FESTİVAL PAZARI • İNDİRİMLİ TEZGAH", 26f, FontStyles.Bold, new Color32(252, 224, 146, 255), TextAlignmentOptions.Left);
            SetTopLeft(_headerTitleText.rectTransform, 26f, -16f, 620f, 40f);

            _goldDisplayText = CreateTMP("GoldText", frame.transform, "Altın: 150g", 21f, FontStyles.Bold, new Color32(252, 218, 92, 255), TextAlignmentOptions.Right);
            SetTopRight(_goldDisplayText.rectTransform, -172f, -18f, 220f, 36f);

            GameObject closeGo = CreateUI("CloseBtn", frame.transform);
            SetTopRight(closeGo.GetComponent<RectTransform>(), -20f, -15f, 134f, 40f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = new Color32(158, 46, 36, 255);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(CloseViaManager);
            TextMeshProUGUI cTxt = CreateTMP("CloseTxt", closeGo.transform, "Kapat [Esc]", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(cTxt.rectTransform);

            GameObject sheet = CreateUI("ParchmentSheet", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 20f, 20f, 20f, 70f);
            sheet.AddComponent<Image>().color = new Color32(239, 226, 196, 255);

            GameObject gridGo = CreateUI("DealsGrid", sheet.transform);
            StretchFull(gridGo.GetComponent<RectTransform>(), 22f, 22f, 22f, 22f);
            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(476f, 180f);
            grid.spacing = new Vector2(22f, 18f);
            grid.childAlignment = TextAnchor.UpperCenter;
            _dealsGridRoot = gridGo.transform;

            _panelRoot.SetActive(false);
        }

        private void RefreshDealsUI()
        {
            if (VillageEventManager.Instance != null &&
                VillageEventManager.TryGetFestivalDef(VillageEventManager.Instance.ActiveFestival, out VillageFestivalDef fDef))
            {
                _headerTitleText.text = $"{fDef.Title.ToUpperInvariant()} • İNDİRİMLİ PAZAR";
            }

            int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            if (_goldDisplayText != null) _goldDisplayText.text = $"Altın: {gold:N0}g";

            for (int i = 0; i < _dealCards.Count; i++)
            {
                if (_dealCards[i] != null) Destroy(_dealCards[i]);
            }
            _dealCards.Clear();

            for (int i = 0; i < _activeDeals.Count; i++)
            {
                FestivalDeal deal = _activeDeals[i];
                GameObject card = CreateUI($"Deal_{i}", _dealsGridRoot);
                card.AddComponent<Image>().color = new Color32(248, 240, 218, 255);
                Outline co = card.AddComponent<Outline>();
                co.effectColor = new Color32(126, 88, 48, 210);
                co.effectDistance = new Vector2(2f, -2f);

                // Discount Badge
                GameObject badge = CreateUI("Badge", card.transform);
                SetTopRight(badge.GetComponent<RectTransform>(), -12f, -12f, 134f, 26f);
                badge.AddComponent<Image>().color = deal.BadgeColor;
                TextMeshProUGUI bTxt = CreateTMP("BTxt", badge.transform, deal.BadgeText, 13f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(bTxt.rectTransform);

                TextMeshProUGUI title = CreateTMP("Title", card.transform, deal.Title, 20f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Left);
                SetTopLeft(title.rectTransform, 16f, -12f, 310f, 30f);

                TextMeshProUGUI sub = CreateTMP("Sub", card.transform, deal.Subtitle, 15f, FontStyles.Italic, InkWarm, TextAlignmentOptions.Left);
                SetTopLeft(sub.rectTransform, 16f, -44f, 444f, 40f);

                // Price + Stock row
                TextMeshProUGUI priceTxt = CreateTMP(
                    "Price",
                    card.transform,
                    $"<s><color=#8A745E>{deal.NormalPrice}g</color></s>   <color=#236B2A><b>{deal.DiscountPrice}g</b></color>",
                    22f,
                    FontStyles.Normal,
                    InkEspresso,
                    TextAlignmentOptions.Left);
                SetTopLeft(priceTxt.rectTransform, 16f, -112f, 210f, 36f);

                TextMeshProUGUI stockTxt = CreateTMP("Stock", card.transform, $"Stok: {deal.RemainingStock}/{deal.MaxStock}", 15f, FontStyles.Bold, InkWarm, TextAlignmentOptions.Left);
                SetTopLeft(stockTxt.rectTransform, 16f, -146f, 180f, 24f);

                // Buy button
                bool canBuy = deal.RemainingStock > 0 && (GameTestMode.UnlimitedResources || gold >= deal.DiscountPrice);
                GameObject buyGo = CreateUI("BuyBtn", card.transform);
                SetTopRight(buyGo.GetComponent<RectTransform>(), -16f, -114f, 186f, 48f);
                Image buyImg = buyGo.AddComponent<Image>();
                buyImg.color = deal.RemainingStock <= 0
                    ? new Color32(126, 114, 98, 220)
                    : (canBuy ? new Color32(52, 134, 58, 255) : new Color32(148, 108, 72, 220));
                Button buyBtn = buyGo.AddComponent<Button>();
                buyBtn.targetGraphic = buyImg;
                buyBtn.interactable = deal.RemainingStock > 0;
                FestivalDeal captured = deal;
                buyBtn.onClick.AddListener(() => TryBuyDeal(captured));

                TextMeshProUGUI buyLbl = CreateTMP("BuyLbl", buyGo.transform, deal.RemainingStock > 0 ? "SATIN AL" : "TÜKENDİ", 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(buyLbl.rectTransform);

                _dealCards.Add(card);
            }
        }

        private void ResolveFont()
        {
            if (TMP_Settings.defaultFontAsset != null) { _font = TMP_Settings.defaultFontAsset; return; }
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (existing != null && existing.font != null) _font = existing.font;
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }

        private static void SetTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetTopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private TextMeshProUGUI CreateTMP(string name, Transform parent, string text, float size, FontStyles style, Color32 color, TextAlignmentOptions align)
        {
            GameObject go = CreateUI(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (_font != null) tmp.font = _font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
