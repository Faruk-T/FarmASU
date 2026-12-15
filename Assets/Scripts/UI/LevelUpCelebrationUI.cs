using System.Collections.Generic;
using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Carved medieval wood & aged parchment Level-Up Celebration Screen ("SEVİYE X OLDUN! — LEVEL X"):
    /// - Mitered rustic wood outer frame with 4 stepped-out L-brackets, diagonal seams & brass rivets
    /// - Dark walnut wood header banner with golden 5-point stars, "SEVİYE X OLDUN!" & bold "LEVEL X" headline
    /// - Aged parchment body with two framed sculpted reward pills:
    ///     * Left: Golden amber pill with embossed 3D gold coin icon ("+150g / ALTIN ÖDÜLÜ")
    ///     * Right: Lush green pill with isometric 3D tilled soil plot icon ("+3 PARSEL / TARLA (9 → 12)")
    /// - Ornate scroll-flourish divider header ("YENİ AÇILANLAR & ARTILAR")
    /// - Recessed dark-wood framed parchment unlocks panel with decorative knotwork bullets
    /// - Pointed-ear carved green primary CTA button ("HARİKA! DEVAM ET")
    /// </summary>
    public class LevelUpCelebrationUI : MonoBehaviour, IModalUI
    {
        public static LevelUpCelebrationUI Instance { get; private set; }

        private static readonly Color32 InkEspresso = new Color32(46, 22, 8, 255);
        private static readonly Color32 InkGreenDark = new Color32(30, 52, 18, 255);
        private static readonly Color32 HeaderGold = new Color32(252, 226, 158, 255);

        private readonly Queue<FarmLevelRewardInfo> _pendingQueue = new Queue<FarmLevelRewardInfo>();

        private GameObject _modalRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _cardRect;
        private TextMeshProUGUI _levelSubtitleText;
        private TextMeshProUGUI _levelNumberText;
        private TextMeshProUGUI _goldAmountText;
        private TextMeshProUGUI _soilAmountText;
        private TextMeshProUGUI _soilRangeText;
        private RectTransform _unlocksListContainer;
        private Button _continueButton;
        private TMP_FontAsset _sharedFont;

        private bool _isOpen;
        private float _animElapsed;

        public string WindowId => "LevelUpCelebrationUI";
        public bool IsOpen => _isOpen;

        // Cached SDF bold materials
        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials = new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached procedural sprites
        private static Sprite s_woodFrameSprite;
        private static Sprite s_darkHeaderSprite;
        private static Sprite s_parchmentSprite;
        private static Sprite s_goldStarSprite;
        private static Sprite s_goldPillSprite;
        private static Sprite s_greenPillSprite;
        private static Sprite s_goldCoinSprite;
        private static Sprite s_soilPlotSprite;
        private static Sprite s_flourishLeftSprite;
        private static Sprite s_flourishRightSprite;
        private static Sprite s_unlocksBoxSprite;
        private static Sprite s_knotBulletSprite;
        private static Sprite s_continueBtnSprite;

        public static LevelUpCelebrationUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            LevelUpCelebrationUI existing = FindAnyObjectByType<LevelUpCelebrationUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = null;
            if (ClockAndGoldHUD.Instance != null)
            {
                hostCanvas = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
            }
            if (hostCanvas == null)
            {
                hostCanvas = FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude);
            }
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("LevelUpCelebrationUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            go.transform.SetAsLastSibling();
            Instance = go.AddComponent<LevelUpCelebrationUI>();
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
            BuildUI();
            if (_modalRoot != null) _modalRoot.SetActive(false);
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
            if (!_isOpen) return;

            _animElapsed += Time.unscaledDeltaTime;

            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = Mathf.Clamp01(_animElapsed / 0.22f);
            }

            if (_cardRect != null)
            {
                float t = Mathf.Clamp01(_animElapsed / 0.34f);
                float inv = t - 1f;
                float scale = 1f + inv * inv * (2.6f * inv + 1.6f);
                scale = Mathf.Lerp(0.84f, 1.0f, Mathf.Clamp(scale, 0f, 1.08f));
                _cardRect.localScale = Vector3.one * scale;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && _animElapsed > 0.35f &&
                (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
            {
                DismissCurrent();
            }
        }

        public void EnqueueLevelUp(FarmLevelRewardInfo info)
        {
            _pendingQueue.Enqueue(info);
            if (!_isOpen)
            {
                ShowNextInQueue();
            }
        }

        private void ShowNextInQueue()
        {
            if (_pendingQueue.Count == 0) return;

            FarmLevelRewardInfo info = _pendingQueue.Dequeue();
            PopulateCard(info);

            FarmAudioAndVfxFeedback.PlayLevelUpCelebration();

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
            _isOpen = true;
            _animElapsed = 0f;
            transform.SetAsLastSibling();
            if (_modalRoot != null)
            {
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);
            }
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
            if (_cardRect != null) _cardRect.localScale = Vector3.one * 0.84f;
        }

        public void Close()
        {
            _isOpen = false;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void DismissCurrent()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }

            // Only advance to queued level-ups on deliberate user dismiss (never inside UIManager.CloseAllModals!)
            if (_pendingQueue.Count > 0)
            {
                ShowNextInQueue();
            }
        }

        private void PopulateCard(FarmLevelRewardInfo info)
        {
            if (_levelSubtitleText != null)
            {
                _levelSubtitleText.text = $"SEVİYE {info.NewLevel} OLDUN!";
            }

            if (_levelNumberText != null)
            {
                _levelNumberText.text = $"LEVEL {info.NewLevel}";
            }

            if (_goldAmountText != null)
            {
                _goldAmountText.text = $"+{info.GoldBonus}g";
            }

            if (_soilAmountText != null)
            {
                int gained = Mathf.Max(0, info.NewSoilLimit - info.PreviousSoilLimit);
                _soilAmountText.text = $"+{gained} PARSEL";
            }

            if (_soilRangeText != null)
            {
                _soilRangeText.text = $"TARLA ({info.PreviousSoilLimit} → {info.NewSoilLimit})";
            }

            RebuildUnlocksList(info.Unlocks);
        }

        private void RebuildUnlocksList(string[] unlocks)
        {
            if (_unlocksListContainer == null) return;

            for (int i = _unlocksListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_unlocksListContainer.GetChild(i).gameObject);
            }

            if (unlocks == null) return;

            for (int i = 0; i < unlocks.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(unlocks[i])) continue;

                GameObject row = new GameObject($"UnlockRow_{i}", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                row.transform.SetParent(_unlocksListContainer, false);

                HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 12f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                // Decorative filigree square knotwork bullet icon
                GameObject iconGo = new GameObject("KnotBullet", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                iconGo.transform.SetParent(row.transform, false);
                LayoutElement iconLe = iconGo.GetComponent<LayoutElement>();
                iconLe.preferredWidth = 19f;
                iconLe.preferredHeight = 19f;
                iconLe.minWidth = 19f;
                iconLe.minHeight = 19f;
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = s_knotBulletSprite;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                // Unlock description text (larger & noticeably bolder weight)
                Color32 deepInk = new Color32(34, 15, 4, 255);
                TextMeshProUGUI txt = CreateText(
                    row.transform,
                    "UnlockLabel",
                    _sharedFont,
                    17.5f,
                    FontStyles.Bold,
                    deepInk,
                    TextAlignmentOptions.MidlineLeft,
                    0.32f);
                txt.text = unlocks[i];
                txt.lineSpacing = 3f;
                txt.outlineWidth = 0.06f;
                txt.outlineColor = deepInk;
                txt.textWrappingMode = TextWrappingModes.Normal;
                LayoutElement txtLe = txt.gameObject.AddComponent<LayoutElement>();
                txtLe.flexibleWidth = 1f;
                Vector2 pref = txt.GetPreferredValues(unlocks[i], 494f, 0f);
                float rowH = Mathf.Max(26f, pref.y + 4f);
                txtLe.preferredHeight = rowH;

                LayoutElement rowLe = row.AddComponent<LayoutElement>();
                rowLe.preferredHeight = rowH;
                rowLe.minHeight = rowH;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_unlocksListContainer);
        }

        private void BuildUI()
        {
            EnsureSpritesBuilt();
            _sharedFont = ResolveFont();

            RectTransform rootRt = GetComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // Fullscreen dark warm backdrop
            _modalRoot = new GameObject("LevelUpModalRoot", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _modalRoot.transform.SetParent(transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color32(14, 11, 8, 212);
            _canvasGroup = _modalRoot.GetComponent<CanvasGroup>();

            // Main Carved Wood & Parchment Card (matches reference ~1.29:1 aspect ratio)
            GameObject cardGo = new GameObject("CelebrationCard", typeof(RectTransform));
            cardGo.transform.SetParent(_modalRoot.transform, false);
            _cardRect = cardGo.GetComponent<RectTransform>();
            _cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRect.pivot = new Vector2(0.5f, 0.5f);
            _cardRect.sizeDelta = new Vector2(676f, 646f);

            // Soft outer drop shadow
            GameObject shadowGo = new GameObject("CardDropShadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(cardGo.transform, false);
            RectTransform shadowRt = shadowGo.GetComponent<RectTransform>();
            shadowRt.anchorMin = Vector2.zero;
            shadowRt.anchorMax = Vector2.one;
            shadowRt.offsetMin = new Vector2(10f, -12f);
            shadowRt.offsetMax = new Vector2(10f, -6f);
            Image shadowImg = shadowGo.GetComponent<Image>();
            shadowImg.color = new Color32(6, 4, 2, 165);
            shadowImg.raycastTarget = false;

            // Interior clipped inside the carved wooden frame
            GameObject interiorGo = new GameObject("InteriorContent", typeof(RectTransform));
            interiorGo.transform.SetParent(cardGo.transform, false);
            Stretch(interiorGo.GetComponent<RectTransform>(), 24f, 24f, 24f, 24f);

            // Aged Parchment Body
            GameObject parchmentGo = new GameObject("ParchmentBody", typeof(RectTransform), typeof(Image));
            parchmentGo.transform.SetParent(interiorGo.transform, false);
            Stretch(parchmentGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 108f);
            Image parchImg = parchmentGo.GetComponent<Image>();
            parchImg.sprite = s_parchmentSprite;
            parchImg.type = Image.Type.Simple;
            parchImg.raycastTarget = false;

            // Dark Walnut Wood Header Banner
            GameObject bannerGo = new GameObject("TopWoodHeader", typeof(RectTransform), typeof(Image));
            bannerGo.transform.SetParent(interiorGo.transform, false);
            RectTransform bRt = bannerGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(0f, 112f);
            Image bannerImg = bannerGo.GetComponent<Image>();
            bannerImg.sprite = s_darkHeaderSprite;
            bannerImg.type = Image.Type.Simple;
            bannerImg.raycastTarget = false;

            // Header Row 1: [5-point Star] SEVİYE X OLDUN! [5-point Star]
            GameObject subRowGo = new GameObject("SubtitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            subRowGo.transform.SetParent(bannerGo.transform, false);
            RectTransform subRowRt = subRowGo.GetComponent<RectTransform>();
            subRowRt.anchorMin = new Vector2(0f, 1f);
            subRowRt.anchorMax = new Vector2(1f, 1f);
            subRowRt.pivot = new Vector2(0.5f, 1f);
            subRowRt.anchoredPosition = new Vector2(0f, -12f);
            subRowRt.sizeDelta = new Vector2(0f, 28f);
            HorizontalLayoutGroup subHlg = subRowGo.GetComponent<HorizontalLayoutGroup>();
            subHlg.spacing = 10f;
            subHlg.childAlignment = TextAnchor.MiddleCenter;
            subHlg.childControlWidth = true;
            subHlg.childControlHeight = true;
            subHlg.childForceExpandWidth = false;
            subHlg.childForceExpandHeight = false;

            CreateStarIcon(subRowGo.transform, "LeftStar", 18f);

            _levelSubtitleText = CreateText(
                subRowGo.transform,
                "Subtitle",
                _sharedFont,
                20f,
                FontStyles.Bold,
                new Color32(252, 232, 180, 255),
                TextAlignmentOptions.Center,
                0.15f);
            _levelSubtitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _levelSubtitleText.outlineWidth = 0.18f;
            _levelSubtitleText.outlineColor = new Color32(28, 12, 4, 255);

            CreateStarIcon(subRowGo.transform, "RightStar", 18f);

            // Header Row 2: Big "LEVEL X" Headline
            _levelNumberText = CreateText(
                bannerGo.transform,
                "LevelHeadline",
                _sharedFont,
                48f,
                FontStyles.Bold,
                HeaderGold,
                TextAlignmentOptions.Center,
                0.22f);
            _levelNumberText.outlineWidth = 0.22f;
            _levelNumberText.outlineColor = new Color32(24, 10, 4, 255);
            RectTransform lvRt = _levelNumberText.rectTransform;
            lvRt.anchorMin = new Vector2(0f, 0f);
            lvRt.anchorMax = new Vector2(1f, 0f);
            lvRt.pivot = new Vector2(0.5f, 0f);
            lvRt.anchoredPosition = new Vector2(0f, 16f);
            lvRt.sizeDelta = new Vector2(-24f, 56f);

            // -----------------------------------------------------------------
            // TWO SCULPTED REWARD PILLS SIDE BY SIDE
            // -----------------------------------------------------------------
            GameObject goldPill = CreateRewardPill(parchmentGo.transform, "GoldRewardPill", new Vector2(-144f, -18f), new Vector2(274f, 78f), s_goldPillSprite);
            CreatePillIcon(goldPill.transform, "GoldCoinIcon", s_goldCoinSprite, new Vector2(18f, 0f), new Vector2(46f, 46f));

            _goldAmountText = CreateText(goldPill.transform, "GoldAmount", _sharedFont, 24f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center, 0.20f);
            RectTransform gaRt = _goldAmountText.rectTransform;
            gaRt.anchorMin = new Vector2(0f, 0.5f);
            gaRt.anchorMax = new Vector2(1f, 1f);
            gaRt.offsetMin = new Vector2(68f, -4f);
            gaRt.offsetMax = new Vector2(-14f, -8f);

            TextMeshProUGUI goldSub = CreateText(goldPill.transform, "GoldSubtitle", _sharedFont, 15.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center, 0.19f);
            goldSub.text = "ALTIN ÖDÜLÜ";
            RectTransform gsRt = goldSub.rectTransform;
            gsRt.anchorMin = new Vector2(0f, 0f);
            gsRt.anchorMax = new Vector2(1f, 0.5f);
            gsRt.offsetMin = new Vector2(68f, 10f);
            gsRt.offsetMax = new Vector2(-14f, 2f);

            GameObject soilPill = CreateRewardPill(parchmentGo.transform, "SoilRewardPill", new Vector2(144f, -18f), new Vector2(274f, 78f), s_greenPillSprite);
            CreatePillIcon(soilPill.transform, "SoilPlotIcon", s_soilPlotSprite, new Vector2(14f, 0f), new Vector2(62f, 48f));

            _soilAmountText = CreateText(soilPill.transform, "SoilAmount", _sharedFont, 22f, FontStyles.Bold, InkGreenDark, TextAlignmentOptions.Center, 0.20f);
            RectTransform saRt = _soilAmountText.rectTransform;
            saRt.anchorMin = new Vector2(0f, 0.5f);
            saRt.anchorMax = new Vector2(1f, 1f);
            saRt.offsetMin = new Vector2(76f, -4f);
            saRt.offsetMax = new Vector2(-12f, -8f);

            _soilRangeText = CreateText(soilPill.transform, "SoilSubtitle", _sharedFont, 15.5f, FontStyles.Bold, InkGreenDark, TextAlignmentOptions.Center, 0.19f);
            RectTransform srRt = _soilRangeText.rectTransform;
            srRt.anchorMin = new Vector2(0f, 0f);
            srRt.anchorMax = new Vector2(1f, 0.5f);
            srRt.offsetMin = new Vector2(76f, 10f);
            srRt.offsetMax = new Vector2(-12f, 2f);

            // -----------------------------------------------------------------
            // ORNATE SECTION HEADER ("~~~ YENİ AÇILANLAR & ARTILAR ~~~")
            // -----------------------------------------------------------------
            GameObject secRow = new GameObject("UnlocksSectionHeader", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            secRow.transform.SetParent(parchmentGo.transform, false);
            RectTransform secRt = secRow.GetComponent<RectTransform>();
            secRt.anchorMin = new Vector2(0.5f, 1f);
            secRt.anchorMax = new Vector2(0.5f, 1f);
            secRt.pivot = new Vector2(0.5f, 1f);
            secRt.anchoredPosition = new Vector2(0f, -108f);
            secRt.sizeDelta = new Vector2(560f, 26f);

            HorizontalLayoutGroup secHlg = secRow.GetComponent<HorizontalLayoutGroup>();
            secHlg.spacing = 10f;
            secHlg.childAlignment = TextAnchor.MiddleCenter;
            secHlg.childControlWidth = true;
            secHlg.childControlHeight = true;
            secHlg.childForceExpandWidth = false;
            secHlg.childForceExpandHeight = false;

            CreateFlourishOrnament(secRow.transform, "LeftFlourish", s_flourishLeftSprite);

            TextMeshProUGUI secLbl = CreateText(secRow.transform, "SectionTitle", _sharedFont, 18.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center, 0.22f);
            secLbl.text = "YENİ AÇILANLAR & ARTILAR";
            secLbl.textWrappingMode = TextWrappingModes.NoWrap;

            CreateFlourishOrnament(secRow.transform, "RightFlourish", s_flourishRightSprite);

            // -----------------------------------------------------------------
            // RECESSED WOOD-FRAMED PARCHMENT UNLOCKS BOX
            // -----------------------------------------------------------------
            GameObject listBox = new GameObject("UnlocksListBox", typeof(RectTransform), typeof(Image));
            listBox.transform.SetParent(parchmentGo.transform, false);
            RectTransform lbRt = listBox.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0.5f, 1f);
            lbRt.anchorMax = new Vector2(0.5f, 1f);
            lbRt.pivot = new Vector2(0.5f, 1f);
            lbRt.anchoredPosition = new Vector2(0f, -142f);
            lbRt.sizeDelta = new Vector2(580f, 262f);
            Image lbImg = listBox.GetComponent<Image>();
            lbImg.sprite = s_unlocksBoxSprite;
            lbImg.type = Image.Type.Simple;
            lbImg.raycastTarget = false;

            GameObject listContentGo = new GameObject("UnlocksListRows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(RectMask2D));
            listContentGo.transform.SetParent(listBox.transform, false);
            _unlocksListContainer = listContentGo.GetComponent<RectTransform>();
            Stretch(_unlocksListContainer, 28f, 22f, 26f, 24f);
            VerticalLayoutGroup listVlg = listContentGo.GetComponent<VerticalLayoutGroup>();
            listVlg.spacing = 10f;
            listVlg.childAlignment = TextAnchor.UpperLeft;
            listVlg.childControlWidth = true;
            listVlg.childControlHeight = true;
            listVlg.childForceExpandWidth = true;
            listVlg.childForceExpandHeight = false;

            // -----------------------------------------------------------------
            // PRIMARY CARVED GREEN CONTINUE BUTTON ("HARİKA! DEVAM ET")
            // -----------------------------------------------------------------
            GameObject btnGo = new GameObject("ContinueBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parchmentGo.transform, false);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0f);
            btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.pivot = new Vector2(0.5f, 0f);
            btnRt.anchoredPosition = new Vector2(0f, 16f);
            btnRt.sizeDelta = new Vector2(314f, 56f);
            Image btnBg = btnGo.GetComponent<Image>();
            btnBg.sprite = s_continueBtnSprite;
            btnBg.type = Image.Type.Simple;
            btnBg.color = Color.white;

            _continueButton = btnGo.GetComponent<Button>();
            _continueButton.targetGraphic = btnBg;
            ColorBlock cb = _continueButton.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.04f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            _continueButton.colors = cb;
            _continueButton.onClick.AddListener(DismissCurrent);

            TextMeshProUGUI btnLbl = CreateText(
                btnGo.transform,
                "Label",
                _sharedFont,
                21f,
                FontStyles.Bold,
                new Color32(252, 240, 206, 255),
                TextAlignmentOptions.Center,
                0.18f);
            btnLbl.text = "HARİKA! DEVAM ET";
            btnLbl.outlineWidth = 0.22f;
            btnLbl.outlineColor = new Color32(20, 42, 14, 255);
            Stretch(btnLbl.rectTransform, 18f, 6f, 18f, 6f);

            // Outer Carved Mitered Wood Frame Overlay (drawn on top with 4 stepped corner brackets & brass rivets)
            GameObject frameGo = new GameObject("CarvedWoodFrameOverlay", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(cardGo.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = s_woodFrameSprite;
            frameImg.type = Image.Type.Simple;
            frameImg.raycastTarget = false;
        }

        private static GameObject CreateRewardPill(Transform parent, string name, Vector2 pos, Vector2 size, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
            return go;
        }

        private static void CreatePillIcon(Transform parent, string name, Sprite sprite, Vector2 offset, Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static void CreateStarIcon(Transform parent, string name, float size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = size;
            le.preferredHeight = size;
            le.minWidth = size;
            le.minHeight = size;
            Image img = go.GetComponent<Image>();
            img.sprite = s_goldStarSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private static void CreateFlourishOrnament(Transform parent, string name, Sprite sprite)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 128f;
            le.preferredHeight = 16f;
            le.flexibleWidth = 1f;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.raycastTarget = false;
        }

        private static TextMeshProUGUI CreateText(
            Transform parent,
            string name,
            TMP_FontAsset font,
            float size,
            FontStyles style,
            Color color,
            TextAlignmentOptions align,
            float faceDilate = 0f)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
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
            mat.name = $"{font.name}_LevelUpBold_{bucket}";
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
            }
            s_boldMaterials[key] = mat;
            return mat;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        private static TMP_FontAsset ResolveFont()
        {
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return existing != null ? existing.font : TMP_Settings.defaultFontAsset;
        }

        // =========================================================================
        // PROCEDURAL ART SPRITES (Faithful to Level-Up Celebration Reference)
        // =========================================================================

        private static void EnsureSpritesBuilt()
        {
            if (s_woodFrameSprite != null) return;

            s_woodFrameSprite = CreateMiteredWoodFrameSprite(676, 646, 24, 5);
            s_darkHeaderSprite = CreateDarkWoodHeaderSprite(640, 120);
            s_parchmentSprite = CreateAgedParchmentSprite(640, 490);
            s_goldStarSprite = CreateFivePointStarSprite(48, 48);
            s_goldPillSprite = CreateFramedPillSprite(320, 92,
                new Color(0.96f, 0.77f, 0.35f, 1f),
                new Color(0.84f, 0.52f, 0.14f, 1f),
                new Color(1.00f, 0.89f, 0.56f, 1f));
            s_greenPillSprite = CreateFramedPillSprite(320, 92,
                new Color(0.69f, 0.82f, 0.52f, 1f),
                new Color(0.45f, 0.62f, 0.32f, 1f),
                new Color(0.84f, 0.93f, 0.70f, 1f));
            s_goldCoinSprite = CreateGoldCoinSprite(64, 64);
            s_soilPlotSprite = CreateIsometricSoilPlotSprite(80, 64);
            s_flourishLeftSprite = CreateScrollFlourishSprite(160, 24, flipHorizontal: false);
            s_flourishRightSprite = CreateScrollFlourishSprite(160, 24, flipHorizontal: true);
            s_unlocksBoxSprite = CreateFramedScrollBoxSprite(580, 262);
            s_knotBulletSprite = CreateKnotBulletSprite(32, 32);
            s_continueBtnSprite = CreatePointedGreenButtonSprite(360, 68);
        }

        private static Sprite CreateMiteredWoodFrameSprite(int w, int h, int rail, int protrude)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            Color32 darkOutline = new Color32(30, 15, 7, 255);
            Color32 woodBase = new Color32(118, 70, 38, 255);
            Color32 woodLight = new Color32(170, 116, 70, 255);
            Color32 woodDark = new Color32(62, 32, 15, 255);
            Color32 bracketBase = new Color32(130, 80, 44, 255);
            Color32 bracketLight = new Color32(184, 128, 78, 255);

            int innerEdge = protrude + rail;
            int armH = innerEdge + 46;
            int armV = innerEdge + 42;

            float rivetX = protrude + rail * 0.44f;
            float rivetY = innerEdge + 18f;
            Vector2[] rivets =
            {
                new Vector2(rivetX, rivetY),
                new Vector2(w - 1 - rivetX, rivetY),
                new Vector2(rivetX, h - 1 - rivetY),
                new Vector2(w - 1 - rivetX, h - 1 - rivetY)
            };

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int dxL = x;
                    int dxR = w - 1 - x;
                    int dyB = y;
                    int dyT = h - 1 - y;
                    int minX = Mathf.Min(dxL, dxR);
                    int minY = Mathf.Min(dyB, dyT);

                    if (minX + minY < 5)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool inCornerHoriz = minY < innerEdge && minX < armH;
                    bool inCornerVert = minX < innerEdge && minY < armV;
                    bool inCorner = inCornerHoriz || inCornerVert;

                    bool inMainRail =
                        (minX >= protrude && minX < innerEdge && minY >= protrude) ||
                        (minY >= protrude && minY < innerEdge && minX >= protrude);

                    if (!inCorner && !inMainRail)
                    {
                        if (minX >= innerEdge && minY >= innerEdge)
                        {
                            int sDist = Mathf.Min(minX - innerEdge, minY - innerEdge);
                            if (sDist < 10)
                            {
                                byte a = (byte)Mathf.RoundToInt((1f - sDist / 10f) * 95f);
                                px[y * w + x] = new Color32(24, 11, 4, a);
                                continue;
                            }
                        }
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool onContour;
                    if (inCorner)
                    {
                        bool outerE = minX < 3 || minY < 3 || (minX + minY < 8);
                        bool innerE = (minX >= innerEdge - 3 && minY >= innerEdge - 3)
                            || (inCornerHoriz && minY >= innerEdge - 3 && minX >= innerEdge - 3)
                            || (inCornerVert && minX >= innerEdge - 3 && minY >= innerEdge - 3);
                        bool armSeam = (inCornerHoriz && minX >= armH - 3 && minY < innerEdge)
                            || (inCornerVert && minY >= armV - 3 && minX < innerEdge);
                        bool miter = minX < innerEdge && minY < innerEdge && Mathf.Abs(minX - minY) <= 1;
                        onContour = outerE || innerE || armSeam || miter;
                    }
                    else
                    {
                        bool outerRailE = (minX < innerEdge && minX < protrude + 3) || (minY < innerEdge && minY < protrude + 3);
                        bool openSideE = (minX >= innerEdge - 3 && minX < innerEdge && minY >= innerEdge)
                            || (minY >= innerEdge - 3 && minY < innerEdge && minX >= innerEdge);
                        onContour = outerRailE || openSideE;
                    }

                    if (onContour)
                    {
                        px[y * w + x] = darkOutline;
                        continue;
                    }

                    bool horizontal = minY < minX;
                    float gCoord = horizontal
                        ? (y * 0.42f + Mathf.Sin(x * 0.03f) * 2.3f)
                        : (x * 0.42f + Mathf.Sin(y * 0.03f) * 2.3f);
                    float grain = Mathf.Sin(gCoord) * 9.5f + Mathf.Sin(gCoord * 2.3f) * 4f;

                    Color32 baseC = inCorner ? bracketBase : woodBase;
                    Color32 lightC = inCorner ? bracketLight : woodLight;

                    float span = inCorner ? innerEdge : rail;
                    float off = inCorner ? 0f : protrude;
                    float bevel;
                    if (horizontal)
                    {
                        float p = (dyT < dyB) ? Mathf.Clamp01((dyT - off) / span) : Mathf.Clamp01((dyB - off) / span);
                        bevel = (dyT < dyB)
                            ? (p < 0.28f ? 0.56f : (p > 0.72f ? -0.45f : 0f))
                            : (p < 0.28f ? -0.45f : (p > 0.72f ? 0.45f : 0f));
                    }
                    else
                    {
                        float p = (dxL < dxR) ? Mathf.Clamp01((dxL - off) / span) : Mathf.Clamp01((dxR - off) / span);
                        bevel = (dxL < dxR)
                            ? (p < 0.28f ? 0.48f : (p > 0.72f ? -0.40f : 0f))
                            : (p < 0.28f ? -0.45f : (p > 0.72f ? 0.36f : 0f));
                    }

                    Color col = baseC;
                    if (bevel > 0f) col = Color.Lerp(col, lightC, bevel);
                    else if (bevel < 0f) col = Color.Lerp(col, woodDark, -bevel);

                    if (!inCorner)
                    {
                        int nH = minX - armH;
                        int nV = minY - armV;
                        if ((minY < innerEdge && nH >= 0 && nH < 7) || (minX < innerEdge && nV >= 0 && nV < 7))
                        {
                            col = Color.Lerp(col, woodDark, 0.36f);
                        }
                    }

                    float gD = grain / 255f;
                    col.r = Mathf.Clamp01(col.r + gD);
                    col.g = Mathf.Clamp01(col.g + gD * 0.75f);
                    col.b = Mathf.Clamp01(col.b + gD * 0.5f);
                    col.a = 1f;
                    px[y * w + x] = col;
                }
            }

            for (int r = 0; r < rivets.Length; r++)
            {
                DrawBrassRivet(px, w, h, rivets[r].x, rivets[r].y, 4.4f);
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DrawBrassRivet(Color32[] px, int w, int h, float cx, float cy, float radius)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - radius - 2));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + radius + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - radius - 2));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + radius + 2));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d <= radius + 1.1f)
                    {
                        if (d > radius - 0.6f)
                        {
                            px[y * w + x] = new Color32(32, 15, 7, 255);
                        }
                        else
                        {
                            float spec = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-1.2f, 1.2f)) / (radius * 1.4f));
                            px[y * w + x] = Color.Lerp(new Color(0.50f, 0.34f, 0.18f, 1f), new Color(0.92f, 0.80f, 0.58f, 1f), spec);
                        }
                    }
                }
            }
        }

        private static Sprite CreateDarkWoodHeaderSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    if (y < 3) { px[y * w + x] = new Color32(28, 13, 5, 255); continue; }
                    if (y < 7) { px[y * w + x] = new Color32(88, 50, 26, 255); continue; }
                    if (y < 11) { px[y * w + x] = new Color32(132, 82, 44, 255); continue; }
                    if (y < 14) { px[y * w + x] = new Color32(34, 16, 7, 255); continue; }

                    float g = Mathf.Sin(y * 0.52f + Mathf.Sin(x * 0.02f) * 2.8f) * 0.03f
                            + Mathf.Sin(y * 1.4f + x * 0.008f) * 0.014f;
                    float shade = Mathf.Lerp(0.84f, 1.08f, ny);
                    if (y > h - 8) shade *= 0.68f;

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(0.28f * shade + g),
                        Mathf.Clamp01(0.16f * shade + g * 0.7f),
                        Mathf.Clamp01(0.09f * shade + g * 0.5f),
                        1f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateAgedParchmentSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            Color centerCol = new Color(0.95f, 0.85f, 0.65f, 1f);
            Color edgeCol = new Color(0.77f, 0.58f, 0.34f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float edgeY = Mathf.Min(ny, 1f - ny) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float edgeX = Mathf.Min(nx, 1f - nx) * 2f;
                    float vig = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(edgeX, edgeY) / 0.24f));

                    float mottle = (Mathf.Sin(x * 0.035f + y * 0.025f) * Mathf.Cos(y * 0.045f - x * 0.018f)) * 0.016f;
                    Color c = Color.Lerp(edgeCol, centerCol, vig);

                    if (y > h - 18)
                    {
                        float t = (float)(y - (h - 18)) / 18f;
                        c = Color.Lerp(c, new Color(0.42f, 0.25f, 0.12f, 1f), t * 0.38f);
                    }

                    c.r = Mathf.Clamp01(c.r + mottle);
                    c.g = Mathf.Clamp01(c.g + mottle * 0.85f);
                    c.b = Mathf.Clamp01(c.b + mottle * 0.6f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateFivePointStarSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float outerR = w * 0.44f;
            float innerR = outerR * 0.42f;

            Vector2[] poly = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float ang = (90f + i * 36f) * Mathf.Deg2Rad;
                float r = (i % 2 == 0) ? outerR : innerR;
                poly[i] = new Vector2(cx + Mathf.Cos(ang) * r, cy + Mathf.Sin(ang) * r);
            }

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool inside = PointInPolygon(x, y, poly);
                    float edgeDist = MinDistToPolygonEdges(x, y, poly);
                    if (!inside)
                    {
                        px[y * w + x] = edgeDist < 1.8f ? new Color32(52, 24, 8, 220) : new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float ny = Mathf.Clamp01((y - (cy - outerR)) / (2f * outerR));
                    Color c = Color.Lerp(new Color(0.88f, 0.54f, 0.12f, 1f), new Color(1.00f, 0.88f, 0.46f, 1f), ny);
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateFramedPillSprite(int w, int h, Color fillTop, Color fillBottom, Color innerHighlight)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            float cx = w * 0.5f;
            float cy = h * 0.5f + 2f;
            float halfW = w * 0.5f - 5f;
            float halfH = h * 0.5f - 6f;

            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Clamp01((float)y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, 13f);
                    if (sd > 0f)
                    {
                        float shadowSd = SignedDistRoundedBox(x - cx, y - (cy - 4f), halfW, halfH, 13f);
                        if (shadowSd < 4f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - (shadowSd + 1f) / 5f) * 100f);
                            px[y * w + x] = new Color32(28, 13, 5, a);
                        }
                        else
                        {
                            px[y * w + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    if (sd > -2.8f)
                    {
                        px[y * w + x] = new Color32(34, 17, 7, 255); // Crisp dark outline
                    }
                    else if (sd > -7.8f)
                    {
                        // Carved dark-wood bevel border around the pill
                        bool lit = y > cy;
                        px[y * w + x] = lit ? new Color32(142, 94, 54, 255) : new Color32(72, 40, 20, 255);
                    }
                    else if (sd > -10.2f)
                    {
                        px[y * w + x] = new Color32(38, 19, 8, 255); // Recessed inner seam
                    }
                    else if (sd > -12.6f && y > cy)
                    {
                        px[y * w + x] = innerHighlight;
                    }
                    else
                    {
                        Color c = Color.Lerp(fillBottom, fillTop, ny);
                        px[y * w + x] = c;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateGoldCoinSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f + 1f;
            float r = w * 0.41f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d > r + 1.8f)
                    {
                        float sdShadow = Mathf.Sqrt(dx * dx + (dy + 3f) * (dy + 3f)) - r;
                        if (sdShadow < 3f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - sdShadow / 3f) * 95f);
                            px[y * w + x] = new Color32(58, 30, 6, a);
                        }
                        else px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (d > r - 1.2f)
                    {
                        px[y * w + x] = new Color32(96, 52, 10, 255);
                    }
                    else if (d > r - 5.2f)
                    {
                        float t = Mathf.Clamp01(0.5f + (dy - dx * 0.4f) / (2f * r));
                        px[y * w + x] = Color.Lerp(new Color(0.84f, 0.52f, 0.08f, 1f), new Color(1.00f, 0.93f, 0.58f, 1f), t);
                    }
                    else if (d > r - 7.0f)
                    {
                        px[y * w + x] = new Color32(154, 96, 18, 255);
                    }
                    else
                    {
                        float gleam = Mathf.Clamp01(1f - Mathf.Abs((dx + dy) * 0.5f - r * 0.16f) / (r * 0.42f));
                        float grad = Mathf.Clamp01((dy + r) / (2f * r));
                        Color baseGold = Color.Lerp(new Color(0.92f, 0.64f, 0.14f, 1f), new Color(1.00f, 0.87f, 0.36f, 1f), grad);
                        px[y * w + x] = Color.Lerp(baseGold, new Color(1.00f, 0.97f, 0.78f, 1f), gleam * 0.45f);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateIsometricSoilPlotSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            float cx = w * 0.5f;
            float cy = h * 0.52f;
            float rx = w * 0.43f;
            float ry = h * 0.33f;

            // Isometric 3D raised wood border thickness below top diamond
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float nyTop = (y - cy) / ry;
                    float dTop = Mathf.Abs(nx) + Mathf.Abs(nyTop);

                    // Lower wooden side walls (extruded down by 8px)
                    float nyBot = (y - (cy - 7f)) / ry;
                    float dBot = Mathf.Abs(nx) + Mathf.Abs(nyBot);

                    if (dTop <= 1.06f)
                    {
                        if (dTop > 0.95f)
                        {
                            px[y * w + x] = new Color32(36, 20, 9, 255); // Dark contour
                        }
                        else if (dTop > 0.76f)
                        {
                            // Warm wooden garden bed top rim
                            bool lit = nyTop > 0f;
                            px[y * w + x] = lit ? new Color32(158, 108, 60, 255) : new Color32(124, 78, 40, 255);
                        }
                        else
                        {
                            // Tilled dark soil furrows running diagonally inside the bed
                            float furrow = Mathf.Sin((nx + nyTop) * 19f) * 0.5f + 0.5f;
                            Color soilDark = new Color(0.28f, 0.16f, 0.08f, 1f);
                            Color soilLight = new Color(0.46f, 0.28f, 0.15f, 1f);
                            px[y * w + x] = Color.Lerp(soilDark, soilLight, furrow);
                        }
                    }
                    else if (y < cy && dBot <= 1.06f && Mathf.Abs(nx) <= 1.03f)
                    {
                        bool onSideOutline = dBot > 0.94f || Mathf.Abs(nx) > 0.94f;
                        if (onSideOutline)
                        {
                            px[y * w + x] = new Color32(36, 20, 9, 255);
                        }
                        else
                        {
                            // Left side lighter brown, right side shaded dark brown
                            px[y * w + x] = nx < 0f ? new Color32(114, 70, 34, 255) : new Color32(74, 42, 18, 255);
                        }
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateScrollFlourishSprite(int w, int h, bool flipHorizontal)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            int midY = h / 2;
            Color32 ink = new Color32(116, 72, 34, 220);

            // Tapered horizontal line from outer end (x=4) toward scroll curl (x=w-24)
            for (int x = 4; x < w - 22; x++)
            {
                float t = (float)(x - 4) / Mathf.Max(1f, (w - 26));
                byte a = (byte)Mathf.RoundToInt(Mathf.Lerp(45f, 225f, t));
                Color32 c = new Color32(ink.r, ink.g, ink.b, a);
                int drawX = flipHorizontal ? (w - 1 - x) : x;
                px[midY * w + drawX] = c;
                if (t > 0.4f && midY + 1 < h) px[(midY + 1) * w + drawX] = new Color32(ink.r, ink.g, ink.b, (byte)(a * 0.7f));
            }

            // Delicate double-leaf/diamond scroll ornament near inner tip (around x = w-16 .. w-4)
            for (float a = 0f; a < Mathf.PI * 2f; a += 0.08f)
            {
                float sx = (w - 14f) + Mathf.Cos(a) * 8f;
                float sy = midY + Mathf.Sin(a) * 4.5f;
                int ix = Mathf.RoundToInt(flipHorizontal ? (w - 1 - sx) : sx);
                int iy = Mathf.RoundToInt(sy);
                if (ix >= 0 && ix < w && iy >= 0 && iy < h) px[iy * w + ix] = ink;
            }
            // Inner diamond dot
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (Mathf.Abs(dx) + Mathf.Abs(dy) <= 2)
                    {
                        int ix = flipHorizontal ? (w - 1 - (w - 14 + dx)) : (w - 14 + dx);
                        int iy = midY + dy;
                        if (ix >= 0 && ix < w && iy >= 0 && iy < h) px[iy * w + ix] = ink;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateFramedScrollBoxSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 2f;

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, 10f);
                    if (sd > 0f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (sd > -2.5f)
                    {
                        px[y * w + x] = new Color32(44, 23, 10, 255);
                    }
                    else if (sd > -8.5f)
                    {
                        bool lit = y > cy;
                        px[y * w + x] = lit ? new Color32(138, 92, 54, 255) : new Color32(84, 50, 26, 255);
                    }
                    else if (sd > -10.5f)
                    {
                        px[y * w + x] = new Color32(52, 28, 13, 255);
                    }
                    else
                    {
                        // Soft warm cream-parchment interior with recessed inner shadow near top
                        Color inner = Color.Lerp(new Color(0.89f, 0.77f, 0.58f, 1f), new Color(0.95f, 0.87f, 0.71f, 1f), ny);
                        if (sd > -16f)
                        {
                            float s = 1f - Mathf.Clamp01((-sd - 10.5f) / 5.5f);
                            inner = Color.Lerp(inner, new Color(0.62f, 0.44f, 0.25f, 1f), s * 0.28f);
                        }
                        px[y * w + x] = inner;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateKnotBulletSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            Color32 dark = new Color32(84, 46, 16, 255);
            Color32 gold = new Color32(196, 142, 68, 255);

            // Ornamental Celtic/filigree square knot with 4 corner loops + center diamond
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float dy = Mathf.Abs(y - cy);

                    // Outer decorative frame + corner loops
                    float box = Mathf.Max(dx, dy);
                    float cornerLoop = Vector2.Distance(new Vector2(dx, dy), new Vector2(8.5f, 8.5f));
                    float centerDiamond = dx + dy;

                    bool onRing = (box >= 7.5f && box <= 10.8f) || (cornerLoop >= 2.2f && cornerLoop <= 4.5f) || (centerDiamond >= 3.2f && centerDiamond <= 5.6f);
                    if (onRing)
                    {
                        bool highlight = (box >= 8.3f && box <= 9.8f) || (centerDiamond >= 3.8f && centerDiamond <= 4.8f);
                        px[y * w + x] = highlight ? gold : dark;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreatePointedGreenButtonSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f + 1.5f;
            float bodyHalfW = w * 0.5f - 15f;
            float bodyHalfH = h * 0.5f - 5f;
            float innerHalfW = w * 0.5f - 23f;
            float innerHalfH = h * 0.5f - 13f;

            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Clamp01((float)y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float dy = y - cy;
                    float ady = Mathf.Abs(dy);

                    float sdBody = SignedDistRoundedBox(dx, ady, bodyHalfW, bodyHalfH, 10f);
                    // Subtle pointed side ears on left and right matching reference CTA button
                    float tipX = w * 0.5f - 3f;
                    float earBase = bodyHalfW - 4f;
                    float sdEar = (dx <= tipX)
                        ? (ady - Mathf.Lerp(bodyHalfH * 0.48f, 1.0f, Mathf.Clamp01((dx - earBase) / Mathf.Max(1f, tipX - earBase))))
                        : Vector2.Distance(new Vector2(dx, ady), new Vector2(tipX, 0f));
                    if (dx < earBase) sdEar = Mathf.Max(sdEar, earBase - dx);

                    float sdOuter = Mathf.Min(sdBody, sdEar);
                    if (sdOuter > 0f)
                    {
                        float sdShad = SignedDistRoundedBox(dx, Mathf.Abs(dy + 3.5f), bodyHalfW, bodyHalfH, 10f);
                        if (sdShad < 3.5f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - (sdShad + 1f) / 4.5f) * 105f);
                            px[y * w + x] = new Color32(24, 12, 5, a);
                        }
                        else px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float sdInner = SignedDistRoundedBox(dx, ady, innerHalfW, innerHalfH, 7f);
                    if (sdInner < 0f)
                    {
                        if (sdInner > -2.2f)
                        {
                            px[y * w + x] = (dy > 0f) ? new Color32(154, 204, 114, 255) : new Color32(34, 68, 24, 255);
                        }
                        else
                        {
                            Color gBot = new Color(0.22f, 0.45f, 0.16f, 1f);
                            Color gTop = new Color(0.42f, 0.68f, 0.30f, 1f);
                            px[y * w + x] = Color.Lerp(gBot, gTop, ny);
                        }
                        continue;
                    }

                    // Carved wooden outer casing
                    if (sdOuter > -2.6f)
                    {
                        px[y * w + x] = new Color32(30, 15, 6, 255);
                    }
                    else if (sdOuter > -5.5f)
                    {
                        px[y * w + x] = (dy > 0f) ? new Color32(150, 100, 58, 255) : new Color32(68, 36, 17, 255);
                    }
                    else
                    {
                        px[y * w + x] = new Color32(106, 64, 34, 255);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float SignedDistRoundedBox(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f));
            float inDist = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outDist + inDist - r;
        }

        private static bool PointInPolygon(float x, float y, Vector2[] poly)
        {
            bool inside = false;
            int j = poly.Length - 1;
            for (int i = 0; i < poly.Length; j = i++)
            {
                if (((poly[i].y > y) != (poly[j].y > y)) &&
                    (x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y + 1e-5f) + poly[i].x))
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static float MinDistToPolygonEdges(float x, float y, Vector2[] poly)
        {
            float minDist = 999f;
            Vector2 p = new Vector2(x, y);
            for (int i = 0; i < poly.Length; i++)
            {
                Vector2 a = poly[i];
                Vector2 b = poly[(i + 1) % poly.Length];
                Vector2 ab = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, Vector2.Dot(ab, ab)));
                float d = Vector2.Distance(p, a + ab * t);
                if (d < minDist) minDist = d;
            }
            return minDist;
        }
    }
}
