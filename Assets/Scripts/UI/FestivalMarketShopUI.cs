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
            public int StallIndex;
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

        private const string ResourceFolder = "UI/VillageRelations/";
        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        private static readonly Color32 WoodOuterBg       = new Color32(91, 56, 32, 255);
        private static readonly Color32 WoodPlaqueBg      = new Color32(82, 50, 26, 255);
        private static readonly Color32 GoldBorder        = new Color32(216, 173, 86, 255);
        private static readonly Color32 GoldTitle         = new Color32(246, 216, 140, 255);
        private static readonly Color32 ParchmentPage     = new Color32(244, 232, 205, 255);
        private static readonly Color32 ParchmentHairline = new Color32(204, 180, 138, 255);
        private static readonly Color32 CardCream         = new Color32(251, 244, 228, 255);
        private static readonly Color32 CardBorderOuter   = new Color32(194, 166, 119, 255);
        private static readonly Color32 CardBorderInner   = new Color32(219, 200, 160, 255);
        private static readonly Color32 CardPinDot        = new Color32(166, 134, 86, 255);
        private static readonly Color32 CloseBtnBg        = new Color32(158, 53, 42, 255);
        private static readonly Color32 BuyBtnGreen       = new Color32(63, 124, 70, 255);
        private static readonly Color32 BuyBtnGoldBorder  = new Color32(201, 167, 90, 255);
        private static readonly Color32 InkEspresso       = new Color32(43, 24, 10, 255);
        private static readonly Color32 InkWarm           = new Color32(92, 62, 34, 255);

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TMP_FontAsset _font;

        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _goldDisplayText;
        private Transform _dealsGridRoot;

        private readonly List<FestivalDeal> _activeDeals = new List<FestivalDeal>();
        private readonly List<GameObject> _dealCards = new List<GameObject>();
        private int _activeStallIndex;
        private string _activeStallTitle = "Tohum & Meyve Tezgahı";

        public void SetActiveStall(int stallIndex, string stallTitle)
        {
            _activeStallIndex = Mathf.Clamp(stallIndex, 0, 2);
            if (!string.IsNullOrEmpty(stallTitle))
            {
                _activeStallTitle = stallTitle;
            }
        }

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

            // =========================================================================
            // TEZGAH 0 — TOHUM & MEYVE TEZGAHI (4 benzersiz tohum/meyve fırsatı)
            // =========================================================================
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 0,
                Title = "Buğday & Arpa Tohum Paketi",
                Subtitle = "5× Buğday Tohumu (Çantaya eklenir)",
                BadgeText = "-%44 İNDİRİM",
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
                StallIndex = 0,
                Title = "Bereketli Mısır Tohumu Paketi",
                Subtitle = "5× Mısır Tohumu (Çantaya eklenir)",
                BadgeText = "-%44 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "corn_seed",
                Quantity = 5,
                NormalPrice = 75,
                DiscountPrice = 42,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.InventorySeed
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 0,
                Title = "Domates Tohumu Kesesi",
                Subtitle = "5× Domates Tohumu (Çantaya eklenir)",
                BadgeText = "-%47 İNDİRİM",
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
                StallIndex = 0,
                Title = kind == VillageFestivalKind.HasatPanayiri ? "Panayır Özel: Taze Kiraz Kasası" : "Taze Vadi Elması Kasası",
                Subtitle = kind == VillageFestivalKind.HasatPanayiri ? "4× Kiraz (Doğrudan Siloya gider)" : "4× Elma (Doğrudan Siloya gider)",
                BadgeText = "BAHÇE ÖZEL",
                BadgeColor = new Color32(188, 54, 46, 255),
                ItemId = kind == VillageFestivalKind.HasatPanayiri ? "cherry" : "apple",
                Quantity = 4,
                NormalPrice = 112,
                DiscountPrice = 62,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.SiloStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 0,
                Title = "Şeker Kamışı Fidesi",
                Subtitle = "5× Şeker Kamışı Tohumu (Çantaya eklenir)",
                BadgeText = "-%46 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "sugarcane_seed",
                Quantity = 5,
                NormalPrice = 85,
                DiscountPrice = 46,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.InventorySeed
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 0,
                Title = "Altın Arpa Tohumu Paketi",
                Subtitle = "5× Arpa Tohumu (Çantaya eklenir)",
                BadgeText = "-%43 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "barley_seed",
                Quantity = 5,
                NormalPrice = 60,
                DiscountPrice = 34,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.InventorySeed
            });

            // =========================================================================
            // TEZGAH 1 — FIRIN, BAL & PEYNİR TEZGAHI (6 benzersiz köy lezzeti)
            // =========================================================================
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 1,
                Title = "Sıcak Köy Ekmeği Sepeti",
                Subtitle = "3× Taze Ekmek (Doğrudan Ambara gider)",
                BadgeText = "-%45 İNDİRİM",
                BadgeColor = new Color32(198, 108, 38, 255),
                ItemId = "bread",
                Quantity = 3,
                NormalPrice = 84,
                DiscountPrice = 46,
                RemainingStock = 4,
                MaxStock = 4,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 1,
                Title = "Köy Yumurtası Paketi",
                Subtitle = "4× Taze Yumurta (Doğrudan Ambara gider)",
                BadgeText = "-%45 İNDİRİM",
                BadgeColor = new Color32(198, 108, 38, 255),
                ItemId = "egg",
                Quantity = 4,
                NormalPrice = 80,
                DiscountPrice = 44,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 1,
                Title = "Günlük Taze İnek Sütü",
                Subtitle = "3× İnek Sütü (Doğrudan Ambara gider)",
                BadgeText = "MANDIRA ÖZEL",
                BadgeColor = new Color32(58, 136, 174, 255),
                ItemId = "cow_milk",
                Quantity = 3,
                NormalPrice = 105,
                DiscountPrice = 58,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 1,
                Title = "Yayla Tereyağı Kalıbı",
                Subtitle = "2× Tereyağı (Doğrudan Ambara gider)",
                BadgeText = "-%44 İNDİRİM",
                BadgeColor = new Color32(58, 136, 174, 255),
                ItemId = "butter",
                Quantity = 2,
                NormalPrice = 190,
                DiscountPrice = 106,
                RemainingStock = 2,
                MaxStock = 2,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 1,
                Title = "Olgun Köy Peyniri Tekeri",
                Subtitle = "2× Peynir (Doğrudan Ambara gider)",
                BadgeText = "USTA ÜRÜNÜ",
                BadgeColor = new Color32(168, 96, 36, 255),
                ItemId = "cheese",
                Quantity = 2,
                NormalPrice = 280,
                DiscountPrice = 154,
                RemainingStock = 2,
                MaxStock = 2,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 1,
                Title = "Esmer Köy Şekeri & Kurabiye",
                Subtitle = "3× Esmer Şeker (Doğrudan Ambara gider)",
                BadgeText = "-%44 İNDİRİM",
                BadgeColor = new Color32(168, 96, 36, 255),
                ItemId = "brown_sugar",
                Quantity = 3,
                NormalPrice = 114,
                DiscountPrice = 64,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnStorage
            });

            // =========================================================================
            // TEZGAH 2 — MARANGOZ, HIRDAVAT & YEM TEZGAHI (6 benzersiz inşaat/yem paketi)
            // =========================================================================
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 2,
                Title = "Marangoz Kalas Paketi",
                Subtitle = "3× Kalas — Yapı & Tamir (Doğrudan Ambara)",
                BadgeText = "-%44 İNDİRİM",
                BadgeColor = new Color32(154, 106, 62, 255),
                ItemId = FarmStorageManager.PlankItemId,
                Quantity = 3,
                NormalPrice = 135,
                DiscountPrice = 75,
                RemainingStock = 4,
                MaxStock = 4,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 2,
                Title = "Demirci Cıvata Paketi",
                Subtitle = "3× Cıvata — Makine & Yapı (Doğrudan Ambara)",
                BadgeText = "-%45 İNDİRİM",
                BadgeColor = new Color32(154, 106, 62, 255),
                ItemId = FarmStorageManager.BoltItemId,
                Quantity = 3,
                NormalPrice = 195,
                DiscountPrice = 108,
                RemainingStock = 4,
                MaxStock = 4,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 2,
                Title = "Usta Tamir & İnşaat Seti",
                Subtitle = "2× Kalas + 2× Cıvata (Doğrudan Ambara)",
                BadgeText = "SÜPER PAKET",
                BadgeColor = new Color32(179, 61, 53, 255),
                ItemId = FarmStorageManager.PlankItemId,
                Quantity = 2,
                NormalPrice = 220,
                DiscountPrice = 118,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnPlankAndBoltPack
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 2,
                Title = "Depo Genişletme: Çivi & Vida",
                Subtitle = "2× Çivi + 2× Vida (Doğrudan Ambara)",
                BadgeText = "NADİR MALZEME",
                BadgeColor = new Color32(154, 106, 62, 255),
                ItemId = FarmStorageManager.NailItemId,
                Quantity = 2,
                NormalPrice = 140,
                DiscountPrice = 76,
                RemainingStock = 3,
                MaxStock = 3,
                Delivery = DealDeliveryKind.BarnNailAndScrewPack
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 2,
                Title = "Tavuk Yemi Çuvalı",
                Subtitle = "4× Tavuk Yemi (Doğrudan Ambara gider)",
                BadgeText = "-%47 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "feed_chicken",
                Quantity = 4,
                NormalPrice = 72,
                DiscountPrice = 38,
                RemainingStock = 4,
                MaxStock = 4,
                Delivery = DealDeliveryKind.BarnStorage
            });
            _activeDeals.Add(new FestivalDeal
            {
                StallIndex = 2,
                Title = "İnek Yemi Çuvalı",
                Subtitle = "4× İnek Yemi (Doğrudan Ambara gider)",
                BadgeText = "-%46 İNDİRİM",
                BadgeColor = new Color32(46, 134, 62, 255),
                ItemId = "feed_cow",
                Quantity = 4,
                NormalPrice = 96,
                DiscountPrice = 52,
                RemainingStock = 4,
                MaxStock = 4,
                Delivery = DealDeliveryKind.BarnStorage
            });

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
                ToastNotificationUI.Show($"Yetersiz altın! {deal.DiscountPrice}$ gerekli.", ToastType.Warning);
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
            ToastNotificationUI.Show($"{deal.Title} satın alındı! (-{deal.DiscountPrice}$)", ToastType.Success);
            RefreshDealsUI();
        }

        private static bool DeliverDealItems(FestivalDeal deal)
        {
            switch (deal.Delivery)
            {
                case DealDeliveryKind.InventorySeed:
                {
                    InventoryController inv = FindAnyObjectByType<InventoryController>(FindObjectsInactive.Include);
                    ItemDatabase db = FarmASU.Farming.FruitTreeCatalog.ResolveItemDatabase();
                    ItemDefinition def = db != null ? db.GetItem(deal.ItemId) : null;
                    if (inv == null || def == null) return false;
                    int unadded = inv.TryAddItem(def, deal.Quantity);
                    return unadded < deal.Quantity;
                }

                case DealDeliveryKind.BarnStorage:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    int rem = st.TryDeposit(FarmStorageKind.Barn, deal.ItemId, deal.Quantity);
                    return rem < deal.Quantity;
                }

                case DealDeliveryKind.SiloStorage:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    int rem = st.TryDeposit(FarmStorageKind.Silo, deal.ItemId, deal.Quantity);
                    return rem < deal.Quantity;
                }

                case DealDeliveryKind.BarnNailAndScrewPack:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    int remA = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.NailItemId, deal.Quantity);
                    int remB = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.ScrewItemId, deal.Quantity);
                    return (remA + remB) < (deal.Quantity * 2);
                }

                case DealDeliveryKind.BarnPlankAndBoltPack:
                {
                    FarmStorageManager st = FarmStorageManager.Instance;
                    if (st == null) return false;
                    int remA = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.PlankItemId, deal.Quantity);
                    int remB = st.TryDeposit(FarmStorageKind.Barn, FarmStorageManager.BoltItemId, deal.Quantity);
                    return (remA + remB) < (deal.Quantity * 2);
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
            _panelRoot.AddComponent<Image>().color = new Color32(16, 10, 6, 182);
            Button backdropBtn = _panelRoot.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(CloseViaManager);

            // Outer Carved Walnut Book Frame (1120 x 744)
            GameObject frame = CreateUI("WoodFrame", _panelRoot.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(1120f, 744f);
            frame.AddComponent<Image>().color = WoodOuterBg;

            Shadow outerShadow = frame.AddComponent<Shadow>();
            outerShadow.effectColor = new Color32(10, 5, 2, 200);
            outerShadow.effectDistance = new Vector2(0f, -8f);

            Outline fo = frame.AddComponent<Outline>();
            fo.effectColor = GoldBorder;
            fo.effectDistance = new Vector2(3f, -3f);

            CreateCornerBrass(frame.transform, new Vector2(0f, 1f), new Vector2(10f, -10f));
            CreateCornerBrass(frame.transform, new Vector2(1f, 1f), new Vector2(-10f, -10f));
            CreateCornerBrass(frame.transform, new Vector2(0f, 0f), new Vector2(10f, 10f));
            CreateCornerBrass(frame.transform, new Vector2(1f, 0f), new Vector2(-10f, 10f));

            // Header Title
            _headerTitleText = CreateTMP("HeaderTitle", frame.transform, "KÖY PAZARI GÜNÜ • İNDİRİMLİ PAZAR", 27f, FontStyles.Bold, GoldTitle, TextAlignmentOptions.MidlineLeft);
            SetTopLeft(_headerTitleText.rectTransform, 30f, -14f, 670f, 46f);
            Shadow titleSh = _headerTitleText.gameObject.AddComponent<Shadow>();
            titleSh.effectColor = new Color32(34, 18, 6, 220);
            titleSh.effectDistance = new Vector2(1.5f, -2f);

            // Gold Coin Pill Plaque (right-center)
            GameObject goldPill = CreateUI("GoldPill", frame.transform);
            SetTopRight(goldPill.GetComponent<RectTransform>(), -182f, -16f, 198f, 42f);
            goldPill.AddComponent<Image>().color = WoodPlaqueBg;
            Outline gpOut = goldPill.AddComponent<Outline>();
            gpOut.effectColor = new Color32(194, 152, 74, 220);
            gpOut.effectDistance = new Vector2(1.5f, -1.5f);

            HorizontalLayoutGroup gpHlg = goldPill.AddComponent<HorizontalLayoutGroup>();
            gpHlg.childAlignment = TextAnchor.MiddleCenter;
            gpHlg.spacing = 8f;
            gpHlg.childControlWidth = false;
            gpHlg.childControlHeight = false;

            Sprite coinSpr = LoadResourceSprite("Icon_GoldCoin");
            if (coinSpr != null)
            {
                GameObject cIcon = CreateUI("CoinIcon", goldPill.transform);
                Image ciImg = cIcon.AddComponent<Image>();
                ciImg.sprite = coinSpr;
                ciImg.preserveAspect = true;
                ciImg.raycastTarget = false;
                cIcon.GetComponent<RectTransform>().sizeDelta = new Vector2(24f, 24f);
            }

            _goldDisplayText = CreateTMP("GoldText", goldPill.transform, "Kasa: 150$", 19f, FontStyles.Bold, new Color32(252, 232, 178, 255), TextAlignmentOptions.MidlineLeft);
            _goldDisplayText.textWrappingMode = TextWrappingModes.NoWrap;
            ContentSizeFitter gCsf = _goldDisplayText.gameObject.AddComponent<ContentSizeFitter>();
            gCsf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            gCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Crimson-Wood "Kapat [Esc]" Button
            GameObject closeGo = CreateUI("CloseBtn", frame.transform);
            SetTopRight(closeGo.GetComponent<RectTransform>(), -24f, -15f, 142f, 44f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = CloseBtnBg;
            Outline cOut = closeGo.AddComponent<Outline>();
            cOut.effectColor = GoldBorder;
            cOut.effectDistance = new Vector2(2f, -2f);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(CloseViaManager);
            TextMeshProUGUI cTxt = CreateTMP("CloseTxt", closeGo.transform, "Kapat [Esc]", 17.5f, FontStyles.Bold, new Color32(255, 244, 222, 255), TextAlignmentOptions.Center);
            StretchFull(cTxt.rectTransform);

            // Inner Antique Parchment Page
            GameObject sheet = CreateUI("ParchmentSheet", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 22f, 22f, 22f, 74f);
            sheet.AddComponent<Image>().color = ParchmentPage;
            Outline sheetOut = sheet.AddComponent<Outline>();
            sheetOut.effectColor = new Color32(142, 104, 62, 220);
            sheetOut.effectDistance = new Vector2(2f, -2f);

            GameObject pageHl = CreateUI("PageHairline", sheet.transform);
            StretchFull(pageHl.GetComponent<RectTransform>(), 7f, 7f, 7f, 7f);
            Image phImg = pageHl.AddComponent<Image>();
            phImg.color = new Color32(0, 0, 0, 0);
            phImg.raycastTarget = false;
            Outline phOut = pageHl.AddComponent<Outline>();
            phOut.effectColor = ParchmentHairline;
            phOut.effectDistance = new Vector2(1.5f, -1.5f);

            // 2x3 Grid of 6 Deal Cards
            GameObject gridGo = CreateUI("DealsGrid", sheet.transform);
            StretchFull(gridGo.GetComponent<RectTransform>(), 22f, 20f, 22f, 20f);
            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(506f, 192f);
            grid.spacing = new Vector2(20f, 16f);
            grid.childAlignment = TextAnchor.UpperCenter;
            _dealsGridRoot = gridGo.transform;

            _panelRoot.SetActive(false);
        }

        private void RefreshDealsUI()
        {
            string stallUpper = string.IsNullOrEmpty(_activeStallTitle) ? "FESTİVAL PAZARI" : _activeStallTitle.ToUpperInvariant();
            if (VillageEventManager.Instance != null &&
                VillageEventManager.TryGetFestivalDef(VillageEventManager.Instance.ActiveFestival, out VillageFestivalDef fDef))
            {
                _headerTitleText.text = $"{fDef.Title.ToUpperInvariant()} • {stallUpper}";
            }
            else if (_headerTitleText != null)
            {
                _headerTitleText.text = $"{stallUpper} • İNDİRİMLİ PAZAR";
            }

            int gold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            if (_goldDisplayText != null) _goldDisplayText.text = $"Kasa: {gold:N0}$";

            for (int i = 0; i < _dealCards.Count; i++)
            {
                if (_dealCards[i] != null) Destroy(_dealCards[i]);
            }
            _dealCards.Clear();

            for (int i = 0; i < _activeDeals.Count; i++)
            {
                FestivalDeal deal = _activeDeals[i];
                if (deal.StallIndex != _activeStallIndex) continue;
                GameObject card = CreateAntiqueDealCard($"Deal_{i}", _dealsGridRoot);

                // Top-left: 1:1 Illustrated Wood-Framed Deal Icon (84x84)
                GameObject iconGo = CreateUI("DealIcon", card.transform);
                SetTopLeft(iconGo.GetComponent<RectTransform>(), 14f, -14f, 84f, 84f);
                Image iconImg = iconGo.AddComponent<Image>();
                Sprite dealSpr = ResolveDealIconSprite(deal);
                if (dealSpr != null)
                {
                    iconImg.sprite = dealSpr;
                    iconImg.preserveAspect = true;
                    iconImg.color = Color.white;
                }
                else
                {
                    iconImg.color = new Color32(236, 220, 186, 255);
                    Outline io = iconGo.AddComponent<Outline>();
                    io.effectColor = CardBorderOuter;
                    io.effectDistance = new Vector2(2f, -2f);
                }

                // Top-right: Colored Ribbon Badge
                GameObject badge = CreateUI("Badge", card.transform);
                SetTopRight(badge.GetComponent<RectTransform>(), 2f, -12f, 152f, 30f);
                Image bImg = badge.AddComponent<Image>();
                bImg.color = NormalizeRibbonColor(deal.BadgeText, deal.BadgeColor);
                Shadow bSh = badge.AddComponent<Shadow>();
                bSh.effectColor = new Color32(28, 16, 8, 130);
                bSh.effectDistance = new Vector2(0f, -2f);
                TextMeshProUGUI bTxt = CreateTMP("BTxt", badge.transform, deal.BadgeText, 13.5f, FontStyles.Bold, new Color32(255, 248, 232, 255), TextAlignmentOptions.Center);
                StretchFull(bTxt.rectTransform);

                // Deal Title & Subtitle (to the right of icon)
                TextMeshProUGUI title = CreateTMP("Title", card.transform, deal.Title, 19.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.TopLeft);
                SetTopLeft(title.rectTransform, 110f, -14f, 236f, 48f);

                TextMeshProUGUI sub = CreateTMP("Sub", card.transform, deal.Subtitle, 13.5f, FontStyles.Italic, InkWarm, TextAlignmentOptions.TopLeft);
                SetTopLeft(sub.rectTransform, 110f, -64f, 378f, 34f);

                // Bottom-left: Crystal-clear single rich-text discount line (never overlaps!)
                int savedGold = Mathf.Max(0, deal.NormalPrice - deal.DiscountPrice);
                string priceHtml = $"<color=#7D6B57><s>{deal.NormalPrice}$</s></color>  →  <b><size=22><color=#1E7A34>{deal.DiscountPrice}$</color></size></b>  <size=13><color=#B33D35>(-{savedGold}$)</color></size>";
                TextMeshProUGUI priceTxt = CreateTMP("PriceBanner", card.transform, priceHtml, 17f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.MidlineLeft);
                priceTxt.richText = true;
                priceTxt.textWrappingMode = TextWrappingModes.NoWrap;
                RectTransform prRt = priceTxt.rectTransform;
                prRt.anchorMin = new Vector2(0f, 0f);
                prRt.anchorMax = new Vector2(0f, 0f);
                prRt.pivot = new Vector2(0f, 0f);
                prRt.anchoredPosition = new Vector2(16f, 40f);
                prRt.sizeDelta = new Vector2(280f, 32f);

                // Stock line below price
                TextMeshProUGUI stockTxt = CreateTMP("Stock", card.transform, $"Kalan Stok: {deal.RemainingStock}/{deal.MaxStock}", 14f, FontStyles.Bold, InkWarm, TextAlignmentOptions.BottomLeft);
                RectTransform stRt = stockTxt.rectTransform;
                stRt.anchorMin = new Vector2(0f, 0f);
                stRt.anchorMax = new Vector2(0f, 0f);
                stRt.pivot = new Vector2(0f, 0f);
                stRt.anchoredPosition = new Vector2(16f, 15f);
                stRt.sizeDelta = new Vector2(180f, 24f);

                // Bottom-right: Beveled Forest-Green "SATIN AL — XX$" Button with Gold Border
                bool canBuy = deal.RemainingStock > 0 && (GameTestMode.UnlimitedResources || gold >= deal.DiscountPrice);
                GameObject buyGo = CreateUI("BuyBtn", card.transform);
                RectTransform bRt = buyGo.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(1f, 0f);
                bRt.anchorMax = new Vector2(1f, 0f);
                bRt.pivot = new Vector2(1f, 0f);
                bRt.anchoredPosition = new Vector2(-14f, 16f);
                bRt.sizeDelta = new Vector2(204f, 48f);

                Image buyImg = buyGo.AddComponent<Image>();
                buyImg.color = deal.RemainingStock <= 0
                    ? new Color32(126, 114, 98, 220)
                    : (canBuy ? BuyBtnGreen : new Color32(138, 106, 72, 225));

                Outline buyOut = buyGo.AddComponent<Outline>();
                buyOut.effectColor = deal.RemainingStock > 0 ? BuyBtnGoldBorder : new Color32(158, 146, 128, 200);
                buyOut.effectDistance = new Vector2(2f, -2f);

                Shadow buySh = buyGo.AddComponent<Shadow>();
                buySh.effectColor = new Color32(24, 16, 8, 150);
                buySh.effectDistance = new Vector2(0f, -2f);

                Button buyBtn = buyGo.AddComponent<Button>();
                buyBtn.targetGraphic = buyImg;
                buyBtn.interactable = deal.RemainingStock > 0;
                FestivalDeal captured = deal;
                buyBtn.onClick.AddListener(() => TryBuyDeal(captured));

                string buyText = deal.RemainingStock > 0 ? $"SATIN AL • {deal.DiscountPrice}$" : "TÜKENDİ";
                TextMeshProUGUI buyLbl = CreateTMP("BuyLbl", buyGo.transform, buyText, 16.5f, FontStyles.Bold, new Color32(255, 248, 232, 255), TextAlignmentOptions.Center);
                StretchFull(buyLbl.rectTransform);

                _dealCards.Add(card);
            }
        }

        private static GameObject CreateAntiqueDealCard(string name, Transform parent)
        {
            GameObject card = CreateUI(name, parent);
            card.AddComponent<Image>().color = CardCream;

            Outline outer = card.AddComponent<Outline>();
            outer.effectColor = CardBorderOuter;
            outer.effectDistance = new Vector2(1.8f, -1.8f);

            GameObject inner = CreateUI("InnerHairline", card.transform);
            StretchFull(inner.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
            Image iImg = inner.AddComponent<Image>();
            iImg.color = new Color32(0, 0, 0, 0);
            iImg.raycastTarget = false;
            Outline innerOut = inner.AddComponent<Outline>();
            innerOut.effectColor = CardBorderInner;
            innerOut.effectDistance = new Vector2(1f, -1f);

            CreatePinDot(card.transform, new Vector2(0f, 1f), new Vector2(6f, -6f));
            CreatePinDot(card.transform, new Vector2(1f, 1f), new Vector2(-6f, -6f));
            CreatePinDot(card.transform, new Vector2(0f, 0f), new Vector2(6f, 6f));
            CreatePinDot(card.transform, new Vector2(1f, 0f), new Vector2(-6f, 6f));

            return card;
        }

        private static void CreatePinDot(Transform parent, Vector2 anchor, Vector2 offset)
        {
            GameObject dot = CreateUI("PinDot", parent);
            Image img = dot.AddComponent<Image>();
            img.color = CardPinDot;
            img.raycastTarget = false;
            RectTransform rt = dot.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(4f, 4f);
        }

        private static void CreateCornerBrass(Transform parent, Vector2 anchor, Vector2 offset)
        {
            GameObject br = CreateUI("CornerBrass", parent);
            Image img = br.AddComponent<Image>();
            img.color = GoldBorder;
            img.raycastTarget = false;
            RectTransform rt = br.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(9f, 9f);
        }

        private static Color32 NormalizeRibbonColor(string badgeText, Color32 fallback)
        {
            if (string.IsNullOrEmpty(badgeText)) return fallback;
            if (badgeText.Contains("İNDİRİM")) return new Color32(62, 126, 74, 255);
            if (badgeText.Contains("NADİR")) return new Color32(154, 106, 62, 255);
            if (badgeText.Contains("PAZAR")) return new Color32(179, 61, 53, 255);
            return fallback;
        }

        private static Sprite ResolveDealIconSprite(FestivalDeal deal)
        {
            if (deal == null || string.IsNullOrEmpty(deal.ItemId)) return null;
            ItemDatabase db = FarmASU.Farming.FruitTreeCatalog.ResolveItemDatabase();
            ItemDefinition def = db != null ? db.GetItem(deal.ItemId) : null;
            if (def != null && def.Icon != null) return def.Icon;

            string id = deal.ItemId.ToLowerInvariant();
            if (id.Contains("wheat") || id.Contains("barley") || id.Contains("feed_chicken")) return LoadResourceSprite("Icon_Deal_Wheat");
            if (id.Contains("corn") || id.Contains("feed_cow")) return LoadResourceSprite("Icon_Deal_Corn");
            if (id.Contains("plank")) return LoadResourceSprite("Icon_Deal_Plank");
            if (id.Contains("bolt") || id.Contains("nail") || id.Contains("screw")) return LoadResourceSprite("Icon_Deal_Bolt");
            if (id.Contains("tomato") || id.Contains("apple") || id.Contains("cherry")) return LoadResourceSprite("Icon_Deal_Tomato");
            if (id.Contains("sugar")) return LoadResourceSprite("Icon_Deal_Sugarcane");
            return ItemIconFallbackRegistry.Resolve(id, ItemCategory.ProcessedGood);
        }

        private static Sprite LoadResourceSprite(string fileNameWithoutExt)
        {
            if (string.IsNullOrEmpty(fileNameWithoutExt)) return null;
            if (SpriteCache.TryGetValue(fileNameWithoutExt, out Sprite cached) && cached != null)
            {
                return cached;
            }

            string path = ResourceFolder + fileNameWithoutExt;
            Sprite s = Resources.Load<Sprite>(path);
            if (s == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(path);
                if (tex != null)
                {
                    tex.filterMode = FilterMode.Bilinear;
                    tex.wrapMode = TextureWrapMode.Clamp;
                    s = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f);
                }
            }

            if (s != null) SpriteCache[fileNameWithoutExt] = s;
            return s;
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
