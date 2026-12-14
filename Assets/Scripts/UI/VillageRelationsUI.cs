using FarmASU.Core;
using FarmASU.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Press [N] anytime to open the Rustic Village Book ("Köy Defteri & İlişkiler"):
    /// - Tab 1 (KÖYLÜLER & GÜVEN): 6 detailed villager cards with portraits, Turkish quotes,
    ///   5-heart trust levels, progress bars, active economy perks, and rank-up gift previews.
    /// - Tab 2 (KÖY FESTİVALLERİ): Active event status / countdown + full 4-festival calendar cards.
    /// </summary>
    public class VillageRelationsUI : MonoBehaviour, IModalUI
    {
        public static VillageRelationsUI Instance { get; private set; }

        public string WindowId => "VillageRelations";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private static readonly Color32 InkEspresso = new Color32(46, 24, 10, 255);
        private static readonly Color32 InkWarm = new Color32(94, 58, 28, 255);
        private static readonly Color32 TabActiveBg = new Color32(239, 226, 196, 255);
        private static readonly Color32 TabInactiveBg = new Color32(146, 112, 74, 255);

        private Canvas _canvas;
        private GameObject _panelRoot;
        private TMP_FontAsset _font;

        private Image _villagersTabImg;
        private Image _festivalsTabImg;
        private GameObject _villagersContentRoot;
        private GameObject _festivalsContentRoot;

        private struct VillagerCardRefs
        {
            public VillagerId Id;
            public TextMeshProUGUI RankBadgeText;
            public TextMeshProUGUI HeartsText;
            public Image ProgressFill;
            public TextMeshProUGUI ProgressLabel;
            public TextMeshProUGUI PerkText;
        }

        private readonly VillagerCardRefs[] _villagerCards = new VillagerCardRefs[6];
        private TextMeshProUGUI _festivalStatusBannerText;
        private Image _festivalStatusBannerBg;
        private readonly Image[] _festivalCardOutlines = new Image[4];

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
            ResolveFont();
            BuildBookCanvas();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.nKey.wasPressedThisFrame)
            {
                if ((SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) ||
                    (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind) ||
                    (OpeningStoryIntroController.Instance != null && OpeningStoryIntroController.Instance.IsOpen) ||
                    (StoryMilestoneCinematicController.Instance != null && StoryMilestoneCinematicController.Instance.IsOpen))
                {
                    return;
                }

                if (UIManager.Instance != null)
                {
                    if (IsOpen) UIManager.Instance.CloseModal(this);
                    else if (!UIManager.Instance.IsAnyModalOpen) UIManager.Instance.OpenModal(this);
                }
                else
                {
                    if (IsOpen) Close();
                    else Open();
                }
            }
        }

        public void Open()
        {
            if (_panelRoot == null) return;
            _panelRoot.SetActive(true);
            RefreshAllContent();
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

        private void SwitchTab(bool showVillagers)
        {
            if (_villagersContentRoot != null) _villagersContentRoot.SetActive(showVillagers);
            if (_festivalsContentRoot != null) _festivalsContentRoot.SetActive(!showVillagers);
            if (_villagersTabImg != null) _villagersTabImg.color = showVillagers ? TabActiveBg : TabInactiveBg;
            if (_festivalsTabImg != null) _festivalsTabImg.color = !showVillagers ? TabActiveBg : TabInactiveBg;
            RefreshAllContent();
        }

        private void RefreshAllContent()
        {
            VillageRelationshipManager rel = VillageRelationshipManager.EnsureInstance();
            if (rel != null)
            {
                for (int i = 0; i < _villagerCards.Length; i++)
                {
                    VillagerCardRefs card = _villagerCards[i];
                    int rank = rel.GetRank(card.Id);
                    string rankTitle = rel.GetRankTitle(card.Id);
                    float p01 = rel.GetRankProgress01(card.Id, out int cur, out int needed);

                    if (card.RankBadgeText != null)
                    {
                        card.RankBadgeText.text = $"Sv.{rank} • {rankTitle}";
                    }
                    if (card.HeartsText != null)
                    {
                        string filled = new string('♥', rank);
                        string empty = new string('♡', Mathf.Max(0, 5 - rank));
                        card.HeartsText.text = $"<color=#C63228>{filled}</color><color=#A48E72>{empty}</color>";
                    }
                    if (card.ProgressFill != null)
                    {
                        card.ProgressFill.fillAmount = p01;
                    }
                    if (card.ProgressLabel != null)
                    {
                        card.ProgressLabel.text = rank >= 5 ? "MAKSİMUM GÜVEN" : $"{cur} / {needed} Güven";
                    }
                    if (card.PerkText != null)
                    {
                        card.PerkText.text = rel.GetActivePerkSummary(card.Id);
                    }
                }
            }

            // Refresh Festival Tab
            VillageEventManager ev = VillageEventManager.EnsureInstance();
            TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            int day = tm != null ? tm.Day : 1;

            if (_festivalStatusBannerText != null && ev != null)
            {
                if (ev.ActiveFestival != VillageFestivalKind.None &&
                    VillageEventManager.TryGetFestivalDef(ev.ActiveFestival, out VillageFestivalDef activeDef))
                {
                    _festivalStatusBannerText.text = $"BUGÜN AKTİF ETKİNLİK: <b>{activeDef.Title.ToUpperInvariant()}</b>  —  {activeDef.ShortBanner}";
                    if (_festivalStatusBannerBg != null) _festivalStatusBannerBg.color = activeDef.BannerAccent;
                }
                else
                {
                    VillageEventManager.GetNextUpcomingFestival(day, out int daysUntil, out VillageFestivalDef nextDef);
                    _festivalStatusBannerText.text = $"Bugün Normal Çiftlik Günü ({day}. Gün)  •  Sonraki Etkinlik: <b>{daysUntil} gün sonra — {nextDef.Title}</b>";
                    if (_festivalStatusBannerBg != null) _festivalStatusBannerBg.color = new Color32(118, 84, 48, 255);
                }
            }

            for (int i = 0; i < _festivalCardOutlines.Length; i++)
            {
                if (_festivalCardOutlines[i] == null) continue;
                bool isToday = ev != null && ev.ActiveFestival == VillageEventManager.Festivals[i].Kind;
                _festivalCardOutlines[i].color = isToday
                    ? new Color32(252, 232, 162, 255)
                    : new Color32(248, 240, 218, 255);
            }
        }

        // =========================================================================
        // UI CONSTRUCTION
        // =========================================================================

        private void BuildBookCanvas()
        {
            GameObject canvasGo = new GameObject("VillageRelationsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 225;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _panelRoot = CreateUI("BookBackdrop", canvasGo.transform);
            StretchFull(_panelRoot.GetComponent<RectTransform>());
            _panelRoot.AddComponent<Image>().color = new Color(0.05f, 0.03f, 0.02f, 0.78f);

            // Outer carved walnut frame
            GameObject frame = CreateUI("BookWoodFrame", _panelRoot.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(1140f, 790f);
            frame.AddComponent<Image>().color = new Color32(78, 48, 24, 255);
            Outline fOut = frame.AddComponent<Outline>();
            fOut.effectColor = new Color32(218, 174, 78, 235);
            fOut.effectDistance = new Vector2(3f, -3f);

            // Title & Close button
            TextMeshProUGUI title = CreateTMP("Title", frame.transform, "KÖY DEFTERİ & İLİŞKİLER", 29f, FontStyles.Bold, new Color32(252, 224, 146, 255), TextAlignmentOptions.Left);
            title.rectTransform.anchorMin = new Vector2(0f, 1f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            title.rectTransform.pivot = new Vector2(0f, 1f);
            title.rectTransform.anchoredPosition = new Vector2(28f, -15f);
            title.rectTransform.sizeDelta = new Vector2(460f, 44f);
            title.characterSpacing = 2.5f;

            // Tabs
            _villagersTabImg = CreateTabButton(frame.transform, "KÖYLÜLER & GÜVEN", new Vector2(460f, -15f), () => SwitchTab(true));
            _festivalsTabImg = CreateTabButton(frame.transform, "KÖY FESTİVALLERİ", new Vector2(710f, -15f), () => SwitchTab(false));

            GameObject closeGo = CreateUI("CloseBtn", frame.transform);
            RectTransform cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-20f, -15f);
            cRt.sizeDelta = new Vector2(138f, 42f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = new Color32(158, 46, 36, 255);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(CloseViaManager);
            TextMeshProUGUI cTxt = CreateTMP("CloseTxt", closeGo.transform, "Kapat [N]", 18f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(cTxt.rectTransform);

            // Inner aged parchment sheet
            GameObject sheet = CreateUI("BookParchment", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 20f, 20f, 20f, 72f);
            sheet.AddComponent<Image>().color = new Color32(239, 226, 196, 255);

            BuildVillagersTab(sheet.transform);
            BuildFestivalsTab(sheet.transform);

            SwitchTab(true);
            _panelRoot.SetActive(false);
        }

        private Image CreateTabButton(Transform parent, string label, Vector2 anchoredTopLeft, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUI("Tab_" + label, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredTopLeft;
            rt.sizeDelta = new Vector2(236f, 44f);
            Image img = go.AddComponent<Image>();
            img.color = TabInactiveBg;
            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);
            TextMeshProUGUI txt = CreateTMP("TabText", go.transform, label, 17f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
            StretchFull(txt.rectTransform);
            return img;
        }

        private void BuildVillagersTab(Transform sheet)
        {
            _villagersContentRoot = CreateUI("VillagersTabContent", sheet);
            StretchFull(_villagersContentRoot.GetComponent<RectTransform>(), 22f, 20f, 22f, 18f);

            GridLayoutGroup grid = _villagersContentRoot.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(514f, 206f);
            grid.spacing = new Vector2(20f, 16f);
            grid.childAlignment = TextAnchor.UpperCenter;

            for (int i = 0; i < VillageRelationshipManager.Profiles.Length; i++)
            {
                VillagerProfileDef p = VillageRelationshipManager.Profiles[i];
                GameObject card = CreateUI($"Card_{p.Id}", _villagersContentRoot.transform);
                card.AddComponent<Image>().color = new Color32(248, 240, 218, 255);
                Outline co = card.AddComponent<Outline>();
                co.effectColor = new Color32(126, 88, 48, 210);
                co.effectDistance = new Vector2(2f, -2f);

                // Portrait badge
                GameObject port = CreateUI("Portrait", card.transform);
                RectTransform pRt = port.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(0f, 1f);
                pRt.anchorMax = new Vector2(0f, 1f);
                pRt.pivot = new Vector2(0f, 1f);
                pRt.anchoredPosition = new Vector2(14f, -14f);
                pRt.sizeDelta = new Vector2(68f, 68f);
                port.AddComponent<Image>().color = p.PortraitBg;
                Outline po = port.AddComponent<Outline>();
                po.effectColor = p.AccentColor;
                po.effectDistance = new Vector2(2.5f, -2.5f);
                TextMeshProUGUI initTxt = CreateTMP("Initials", port.transform, p.Initials, 26f, FontStyles.Bold, p.AccentColor, TextAlignmentOptions.Center);
                StretchFull(initTxt.rectTransform);

                // Name & Role
                TextMeshProUGUI nameTxt = CreateTMP("Name", card.transform, p.DisplayName, 21f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Left);
                SetTopLeft(nameTxt.rectTransform, 94f, -12f, 250f, 28f);

                TextMeshProUGUI roleTxt = CreateTMP("Role", card.transform, p.RoleTitle, 15f, FontStyles.Italic, InkWarm, TextAlignmentOptions.Left);
                SetTopLeft(roleTxt.rectTransform, 94f, -38f, 220f, 22f);

                // Rank badge (top-right)
                TextMeshProUGUI rankTxt = CreateTMP("Rank", card.transform, "Sv.1 • Yabancı", 15f, FontStyles.Bold, new Color32(138, 62, 24, 255), TextAlignmentOptions.Right);
                SetTopRight(rankTxt.rectTransform, -14f, -14f, 170f, 24f);

                // Hearts row (below rank)
                TextMeshProUGUI heartsTxt = CreateTMP("Hearts", card.transform, "♥♡♡♡♡", 20f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Right);
                SetTopRight(heartsTxt.rectTransform, -14f, -38f, 170f, 28f);

                // Progress bar
                GameObject barBg = CreateUI("BarBg", card.transform);
                SetTopLeft(barBg.GetComponent<RectTransform>(), 94f, -66f, 404f, 18f);
                barBg.AddComponent<Image>().color = new Color32(184, 162, 130, 255);

                GameObject barFill = CreateUI("BarFill", barBg.transform);
                StretchFull(barFill.GetComponent<RectTransform>(), 2f, 2f, 2f, 2f);
                Image fillImg = barFill.AddComponent<Image>();
                fillImg.color = new Color32(218, 134, 42, 255);
                fillImg.type = Image.Type.Filled;
                fillImg.fillMethod = Image.FillMethod.Horizontal;

                TextMeshProUGUI barLbl = CreateTMP("BarLbl", barBg.transform, "0 / 40 Güven", 12f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
                StretchFull(barLbl.rectTransform);

                // Quote
                TextMeshProUGUI quoteTxt = CreateTMP("Quote", card.transform, p.Motto, 14f, FontStyles.Italic, InkWarm, TextAlignmentOptions.Left);
                SetTopLeft(quoteTxt.rectTransform, 14f, -94f, 486f, 38f);

                // Active Perk Highlight Strip
                GameObject perkBox = CreateUI("PerkBox", card.transform);
                SetTopLeft(perkBox.GetComponent<RectTransform>(), 14f, -138f, 486f, 54f);
                perkBox.AddComponent<Image>().color = new Color32(228, 212, 178, 255);

                TextMeshProUGUI perkTxt = CreateTMP("PerkText", perkBox.transform, "", 15f, FontStyles.Bold, new Color32(38, 92, 42, 255), TextAlignmentOptions.Left);
                SetTopLeft(perkTxt.rectTransform, 10f, -4f, 466f, 24f);

                TextMeshProUGUI giftTxt = CreateTMP("GiftText", perkBox.transform, p.NextGiftHint, 13f, FontStyles.Normal, InkWarm, TextAlignmentOptions.Left);
                SetTopLeft(giftTxt.rectTransform, 10f, -28f, 466f, 22f);

                _villagerCards[i] = new VillagerCardRefs
                {
                    Id = p.Id,
                    RankBadgeText = rankTxt,
                    HeartsText = heartsTxt,
                    ProgressFill = fillImg,
                    ProgressLabel = barLbl,
                    PerkText = perkTxt
                };
            }
        }

        private void BuildFestivalsTab(Transform sheet)
        {
            _festivalsContentRoot = CreateUI("FestivalsTabContent", sheet);
            StretchFull(_festivalsContentRoot.GetComponent<RectTransform>(), 24f, 22f, 24f, 20f);

            // Top live status banner
            GameObject banner = CreateUI("FestivalStatusBanner", _festivalsContentRoot.transform);
            RectTransform bRt = banner.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(0f, 54f);
            _festivalStatusBannerBg = banner.AddComponent<Image>();
            _festivalStatusBannerBg.color = new Color32(118, 84, 48, 255);

            _festivalStatusBannerText = CreateTMP("BannerTxt", banner.transform, "", 19f, FontStyles.Normal, new Color32(255, 248, 226, 255), TextAlignmentOptions.Center);
            StretchFull(_festivalStatusBannerText.rectTransform, 16f, 4f, 16f, 4f);

            // 2x2 Festival Calendar Grid
            GameObject gridGo = CreateUI("FestivalGrid", _festivalsContentRoot.transform);
            RectTransform gRt = gridGo.GetComponent<RectTransform>();
            gRt.anchorMin = Vector2.zero;
            gRt.anchorMax = Vector2.one;
            gRt.offsetMin = Vector2.zero;
            gRt.offsetMax = new Vector2(0f, -72f);

            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(512f, 272f);
            grid.spacing = new Vector2(22f, 20f);
            grid.childAlignment = TextAnchor.UpperCenter;

            for (int i = 0; i < VillageEventManager.Festivals.Length; i++)
            {
                VillageFestivalDef f = VillageEventManager.Festivals[i];
                GameObject card = CreateUI($"FestCard_{f.Kind}", gridGo.transform);
                Image cardImg = card.AddComponent<Image>();
                cardImg.color = new Color32(248, 240, 218, 255);
                _festivalCardOutlines[i] = cardImg;

                Outline co = card.AddComponent<Outline>();
                co.effectColor = f.BannerAccent;
                co.effectDistance = new Vector2(2.5f, -2.5f);

                // Colored ribbon header
                GameObject hdr = CreateUI("FestHdr", card.transform);
                RectTransform hRt = hdr.GetComponent<RectTransform>();
                hRt.anchorMin = new Vector2(0f, 1f);
                hRt.anchorMax = new Vector2(1f, 1f);
                hRt.pivot = new Vector2(0.5f, 1f);
                hRt.anchoredPosition = Vector2.zero;
                hRt.sizeDelta = new Vector2(0f, 48f);
                hdr.AddComponent<Image>().color = f.BannerAccent;

                TextMeshProUGUI fTitle = CreateTMP("FTitle", hdr.transform, f.Title.ToUpperInvariant(), 21f, FontStyles.Bold, new Color32(255, 248, 228, 255), TextAlignmentOptions.Center);
                StretchFull(fTitle.rectTransform);

                TextMeshProUGUI fSched = CreateTMP("FSched", card.transform, f.ScheduleHint, 16f, FontStyles.Bold, new Color32(138, 66, 26, 255), TextAlignmentOptions.Left);
                SetTopLeft(fSched.rectTransform, 18f, -62f, 476f, 26f);

                TextMeshProUGUI fDesc = CreateTMP("FDesc", card.transform, f.Description, 17f, FontStyles.Normal, InkEspresso, TextAlignmentOptions.TopLeft);
                SetTopLeft(fDesc.rectTransform, 18f, -96f, 476f, 114f);

                TextMeshProUGUI fQuote = CreateTMP("FQuote", card.transform, f.MuhtarAnnouncement, 14f, FontStyles.Italic, InkWarm, TextAlignmentOptions.TopLeft);
                SetTopLeft(fQuote.rectTransform, 18f, -214f, 476f, 48f);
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
