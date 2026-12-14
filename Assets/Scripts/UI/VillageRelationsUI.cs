using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Köy Defteri & İlişkiler modal UI ([N] hotkey or bottom-left [N] KÖY HUD button).
    /// 1:1 carved-walnut & antique-parchment book design:
    /// - Tab 1: KÖYLÜLER & GÜVEN (6 illustrated villager cards, hearts, golden trust meter, perks & rank-up gifts)
    /// - Tab 2: KÖY FESTİVALLERİ (dark-wood calendar plaque + 4 folded-ribbon festival cards)
    /// </summary>
    public class VillageRelationsUI : MonoBehaviour, IModalUI
    {
        private enum TabMode
        {
            Villagers = 0,
            Festivals = 1
        }

        // Exact 1:1 palette from reference design
        private static readonly Color32 WoodOuterBg       = new Color32(91, 56, 32, 255);    // #5B3820
        private static readonly Color32 WoodOuterDark     = new Color32(58, 33, 16, 255);    // #3A2110
        private static readonly Color32 WoodHeaderStrip   = new Color32(102, 63, 35, 255);   // #663F23
        private static readonly Color32 GoldBorder        = new Color32(216, 173, 86, 255);  // #D8AD56
        private static readonly Color32 GoldTitle         = new Color32(246, 216, 140, 255); // #F6D88C
        private static readonly Color32 ParchmentPage     = new Color32(244, 232, 205, 255); // #F4E8CD
        private static readonly Color32 ParchmentHairline = new Color32(204, 180, 138, 255); // #CCB48A
        private static readonly Color32 CardCream         = new Color32(251, 244, 228, 255); // #FBF4E4
        private static readonly Color32 CardBorderOuter   = new Color32(194, 166, 119, 255); // #C2A677
        private static readonly Color32 CardBorderInner   = new Color32(219, 200, 160, 255); // #DBC8A0
        private static readonly Color32 CardPinDot        = new Color32(166, 134, 86, 255);  // #A68656
        private static readonly Color32 InactiveTabBg     = new Color32(154, 108, 66, 255);  // #9A6C42
        private static readonly Color32 InactiveTabBorder = new Color32(94, 59, 30, 255);    // #5E3B1E
        private static readonly Color32 CloseBtnBg        = new Color32(158, 53, 42, 255);   // #9E352A
        private static readonly Color32 CloseBtnHover     = new Color32(182, 64, 52, 255);   // #B64034
        private static readonly Color32 InkDark           = new Color32(43, 24, 10, 255);    // #2B180A
        private static readonly Color32 InkMuted          = new Color32(107, 78, 52, 255);   // #6B4E34
        private static readonly Color32 InkQuote          = new Color32(84, 57, 34, 255);    // #543922
        private static readonly Color32 RankLabelInk      = new Color32(138, 69, 32, 255);   // #8A4520
        private static readonly Color32 BarFrameColor     = new Color32(138, 93, 32, 255);   // #8A5D20
        private static readonly Color32 BarTrackBg        = new Color32(226, 198, 138, 255); // #E2C68A
        private static readonly Color32 BarFillGold       = new Color32(217, 156, 52, 255);  // #D99C34
        private static readonly Color32 PerkBoxBg         = new Color32(232, 229, 212, 255); // #E8E5D4
        private static readonly Color32 PerkBoxBorder     = new Color32(204, 199, 176, 255); // #CCC7B0
        private static readonly Color32 PerkUnlockedInk   = new Color32(42, 92, 38, 255);    // #2A5C26
        private static readonly Color32 PlaqueDarkWood    = new Color32(91, 58, 33, 255);    // #5B3A21
        private static readonly Color32 PlaqueActiveWood  = new Color32(124, 78, 26, 255);   // #7C4E1A
        private static readonly Color32 QuoteBoxBg        = new Color32(243, 233, 210, 255); // #F3E9D2
        private static readonly Color32 QuoteBoxBorder    = new Color32(213, 195, 159, 255); // #D5C39F

        private const string ResourceFolder = "UI/VillageRelations/";

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        public static VillageRelationsUI Instance { get; private set; }

        public string WindowId => "VillageRelations";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TabMode _activeTab = TabMode.Villagers;

        private Button _villagersTabBtn;
        private Image _villagersTabImg;
        private RectTransform _villagersTabRt;
        private TextMeshProUGUI _villagersTabLabel;
        private GameObject _villagersTabSeamCover;

        private Button _festivalsTabBtn;
        private Image _festivalsTabImg;
        private RectTransform _festivalsTabRt;
        private TextMeshProUGUI _festivalsTabLabel;
        private GameObject _festivalsTabSeamCover;

        private GameObject _villagersContent;
        private GameObject _festivalsContent;

        // Villager card dynamic elements
        private readonly List<VillagerCardWidgets> _villagerCards = new List<VillagerCardWidgets>(6);

        // Festival tab dynamic elements
        private Image _festivalStatusPlaqueBg;
        private TextMeshProUGUI _festivalStatusText;
        private readonly List<FestivalCardWidgets> _festivalCards = new List<FestivalCardWidgets>(4);

        private sealed class VillagerCardWidgets
        {
            public VillagerProfileDef Profile;
            public TextMeshProUGUI RankLabel;
            public TextMeshProUGUI HeartsLabel;
            public Image ProgressFill;
            public TextMeshProUGUI ProgressLabel;
            public TextMeshProUGUI PerkLine;
            public TextMeshProUGUI GiftLine;
        }

        private sealed class FestivalCardWidgets
        {
            public VillageFestivalDef Def;
            public Outline OuterBorder;
            public GameObject ActivePill;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            EnsureCreated();
        }

        public static VillageRelationsUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            VillageRelationsUI existing = FindAnyObjectByType<VillageRelationsUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[VillageRelationsUI]");
            Instance = go.AddComponent<VillageRelationsUI>();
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
            VillageRelationshipManager.EnsureInstance();
            VillageEventManager.EnsureInstance();
            BuildUI();
            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (VillageRelationshipManager.Instance != null)
            {
                VillageRelationshipManager.Instance.OnRelationshipsChanged -= RefreshAll;
                VillageRelationshipManager.Instance.OnRelationshipsChanged += RefreshAll;
            }

            if (VillageEventManager.Instance != null)
            {
                VillageEventManager.Instance.OnActiveFestivalChanged -= HandleFestivalChanged;
                VillageEventManager.Instance.OnActiveFestivalChanged += HandleFestivalChanged;
            }
        }

        private void OnDestroy()
        {
            if (VillageRelationshipManager.Instance != null)
            {
                VillageRelationshipManager.Instance.OnRelationshipsChanged -= RefreshAll;
            }

            if (VillageEventManager.Instance != null)
            {
                VillageEventManager.Instance.OnActiveFestivalChanged -= HandleFestivalChanged;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) return;
            if (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind) return;

            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.nKey.wasPressedThisFrame)
            {
                bool anyModalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
                if (!anyModalOpen || IsOpen)
                {
                    Toggle();
                }
            }
        }

        public void Toggle()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ToggleModal(this);
            }
            else
            {
                if (IsOpen) Close();
                else Open();
            }
        }

        public void Open()
        {
            if (_panelRoot == null) BuildUI();
            _panelRoot.SetActive(true);
            RefreshAll();
        }

        public void Close()
        {
            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        private void HandleFestivalChanged(VillageFestivalKind _)
        {
            if (IsOpen) RefreshAll();
        }

        // ---------------------------------------------------------------------
        // UI Construction (1:1 Carved Walnut Book + Antique Parchment Design)
        // ---------------------------------------------------------------------

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("VillageRelationsCanvas");
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 165;

            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<GraphicRaycaster>();

            // Dimmed fullscreen backdrop
            _panelRoot = new GameObject("PanelRoot");
            _panelRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform rootRt = _panelRoot.AddComponent<RectTransform>();
            StretchFull(rootRt);

            Image backdrop = _panelRoot.AddComponent<Image>();
            backdrop.color = new Color32(16, 10, 6, 178);

            // Click outside to close
            Button backdropBtn = _panelRoot.AddComponent<Button>();
            backdropBtn.transition = Selectable.Transition.None;
            backdropBtn.onClick.AddListener(Close);

            // Outer Carved Walnut Book Frame (1140 x 756)
            GameObject frame = new GameObject("BookFrame");
            frame.transform.SetParent(_panelRoot.transform, false);
            RectTransform frameRt = frame.AddComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.sizeDelta = new Vector2(1140f, 756f);

            Image frameBg = frame.AddComponent<Image>();
            frameBg.color = WoodOuterBg;
            frameBg.raycastTarget = true;

            // Deep drop shadow + double gold outer trim
            Shadow outerShadow = frame.AddComponent<Shadow>();
            outerShadow.effectColor = new Color32(12, 6, 2, 200);
            outerShadow.effectDistance = new Vector2(0f, -8f);

            Outline goldTrim = frame.AddComponent<Outline>();
            goldTrim.effectColor = GoldBorder;
            goldTrim.effectDistance = new Vector2(3f, -3f);

            // Subtle inner dark walnut bevel border inside frame
            GameObject innerWoodBevel = CreatePanel("InnerWoodBevel", frame.transform, new Color32(74, 44, 24, 255));
            RectTransform bevelRt = innerWoodBevel.GetComponent<RectTransform>();
            bevelRt.anchorMin = Vector2.zero;
            bevelRt.anchorMax = Vector2.one;
            bevelRt.offsetMin = new Vector2(6f, 6f);
            bevelRt.offsetMax = new Vector2(-6f, -6f);
            Outline bevelGold = innerWoodBevel.AddComponent<Outline>();
            bevelGold.effectColor = new Color32(178, 134, 62, 180);
            bevelGold.effectDistance = new Vector2(1.5f, -1.5f);

            // Corner brass accents on the outer wooden frame
            CreateCornerBracket(frame.transform, new Vector2(0f, 1f), new Vector2(10f, -10f));
            CreateCornerBracket(frame.transform, new Vector2(1f, 1f), new Vector2(-10f, -10f));
            CreateCornerBracket(frame.transform, new Vector2(0f, 0f), new Vector2(10f, 10f));
            CreateCornerBracket(frame.transform, new Vector2(1f, 0f), new Vector2(-10f, 10f));

            // Inner Parchment Page (built BEFORE header tabs so active tab seam cover overlays cleanly)
            GameObject page = CreatePanel("ParchmentPage", frame.transform, ParchmentPage);
            RectTransform pageRt = page.GetComponent<RectTransform>();
            pageRt.anchorMin = Vector2.zero;
            pageRt.anchorMax = Vector2.one;
            pageRt.offsetMin = new Vector2(22f, 22f);
            pageRt.offsetMax = new Vector2(-22f, -76f);

            Outline pageOuterLine = page.AddComponent<Outline>();
            pageOuterLine.effectColor = new Color32(142, 104, 62, 220);
            pageOuterLine.effectDistance = new Vector2(2f, -2f);

            // Subtle antique hairline frame inside the parchment page
            GameObject pageHairline = CreatePanel("PageHairlineFrame", page.transform, new Color32(0, 0, 0, 0));
            RectTransform hlRt = pageHairline.GetComponent<RectTransform>();
            hlRt.anchorMin = Vector2.zero;
            hlRt.anchorMax = Vector2.one;
            hlRt.offsetMin = new Vector2(7f, 7f);
            hlRt.offsetMax = new Vector2(-7f, -7f);
            pageHairline.GetComponent<Image>().raycastTarget = false;
            Outline hlOutline = pageHairline.AddComponent<Outline>();
            hlOutline.effectColor = ParchmentHairline;
            hlOutline.effectDistance = new Vector2(1.5f, -1.5f);

            // Header Bar (height 76px at top of wooden frame)
            GameObject header = CreatePanel("HeaderBar", frame.transform, new Color32(0, 0, 0, 0));
            header.GetComponent<Image>().raycastTarget = false;
            RectTransform headerRt = header.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 76f);

            // Left Title: "KÖY DEFTERİ & İLİŞKİLER"
            TextMeshProUGUI titleText = CreateLabel(
                "Title", header.transform,
                "KÖY DEFTERİ & İLİŞKİLER", 29f, FontStyles.Bold,
                GoldTitle, TextAlignmentOptions.MidlineLeft);
            RectTransform titleRt = titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 0f);
            titleRt.anchorMax = new Vector2(0f, 1f);
            titleRt.pivot = new Vector2(0f, 0.5f);
            titleRt.anchoredPosition = new Vector2(30f, 0f);
            titleRt.sizeDelta = new Vector2(430f, 0f);
            Shadow titleShadow = titleText.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color32(34, 18, 6, 220);
            titleShadow.effectDistance = new Vector2(1.5f, -2f);

            // Subtle golden rule accent beneath title
            GameObject titleRule = CreatePanel("TitleGoldRule", header.transform, new Color32(216, 173, 86, 130));
            titleRule.GetComponent<Image>().raycastTarget = false;
            RectTransform ruleRt = titleRule.GetComponent<RectTransform>();
            ruleRt.anchorMin = new Vector2(0f, 0f);
            ruleRt.anchorMax = new Vector2(0f, 0f);
            ruleRt.pivot = new Vector2(0f, 0f);
            ruleRt.anchoredPosition = new Vector2(30f, 12f);
            ruleRt.sizeDelta = new Vector2(380f, 2f);

            // Center Folder Tabs sitting flush on top of ParchmentPage
            BuildBookTab(
                header.transform,
                "TabVillagers",
                "KÖYLÜLER & GÜVEN",
                466f, 224f,
                () => SwitchTab(TabMode.Villagers),
                out _villagersTabBtn,
                out _villagersTabImg,
                out _villagersTabRt,
                out _villagersTabLabel,
                out _villagersTabSeamCover);

            BuildBookTab(
                header.transform,
                "TabFestivals",
                "KÖY FESTİVALLERİ",
                704f, 224f,
                () => SwitchTab(TabMode.Festivals),
                out _festivalsTabBtn,
                out _festivalsTabImg,
                out _festivalsTabRt,
                out _festivalsTabLabel,
                out _festivalsTabSeamCover);

            // Right Crimson-Wood "Kapat [N]" Button
            GameObject closeGo = CreatePanel("CloseButton", header.transform, CloseBtnBg);
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-24f, 0f);
            closeRt.sizeDelta = new Vector2(138f, 44f);

            Outline closeBorder = closeGo.AddComponent<Outline>();
            closeBorder.effectColor = GoldBorder;
            closeBorder.effectDistance = new Vector2(2f, -2f);

            Shadow closeShadow = closeGo.AddComponent<Shadow>();
            closeShadow.effectColor = new Color32(28, 12, 6, 180);
            closeShadow.effectDistance = new Vector2(0f, -2f);

            Button closeBtn = closeGo.AddComponent<Button>();
            ColorBlock cb = closeBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 224, 210, 255);
            cb.pressedColor = new Color32(210, 175, 165, 255);
            closeBtn.colors = cb;
            closeBtn.onClick.AddListener(Close);

            TextMeshProUGUI closeTxt = CreateLabel(
                "Label", closeGo.transform,
                "Kapat [N]", 18f, FontStyles.Bold,
                new Color32(255, 244, 222, 255), TextAlignmentOptions.Center);
            StretchFull(closeTxt.rectTransform);

            // Content Area inside Parchment Page
            GameObject contentArea = new GameObject("ContentArea");
            contentArea.transform.SetParent(page.transform, false);
            RectTransform contentRt = contentArea.AddComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(20f, 18f);
            contentRt.offsetMax = new Vector2(-20f, -18f);

            BuildVillagersTab(contentArea.transform);
            BuildFestivalsTab(contentArea.transform);

            SwitchTab(TabMode.Villagers);
        }

        private void BuildBookTab(
            Transform parent,
            string name,
            string labelText,
            float xPos,
            float width,
            Action onClick,
            out Button btn,
            out Image bgImg,
            out RectTransform rt,
            out TextMeshProUGUI lbl,
            out GameObject seamCover)
        {
            GameObject go = CreatePanel(name, parent, ParchmentPage);
            rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(xPos, 0f);
            rt.sizeDelta = new Vector2(width, 56f);

            bgImg = go.GetComponent<Image>();

            Outline tabBorder = go.AddComponent<Outline>();
            tabBorder.effectColor = new Color32(142, 104, 62, 220);
            tabBorder.effectDistance = new Vector2(2f, -2f);

            // Seamless bottom cover strip so active tab merges directly into ParchmentPage
            seamCover = CreatePanel("SeamCover", go.transform, ParchmentPage);
            seamCover.GetComponent<Image>().raycastTarget = false;
            RectTransform scRt = seamCover.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0f, 0f);
            scRt.anchorMax = new Vector2(1f, 0f);
            scRt.pivot = new Vector2(0.5f, 1f);
            scRt.anchoredPosition = new Vector2(0f, 2f);
            scRt.sizeDelta = new Vector2(-2f, 8f);

            btn = go.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            lbl = CreateLabel(
                "Label", go.transform,
                labelText, 17f, FontStyles.Bold,
                InkDark, TextAlignmentOptions.Center);
            StretchFull(lbl.rectTransform);
        }

        // ---------------------------------------------------------------------
        // Tab 1: KÖYLÜLER & GÜVEN (2x3 Grid of 6 Illustrated Villager Cards)
        // ---------------------------------------------------------------------

        private void BuildVillagersTab(Transform parent)
        {
            _villagersContent = new GameObject("VillagersTab");
            _villagersContent.transform.SetParent(parent, false);
            RectTransform rt = _villagersContent.AddComponent<RectTransform>();
            StretchFull(rt);

            GridLayoutGroup grid = _villagersContent.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(518f, 198f);
            grid.spacing = new Vector2(20f, 14f);
            grid.childAlignment = TextAnchor.UpperCenter;

            _villagerCards.Clear();
            VillagerProfileDef[] profiles = VillageRelationshipManager.Profiles;
            for (int i = 0; i < profiles.Length; i++)
            {
                _villagerCards.Add(CreateVillagerCard(_villagersContent.transform, profiles[i]));
            }
        }

        private VillagerCardWidgets CreateVillagerCard(Transform parent, VillagerProfileDef profile)
        {
            GameObject card = CreateAntiqueCard($"Villager_{profile.Id}", parent, out _);

            // Top-left: 1:1 Extracted Portrait (68x68)
            GameObject portraitGo = new GameObject("Portrait");
            portraitGo.transform.SetParent(card.transform, false);
            RectTransform pRt = portraitGo.AddComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 1f);
            pRt.anchorMax = new Vector2(0f, 1f);
            pRt.pivot = new Vector2(0f, 1f);
            pRt.anchoredPosition = new Vector2(14f, -14f);
            pRt.sizeDelta = new Vector2(68f, 68f);

            Image pImg = portraitGo.AddComponent<Image>();
            Sprite portraitSprite = LoadResourceSprite(GetPortraitResourceName(profile.Id));
            if (portraitSprite != null)
            {
                pImg.sprite = portraitSprite;
                pImg.preserveAspect = true;
                pImg.color = Color.white;
            }
            else
            {
                pImg.color = profile.PortraitBg;
                Outline pOut = portraitGo.AddComponent<Outline>();
                pOut.effectColor = profile.AccentColor;
                pOut.effectDistance = new Vector2(2f, -2f);
                TextMeshProUGUI initials = CreateLabel(
                    "Initials", portraitGo.transform,
                    profile.Initials, 24f, FontStyles.Bold,
                    Color.white, TextAlignmentOptions.Center);
                StretchFull(initials.rectTransform);
            }

            // Name (bold espresso)
            TextMeshProUGUI nameLbl = CreateLabel(
                "Name", card.transform,
                profile.DisplayName, 21f, FontStyles.Bold,
                InkDark, TextAlignmentOptions.TopLeft);
            SetTopLeftRect(nameLbl.rectTransform, 92f, -13f, 252f, 28f);

            // Role (italic muted brown)
            TextMeshProUGUI roleLbl = CreateLabel(
                "Role", card.transform,
                profile.RoleTitle, 13.5f, FontStyles.Italic,
                InkMuted, TextAlignmentOptions.TopLeft);
            SetTopLeftRect(roleLbl.rectTransform, 92f, -39f, 252f, 20f);

            // Rank Label (top-right: "Sv.1 · Yabancı")
            TextMeshProUGUI rankLbl = CreateLabel(
                "Rank", card.transform,
                "Sv.1 · Yabancı", 14.5f, FontStyles.Bold,
                RankLabelInk, TextAlignmentOptions.TopRight);
            SetTopRightRect(rankLbl.rectTransform, -16f, -15f, 164f, 22f);

            // Hearts (below rank label, right-aligned)
            TextMeshProUGUI heartsLbl = CreateLabel(
                "Hearts", card.transform,
                "♥♡♡♡♡", 16f, FontStyles.Normal,
                new Color32(198, 50, 40, 255), TextAlignmentOptions.TopRight);
            SetTopRightRect(heartsLbl.rectTransform, -16f, -36f, 164f, 22f);

            // Golden Metallic Pill Progress Bar (right of portrait, full remaining width)
            GameObject barFrame = CreatePanel("TrustBarFrame", card.transform, BarTrackBg);
            RectTransform barRt = barFrame.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0f, 1f);
            barRt.anchorMax = new Vector2(1f, 1f);
            barRt.pivot = new Vector2(0f, 1f);
            barRt.offsetMin = new Vector2(92f, -82f);
            barRt.offsetMax = new Vector2(-16f, -62f);

            Outline barOutline = barFrame.AddComponent<Outline>();
            barOutline.effectColor = BarFrameColor;
            barOutline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject fillGo = CreatePanel("Fill", barFrame.transform, BarFillGold);
            Image fillImg = fillGo.GetComponent<Image>();
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            StretchFull(fillRt);
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.08f;

            // Subtle glossy top highlight strip across bar
            GameObject gloss = CreatePanel("Gloss", barFrame.transform, new Color32(255, 246, 208, 105));
            gloss.GetComponent<Image>().raycastTarget = false;
            RectTransform glossRt = gloss.GetComponent<RectTransform>();
            glossRt.anchorMin = new Vector2(0f, 0.55f);
            glossRt.anchorMax = new Vector2(1f, 1f);
            glossRt.offsetMin = new Vector2(2f, 0f);
            glossRt.offsetMax = new Vector2(-2f, -1f);

            TextMeshProUGUI barLbl = CreateLabel(
                "BarText", barFrame.transform,
                "0 / 40 Güven", 12.5f, FontStyles.Bold,
                InkDark, TextAlignmentOptions.Center);
            StretchFull(barLbl.rectTransform);

            // Italic Motto Quote across full card width
            TextMeshProUGUI quoteLbl = CreateLabel(
                "Quote", card.transform,
                profile.Motto, 12.8f, FontStyles.Italic,
                InkQuote, TextAlignmentOptions.MidlineLeft);
            RectTransform quoteRt = quoteLbl.rectTransform;
            quoteRt.anchorMin = new Vector2(0f, 1f);
            quoteRt.anchorMax = new Vector2(1f, 1f);
            quoteRt.pivot = new Vector2(0.5f, 1f);
            quoteRt.offsetMin = new Vector2(16f, -128f);
            quoteRt.offsetMax = new Vector2(-16f, -90f);

            // Bottom Soft Sage-Parchment Perk & Gift Box
            GameObject perkBox = CreatePanel("PerkBox", card.transform, PerkBoxBg);
            RectTransform perkRt = perkBox.GetComponent<RectTransform>();
            perkRt.anchorMin = new Vector2(0f, 0f);
            perkRt.anchorMax = new Vector2(1f, 0f);
            perkRt.pivot = new Vector2(0.5f, 0f);
            perkRt.offsetMin = new Vector2(14f, 12f);
            perkRt.offsetMax = new Vector2(-14f, 64f);

            Outline perkBorder = perkBox.AddComponent<Outline>();
            perkBorder.effectColor = PerkBoxBorder;
            perkBorder.effectDistance = new Vector2(1f, -1f);

            TextMeshProUGUI perkLbl = CreateLabel(
                "PerkLine", perkBox.transform,
                "", 13.5f, FontStyles.Bold,
                InkDark, TextAlignmentOptions.TopLeft);
            RectTransform perkLblRt = perkLbl.rectTransform;
            perkLblRt.anchorMin = new Vector2(0f, 0.5f);
            perkLblRt.anchorMax = new Vector2(1f, 1f);
            perkLblRt.offsetMin = new Vector2(10f, 0f);
            perkLblRt.offsetMax = new Vector2(-10f, -6f);

            TextMeshProUGUI giftLbl = CreateLabel(
                "GiftLine", perkBox.transform,
                profile.NextGiftHint, 11.8f, FontStyles.Normal,
                InkMuted, TextAlignmentOptions.BottomLeft);
            RectTransform giftLblRt = giftLbl.rectTransform;
            giftLblRt.anchorMin = new Vector2(0f, 0f);
            giftLblRt.anchorMax = new Vector2(1f, 0.5f);
            giftLblRt.offsetMin = new Vector2(10f, 6f);
            giftLblRt.offsetMax = new Vector2(-10f, 0f);

            return new VillagerCardWidgets
            {
                Profile = profile,
                RankLabel = rankLbl,
                HeartsLabel = heartsLbl,
                ProgressFill = fillImg,
                ProgressLabel = barLbl,
                PerkLine = perkLbl,
                GiftLine = giftLbl
            };
        }

        // ---------------------------------------------------------------------
        // Tab 2: KÖY FESTİVALLERİ (Dark-Wood Calendar Plaque + 2x2 Ribbon Cards)
        // ---------------------------------------------------------------------

        private void BuildFestivalsTab(Transform parent)
        {
            _festivalsContent = new GameObject("FestivalsTab");
            _festivalsContent.transform.SetParent(parent, false);
            RectTransform rt = _festivalsContent.AddComponent<RectTransform>();
            StretchFull(rt);

            // Top Dark-Wood Status Plaque (height 56px)
            GameObject plaque = CreatePanel("FestivalStatusPlaque", _festivalsContent.transform, PlaqueDarkWood);
            _festivalStatusPlaqueBg = plaque.GetComponent<Image>();
            RectTransform plaqueRt = plaque.GetComponent<RectTransform>();
            plaqueRt.anchorMin = new Vector2(0f, 1f);
            plaqueRt.anchorMax = new Vector2(1f, 1f);
            plaqueRt.pivot = new Vector2(0.5f, 1f);
            plaqueRt.anchoredPosition = Vector2.zero;
            plaqueRt.sizeDelta = new Vector2(0f, 56f);

            Outline plaqueOuter = plaque.AddComponent<Outline>();
            plaqueOuter.effectColor = WoodOuterDark;
            plaqueOuter.effectDistance = new Vector2(2f, -2f);

            // Inner gold hairline border inside dark-wood plaque
            GameObject plaqueInner = CreatePanel("PlaqueGoldFrame", plaque.transform, new Color32(0, 0, 0, 0));
            plaqueInner.GetComponent<Image>().raycastTarget = false;
            RectTransform piRt = plaqueInner.GetComponent<RectTransform>();
            piRt.anchorMin = Vector2.zero;
            piRt.anchorMax = Vector2.one;
            piRt.offsetMin = new Vector2(5f, 5f);
            piRt.offsetMax = new Vector2(-5f, -5f);
            Outline piGold = plaqueInner.AddComponent<Outline>();
            piGold.effectColor = GoldBorder;
            piGold.effectDistance = new Vector2(1.2f, -1.2f);

            // Centered horizontal row inside plaque: [Calendar Icon] + Status Text
            GameObject plaqueRow = new GameObject("PlaqueRow");
            plaqueRow.transform.SetParent(plaque.transform, false);
            RectTransform prRt = plaqueRow.AddComponent<RectTransform>();
            StretchFull(prRt);
            HorizontalLayoutGroup hlg = plaqueRow.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.spacing = 12f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Sprite calSprite = LoadResourceSprite("Icon_Calendar");
            if (calSprite != null)
            {
                GameObject calGo = new GameObject("CalendarIcon");
                calGo.transform.SetParent(plaqueRow.transform, false);
                Image calImg = calGo.AddComponent<Image>();
                calImg.sprite = calSprite;
                calImg.preserveAspect = true;
                calImg.raycastTarget = false;
                RectTransform calRt = calGo.GetComponent<RectTransform>();
                calRt.sizeDelta = new Vector2(26f, 28f);
            }

            _festivalStatusText = CreateLabel(
                "StatusText", plaqueRow.transform,
                "Bugün <b>Normal Çiftlik Günü</b>", 17.5f, FontStyles.Normal,
                new Color32(252, 238, 206, 255), TextAlignmentOptions.MidlineLeft);
            _festivalStatusText.textWrappingMode = TextWrappingModes.NoWrap;
            ContentSizeFitter csf = _festivalStatusText.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // 2x2 Grid of Festival Cards below the plaque
            GameObject gridGo = new GameObject("FestivalGrid");
            gridGo.transform.SetParent(_festivalsContent.transform, false);
            RectTransform gridRt = gridGo.AddComponent<RectTransform>();
            gridRt.anchorMin = Vector2.zero;
            gridRt.anchorMax = Vector2.one;
            gridRt.offsetMin = new Vector2(0f, 0f);
            gridRt.offsetMax = new Vector2(0f, -70f);

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(518f, 266f);
            grid.spacing = new Vector2(20f, 16f);
            grid.childAlignment = TextAnchor.UpperCenter;

            _festivalCards.Clear();
            VillageFestivalDef[] defs = VillageEventManager.Festivals;
            for (int i = 0; i < defs.Length; i++)
            {
                _festivalCards.Add(CreateFestivalCard(gridGo.transform, defs[i]));
            }
        }

        private FestivalCardWidgets CreateFestivalCard(Transform parent, VillageFestivalDef def)
        {
            GameObject card = CreateAntiqueCard($"Festival_{def.Kind}", parent, out Outline outerBorder);

            // Top Folded-Tail Ribbon + Illustrated Icon + Title (1:1 extracted sprite)
            GameObject ribbonGo = new GameObject("RibbonHeader");
            ribbonGo.transform.SetParent(card.transform, false);
            RectTransform ribRt = ribbonGo.AddComponent<RectTransform>();
            ribRt.anchorMin = new Vector2(0.5f, 1f);
            ribRt.anchorMax = new Vector2(0.5f, 1f);
            ribRt.pivot = new Vector2(0.5f, 1f);
            ribRt.anchoredPosition = new Vector2(0f, -10f);
            ribRt.sizeDelta = new Vector2(468f, 62f);

            Image ribImg = ribbonGo.AddComponent<Image>();
            Sprite ribSprite = LoadResourceSprite(GetFestivalRibbonResourceName(def.Kind));
            if (ribSprite != null)
            {
                ribImg.sprite = ribSprite;
                ribImg.preserveAspect = true;
                ribImg.color = Color.white;
            }
            else
            {
                ribImg.color = def.BannerAccent;
                TextMeshProUGUI fbTitle = CreateLabel(
                    "TitleFallback", ribbonGo.transform,
                    def.Title.ToUpperInvariant(), 20f, FontStyles.Bold,
                    Color.white, TextAlignmentOptions.Center);
                StretchFull(fbTitle.rectTransform);
            }

            // "★ BUGÜN AKTİF" pill (shown only when this festival is active today)
            GameObject activePill = CreatePanel("ActivePill", card.transform, new Color32(186, 46, 36, 255));
            RectTransform apRt = activePill.GetComponent<RectTransform>();
            apRt.anchorMin = new Vector2(1f, 1f);
            apRt.anchorMax = new Vector2(1f, 1f);
            apRt.pivot = new Vector2(1f, 1f);
            apRt.anchoredPosition = new Vector2(-14f, -14f);
            apRt.sizeDelta = new Vector2(126f, 24f);
            Outline apBorder = activePill.AddComponent<Outline>();
            apBorder.effectColor = GoldBorder;
            apBorder.effectDistance = new Vector2(1.2f, -1.2f);
            TextMeshProUGUI apLbl = CreateLabel(
                "Label", activePill.transform,
                "★ BUGÜN AKTİF", 11.5f, FontStyles.Bold,
                new Color32(255, 244, 210, 255), TextAlignmentOptions.Center);
            StretchFull(apLbl.rectTransform);
            activePill.SetActive(false);

            // Schedule Subtitle in each festival's accent color
            TextMeshProUGUI schedLbl = CreateLabel(
                "Schedule", card.transform,
                def.ScheduleHint, 15f, FontStyles.Bold,
                GetFestivalScheduleColor(def.Kind), TextAlignmentOptions.TopLeft);
            RectTransform schedRt = schedLbl.rectTransform;
            schedRt.anchorMin = new Vector2(0f, 1f);
            schedRt.anchorMax = new Vector2(1f, 1f);
            schedRt.pivot = new Vector2(0.5f, 1f);
            schedRt.offsetMin = new Vector2(20f, -104f);
            schedRt.offsetMax = new Vector2(-20f, -78f);

            // Description Body
            TextMeshProUGUI descLbl = CreateLabel(
                "Description", card.transform,
                def.Description, 14.2f, FontStyles.Normal,
                InkDark, TextAlignmentOptions.TopLeft);
            RectTransform descRt = descLbl.rectTransform;
            descRt.anchorMin = new Vector2(0f, 1f);
            descRt.anchorMax = new Vector2(1f, 1f);
            descRt.pivot = new Vector2(0.5f, 1f);
            descRt.offsetMin = new Vector2(20f, -188f);
            descRt.offsetMax = new Vector2(-20f, -106f);

            // Bottom Framed Quote Box
            GameObject quoteBox = CreatePanel("QuoteBox", card.transform, QuoteBoxBg);
            RectTransform qbRt = quoteBox.GetComponent<RectTransform>();
            qbRt.anchorMin = new Vector2(0f, 0f);
            qbRt.anchorMax = new Vector2(1f, 0f);
            qbRt.pivot = new Vector2(0.5f, 0f);
            qbRt.offsetMin = new Vector2(16f, 14f);
            qbRt.offsetMax = new Vector2(-16f, 68f);

            Outline qbBorder = quoteBox.AddComponent<Outline>();
            qbBorder.effectColor = QuoteBoxBorder;
            qbBorder.effectDistance = new Vector2(1f, -1f);

            TextMeshProUGUI quoteLbl = CreateLabel(
                "Announcement", quoteBox.transform,
                def.MuhtarAnnouncement, 12.6f, FontStyles.Italic,
                InkQuote, TextAlignmentOptions.MidlineLeft);
            RectTransform qlRt = quoteLbl.rectTransform;
            qlRt.anchorMin = Vector2.zero;
            qlRt.anchorMax = Vector2.one;
            qlRt.offsetMin = new Vector2(12f, 4f);
            qlRt.offsetMax = new Vector2(-12f, -4f);

            return new FestivalCardWidgets
            {
                Def = def,
                OuterBorder = outerBorder,
                ActivePill = activePill
            };
        }

        // ---------------------------------------------------------------------
        // Shared Antique Card Builder & Tab Switching
        // ---------------------------------------------------------------------

        private static GameObject CreateAntiqueCard(string name, Transform parent, out Outline outerOutline)
        {
            GameObject card = CreatePanel(name, parent, CardCream);

            outerOutline = card.AddComponent<Outline>();
            outerOutline.effectColor = CardBorderOuter;
            outerOutline.effectDistance = new Vector2(1.8f, -1.8f);

            // Subtle inner hairline frame
            GameObject innerLine = CreatePanel("InnerHairline", card.transform, new Color32(0, 0, 0, 0));
            innerLine.GetComponent<Image>().raycastTarget = false;
            RectTransform ilRt = innerLine.GetComponent<RectTransform>();
            ilRt.anchorMin = Vector2.zero;
            ilRt.anchorMax = Vector2.one;
            ilRt.offsetMin = new Vector2(4f, 4f);
            ilRt.offsetMax = new Vector2(-4f, -4f);
            Outline innerOut = innerLine.AddComponent<Outline>();
            innerOut.effectColor = CardBorderInner;
            innerOut.effectDistance = new Vector2(1f, -1f);

            // 4 tiny antique corner pin dots
            CreatePinDot(card.transform, new Vector2(0f, 1f), new Vector2(6f, -6f));
            CreatePinDot(card.transform, new Vector2(1f, 1f), new Vector2(-6f, -6f));
            CreatePinDot(card.transform, new Vector2(0f, 0f), new Vector2(6f, 6f));
            CreatePinDot(card.transform, new Vector2(1f, 0f), new Vector2(-6f, 6f));

            return card;
        }

        private static void CreatePinDot(Transform parent, Vector2 anchor, Vector2 offset)
        {
            GameObject dot = CreatePanel("PinDot", parent, CardPinDot);
            dot.GetComponent<Image>().raycastTarget = false;
            RectTransform rt = dot.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(4f, 4f);
        }

        private static void CreateCornerBracket(Transform parent, Vector2 anchor, Vector2 offset)
        {
            GameObject br = CreatePanel("CornerBrass", parent, GoldBorder);
            br.GetComponent<Image>().raycastTarget = false;
            RectTransform rt = br.GetComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(10f, 10f);
        }

        private void SwitchTab(TabMode mode)
        {
            _activeTab = mode;
            bool isVillagers = mode == TabMode.Villagers;

            if (_villagersContent != null) _villagersContent.SetActive(isVillagers);
            if (_festivalsContent != null) _festivalsContent.SetActive(!isVillagers);

            ApplyTabVisual(_villagersTabImg, _villagersTabRt, _villagersTabLabel, _villagersTabSeamCover, isVillagers);
            ApplyTabVisual(_festivalsTabImg, _festivalsTabRt, _festivalsTabLabel, _festivalsTabSeamCover, !isVillagers);

            RefreshAll();
        }

        private static void ApplyTabVisual(
            Image bg,
            RectTransform rt,
            TextMeshProUGUI label,
            GameObject seamCover,
            bool isActive)
        {
            if (bg != null)
            {
                bg.color = isActive ? ParchmentPage : InactiveTabBg;
            }

            if (rt != null)
            {
                rt.sizeDelta = new Vector2(rt.sizeDelta.x, isActive ? 58f : 49f);
                rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, isActive ? 0f : 4f);
            }

            if (label != null)
            {
                label.color = isActive ? InkDark : new Color32(62, 36, 16, 255);
            }

            if (seamCover != null)
            {
                seamCover.SetActive(isActive);
            }
        }

        // ---------------------------------------------------------------------
        // Live Data Binding
        // ---------------------------------------------------------------------

        public void RefreshAll()
        {
            RefreshVillagerCards();
            RefreshFestivalTab();
        }

        private void RefreshVillagerCards()
        {
            VillageRelationshipManager mgr = VillageRelationshipManager.EnsureInstance();

            for (int i = 0; i < _villagerCards.Count; i++)
            {
                VillagerCardWidgets w = _villagerCards[i];
                int rank = mgr.GetRank(w.Profile.Id);
                string title = mgr.GetRankTitle(w.Profile.Id);
                float progress01 = mgr.GetRankProgress01(w.Profile.Id, out int curInRank, out int neededForNext);

                w.RankLabel.text = $"Sv.{rank} · {title}";
                w.HeartsLabel.text = BuildHeartsString(rank);

                // Keep a tiny visible cap at 0 or fill smoothly
                w.ProgressFill.fillAmount = rank >= 5 ? 1f : Mathf.Clamp01(progress01);
                w.ProgressLabel.text = rank >= 5
                    ? "MAKSİMUM GÜVEN ★"
                    : $"{curInRank} / {neededForNext} Güven";

                w.PerkLine.text = BuildActivePerkSummary(w.Profile.Id, rank);
                w.PerkLine.color = rank >= 2 ? PerkUnlockedInk : InkDark;
                w.GiftLine.text = w.Profile.NextGiftHint;
            }
        }

        private void RefreshFestivalTab()
        {
            VillageEventManager evtMgr = VillageEventManager.EnsureInstance();
            int currentDay = TimeManager.Instance != null ? TimeManager.Instance.Day : 1;
            VillageFestivalKind activeKind = evtMgr.ActiveFestival;

            VillageEventManager.GetNextUpcomingFestival(currentDay, out int daysUntil, out VillageFestivalDef nextDef);

            if (activeKind != VillageFestivalKind.None && VillageEventManager.TryGetFestivalDef(activeKind, out VillageFestivalDef activeDef))
            {
                if (_festivalStatusPlaqueBg != null) _festivalStatusPlaqueBg.color = PlaqueActiveWood;
                _festivalStatusText.text =
                    $"BUGÜN ETKİNLİK GÜNÜ: <b>{activeDef.Title.ToUpperInvariant()}</b> ({currentDay}. Gün)  •  Sonraki: <b>{daysUntil} gün sonra — {nextDef.Title}</b>";
            }
            else
            {
                if (_festivalStatusPlaqueBg != null) _festivalStatusPlaqueBg.color = PlaqueDarkWood;
                _festivalStatusText.text =
                    $"Bugün <b>Normal Çiftlik Günü ({currentDay}. Gün)</b>  •  Sonraki Etkinlik: <b>{daysUntil} gün sonra — {nextDef.Title}</b>";
            }

            for (int i = 0; i < _festivalCards.Count; i++)
            {
                FestivalCardWidgets w = _festivalCards[i];
                bool isToday = activeKind == w.Def.Kind;
                if (w.ActivePill != null) w.ActivePill.SetActive(isToday);
                if (w.OuterBorder != null)
                {
                    w.OuterBorder.effectColor = isToday
                        ? new Color32(216, 158, 42, 255)
                        : CardBorderOuter;
                    w.OuterBorder.effectDistance = isToday
                        ? new Vector2(3f, -3f)
                        : new Vector2(1.8f, -1.8f);
                }
            }
        }

        // ---------------------------------------------------------------------
        // Resource & Formatting Helpers
        // ---------------------------------------------------------------------

        private static string GetPortraitResourceName(VillagerId id)
        {
            switch (id)
            {
                case VillagerId.MuhtarKazim:   return "Portrait_MuhtarKazim";
                case VillagerId.FirinciHasan:  return "Portrait_FirinciHasan";
                case VillagerId.HatceNine:     return "Portrait_HatceNine";
                case VillagerId.PazarciAyse:   return "Portrait_PazarciAyse";
                case VillagerId.LazTemel:      return "Portrait_LazTemel";
                case VillagerId.PastaciZeynep: return "Portrait_PastaciZeynep";
                default:                       return "Portrait_MuhtarKazim";
            }
        }

        private static string GetFestivalRibbonResourceName(VillageFestivalKind kind)
        {
            switch (kind)
            {
                case VillageFestivalKind.KoyPazari:      return "Ribbon_KoyPazari";
                case VillageFestivalKind.FirinSenligi:   return "Ribbon_FirinSenligi";
                case VillageFestivalKind.MandiraBayrami: return "Ribbon_MandiraBayrami";
                case VillageFestivalKind.HasatPanayiri:  return "Ribbon_HasatPanayiri";
                default:                                 return "Ribbon_KoyPazari";
            }
        }

        private static Color32 GetFestivalScheduleColor(VillageFestivalKind kind)
        {
            switch (kind)
            {
                case VillageFestivalKind.KoyPazari:      return new Color32(158, 110, 32, 255); // Warm ochre
                case VillageFestivalKind.FirinSenligi:   return new Color32(168, 82, 34, 255);  // Terracotta
                case VillageFestivalKind.MandiraBayrami: return new Color32(62, 108, 138, 255); // Slate blue
                case VillageFestivalKind.HasatPanayiri:  return new Color32(142, 44, 48, 255);  // Burgundy
                default:                                 return RankLabelInk;
            }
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

            if (s != null)
            {
                SpriteCache[fileNameWithoutExt] = s;
            }

            return s;
        }

        private static string BuildHeartsString(int rank)
        {
            int filled = Mathf.Clamp(rank, 1, 5);
            string s = "<color=#C63228>";
            for (int i = 0; i < filled; i++) s += "♥";
            s += "</color><color=#B59F82>";
            for (int i = filled; i < 5; i++) s += "♡";
            s += "</color>";
            return s;
        }

        private static string BuildActivePerkSummary(VillagerId id, int rank)
        {
            int activeSteps = Mathf.Max(0, rank - 1);
            switch (id)
            {
                case VillagerId.MuhtarKazim:
                    return activeSteps == 0
                        ? "Sv.2'de açılır: +%5 Sipariş Altını"
                        : $"Aktif Bonus: +%{activeSteps * 5} Sipariş Panosu Altını";
                case VillagerId.FirinciHasan:
                    return activeSteps == 0
                        ? "Sv.2'de açılır: +%7 Fırın Altını"
                        : $"Aktif Bonus: +%{activeSteps * 7} Fırın Ürünleri Altını";
                case VillagerId.HatceNine:
                    return activeSteps == 0
                        ? "Sv.2'de açılır: +%8 Ekstra XP"
                        : $"Aktif Bonus: +%{activeSteps * 8} Sipariş & Satış XP'si";
                case VillagerId.PazarciAyse:
                    return activeSteps == 0
                        ? "Sv.2'de açılır: -%5 Mağaza İndirimi"
                        : $"Aktif Bonus: -%{Mathf.Min(20, activeSteps * 5)} Tüccar Mağazası İndirimi";
                case VillagerId.LazTemel:
                    return activeSteps == 0
                        ? "Sv.2'de açılır: +%7 Hayvansal + Kalas/Civata"
                        : $"Aktif Bonus: +%{activeSteps * 7} Hayvansal Ürün Altını";
                case VillagerId.PastaciZeynep:
                    return activeSteps == 0
                        ? "Sv.2'de açılır: +%8 Gurme Altını"
                        : $"Aktif Bonus: +%{activeSteps * 8} Gurme & Tatlı Altını";
                default:
                    return "";
            }
        }

        private static GameObject CreatePanel(string name, Transform parent, Color32 color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static TextMeshProUGUI CreateLabel(
            string name,
            Transform parent,
            string text,
            float fontSize,
            FontStyles style,
            Color32 color,
            TextAlignmentOptions alignment)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetTopLeftRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private static void SetTopRightRect(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
