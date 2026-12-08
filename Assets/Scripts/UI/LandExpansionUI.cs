using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.Environment
{
    /// <summary>
    /// Cozy Rustic Carved-Wood & Cream-Parchment Land Expansion purchase modal ("SATILIK ARAZİ").
    /// Opened when interacting ([E]) with any locked Land Expansion signpost across Rings 1-4.
    /// </summary>
    public class LandExpansionUI : MonoBehaviour, IModalUI
    {
        public static LandExpansionUI Instance { get; private set; }

        // Palette matched to the cozy rustic wood & parchment design
        private static readonly Color32 InkTitleWhite = new Color32(255, 252, 245, 255);
        private static readonly Color32 InkSectionBold = new Color32(58, 36, 19, 255);
        private static readonly Color32 InkBody = new Color32(68, 44, 24, 255);
        private static readonly Color32 InkDesc = new Color32(82, 56, 34, 255);
        private static readonly Color32 TitleOutlineDark = new Color32(54, 28, 10, 235);
        private static readonly Color32 ButtonOutlineDark = new Color32(24, 16, 8, 210);

        private const string UnmetHex = "#A83226";
        private const string MetGreenHex = "#2D6B31";

        private GameObject _modalRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _cardWrapperRt;
        private RectTransform _bodyFrameRt;

        private TextMeshProUGUI _titleText;
        private LayoutElement _titleLayout;
        private TextMeshProUGUI _descText;
        private TextMeshProUGUI _reqHeaderText;

        private GameObject _adjacentRowGo;
        private Image _adjacentIconImg;
        private TextMeshProUGUI _adjacentText;

        private TextMeshProUGUI _levelText;
        private TextMeshProUGUI _priceText;

        private TextMeshProUGUI _soilText;
        private TextMeshProUGUI _areaText;

        private GameObject _bonusTreeRowGo;
        private TextMeshProUGUI _bonusTreeText;

        private Button _buyButton;
        private Image _buyButtonBg;
        private Image _buyCoinIcon;
        private TextMeshProUGUI _buyButtonLabel;
        private LayoutElement _buyButtonLabelLayout;

        private TMP_FontAsset _sharedFont;
        private string _activeZoneId;
        private bool _isOpen;
        private float _openAnimTime;

        public string WindowId => "LandExpansionUI";
        public bool IsOpen => _isOpen;

        // Cached SDF bold materials
        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials =
            new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached procedural sprites
        private static Sprite s_cardShadowSprite;
        private static Sprite s_bodyWoodFrameSprite;
        private static Sprite s_headerBannerSprite;
        private static Sprite s_headerWheatLeftSprite;
        private static Sprite s_headerWheatRightSprite;
        private static Sprite s_scrollGearIcon;
        private static Sprite s_levelUpArrowIcon;
        private static Sprite s_goldCoinIcon;
        private static Sprite s_wheatStarIcon;
        private static Sprite s_shovelPlotIcon;
        private static Sprite s_areaMeasureIcon;
        private static Sprite s_checkBadgeIcon;
        private static Sprite s_lockBadgeIcon;
        private static Sprite s_bonusTreeIcon;
        private static Sprite s_btnGreenSprite;
        private static Sprite s_btnDisabledSprite;
        private static Sprite s_btnCloseSprite;

        public static LandExpansionUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            LandExpansionUI existing = FindAnyObjectByType<LandExpansionUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ResolveOverlayCanvas();
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("LandExpansionUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<LandExpansionUI>();
            return Instance;
        }

        private static Canvas ResolveOverlayCanvas()
        {
            if (ClockAndGoldHUD.Instance != null)
            {
                Canvas hudCanvas = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
                if (hudCanvas != null && hudCanvas.renderMode != RenderMode.WorldSpace)
                {
                    return hudCanvas;
                }
            }

            Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude);
            for (int i = 0; i < allCanvases.Length; i++)
            {
                if (allCanvases[i] != null && allCanvases[i].isRootCanvas &&
                    allCanvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    return allCanvases[i];
                }
            }

            // Fallback: create dedicated ScreenSpaceOverlay Canvas (1920x1080)
            GameObject canvasGo = new GameObject("LandExpansionCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 140;

            CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject esGo = new GameObject("EventSystem", typeof(EventSystem));
                esGo.AddComponent<StandaloneInputModule>();
            }

            return canvas;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            BuildUI();
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_isOpen) return;

            _openAnimTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_openAnimTime / 0.18f);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = ease;
            }

            if (_cardWrapperRt != null)
            {
                float s = Mathf.Lerp(0.94f, 1f, ease);
                _cardWrapperRt.localScale = new Vector3(s, s, 1f);
            }
        }

        public void OpenForZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return;
            _activeZoneId = zoneId;
            RefreshView();

            if (UIManager.Instance != null) UIManager.Instance.OpenModal(this);
            else Open();
        }

        public void Open()
        {
            _isOpen = true;
            _openAnimTime = 0f;

            if (_modalRoot != null)
            {
                transform.SetAsLastSibling();
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);

                if (_canvasGroup != null) _canvasGroup.alpha = 0f;
                if (_cardWrapperRt != null) _cardWrapperRt.localScale = new Vector3(0.94f, 0.94f, 1f);

                if (_bodyFrameRt != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_bodyFrameRt);
                }
                if (_cardWrapperRt != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_cardWrapperRt);
                }
                if (_titleText != null)
                {
                    FitSingleLineLabelWidth(_titleText, _titleLayout, 610f);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_titleText.transform.parent as RectTransform);
                }
                if (_buyButtonLabel != null)
                {
                    FitSingleLineLabelWidth(_buyButtonLabel, _buyButtonLabelLayout, 370f);
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_buyButtonLabel.transform.parent as RectTransform);
                }
            }
        }

        public void Close()
        {
            _isOpen = false;
            _activeZoneId = null;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void CloseViaManager()
        {
            if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
            else Close();
        }

        private void RefreshView()
        {
            if (!LandExpansionManager.TryGetDefinition(_activeZoneId, out LandExpansionZoneDef def)) return;

            LandExpansionManager mgr = LandExpansionManager.EnsureInstance();
            bool canBuy = mgr.CanPurchaseZone(def.ZoneId, out string blockReason);
            bool unlimited = GameTestMode.UnlimitedResources;
            bool adjacentOk = mgr.IsAdjacentToUnlockedLand(def) || unlimited;

            int curLevel = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
            int curGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

            bool levelOk = curLevel >= def.RequiredLevel || unlimited;
            bool goldOk = curGold >= def.GoldCost || unlimited;

            if (_titleText != null)
            {
                _titleText.text = $"SATILIK ARAZİ — {def.DisplayName}";
                FitSingleLineLabelWidth(_titleText, _titleLayout, 610f);
            }

            if (_descText != null)
            {
                _descText.text = def.Description;
            }

            if (_reqHeaderText != null)
            {
                _reqHeaderText.text = $"Gereksinimler (Halka {def.Ring}/{LandExpansionManager.MaxRingCount}):";
            }

            // Ring 2-4 adjacency row
            if (_adjacentRowGo != null)
            {
                bool showAdj = def.Ring > 1;
                _adjacentRowGo.SetActive(showAdj);
                if (showAdj)
                {
                    if (_adjacentIconImg != null)
                    {
                        _adjacentIconImg.sprite = adjacentOk ? s_checkBadgeIcon : s_lockBadgeIcon;
                    }
                    if (_adjacentText != null)
                    {
                        _adjacentText.text = adjacentOk
                            ? $"Bitişik Parsel: <color={MetGreenHex}><b>Açık</b></color>"
                            : $"Bitişik Parsel: <color={UnmetHex}><b>Önce bitişik iç parseli aç</b></color>";
                    }
                }
            }

            if (_levelText != null)
            {
                _levelText.text = levelOk
                    ? $"Çiftlik Seviyesi: {curLevel}/{def.RequiredLevel}"
                    : $"Çiftlik Seviyesi: <color={UnmetHex}><b>{curLevel}/{def.RequiredLevel}</b></color>";
            }

            if (_priceText != null)
            {
                _priceText.text = goldOk
                    ? $"Fiyat: {def.GoldCost}g (Kasa: {curGold}g)"
                    : $"Fiyat: {def.GoldCost}g (<color={UnmetHex}><b>Kasa: {curGold}g</b></color>)";
            }

            if (_soilText != null)
            {
                _soilText.text = $"Tarla Kapasitesi: <b>+{def.BonusSoilPlots} Parsel</b>";
            }

            if (_areaText != null)
            {
                _areaText.text = $"{def.SizeXZ.x:0}m × {def.SizeXZ.y:0}m İnşa & Tarım Alanı (+ ağaç/kaya temizleme izni)";
            }

            // Optional Bonus Fruit Tree row (e.g., Doğu Meyve Bahçesi, Kuzey Kiraz Bahçesi)
            if (_bonusTreeRowGo != null)
            {
                bool hasTree = !string.IsNullOrEmpty(def.BonusFruitTreeId);
                _bonusTreeRowGo.SetActive(hasTree);
                if (hasTree && _bonusTreeText != null)
                {
                    string treeName = FruitTreeCatalog.GetSpec(def.BonusFruitTreeId).DisplayName;
                    _bonusTreeText.text = $"Bonus Fidan: <b>1× {treeName}</b>";
                }
            }

            if (_buyButton != null)
            {
                _buyButton.interactable = canBuy;
            }

            if (_buyButtonBg != null)
            {
                _buyButtonBg.sprite = canBuy ? s_btnGreenSprite : s_btnDisabledSprite;
                _buyButtonBg.color = Color.white;
            }

            if (_buyCoinIcon != null)
            {
                _buyCoinIcon.color = canBuy ? Color.white : new Color(0.92f, 0.90f, 0.85f, 0.58f);
            }

            if (_buyButtonLabel != null)
            {
                if (canBuy)
                {
                    _buyButtonLabel.text = $"ARAZİYİ SATIN AL ({def.GoldCost}g)";
                }
                else if (!adjacentOk)
                {
                    _buyButtonLabel.text = "ÖNCE BİTİŞİK PARSELİ AÇ";
                }
                else if (!levelOk)
                {
                    _buyButtonLabel.text = $"SEVİYE {def.RequiredLevel} GEREKLİ ({def.GoldCost}g)";
                }
                else if (!goldOk)
                {
                    _buyButtonLabel.text = $"YETERSİZ ALTIN ({def.GoldCost}g)";
                }
                else
                {
                    _buyButtonLabel.text = string.IsNullOrEmpty(blockReason) ? "KİLİTLİ" : "KOŞULLAR EKSİK";
                }
                FitSingleLineLabelWidth(_buyButtonLabel, _buyButtonLabelLayout, 370f);
            }

            if (_bodyFrameRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_bodyFrameRt);
            }
            if (_cardWrapperRt != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_cardWrapperRt);
            }
        }

        // =========================================================================
        // UI HIERARCHY BUILDER
        // =========================================================================

        private void BuildUI()
        {
            EnsureSpritesBuilt();
            _sharedFont = ResolveFont();

            RectTransform rt = GetComponent<RectTransform>();
            Stretch(rt, 0f, 0f, 0f, 0f);

            // Subtle warm translucent backdrop (clicking outside closes cleanly)
            _modalRoot = new GameObject("LandExpansionModalRoot",
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            _modalRoot.transform.SetParent(transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image backdropImg = _modalRoot.GetComponent<Image>();
            backdropImg.color = new Color32(16, 12, 8, 92);
            Button backdropBtn = _modalRoot.GetComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(CloseViaManager);
            _canvasGroup = _modalRoot.GetComponent<CanvasGroup>();

            // Centered Card Wrapper (auto-fits vertical height of BodyFrame + hosts drop shadow behind it)
            GameObject wrapperGo = new GameObject("CardWrapper",
                typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            wrapperGo.transform.SetParent(_modalRoot.transform, false);
            _cardWrapperRt = wrapperGo.GetComponent<RectTransform>();
            _cardWrapperRt.anchorMin = new Vector2(0.5f, 0.5f);
            _cardWrapperRt.anchorMax = new Vector2(0.5f, 0.5f);
            _cardWrapperRt.pivot = new Vector2(0.5f, 0.5f);
            _cardWrapperRt.anchoredPosition = Vector2.zero;
            _cardWrapperRt.sizeDelta = new Vector2(760f, 540f);

            VerticalLayoutGroup wrapVlg = wrapperGo.GetComponent<VerticalLayoutGroup>();
            wrapVlg.childAlignment = TextAnchor.MiddleCenter;
            wrapVlg.childControlWidth = true;
            wrapVlg.childControlHeight = true;
            wrapVlg.childForceExpandWidth = true;
            wrapVlg.childForceExpandHeight = false;

            ContentSizeFitter wrapCsf = wrapperGo.GetComponent<ContentSizeFitter>();
            wrapCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            wrapCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Soft outer drop shadow behind the wooden card
            GameObject shadowGo = new GameObject("CardDropShadow",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            shadowGo.transform.SetParent(wrapperGo.transform, false);
            shadowGo.GetComponent<LayoutElement>().ignoreLayout = true;
            RectTransform shadowRt = shadowGo.GetComponent<RectTransform>();
            shadowRt.anchorMin = Vector2.zero;
            shadowRt.anchorMax = Vector2.one;
            shadowRt.offsetMin = new Vector2(-22f, -26f);
            shadowRt.offsetMax = new Vector2(22f, 16f);
            Image shadowImg = shadowGo.GetComponent<Image>();
            shadowImg.sprite = s_cardShadowSprite;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.color = Color.white;
            shadowImg.raycastTarget = false;

            // Main Wooden Outer Frame + Cream Parchment Body
            GameObject bodyGo = new GameObject("BodyFrame",
                typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            bodyGo.transform.SetParent(wrapperGo.transform, false);
            _bodyFrameRt = bodyGo.GetComponent<RectTransform>();
            Image bodyImg = bodyGo.GetComponent<Image>();
            bodyImg.sprite = s_bodyWoodFrameSprite;
            bodyImg.type = Image.Type.Sliced;
            bodyImg.color = Color.white;
            bodyImg.raycastTarget = true; // Absorbs clicks inside card so backdrop doesn't close

            VerticalLayoutGroup bodyVlg = bodyGo.GetComponent<VerticalLayoutGroup>();
            // Top padding reserves clean room for the overhanging wooden header banner
            bodyVlg.padding = new RectOffset(42, 42, 92, 34);
            bodyVlg.spacing = 0f;
            bodyVlg.childAlignment = TextAnchor.UpperLeft;
            bodyVlg.childControlWidth = true;
            bodyVlg.childControlHeight = true;
            bodyVlg.childForceExpandWidth = true;
            bodyVlg.childForceExpandHeight = false;

            ContentSizeFitter bodyCsf = bodyGo.GetComponent<ContentSizeFitter>();
            bodyCsf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            bodyCsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 1. Italic Description Paragraph
            _descText = CreateText(
                bodyGo.transform,
                "Description",
                _sharedFont,
                20.5f,
                FontStyles.Italic,
                InkDesc,
                TextAlignmentOptions.TopLeft,
                0f);
            _descText.lineSpacing = 6f;

            CreateSpacer(bodyGo.transform, 22f);

            // 2. Requirements Section ("Gereksinimler (Halka X/4):")
            _reqHeaderText = CreateSectionHeaderRow(
                bodyGo.transform,
                "RequirementsHeader",
                s_scrollGearIcon,
                "Gereksinimler (Halka 1/4):");

            CreateSpacer(bodyGo.transform, 9f);

            // Optional Ring 2-4 Adjacency Requirement Row
            _adjacentRowGo = CreateIconTextRow(
                bodyGo.transform,
                "AdjacentRow",
                s_checkBadgeIcon,
                24f,
                out _adjacentIconImg,
                out _adjacentText,
                bottomPadding: 7);
            _adjacentRowGo.SetActive(false);

            // Farm Level Row
            CreateIconTextRow(
                bodyGo.transform,
                "LevelRow",
                s_levelUpArrowIcon,
                26f,
                out _,
                out _levelText);

            CreateSpacer(bodyGo.transform, 7f);

            // Price Row
            CreateIconTextRow(
                bodyGo.transform,
                "PriceRow",
                s_goldCoinIcon,
                26f,
                out _,
                out _priceText);

            CreateSpacer(bodyGo.transform, 24f);

            // 3. Benefits Section ("Kazanımlar:")
            CreateSectionHeaderRow(
                bodyGo.transform,
                "BenefitsHeader",
                s_wheatStarIcon,
                "Kazanımlar:");

            CreateSpacer(bodyGo.transform, 9f);

            // Soil Capacity Row
            CreateIconTextRow(
                bodyGo.transform,
                "SoilCapacityRow",
                s_shovelPlotIcon,
                26f,
                out _,
                out _soilText);

            CreateSpacer(bodyGo.transform, 7f);

            // Area & Clearing Row
            CreateIconTextRow(
                bodyGo.transform,
                "AreaRow",
                s_areaMeasureIcon,
                26f,
                out _,
                out _areaText);

            // Optional Bonus Fruit Tree Row
            _bonusTreeRowGo = CreateIconTextRow(
                bodyGo.transform,
                "BonusTreeRow",
                s_bonusTreeIcon,
                26f,
                out _,
                out _bonusTreeText,
                topPadding: 7);
            _bonusTreeRowGo.SetActive(false);

            CreateSpacer(bodyGo.transform, 28f);

            // 4. Bottom Buttons Row: [ARAZİYİ SATIN AL (140g)] + [KAPAT]
            GameObject btnRowGo = new GameObject("ButtonsRow",
                typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            btnRowGo.transform.SetParent(bodyGo.transform, false);
            LayoutElement btnRowLe = btnRowGo.GetComponent<LayoutElement>();
            btnRowLe.minHeight = 60f;
            btnRowLe.preferredHeight = 60f;

            HorizontalLayoutGroup btnHlg = btnRowGo.GetComponent<HorizontalLayoutGroup>();
            btnHlg.spacing = 18f;
            btnHlg.childAlignment = TextAnchor.MiddleCenter;
            btnHlg.childControlWidth = true;
            btnHlg.childControlHeight = true;
            btnHlg.childForceExpandWidth = true;
            btnHlg.childForceExpandHeight = true;

            BuildBuyButton(btnRowGo.transform);
            BuildCloseButton(btnRowGo.transform);

            // 5. Overhanging Carved-Wood Top Header Banner (LAST child so it renders on top of BodyFrame!)
            BuildHeaderBanner(bodyGo.transform);
        }

        private void BuildHeaderBanner(Transform parent)
        {
            GameObject headerGo = new GameObject("HeaderBanner",
                typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            headerGo.transform.SetParent(parent, false);
            headerGo.GetComponent<LayoutElement>().ignoreLayout = true;

            RectTransform hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0.5f, 1f);
            hRt.anchorMax = new Vector2(0.5f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(788f, 84f);
            hRt.anchoredPosition = new Vector2(0f, 12f);

            Image hImg = headerGo.GetComponent<Image>();
            hImg.sprite = s_headerBannerSprite;
            hImg.type = Image.Type.Sliced;
            hImg.color = Color.white;
            hImg.raycastTarget = true;

            // Centered Row: [WheatLeft] SATILIK ARAZİ — Kuzey Parseli [WheatRight]
            GameObject rowGo = new GameObject("TitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(headerGo.transform, false);
            Stretch(rowGo.GetComponent<RectTransform>(), 28f, 10f, 28f, 8f);

            HorizontalLayoutGroup hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 14f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateFixedIcon(rowGo.transform, "WheatLeft", s_headerWheatLeftSprite, 40f, 26f);

            _titleText = CreateText(
                rowGo.transform,
                "Title",
                _sharedFont,
                27f,
                FontStyles.Bold,
                InkTitleWhite,
                TextAlignmentOptions.Center,
                0.14f);
            _titleText.textWrappingMode = TextWrappingModes.NoWrap;
            _titleText.enableAutoSizing = true;
            _titleText.fontSizeMin = 19f;
            _titleText.fontSizeMax = 27f;
            _titleText.outlineWidth = 0.14f;
            _titleText.outlineColor = TitleOutlineDark;

            Shadow titleShadow = _titleText.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color32(42, 20, 6, 175);
            titleShadow.effectDistance = new Vector2(0f, -2f);

            _titleLayout = _titleText.gameObject.AddComponent<LayoutElement>();
            _titleLayout.flexibleWidth = 0f;
            _titleLayout.preferredHeight = 42f;

            CreateFixedIcon(rowGo.transform, "WheatRight", s_headerWheatRightSprite, 40f, 26f);
        }

        private TextMeshProUGUI CreateSectionHeaderRow(Transform parent, string name, Sprite iconSprite, string initialText)
        {
            GameObject rowGo = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(parent, false);

            HorizontalLayoutGroup hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            CreateFixedIcon(rowGo.transform, "Icon", iconSprite, 27f, 27f);

            TextMeshProUGUI lbl = CreateText(
                rowGo.transform,
                "Label",
                _sharedFont,
                23f,
                FontStyles.Bold,
                InkSectionBold,
                TextAlignmentOptions.MidlineLeft,
                0.10f);
            lbl.text = initialText;
            LayoutElement lblLe = lbl.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;
            lblLe.minHeight = 30f;

            return lbl;
        }

        private GameObject CreateIconTextRow(
            Transform parent,
            string name,
            Sprite iconSprite,
            float iconSize,
            out Image iconImg,
            out TextMeshProUGUI textTmp,
            int topPadding = 0,
            int bottomPadding = 0)
        {
            GameObject rowGo = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rowGo.transform.SetParent(parent, false);

            HorizontalLayoutGroup hlg = rowGo.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(0, 0, topPadding, bottomPadding);
            hlg.spacing = 11f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            iconImg = CreateFixedIcon(rowGo.transform, "Icon", iconSprite, iconSize, iconSize);

            textTmp = CreateText(
                rowGo.transform,
                "Label",
                _sharedFont,
                20.5f,
                FontStyles.Normal,
                InkBody,
                TextAlignmentOptions.MidlineLeft,
                0f);
            LayoutElement lblLe = textTmp.gameObject.AddComponent<LayoutElement>();
            lblLe.flexibleWidth = 1f;
            lblLe.minHeight = 28f;

            return rowGo;
        }

        private void BuildBuyButton(Transform parent)
        {
            GameObject buyGo = new GameObject("BuyBtn",
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            buyGo.transform.SetParent(parent, false);

            LayoutElement le = buyGo.GetComponent<LayoutElement>();
            le.flexibleWidth = 68f;
            le.preferredWidth = 440f;
            le.minHeight = 60f;

            _buyButtonBg = buyGo.GetComponent<Image>();
            _buyButtonBg.sprite = s_btnGreenSprite;
            _buyButtonBg.type = Image.Type.Sliced;
            _buyButtonBg.color = Color.white;

            _buyButton = buyGo.GetComponent<Button>();
            _buyButton.targetGraphic = _buyButtonBg;
            ColorBlock cb = _buyButton.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.07f, 1.07f, 1.03f, 1f);
            cb.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            cb.disabledColor = Color.white;
            _buyButton.colors = cb;

            // Centered Coin Icon + Text
            GameObject innerGo = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            innerGo.transform.SetParent(buyGo.transform, false);
            Stretch(innerGo.GetComponent<RectTransform>(), 16f, 6f, 16f, 4f);

            HorizontalLayoutGroup hlg = innerGo.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _buyCoinIcon = CreateFixedIcon(innerGo.transform, "CoinIcon", s_goldCoinIcon, 26f, 26f);

            _buyButtonLabel = CreateText(
                innerGo.transform,
                "Label",
                _sharedFont,
                21f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                0.12f);
            _buyButtonLabel.textWrappingMode = TextWrappingModes.NoWrap;
            _buyButtonLabel.enableAutoSizing = true;
            _buyButtonLabel.fontSizeMin = 15.5f;
            _buyButtonLabel.fontSizeMax = 21f;
            _buyButtonLabel.outlineWidth = 0.12f;
            _buyButtonLabel.outlineColor = ButtonOutlineDark;

            Shadow lblShadow = _buyButtonLabel.gameObject.AddComponent<Shadow>();
            lblShadow.effectColor = new Color32(18, 36, 14, 150);
            lblShadow.effectDistance = new Vector2(0f, -1.5f);

            _buyButtonLabelLayout = _buyButtonLabel.gameObject.AddComponent<LayoutElement>();
            _buyButtonLabelLayout.preferredHeight = 36f;

            _buyButton.onClick.AddListener(() =>
            {
                if (!string.IsNullOrEmpty(_activeZoneId) &&
                    LandExpansionManager.EnsureInstance().TryPurchaseZone(_activeZoneId))
                {
                    CloseViaManager();
                }
                else
                {
                    RefreshView();
                }
            });
        }

        private void BuildCloseButton(Transform parent)
        {
            GameObject closeGo = new GameObject("CloseBtn",
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            closeGo.transform.SetParent(parent, false);

            LayoutElement le = closeGo.GetComponent<LayoutElement>();
            le.flexibleWidth = 32f;
            le.preferredWidth = 205f;
            le.minHeight = 60f;

            Image closeBg = closeGo.GetComponent<Image>();
            closeBg.sprite = s_btnCloseSprite;
            closeBg.type = Image.Type.Sliced;
            closeBg.color = Color.white;

            Button closeBtn = closeGo.GetComponent<Button>();
            closeBtn.targetGraphic = closeBg;
            ColorBlock cb = closeBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.06f, 1.02f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            closeBtn.colors = cb;

            TextMeshProUGUI closeLabel = CreateText(
                closeGo.transform,
                "Label",
                _sharedFont,
                21f,
                FontStyles.Bold,
                Color.white,
                TextAlignmentOptions.Center,
                0.12f);
            closeLabel.text = "KAPAT";
            closeLabel.outlineWidth = 0.12f;
            closeLabel.outlineColor = ButtonOutlineDark;
            Stretch(closeLabel.rectTransform, 8f, 6f, 8f, 4f);

            Shadow closeShadow = closeLabel.gameObject.AddComponent<Shadow>();
            closeShadow.effectColor = new Color32(46, 16, 6, 150);
            closeShadow.effectDistance = new Vector2(0f, -1.5f);

            closeBtn.onClick.AddListener(CloseViaManager);
        }

        private static Image CreateFixedIcon(Transform parent, string name, Sprite sprite, float width, float height)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minWidth = width;
            le.preferredWidth = width;
            le.minHeight = height;
            le.preferredHeight = height;

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static void CreateSpacer(Transform parent, float height)
        {
            GameObject go = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            float size,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            float faceDilate)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;

            if (faceDilate > 0.001f && tmp.font != null && tmp.font.material != null)
            {
                Material boldMat = GetOrCreateBoldMaterial(tmp.font, faceDilate);
                if (boldMat != null)
                {
                    tmp.fontSharedMaterial = boldMat;
                }
            }

            return tmp;
        }

        private static Material GetOrCreateBoldMaterial(TMP_FontAsset font, float faceDilate)
        {
            int bucket = Mathf.RoundToInt(faceDilate * 100f);
            var key = (font, bucket);
            if (s_boldMaterials.TryGetValue(key, out Material cached) && cached != null)
            {
                return cached;
            }

            Material mat = new Material(font.material);
            mat.name = $"{font.name}_LandExpansionBold_{bucket}";
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
            }
            s_boldMaterials[key] = mat;
            return mat;
        }

        private static void FitSingleLineLabelWidth(TextMeshProUGUI tmp, LayoutElement le, float maxWidth)
        {
            if (tmp == null || le == null) return;
            Vector2 pref = tmp.GetPreferredValues(tmp.text);
            le.preferredWidth = pref.x > maxWidth ? maxWidth : -1f;
        }

        private static TMP_FontAsset ResolveFont()
        {
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return existing != null ? existing.font : TMP_Settings.defaultFontAsset;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // =========================================================================
        // PROCEDURAL COZY RUSTIC UI ART & ILLUSTRATED ICONS
        // =========================================================================

        private static void EnsureSpritesBuilt()
        {
            if (s_bodyWoodFrameSprite != null) return;

            s_cardShadowSprite = CreateSoftShadowSprite(128, 128, 34);
            s_bodyWoodFrameSprite = CreateWoodenParchmentBodySprite(240, 240, 42);
            s_headerBannerSprite = CreateWoodenHeaderBannerSprite(260, 88, 42);

            s_headerWheatLeftSprite = CreateHeaderWheatSprigSprite(80, 52, flipRight: false);
            s_headerWheatRightSprite = CreateHeaderWheatSprigSprite(80, 52, flipRight: true);

            s_scrollGearIcon = CreateScrollGearIconSprite(64);
            s_levelUpArrowIcon = CreateLevelUpArrowIconSprite(64);
            s_goldCoinIcon = CreateGoldCoinIconSprite(64);
            s_wheatStarIcon = CreateWheatStarIconSprite(64);
            s_shovelPlotIcon = CreateShovelPlotIconSprite(64);
            s_areaMeasureIcon = CreateAreaMeasureIconSprite(64);
            s_checkBadgeIcon = CreateStatusBadgeIconSprite(64, isUnlocked: true);
            s_lockBadgeIcon = CreateStatusBadgeIconSprite(64, isUnlocked: false);
            s_bonusTreeIcon = CreateBonusTreeIconSprite(64);

            s_btnGreenSprite = CreateBeveledButtonSprite(
                144, 64, 22,
                topFill: new Color32(78, 144, 72, 255),
                botFill: new Color32(51, 111, 50, 255),
                topRim: new Color32(118, 182, 108, 255),
                botBevel: new Color32(34, 76, 33, 255),
                outline: new Color32(36, 70, 32, 255));

            s_btnDisabledSprite = CreateBeveledButtonSprite(
                144, 64, 22,
                topFill: new Color32(146, 136, 120, 255),
                botFill: new Color32(112, 104, 91, 255),
                topRim: new Color32(174, 164, 148, 255),
                botBevel: new Color32(82, 75, 65, 255),
                outline: new Color32(68, 61, 52, 255));

            s_btnCloseSprite = CreateBeveledButtonSprite(
                144, 64, 22,
                topFill: new Color32(186, 98, 60, 255),
                botFill: new Color32(148, 69, 39, 255),
                topRim: new Color32(216, 132, 92, 255),
                botBevel: new Color32(104, 46, 24, 255),
                outline: new Color32(84, 38, 20, 255));
        }

        private static Sprite CreateSoftShadowSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float halfW = w * 0.5f - 22f;
            float halfH = h * 0.5f - 22f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, halfW, halfH, 16f);
                    float a = sd <= 0f ? 0.42f : Mathf.Clamp01(1f - sd / 22f);
                    a = a * a * 0.42f;
                    px[y * w + x] = new Color32(12, 7, 3, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        /// <summary>
        /// 9-slice warm carved chestnut wooden frame containing soft cream parchment and a crisp inner hairline border.
        /// </summary>
        private static Sprite CreateWoodenParchmentBodySprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float outerHalfW = w * 0.5f - 1.5f;
            float outerHalfH = h * 0.5f - 1.5f;
            float innerHalfW = outerHalfW - 14.5f;
            float innerHalfH = outerHalfH - 14.5f;
            float hairlineHalfW = innerHalfW - 6.5f;
            float hairlineHalfH = innerHalfH - 6.5f;

            Color outerOutline = new Color32(78, 43, 19, 255);
            Color woodLight = new Color32(180, 124, 76, 255);
            Color woodMid = new Color32(154, 99, 56, 255);
            Color woodDark = new Color32(118, 72, 37, 255);
            Color innerWoodRim = new Color32(102, 58, 28, 255);
            Color cornerGold = new Color32(219, 168, 104, 255);

            Color parchCenter = new Color32(252, 248, 238, 255);
            Color parchEdge = new Color32(240, 230, 209, 255);
            Color parchHairline = new Color32(217, 198, 166, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float sdOuter = SdfRoundedBox(dx, dy, outerHalfW, outerHalfH, 16f);

                    if (sdOuter > 1.0f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sdOuter);
                    float sdInner = SdfRoundedBox(dx, dy, innerHalfW, innerHalfH, 8f);

                    Color col;
                    if (sdOuter > -2.5f)
                    {
                        // Dark chestnut outer outline
                        col = outerOutline;
                    }
                    else if (sdInner > 0f)
                    {
                        // Wooden border rail with subtle wood grain and bevel
                        bool horizontalRail = Mathf.Abs(dy) > innerHalfH - 2f;
                        float grainCoord = horizontalRail
                            ? (y * 0.55f + Mathf.Sin(x * 0.12f) * 1.4f)
                            : (x * 0.55f + Mathf.Sin(y * 0.12f) * 1.4f);
                        float grain = Mathf.Sin(grainCoord) * 0.5f + 0.5f;
                        col = Color.Lerp(woodDark, woodMid, 0.35f + grain * 0.65f);

                        // Outer highlight / inner recess bevel along wood frame
                        if (sdOuter > -5.5f)
                        {
                            col = Color.Lerp(col, woodLight, 0.45f);
                        }
                        if (sdInner < 2.2f)
                        {
                            col = Color.Lerp(innerWoodRim, col, sdInner / 2.2f);
                        }

                        // Subtle golden curved corner accents in bottom-left & bottom-right corners
                        if (y < 26)
                        {
                            float cornerX = x < w * 0.5f ? x : (w - 1 - x);
                            float distCornerArc = Vector2.Distance(new Vector2(cornerX, y), new Vector2(18f, 18f));
                            if (cornerX < 24 && Mathf.Abs(distCornerArc - 11.5f) < 1.35f && cornerX < 18 && y < 18)
                            {
                                col = Color.Lerp(col, cornerGold, 0.72f);
                            }
                        }
                    }
                    else
                    {
                        // Cream parchment body
                        float edgeWarmth = Mathf.Clamp01((-sdInner) / 18f);
                        float paperTex = Mathf.Sin(x * 0.23f) * Mathf.Cos(y * 0.29f) * 0.015f;
                        col = Color.Lerp(parchEdge, parchCenter, Mathf.Clamp01(edgeWarmth + paperTex));

                        // Crisp inner shadow right next to wood frame
                        if (sdInner > -3.5f)
                        {
                            float s = 1f - (-sdInner) / 3.5f;
                            col = Color.Lerp(col, new Color32(198, 178, 146, 255), s * 0.55f);
                        }

                        // Delicate inner rounded hairline border
                        float sdHair = SdfRoundedBox(dx, dy, hairlineHalfW, hairlineHalfH, 6f);
                        if (Mathf.Abs(sdHair) < 1.15f)
                        {
                            float lineBlend = 1f - Mathf.Abs(sdHair) / 1.15f;
                            col = Color.Lerp(col, parchHairline, lineBlend * 0.85f);
                        }
                    }

                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        /// <summary>
        /// 9-slice carved chestnut wooden header banner with inset golden ornamental line & corner flourishes,
        /// plus a soft downward drop shadow onto the parchment body.
        /// </summary>
        private static Sprite CreateWoodenHeaderBannerSprite(int w, int h, int borderX)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            int shadowPadBottom = 6;
            float cx = (w - 1) * 0.5f;
            float cy = shadowPadBottom + (h - shadowPadBottom - 1) * 0.5f;
            float halfW = w * 0.5f - 2f;
            float halfH = (h - shadowPadBottom) * 0.5f - 1.5f;

            Color outline = new Color32(76, 40, 16, 255);
            Color woodTop = new Color32(168, 107, 60, 255);
            Color woodBot = new Color32(126, 72, 36, 255);
            Color woodHighlight = new Color32(198, 138, 86, 255);
            Color woodDarkShade = new Color32(96, 52, 23, 255);
            Color goldLine = new Color32(226, 178, 98, 255);
            Color goldBright = new Color32(244, 206, 128, 255);

            float goldInset = 7.5f;
            float goldHalfW = halfW - goldInset;
            float goldHalfH = halfH - goldInset;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float sd = SdfRoundedBox(dx, dy, halfW, halfH, 11f);

                    if (sd > 1.0f)
                    {
                        // Soft downward drop shadow beneath the wooden header
                        float sdShad = SdfRoundedBox(dx, dy + 4.0f, halfW - 2f, halfH, 11f);
                        if (sdShad < 5.0f && y < cy)
                        {
                            float sa = Mathf.Clamp01(1f - (sdShad + 1f) / 6f);
                            px[y * w + x] = new Color32(36, 20, 8, (byte)Mathf.RoundToInt(sa * sa * 105f));
                        }
                        else
                        {
                            px[y * w + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;

                    if (sd > -2.6f)
                    {
                        col = outline;
                    }
                    else
                    {
                        float ny = Mathf.Clamp01((y - shadowPadBottom) / (float)(h - shadowPadBottom));
                        float grain = Mathf.Sin(y * 0.62f + Mathf.Sin(x * 0.08f) * 2.2f) * 0.5f + 0.5f;
                        float fineGrain = Mathf.Sin(y * 1.45f + x * 0.03f) * 0.5f + 0.5f;
                        col = Color.Lerp(woodBot, woodTop, ny * 0.7f + grain * 0.22f + fineGrain * 0.08f);

                        // Subtle horizontal plank seam line across upper/lower thirds
                        if (Mathf.Abs(ny - 0.52f) < 0.015f)
                        {
                            col = Color.Lerp(col, woodDarkShade, 0.22f);
                        }

                        // Crisp bevel top highlight & bottom shade
                        if (sd > -5.0f && dy > 0f)
                        {
                            col = Color.Lerp(col, woodHighlight, 0.42f);
                        }
                        else if (sd > -5.5f && dy < 0f)
                        {
                            col = Color.Lerp(col, woodDarkShade, 0.48f);
                        }

                        // Inset golden ornamental border + corner scroll flourishes
                        float absX = Mathf.Abs(dx);
                        float absY = Mathf.Abs(dy);
                        float sdGold = SdfRoundedBox(dx, dy, goldHalfW, goldHalfH, 5f);

                        bool inCornerBox = absX > goldHalfW - 11.5f && absY > goldHalfH - 11.5f;
                        float goldStrength = 0f;

                        if (!inCornerBox && Mathf.Abs(sdGold) < 1.25f)
                        {
                            goldStrength = 1f - Mathf.Abs(sdGold) / 1.25f;
                        }
                        else if (inCornerBox)
                        {
                            // Classic concave scallop flourish + tucked corner highlight dot
                            float localX = goldHalfW - absX; // 0 at outer gold edge, 11.5 at inner corner
                            float localY = goldHalfH - absY;
                            if (localX >= -0.8f && localY >= -0.8f)
                            {
                                float arcDist = Vector2.Distance(new Vector2(localX, localY), new Vector2(11.5f, 11.5f));
                                float dArc = Mathf.Abs(arcDist - 11.5f);
                                if (dArc < 1.35f)
                                {
                                    goldStrength = Mathf.Max(goldStrength, 1f - dArc / 1.35f);
                                }
                                float dotDist = Vector2.Distance(new Vector2(localX, localY), new Vector2(3.2f, 3.2f));
                                if (dotDist < 2.2f)
                                {
                                    goldStrength = Mathf.Max(goldStrength, 1f - dotDist / 2.2f);
                                }
                            }
                        }

                        if (goldStrength > 0.01f)
                        {
                            Color gCol = Color.Lerp(goldLine, goldBright, ny * 0.5f);
                            col = Color.Lerp(col, gCol, goldStrength * 0.86f);
                        }
                    }

                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(borderX, 30, borderX, 26));
        }

        /// <summary>
        /// Graceful golden wheat/leaf sprig flanking the header title.
        /// </summary>
        private static Sprite CreateHeaderWheatSprigSprite(int w, int h, bool flipRight)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            Color32 stemCol = new Color32(214, 158, 76, 255);
            Color32 leafLight = new Color32(246, 210, 128, 255);
            Color32 leafDark = new Color32(204, 148, 66, 255);
            Color32 outline = new Color32(98, 56, 20, 220);

            // Curved stem from inner-bottom to outer-top-left
            for (float t = 0f; t <= 1f; t += 0.01f)
            {
                float sx = Mathf.Lerp(70f, 16f, t);
                float sy = Mathf.Lerp(11f, 36f, t) - Mathf.Sin(t * Mathf.PI) * 5.5f;
                DrawAACircle(px, w, h, sx, sy, 1.85f, stemCol);
            }

            // 4 pairs of pointed golden wheat grains/leaves along stem + tip grain
            for (int i = 0; i < 4; i++)
            {
                float t = 0.20f + i * 0.21f;
                float bx = Mathf.Lerp(70f, 16f, t);
                float by = Mathf.Lerp(11f, 36f, t) - Mathf.Sin(t * Mathf.PI) * 5.5f;

                DrawWheatKernel(px, w, h, bx - 2.0f, by + 6.5f, 7.2f, 3.2f, 122f, outline, leafLight, leafDark);
                DrawWheatKernel(px, w, h, bx - 6.5f, by - 4.0f, 7.2f, 3.2f, 188f, outline, leafLight, leafDark);
            }

            DrawWheatKernel(px, w, h, 12f, 38f, 7.6f, 3.2f, 152f, outline, leafLight, leafDark);

            if (flipRight)
            {
                FlipHorizontal(px, w, h);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Cream rolled parchment scroll with a dark brown 6-tooth gear emblem in the center ("Gereksinimler" icon).
        /// </summary>
        private static Sprite CreateScrollGearIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(84, 52, 26, 255);
            Color32 scrollFill = new Color32(238, 222, 184, 255);
            Color32 scrollShade = new Color32(212, 188, 142, 255);
            Color32 gearCol = new Color32(90, 56, 28, 255);

            // Main scroll body
            FillRoundedBox(px, s, s, 14f, 12f, 44f, 52f, 4f, scrollFill, outline, 2.5f);
            // Top left curled roll
            FillRoundedBox(px, s, s, 8f, 44f, 46f, 56f, 5f, scrollShade, outline, 2.5f);
            // Bottom right curled roll
            FillRoundedBox(px, s, s, 16f, 8f, 56f, 20f, 5f, scrollShade, outline, 2.5f);

            // Small gear wheel centered at (30, 32)
            Vector2 gc = new Vector2(30f, 32f);
            for (int y = 16; y <= 48; y++)
            {
                for (int x = 14; x <= 46; x++)
                {
                    float dx = x - gc.x;
                    float dy = y - gc.y;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Atan2(dy, dx);
                    float tooth = Mathf.Cos(ang * 8f) > 0.15f ? 2.6f : 0f;
                    if (r <= 7.8f + tooth && r >= 3.2f)
                    {
                        px[y * s + x] = gearCol;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Green upward block arrow rising from a flat green pedestal ("Çiftlik Seviyesi" icon).
        /// </summary>
        private static Sprite CreateLevelUpArrowIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(44, 86, 36, 255);
            Color32 greenTop = new Color32(114, 192, 92, 255);
            Color32 greenBot = new Color32(70, 148, 58, 255);

            // Pedestal tray at bottom
            FillRoundedBox(px, s, s, 10f, 10f, 54f, 21f, 4f, greenBot, outline, 2.4f);

            // Arrow shaft + triangular head
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    bool inShaft = x >= 25 && x <= 39 && y >= 18 && y <= 37;
                    bool inHead = false;
                    if (y >= 34 && y <= 55)
                    {
                        float progress = (y - 34f) / 21f;
                        float halfSpan = (1f - progress) * 19f;
                        if (Mathf.Abs(x - 32f) <= halfSpan) inHead = true;
                    }

                    if (inShaft || inHead)
                    {
                        float ny = Mathf.Clamp01((y - 18f) / 37f);
                        px[y * s + x] = (Color32)Color.Lerp(greenBot, greenTop, ny);
                    }
                }
            }

            ApplyOuterOutline(px, s, s, outline, 2);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Glossy golden coin with embossed inner ring and specular highlight ("Fiyat" & Buy button icon).
        /// </summary>
        private static Sprite CreateGoldCoinIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            float c = (s - 1) * 0.5f;
            float rOuter = s * 0.42f;
            Color outline = new Color32(116, 74, 18, 255);
            Color rimDark = new Color32(210, 148, 34, 255);
            Color faceLight = new Color32(255, 232, 114, 255);
            Color faceMid = new Color32(246, 198, 66, 255);
            Color faceLow = new Color32(224, 162, 38, 255);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c;
                    float dy = y - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > rOuter + 1.0f)
                    {
                        px[y * s + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float alpha = Mathf.Clamp01(rOuter + 0.5f - d);
                    Color col;
                    if (d > rOuter - 2.6f)
                    {
                        col = outline;
                    }
                    else if (d > rOuter - 5.2f)
                    {
                        float rimLit = Mathf.Clamp01((-dx * 0.4f + dy * 0.7f) / rOuter * 0.6f + 0.5f);
                        col = Color.Lerp(rimDark, faceLight, rimLit);
                    }
                    else
                    {
                        float sheen = Mathf.Clamp01((-dx * 0.45f + dy * 0.65f) / rOuter * 0.65f + 0.45f);
                        col = Color.Lerp(faceLow, faceMid, sheen);
                        if (Mathf.Abs(d - (rOuter - 8.5f)) < 1.35f)
                        {
                            col = Color.Lerp(col, rimDark, 0.55f);
                        }
                        // Upper-left bright specular arc
                        float specD = Vector2.Distance(new Vector2(dx, dy), new Vector2(-7.5f, 8.5f));
                        if (specD < 7.5f)
                        {
                            col = Color.Lerp(col, faceLight, (1f - specD / 7.5f) * 0.65f);
                        }
                    }

                    col.a = alpha;
                    px[y * s + x] = (Color32)col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Diagonal golden wheat ear accompanied by a small golden 5-point star ("Kazanımlar" icon).
        /// </summary>
        private static Sprite CreateWheatStarIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(94, 58, 18, 255);
            Color32 goldLight = new Color32(252, 218, 112, 255);
            Color32 goldDark = new Color32(204, 146, 44, 255);

            // Diagonal stem
            for (float t = 0f; t <= 1f; t += 0.015f)
            {
                float sx = Mathf.Lerp(12f, 52f, t);
                float sy = Mathf.Lerp(10f, 50f, t);
                DrawAACircle(px, s, s, sx, sy, 2.0f, outline);
            }

            // Wheat kernels
            for (int k = 0; k < 4; k++)
            {
                float t = 0.28f + k * 0.18f;
                float bx = Mathf.Lerp(12f, 52f, t);
                float by = Mathf.Lerp(10f, 50f, t);
                DrawWheatKernel(px, s, s, bx - 4.2f, by + 5.0f, 6.4f, 3.0f, 70f, outline, goldLight, goldDark);
                DrawWheatKernel(px, s, s, bx + 5.0f, by - 4.2f, 6.4f, 3.0f, 20f, outline, goldLight, goldDark);
            }
            DrawWheatKernel(px, s, s, 51f, 50f, 6.6f, 3.0f, 45f, outline, goldLight, goldDark);

            // Tiny 5-point star at upper-left (19, 46)
            DrawFivePointStar(px, s, s, 18.5f, 46.5f, 9.5f, 4.2f, new Color32(255, 224, 96, 255), outline);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Isometric soil patch with a garden trowel/shovel planted diagonally ("Tarla Kapasitesi" icon).
        /// </summary>
        private static Sprite CreateShovelPlotIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(74, 46, 24, 255);
            Color32 soilLight = new Color32(158, 120, 86, 255);
            Color32 soilDark = new Color32(118, 84, 56, 255);
            Color32 bladeLight = new Color32(204, 212, 220, 255);
            Color32 bladeDark = new Color32(146, 156, 166, 255);
            Color32 handleWood = new Color32(194, 134, 76, 255);

            // Isometric soil diamond centered at (30, 21)
            for (int y = 6; y <= 38; y++)
            {
                for (int x = 6; x <= 56; x++)
                {
                    float dx = Mathf.Abs(x - 30f) / 21f;
                    float dy = Mathf.Abs(y - 21f) / 11.5f;
                    float d = dx + dy;
                    if (d <= 1.0f)
                    {
                        bool furrow = ((x + y) % 7) == 0;
                        px[y * s + x] = d > 0.84f ? outline : (furrow ? soilDark : soilLight);
                    }
                }
            }

            // Steel trowel blade tilted into soil
            for (int y = 18; y <= 44; y++)
            {
                for (int x = 18; x <= 44; x++)
                {
                    // Rotate around (31, 31) by 45 degrees
                    float rx = (x - 31f) * 0.707f + (y - 31f) * 0.707f;
                    float ry = -(x - 31f) * 0.707f + (y - 31f) * 0.707f;
                    if (rx >= -10f && rx <= 6f && Mathf.Abs(ry) <= 6.5f * Mathf.Clamp01((rx + 12f) / 10f))
                    {
                        bool edge = rx < -8.2f || rx > 4.5f || Mathf.Abs(ry) > 5.0f * Mathf.Clamp01((rx + 12f) / 10f);
                        px[y * s + x] = edge ? outline : (ry > 0f ? bladeLight : bladeDark);
                    }
                }
            }

            // Wooden handle extending upper-right
            DrawThickSegment(px, s, s, new Vector2(36f, 36f), new Vector2(52f, 52f), 3.4f, outline);
            DrawThickSegment(px, s, s, new Vector2(36f, 36f), new Vector2(52f, 52f), 1.9f, handleWood);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Dashed cream square with horizontal & vertical double-headed measurement arrows ("15m x 15m" icon).
        /// </summary>
        private static Sprite CreateAreaMeasureIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 arrowCol = new Color32(110, 74, 44, 255);
            Color32 boxFill = new Color32(236, 220, 186, 255);
            Color32 dashCol = new Color32(138, 96, 56, 255);

            // Inner square [21..53] x [21..53] with crisp axis-aligned dashes
            for (int y = 21; y <= 53; y++)
            {
                for (int x = 21; x <= 53; x++)
                {
                    bool onHoriz = y <= 23 || y >= 51;
                    bool onVert = x <= 23 || x >= 51;
                    if (onHoriz || onVert)
                    {
                        bool isCorner = onHoriz && onVert;
                        bool dashH = onHoriz && (((x - 21) / 5) % 2 == 0);
                        bool dashV = onVert && (((y - 21) / 5) % 2 == 0);
                        if (isCorner || dashH || dashV) px[y * s + x] = dashCol;
                    }
                    else
                    {
                        px[y * s + x] = boxFill;
                    }
                }
            }

            // Left vertical double arrow (x = 12, y = 20..54)
            DrawThickSegment(px, s, s, new Vector2(12f, 21f), new Vector2(12f, 53f), 1.4f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(8f, 49f), new Vector2(12f, 54f), 1.3f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(16f, 49f), new Vector2(12f, 54f), 1.3f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(8f, 25f), new Vector2(12f, 20f), 1.3f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(16f, 25f), new Vector2(12f, 20f), 1.3f, arrowCol);

            // Bottom horizontal double arrow (y = 12, x = 20..54)
            DrawThickSegment(px, s, s, new Vector2(21f, 12f), new Vector2(53f, 12f), 1.4f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(25f, 8f), new Vector2(20f, 12f), 1.3f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(25f, 16f), new Vector2(20f, 12f), 1.3f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(49f, 8f), new Vector2(54f, 12f), 1.3f, arrowCol);
            DrawThickSegment(px, s, s, new Vector2(49f, 16f), new Vector2(54f, 12f), 1.3f, arrowCol);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateStatusBadgeIconSprite(int s, bool isUnlocked)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            float c = (s - 1) * 0.5f;
            float r = s * 0.39f;
            Color32 outline = isUnlocked ? new Color32(36, 78, 34, 255) : new Color32(102, 34, 26, 255);
            Color32 fill = isUnlocked ? new Color32(78, 154, 70, 255) : new Color32(188, 72, 56, 255);
            Color32 mark = new Color32(255, 250, 240, 255);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(c, c));
                    if (d <= r + 0.5f)
                    {
                        px[y * s + x] = d > r - 2.6f ? outline : fill;
                    }
                }
            }

            if (isUnlocked)
            {
                DrawThickSegment(px, s, s, new Vector2(20f, 32f), new Vector2(28f, 23f), 3.0f, mark);
                DrawThickSegment(px, s, s, new Vector2(28f, 23f), new Vector2(45f, 41f), 3.0f, mark);
            }
            else
            {
                DrawThickSegment(px, s, s, new Vector2(22f, 22f), new Vector2(42f, 42f), 3.0f, mark);
                DrawThickSegment(px, s, s, new Vector2(42f, 22f), new Vector2(22f, 42f), 3.0f, mark);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Cute stylized fruit tree sapling icon for orchard bonus parcels.
        /// </summary>
        private static Sprite CreateBonusTreeIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(58, 36, 16, 255);
            Color32 trunk = new Color32(138, 86, 46, 255);
            Color32 leafLight = new Color32(106, 174, 72, 255);
            Color32 leafDark = new Color32(66, 128, 48, 255);
            Color32 fruitRed = new Color32(218, 62, 52, 255);

            // Trunk
            FillRoundedBox(px, s, s, 27f, 8f, 37f, 32f, 2f, trunk, outline, 2.0f);

            // Canopy puffs
            DrawAACircle(px, s, s, 22f, 36f, 12f, leafDark);
            DrawAACircle(px, s, s, 42f, 36f, 12f, leafDark);
            DrawAACircle(px, s, s, 32f, 44f, 14f, leafLight);
            DrawAACircle(px, s, s, 32f, 34f, 12f, leafLight);

            // Tiny red fruits
            DrawAACircle(px, s, s, 24f, 38f, 3.2f, fruitRed);
            DrawAACircle(px, s, s, 39f, 36f, 3.2f, fruitRed);
            DrawAACircle(px, s, s, 32f, 47f, 3.2f, fruitRed);

            ApplyOuterOutline(px, s, s, outline, 2);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// 9-slice cozy beveled rounded button with top highlight, bottom depth bevel, dark outline, and drop shadow.
        /// </summary>
        private static Sprite CreateBeveledButtonSprite(
            int w,
            int h,
            int border,
            Color32 topFill,
            Color32 botFill,
            Color32 topRim,
            Color32 botBevel,
            Color32 outline)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            int padBot = 5;
            float cx = (w - 1) * 0.5f;
            float cy = padBot + (h - padBot - 1) * 0.5f;
            float halfW = w * 0.5f - 2f;
            float halfH = (h - padBot) * 0.5f - 1.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float sd = SdfRoundedBox(dx, dy, halfW, halfH, 10.5f);

                    if (sd > 1.0f)
                    {
                        float sdShad = SdfRoundedBox(dx, dy + 3.2f, halfW - 1f, halfH, 10.5f);
                        if (sdShad < 3.2f && y < cy)
                        {
                            float sa = Mathf.Clamp01(1f - (sdShad + 0.5f) / 3.8f);
                            px[y * w + x] = new Color32(28, 16, 8, (byte)Mathf.RoundToInt(sa * sa * 95f));
                        }
                        else
                        {
                            px[y * w + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;
                    if (sd > -2.3f)
                    {
                        col = outline;
                    }
                    else if (sd > -4.6f && dy > 0f)
                    {
                        col = topRim;
                    }
                    else if (sd > -6.0f && dy < -halfH + 8f)
                    {
                        col = botBevel;
                    }
                    else
                    {
                        float ny = Mathf.Clamp01((y - padBot) / (float)(h - padBot));
                        col = Color.Lerp(botFill, topFill, ny);
                    }

                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        // =========================================================================
        // PIXEL DRAWING HELPERS
        // =========================================================================

        private static Texture2D CreateTex(int w, int h)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        private static float SdfRoundedBox(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - r;
        }

        private static void FillRoundedBox(
            Color32[] px, int w, int h,
            float xMin, float yMin, float xMax, float yMax,
            float r, Color32 fill, Color32 outline, float outlineW)
        {
            float cx = (xMin + xMax) * 0.5f;
            float cy = (yMin + yMax) * 0.5f;
            float hw = (xMax - xMin) * 0.5f;
            float hh = (yMax - yMin) * 0.5f;

            int ix0 = Mathf.Max(0, Mathf.FloorToInt(xMin - 2));
            int ix1 = Mathf.Min(w - 1, Mathf.CeilToInt(xMax + 2));
            int iy0 = Mathf.Max(0, Mathf.FloorToInt(yMin - 2));
            int iy1 = Mathf.Min(h - 1, Mathf.CeilToInt(yMax + 2));

            for (int y = iy0; y <= iy1; y++)
            {
                for (int x = ix0; x <= ix1; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, hw, hh, r);
                    if (sd <= 0.5f)
                    {
                        px[y * w + x] = sd > -outlineW ? outline : fill;
                    }
                }
            }
        }

        private static void DrawAACircle(Color32[] px, int w, int h, float cx, float cy, float radius, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 1.5f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius + 1.5f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 1.5f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius + 1.5f));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
                    float a = Mathf.Clamp01(radius + 0.5f - d);
                    if (a > 0.01f)
                    {
                        BlendPixel(px, y * w + x, col, a);
                    }
                }
            }
        }

        private static void DrawWheatKernel(
            Color32[] px, int w, int h,
            float cx, float cy, float rx, float ry, float deg,
            Color32 outline, Color32 lightCol, Color32 darkCol)
        {
            float rad = -deg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            int pad = Mathf.CeilToInt(Mathf.Max(rx, ry) + 2f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - pad));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + pad));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - pad));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + pad));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float lx = dx * cos - dy * sin;
                    float ly = dx * sin + dy * cos;
                    float dist = (lx * lx) / (rx * rx) + (ly * ly) / (ry * ry);
                    if (dist <= 1.32f)
                    {
                        Color32 c = dist > 0.80f
                            ? outline
                            : (Color32)Color.Lerp(darkCol, lightCol, Mathf.Clamp01(0.55f + (ly / ry) * 0.45f));
                        float a = Mathf.Clamp01((1.32f - dist) * 5f);
                        BlendPixel(px, y * w + x, c, a);
                    }
                }
            }
        }

        private static void DrawFivePointStar(
            Color32[] px, int w, int h,
            float cx, float cy, float outerR, float innerR,
            Color32 fill, Color32 outline)
        {
            int pad = Mathf.CeilToInt(outerR + 3f);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - pad));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + pad));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - pad));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + pad));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r > outerR + 1.5f) continue;

                    float ang = Mathf.Atan2(dy, dx) - Mathf.PI * 0.5f;
                    float sector = Mathf.PI * 2f / 5f;
                    float a = Mathf.Repeat(ang + sector * 0.5f, sector) - sector * 0.5f;
                    float t = Mathf.Abs(a) / (sector * 0.5f);
                    float maxR = Mathf.Lerp(outerR, innerR, t);

                    if (r <= maxR + 1.4f)
                    {
                        px[y * w + x] = r > maxR - 1.2f ? outline : fill;
                    }
                }
            }
        }

        private static void DrawThickSegment(Color32[] px, int w, int h, Vector2 a, Vector2 b, float radius, Color32 col)
        {
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(1e-5f, Vector2.Dot(ab, ab));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius - 1.5f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius + 1.5f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius - 1.5f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius + 1.5f));

            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                    float d = Vector2.Distance(p, a + ab * t);
                    float alpha = Mathf.Clamp01(radius + 0.5f - d);
                    if (alpha > 0.01f)
                    {
                        BlendPixel(px, y * w + x, col, alpha);
                    }
                }
            }
        }

        private static void ApplyOuterOutline(Color32[] px, int w, int h, Color32 outlineCol, int thickness)
        {
            Color32[] src = (Color32[])px.Clone();
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    if (src[y * w + x].a > 30) continue;

                    bool nearOpaque = false;
                    for (int oy = -thickness; oy <= thickness && !nearOpaque; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= h) continue;
                        for (int ox = -thickness; ox <= thickness; ox++)
                        {
                            int nx = x + ox;
                            if (nx < 0 || nx >= w) continue;
                            if (ox * ox + oy * oy <= thickness * thickness + 1 && src[ny * w + nx].a > 120)
                            {
                                nearOpaque = true;
                                break;
                            }
                        }
                    }

                    if (nearOpaque)
                    {
                        px[y * w + x] = outlineCol;
                    }
                }
            }
        }

        private static void FlipHorizontal(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                for (int x = 0; x < w / 2; x++)
                {
                    Color32 tmp = px[row + x];
                    px[row + x] = px[row + (w - 1 - x)];
                    px[row + (w - 1 - x)] = tmp;
                }
            }
        }

        private static void BlendPixel(Color32[] px, int idx, Color32 src, float srcScale)
        {
            float sa = (src.a / 255f) * srcScale;
            if (sa <= 0.001f) return;

            Color32 dst = px[idx];
            float da = dst.a / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.001f) return;

            float r = (src.r * sa + dst.r * da * (1f - sa)) / outA;
            float g = (src.g * sa + dst.g * da * (1f - sa)) / outA;
            float b = (src.b * sa + dst.b * da * (1f - sa)) / outA;
            px[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(r), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(g), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(b), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
        }
    }
}
