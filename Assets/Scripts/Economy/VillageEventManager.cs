using System;
using FarmASU.Core;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.Economy
{
    public enum VillageFestivalKind
    {
        None = 0,
        KoyPazari = 1,      // Day 5, 25, ... -> Crops & Fruits +40% Gold
        FirinSenligi = 2,   // Day 10, 30, ... -> Bakery Goods +50% Gold & 1.5x XP
        MandiraBayrami = 3, // Day 15, 35, ... -> Dairy/Eggs/Wool +50% Gold & 1.5x XP
        HasatPanayiri = 4   // Day 20, 40, ... -> ALL Goods +35% Gold + Shop -15% Discount
    }

    public readonly struct VillageFestivalDef
    {
        public readonly VillageFestivalKind Kind;
        public readonly string Title;
        public readonly string ShortBanner;
        public readonly string ScheduleHint;
        public readonly string Description;
        public readonly string MuhtarAnnouncement;
        public readonly Color32 BannerAccent;

        public VillageFestivalDef(
            VillageFestivalKind kind,
            string title,
            string shortBanner,
            string scheduleHint,
            string description,
            string muhtarAnnouncement,
            Color32 bannerAccent)
        {
            Kind = kind;
            Title = title;
            ShortBanner = shortBanner;
            ScheduleHint = scheduleHint;
            Description = description;
            MuhtarAnnouncement = muhtarAnnouncement;
            BannerAccent = bannerAccent;
        }
    }

    /// <summary>
    /// Phase 2 Living Village Festival & Market Calendar:
    /// - Every 5th day hosts a rotating special village event (Köy Pazarı, Fırın Şenliği, Mandıra Bayramı, Hasat Panayırı)
    /// - Applies real Gold, XP, and Merchant Shop discount multipliers during active festival days
    /// - Displays a subtle golden top-center Festival Ribbon HUD and triggers a morning Muhtar Kazım announcement!
    /// </summary>
    public class VillageEventManager : MonoBehaviour
    {
        public const int EventIntervalDays = 5;

        public static VillageEventManager Instance { get; private set; }

        public event Action<VillageFestivalKind> OnActiveFestivalChanged;

        public static readonly VillageFestivalDef[] Festivals =
        {
            new VillageFestivalDef(
                VillageFestivalKind.KoyPazari,
                "Köy Pazarı Günü",
                "★ KÖY PAZARI GÜNÜ  •  Ekin & Meyvelerde +%40 Altın ★",
                "Her 20 günde bir (5., 25. Gün...)",
                "Çevre köylerden alıcılar meydana doluştu! Buğday, Arpa, Mısır, Domates, Şeker Kamışı, Elma ve Kiraz teslimatları +%40 ekstra Altın kazandırır.",
                "\"Duyduk duymadık demeyin! Bugün Köy Pazarı Günü — taze ekin ve meyvelere +%40 fazla altın ödeniyor!\"",
                new Color32(218, 152, 42, 255)),

            new VillageFestivalDef(
                VillageFestivalKind.FirinSenligi,
                "Sıcak Fırın Şenliği",
                "★ SICAK FIRIN ŞENLİĞİ  •  Fırın Ürünlerinde +%50 Altın & +%50 XP ★",
                "Her 20 günde bir (10., 30. Gün...)",
                "Hasan Usta ve Zeynep köy meydanında şenlik kurdu! Ekmek, Mısır Ekmeği, Elmalı Turta ve Kurabiye teslimatları +%50 Altın ve +%50 XP verir.",
                "\"Bugün Sıcak Fırın Şenliği yeğenim! Ekmek, turta ve kurabiye getirene +%50 altın ve ekstra XP var!\"",
                new Color32(204, 96, 42, 255)),

            new VillageFestivalDef(
                VillageFestivalKind.MandiraBayrami,
                "Süt & Mandıra Bayramı",
                "★ SÜT & MANDIRA BAYRAMI  •  Hayvansal Ürünlerde +%50 Altın & +%50 XP ★",
                "Her 20 günde bir (15., 35. Gün...)",
                "Köyün en bereketli mandıra günü! Yumurta, İnek Sütü, Krema, Tereyağı, Peynir ve Yün teslimatları +%50 Altın ve +%50 XP verir.",
                "\"Bugün Mandıra Bayramı! Taze süt, yumurta, tereyağı ve peynir satışlarında +%50 bereket bonusu başladı!\"",
                new Color32(72, 156, 192, 255)),

            new VillageFestivalDef(
                VillageFestivalKind.HasatPanayiri,
                "Büyük Hasat Panayırı",
                "★ BÜYÜK HASAT PANAYIRI  •  Tüm Satışlarda +%35 Altın & Mağazada -%15 İndirim ★",
                "Her 20 günde bir (20., 40. Gün...)",
                "Vadinin en büyük bayramı! TÜM sipariş ve köylü satışlarında +%35 Altın bonusu, ayrıca Tüccar Mağazasında tüm gün -%15 şenlik indirimi geçerlidir.",
                "\"Büyük Hasat Panayırı başladı yeğenim! Bugün her üründe +%35 ekstra altın, mağazada da -%15 indirim var!\"",
                new Color32(178, 56, 68, 255))
        };

        public VillageFestivalKind ActiveFestival { get; private set; } = VillageFestivalKind.None;

        private bool _hasManualPreview;
        private VillageFestivalKind _manualPreviewKind = VillageFestivalKind.None;
        private int _lastCheckedDay = -1;
        private int _lastAnnouncedDay = -1;

        // Top-center Festival Ribbon HUD
        private Canvas _ribbonCanvas;
        private GameObject _ribbonRoot;
        private Image _ribbonBg;
        private Image _ribbonLeftIcon;
        private Image _ribbonRightIcon;
        private TextMeshProUGUI _ribbonText;
        private bool _usingIllustratedBanner;

        public static VillageEventManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            VillageEventManager existing = FindAnyObjectByType<VillageEventManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[VillageEventManager]");
            Instance = go.AddComponent<VillageEventManager>();
            return Instance;
        }

        public static VillageFestivalKind GetScheduledFestivalForDay(int day)
        {
            int safeDay = Mathf.Max(1, day);
            if (safeDay % EventIntervalDays != 0) return VillageFestivalKind.None;

            int cycleIndex = ((safeDay / EventIntervalDays) - 1) % 4;
            return (VillageFestivalKind)(cycleIndex + 1);
        }

        public static bool TryGetFestivalDef(VillageFestivalKind kind, out VillageFestivalDef def)
        {
            for (int i = 0; i < Festivals.Length; i++)
            {
                if (Festivals[i].Kind == kind)
                {
                    def = Festivals[i];
                    return true;
                }
            }
            def = default;
            return false;
        }

        public static void GetNextUpcomingFestival(int currentDay, out int daysUntil, out VillageFestivalDef nextDef)
        {
            int safeDay = Mathf.Max(1, currentDay);
            int rem = safeDay % EventIntervalDays;
            int nextEventDay = rem == 0 ? safeDay + EventIntervalDays : safeDay + (EventIntervalDays - rem);
            daysUntil = nextEventDay - safeDay;
            VillageFestivalKind kind = GetScheduledFestivalForDay(nextEventDay);
            if (!TryGetFestivalDef(kind, out nextDef))
            {
                nextDef = Festivals[0];
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            BuildRibbonHud();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            TimeManager tm = TimeManager.Instance;
            int day = tm != null ? tm.Day : 1;

            if (!_hasManualPreview && day != _lastCheckedDay)
            {
                _lastCheckedDay = day;
                SetActiveFestivalInternal(GetScheduledFestivalForDay(day), announce: day != _lastAnnouncedDay);
                if (ActiveFestival != VillageFestivalKind.None)
                {
                    _lastAnnouncedDay = day;
                }
            }

            // Hide festival ribbon during full-screen intro/milestone cinematics
            if (_ribbonRoot != null && ActiveFestival != VillageFestivalKind.None)
            {
                bool cinematicOpen =
                    (OpeningStoryIntroController.Instance != null && OpeningStoryIntroController.Instance.IsOpen) ||
                    (StoryMilestoneCinematicController.Instance != null && StoryMilestoneCinematicController.Instance.IsOpen);
                if (_ribbonRoot.activeSelf == cinematicOpen)
                {
                    _ribbonRoot.SetActive(!cinematicOpen);
                }
            }
        }

        public void SetEventPreview(VillageFestivalKind kind)
        {
            _hasManualPreview = kind != VillageFestivalKind.None;
            _manualPreviewKind = kind;
            SetActiveFestivalInternal(kind, announce: kind != VillageFestivalKind.None);
        }

        public void ResetForNewGame()
        {
            _hasManualPreview = false;
            _manualPreviewKind = VillageFestivalKind.None;
            _lastCheckedDay = -1;
            _lastAnnouncedDay = -1;
            SetActiveFestivalInternal(VillageFestivalKind.None, announce: false);
        }

        public void SyncForLoadedSave()
        {
            _hasManualPreview = false;
            _manualPreviewKind = VillageFestivalKind.None;
            _lastCheckedDay = -1;
            TimeManager tm = TimeManager.Instance;
            int day = tm != null ? tm.Day : 1;
            _lastCheckedDay = day;
            SetActiveFestivalInternal(GetScheduledFestivalForDay(day), announce: false);
        }

        private void SetActiveFestivalInternal(VillageFestivalKind kind, bool announce)
        {
            ActiveFestival = kind;
            RefreshRibbonVisual();
            OnActiveFestivalChanged?.Invoke(kind);

            if (announce && kind != VillageFestivalKind.None && TryGetFestivalDef(kind, out VillageFestivalDef def))
            {
                if (OpeningStoryIntroController.Instance == null || !OpeningStoryIntroController.Instance.IsOpen)
                {
                    OpeningStoryIntroController.ShowVillageSpeechBanner(
                        $"MUHTAR KAZIM • {def.Title.ToUpperInvariant()}",
                        def.MuhtarAnnouncement,
                        6.2f);
                }
            }
        }

        // =========================================================================
        // REAL ECONOMY MULTIPLIERS
        // =========================================================================

        public float GetEventGoldMultiplier(string itemId)
        {
            if (ActiveFestival == VillageFestivalKind.None) return 1f;
            if (ActiveFestival == VillageFestivalKind.HasatPanayiri) return 1.35f;

            string key = string.IsNullOrEmpty(itemId) ? string.Empty : itemId.ToLowerInvariant();
            switch (ActiveFestival)
            {
                case VillageFestivalKind.KoyPazari:
                    if (key == "wheat" || key == "barley" || key == "corn" || key == "tomato" ||
                        key == "sugarcane" || key == "apple" || key == "cherry")
                    {
                        return 1.40f;
                    }
                    return 1f;

                case VillageFestivalKind.FirinSenligi:
                    if (key == "bread" || key == "cornbread" || key == "apple_pie" || key == "cookie")
                    {
                        return 1.50f;
                    }
                    return 1f;

                case VillageFestivalKind.MandiraBayrami:
                    if (key == "egg" || key == "cow_milk" || key == "cream" || key == "butter" ||
                        key == "cheese" || key == "wool")
                    {
                        return 1.50f;
                    }
                    return 1f;

                default:
                    return 1f;
            }
        }

        public float GetEventXpMultiplier(string itemId)
        {
            if (ActiveFestival == VillageFestivalKind.FirinSenligi || ActiveFestival == VillageFestivalKind.MandiraBayrami)
            {
                return GetEventGoldMultiplier(itemId) > 1.01f ? 1.50f : 1f;
            }
            return 1f;
        }

        public float GetEventShopPriceMultiplier()
        {
            return ActiveFestival == VillageFestivalKind.HasatPanayiri ? 0.85f : 1f;
        }

        // =========================================================================
        // TOP-CENTER FESTIVAL RIBBON HUD
        // =========================================================================

        private void BuildRibbonHud()
        {
            GameObject canvasGo = new GameObject("VillageFestivalRibbonCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);

            _ribbonCanvas = canvasGo.GetComponent<Canvas>();
            _ribbonCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _ribbonCanvas.sortingOrder = 120;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _ribbonRoot = new GameObject("FestivalRibbonBar", typeof(RectTransform), typeof(Image));
            _ribbonRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform rt = _ribbonRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -10f);

            _ribbonBg = _ribbonRoot.GetComponent<Image>();
            _ribbonBg.raycastTarget = false;

            Sprite bannerSprite = LoadBannerSprite("UI/VillageRelations/Banner_Festival_Frame");
            _usingIllustratedBanner = bannerSprite != null;

            if (_usingIllustratedBanner)
            {
                rt.sizeDelta = new Vector2(860f, 68f);
                _ribbonBg.sprite = bannerSprite;
                _ribbonBg.preserveAspect = true;
                _ribbonBg.color = Color.white;

                Shadow dropShadow = _ribbonRoot.AddComponent<Shadow>();
                dropShadow.effectColor = new Color32(12, 6, 2, 165);
                dropShadow.effectDistance = new Vector2(0f, -4f);
            }
            else
            {
                rt.sizeDelta = new Vector2(740f, 42f);
                _ribbonBg.color = new Color32(168, 92, 34, 232);
                Outline outline = _ribbonRoot.AddComponent<Outline>();
                outline.effectColor = new Color32(252, 220, 128, 240);
                outline.effectDistance = new Vector2(2f, -2f);
            }

            // Left illustrated basket icon anchored inside the left end of the golden ribbon
            Sprite basketSpr = LoadBannerSprite("UI/VillageRelations/Icon_Banner_Basket");
            if (basketSpr != null && _usingIllustratedBanner)
            {
                GameObject leftGo = new GameObject("LeftIcon", typeof(RectTransform), typeof(Image));
                leftGo.transform.SetParent(_ribbonRoot.transform, false);
                _ribbonLeftIcon = leftGo.GetComponent<Image>();
                _ribbonLeftIcon.sprite = basketSpr;
                _ribbonLeftIcon.preserveAspect = true;
                _ribbonLeftIcon.raycastTarget = false;
                RectTransform lRt = leftGo.GetComponent<RectTransform>();
                lRt.anchorMin = new Vector2(0f, 0.5f);
                lRt.anchorMax = new Vector2(0f, 0.5f);
                lRt.pivot = new Vector2(0f, 0.5f);
                lRt.anchoredPosition = new Vector2(130f, 4f);
                lRt.sizeDelta = new Vector2(44f, 40f);
            }

            // Right sparkling wheat coin icon anchored inside the right end of the golden ribbon
            Sprite coinSpr = LoadBannerSprite("UI/VillageRelations/Icon_Banner_SparkleCoin");
            if (coinSpr != null && _usingIllustratedBanner)
            {
                GameObject rightGo = new GameObject("RightCoinIcon", typeof(RectTransform), typeof(Image));
                rightGo.transform.SetParent(_ribbonRoot.transform, false);
                _ribbonRightIcon = rightGo.GetComponent<Image>();
                _ribbonRightIcon.sprite = coinSpr;
                _ribbonRightIcon.preserveAspect = true;
                _ribbonRightIcon.raycastTarget = false;
                RectTransform rRt = rightGo.GetComponent<RectTransform>();
                rRt.anchorMin = new Vector2(1f, 0.5f);
                rRt.anchorMax = new Vector2(1f, 0.5f);
                rRt.pivot = new Vector2(1f, 0.5f);
                rRt.anchoredPosition = new Vector2(-130f, 4f);
                rRt.sizeDelta = new Vector2(40f, 40f);
            }

            // Center text cleanly bounded between the left and right icons (zero overlap guaranteed!)
            GameObject txtGo = new GameObject("RibbonText", typeof(RectTransform));
            txtGo.transform.SetParent(_ribbonRoot.transform, false);
            _ribbonText = txtGo.AddComponent<TextMeshProUGUI>();
            if (TMP_Settings.defaultFontAsset != null) _ribbonText.font = TMP_Settings.defaultFontAsset;
            else
            {
                TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
                if (existing != null && existing.font != null) _ribbonText.font = existing.font;
            }
            _ribbonText.fontSize = 18.5f;
            _ribbonText.enableAutoSizing = true;
            _ribbonText.fontSizeMin = 12.5f;
            _ribbonText.fontSizeMax = 18.5f;
            _ribbonText.fontStyle = FontStyles.Bold;
            _ribbonText.color = new Color32(255, 250, 234, 255);
            _ribbonText.alignment = TextAlignmentOptions.Center;
            _ribbonText.textWrappingMode = TextWrappingModes.NoWrap;
            _ribbonText.raycastTarget = false;

            RectTransform trt = _ribbonText.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = _usingIllustratedBanner ? new Vector2(180f, 14f) : new Vector2(16f, 2f);
            trt.offsetMax = _usingIllustratedBanner ? new Vector2(-176f, -6f) : new Vector2(-16f, -2f);

            Outline txtOut = txtGo.AddComponent<Outline>();
            txtOut.effectColor = new Color32(68, 36, 10, 235);
            txtOut.effectDistance = new Vector2(1.4f, -1.4f);

            Shadow txtShadow = txtGo.AddComponent<Shadow>();
            txtShadow.effectColor = new Color32(42, 20, 4, 195);
            txtShadow.effectDistance = new Vector2(0f, -2f);

            _ribbonRoot.SetActive(false);
        }

        private void RefreshRibbonVisual()
        {
            if (_ribbonRoot == null) return;

            if (ActiveFestival == VillageFestivalKind.None || !TryGetFestivalDef(ActiveFestival, out VillageFestivalDef def))
            {
                _ribbonRoot.SetActive(false);
                return;
            }

            if (_ribbonBg != null)
            {
                _ribbonBg.color = _usingIllustratedBanner ? Color.white : (Color)def.BannerAccent;
            }

            if (_ribbonText != null)
            {
                string cleanBanner = _usingIllustratedBanner
                    ? def.ShortBanner.Replace("★", string.Empty).Trim()
                    : def.ShortBanner;
                _ribbonText.text = cleanBanner;
            }

            _ribbonRoot.SetActive(true);
        }

        private static Sprite LoadBannerSprite(string resourcePath)
        {
            Sprite s = Resources.Load<Sprite>(resourcePath);
            if (s != null) return s;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;

            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f);
        }
    }
}
