using System.Collections.Generic;
using System.Text.RegularExpressions;
using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Top-right carved medieval wood & aged parchment Quest HUD card ("İLK ADIMLAR"):
    /// - Mitered rustic wood frame with 4 stepped-out corner brackets, diagonal miter seams & brass rivets
    /// - Dark walnut wood header plank with centered golden wheat ear icon + "İLK ADIMLAR • GÖREV X/Y" & bottom wood molding
    /// - Aged parchment body with bold quest title and inline 3D carved wood keycap badges ([1], [4], [B], [E], ...)
    /// - Ornate pointed-finial carved dark-wood progress bar with glossy amber-orange pill fill
    /// - Engraved parchment horizontal divider groove with subtle center downward V-notch
    /// - Footer reward row: "Ödül: +15g  •  [4-point faceted golden star] 10 XP"
    /// </summary>
    public class StarterQuestHUD : MonoBehaviour
    {
        public static StarterQuestHUD Instance { get; private set; }

        private static readonly Regex KeyTokenRegex = new Regex(@"\[([^\]]+)\]", RegexOptions.Compiled);
        private static readonly Color32 InkEspresso = new Color32(46, 21, 7, 255);

        private RectTransform _rootRect;
        private GameObject _cardRoot;
        private TextMeshProUGUI _headerText;
        private TextMeshProUGUI _titleText;
        private RectTransform _descLinesContainer;
        private TextMeshProUGUI _rewardGoldText;
        private TextMeshProUGUI _rewardXpText;
        private Image _progressFill;
        private RectTransform _progressFillArea;
        private TMP_FontAsset _sharedFont;

        private StarterQuestManager _questManager;

        // Cached SDF bold-dilated materials per font (never mutates fontSharedMaterial)
        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials = new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached procedural art sprites (built once per session)
        private static Sprite s_woodFrameSprite;
        private static Sprite s_darkHeaderSprite;
        private static Sprite s_parchmentSprite;
        private static Sprite s_wheatEarSprite;
        private static Sprite s_keycapSprite;
        private static Sprite s_ornateBarFrameSprite;
        private static Sprite s_amberFillSprite;
        private static Sprite s_parchmentDividerSprite;
        private static Sprite s_xpStarSprite;

        public static StarterQuestHUD EnsureCreated()
        {
            if (Instance != null) return Instance;

            StarterQuestHUD existing = FindAnyObjectByType<StarterQuestHUD>(FindObjectsInactive.Include);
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

            GameObject go = new GameObject("StarterQuestHUD", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<StarterQuestHUD>();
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
            BuildCardUI();
        }

        private void Start()
        {
            BindQuestManager();
            RefreshDisplay();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_questManager != null)
            {
                _questManager.OnQuestStateChanged -= RefreshDisplay;
            }

            if (FarmProgressionManager.Instance != null)
            {
                FarmProgressionManager.Instance.OnLevelUp -= HandleLevelUp;
            }
        }

        private void BindQuestManager()
        {
            if (_questManager != null) return;
            _questManager = StarterQuestManager.EnsureInstance();
            if (_questManager != null)
            {
                _questManager.OnQuestStateChanged += RefreshDisplay;
            }

            FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
            if (prog != null)
            {
                prog.OnLevelUp -= HandleLevelUp;
                prog.OnLevelUp += HandleLevelUp;
            }
        }

        private void HandleLevelUp(int newLevel, int newMaxPlots)
        {
            RefreshDisplay();
        }

        private void BuildCardUI()
        {
            EnsureSpritesBuilt();
            _sharedFont = ResolveFont();

            _rootRect = GetComponent<RectTransform>();
            _rootRect.anchorMin = new Vector2(1f, 1f);
            _rootRect.anchorMax = new Vector2(1f, 1f);
            _rootRect.pivot = new Vector2(1f, 1f);
            _rootRect.anchoredPosition = new Vector2(-20f, -20f);
            _rootRect.sizeDelta = new Vector2(476f, 272f);

            // Root container
            _cardRoot = new GameObject("QuestCardPanel", typeof(RectTransform));
            _cardRoot.transform.SetParent(transform, false);
            RectTransform cardRt = _cardRoot.GetComponent<RectTransform>();
            cardRt.anchorMin = Vector2.zero;
            cardRt.anchorMax = Vector2.one;
            cardRt.offsetMin = Vector2.zero;
            cardRt.offsetMax = Vector2.zero;

            // 1. Soft outer drop shadow behind the wooden frame
            GameObject shadowGo = new GameObject("CardDropShadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(_cardRoot.transform, false);
            RectTransform shadowRt = shadowGo.GetComponent<RectTransform>();
            shadowRt.anchorMin = Vector2.zero;
            shadowRt.anchorMax = Vector2.one;
            shadowRt.offsetMin = new Vector2(6f, -6f);
            shadowRt.offsetMax = new Vector2(4f, -4f);
            Image shadowImg = shadowGo.GetComponent<Image>();
            shadowImg.color = new Color32(12, 6, 3, 125);
            shadowImg.raycastTarget = false;

            // 2. Interior area clipped inside the wooden frame border
            GameObject interiorGo = new GameObject("InteriorContent", typeof(RectTransform));
            interiorGo.transform.SetParent(_cardRoot.transform, false);
            RectTransform intRt = interiorGo.GetComponent<RectTransform>();
            intRt.anchorMin = Vector2.zero;
            intRt.anchorMax = Vector2.one;
            intRt.offsetMin = new Vector2(18f, 18f);
            intRt.offsetMax = new Vector2(-18f, -18f);

            // 2a. Aged Parchment Body (fills below the dark wood header)
            GameObject parchmentGo = new GameObject("ParchmentBody", typeof(RectTransform), typeof(Image));
            parchmentGo.transform.SetParent(interiorGo.transform, false);
            RectTransform parchRt = parchmentGo.GetComponent<RectTransform>();
            parchRt.anchorMin = Vector2.zero;
            parchRt.anchorMax = Vector2.one;
            parchRt.offsetMin = Vector2.zero;
            parchRt.offsetMax = new Vector2(0f, -46f);
            Image parchImg = parchmentGo.GetComponent<Image>();
            parchImg.sprite = s_parchmentSprite;
            parchImg.type = Image.Type.Simple;
            parchImg.color = Color.white;
            parchImg.raycastTarget = false;

            // 2b. Dark Walnut Wood Header Plank with bottom horizontal wood molding
            GameObject headerGo = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(interiorGo.transform, false);
            RectTransform headerRt = headerGo.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 48f);
            Image headerImg = headerGo.GetComponent<Image>();
            headerImg.sprite = s_darkHeaderSprite;
            headerImg.type = Image.Type.Simple;
            headerImg.color = Color.white;
            headerImg.raycastTarget = false;

            // Centered group inside header: [Wheat Ear] + "İLK ADIMLAR • GÖREV 1/6"
            GameObject headerGroupGo = new GameObject("HeaderCenteredGroup", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            headerGroupGo.transform.SetParent(headerGo.transform, false);
            RectTransform hgRt = headerGroupGo.GetComponent<RectTransform>();
            hgRt.anchorMin = Vector2.zero;
            hgRt.anchorMax = Vector2.one;
            hgRt.offsetMin = new Vector2(10f, 6f);
            hgRt.offsetMax = new Vector2(-10f, -2f);
            HorizontalLayoutGroup hgLayout = headerGroupGo.GetComponent<HorizontalLayoutGroup>();
            hgLayout.spacing = 9f;
            hgLayout.childAlignment = TextAnchor.MiddleCenter;
            hgLayout.childControlWidth = true;
            hgLayout.childControlHeight = true;
            hgLayout.childForceExpandWidth = false;
            hgLayout.childForceExpandHeight = false;

            // Golden Wheat Ear Icon
            GameObject wheatGo = new GameObject("WheatEarIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            wheatGo.transform.SetParent(headerGroupGo.transform, false);
            LayoutElement wheatLe = wheatGo.GetComponent<LayoutElement>();
            wheatLe.preferredWidth = 31f;
            wheatLe.preferredHeight = 31f;
            wheatLe.minWidth = 31f;
            wheatLe.minHeight = 31f;
            Image wheatImg = wheatGo.GetComponent<Image>();
            wheatImg.sprite = s_wheatEarSprite;
            wheatImg.preserveAspect = true;
            wheatImg.raycastTarget = false;

            // Header Label ("İLK ADIMLAR • GÖREV 1/6")
            _headerText = CreateText(
                headerGroupGo.transform,
                "HeaderLabel",
                _sharedFont,
                21f,
                FontStyles.Bold,
                new Color32(252, 224, 152, 255),
                TextAlignmentOptions.MidlineLeft,
                0.14f);
            _headerText.textWrappingMode = TextWrappingModes.NoWrap;
            _headerText.outlineWidth = 0.18f;
            _headerText.outlineColor = new Color32(28, 12, 4, 255);
            LayoutElement headerTxtLe = _headerText.gameObject.AddComponent<LayoutElement>();
            headerTxtLe.flexibleWidth = 0f;

            // 3. Quest Title ("İlk Ekim")
            _titleText = CreateText(
                parchmentGo.transform,
                "QuestTitle",
                _sharedFont,
                25f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.TopLeft,
                0.24f);
            _titleText.enableAutoSizing = true;
            _titleText.fontSizeMin = 19f;
            _titleText.fontSizeMax = 25f;
            RectTransform titleRt = _titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -10f);
            titleRt.sizeDelta = new Vector2(-36f, 32f);

            // 4. Quest Description Flow Container (renders clean bold text + optional inline 3D wood keycap badges)
            GameObject descContainerGo = new GameObject("QuestDescRows", typeof(RectTransform), typeof(VerticalLayoutGroup));
            descContainerGo.transform.SetParent(parchmentGo.transform, false);
            _descLinesContainer = descContainerGo.GetComponent<RectTransform>();
            _descLinesContainer.anchorMin = new Vector2(0f, 1f);
            _descLinesContainer.anchorMax = new Vector2(1f, 1f);
            _descLinesContainer.pivot = new Vector2(0.5f, 1f);
            _descLinesContainer.anchoredPosition = new Vector2(0f, -45f);
            _descLinesContainer.sizeDelta = new Vector2(-36f, 88f);
            VerticalLayoutGroup descVlg = descContainerGo.GetComponent<VerticalLayoutGroup>();
            descVlg.spacing = 4f;
            descVlg.childAlignment = TextAnchor.UpperLeft;
            descVlg.childControlWidth = true;
            descVlg.childControlHeight = true;
            descVlg.childForceExpandWidth = true;
            descVlg.childForceExpandHeight = false;

            // 5. Ornate Pointed-Finial Carved Wood Progress Bar
            GameObject ornateBarGo = new GameObject("OrnateProgressBar", typeof(RectTransform), typeof(Image));
            ornateBarGo.transform.SetParent(parchmentGo.transform, false);
            RectTransform barRt = ornateBarGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0f);
            barRt.anchorMax = new Vector2(0.5f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.anchoredPosition = new Vector2(0f, 45f);
            barRt.sizeDelta = new Vector2(372f, 38f);
            Image ornateBarImg = ornateBarGo.GetComponent<Image>();
            ornateBarImg.sprite = s_ornateBarFrameSprite;
            ornateBarImg.type = Image.Type.Simple;
            ornateBarImg.raycastTarget = false;

            // Inner Fill Area inside the carved dark wood trough
            GameObject fillAreaGo = new GameObject("ProgressFillArea", typeof(RectTransform), typeof(RectMask2D));
            fillAreaGo.transform.SetParent(ornateBarGo.transform, false);
            _progressFillArea = fillAreaGo.GetComponent<RectTransform>();
            _progressFillArea.anchorMin = Vector2.zero;
            _progressFillArea.anchorMax = Vector2.one;
            _progressFillArea.offsetMin = new Vector2(21f, 10f);
            _progressFillArea.offsetMax = new Vector2(-21f, -10f);

            GameObject fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillAreaGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _progressFill = fillGo.GetComponent<Image>();
            _progressFill.sprite = s_amberFillSprite;
            _progressFill.type = Image.Type.Sliced;
            _progressFill.pixelsPerUnitMultiplier = 1.85f;
            _progressFill.color = Color.white;
            _progressFill.raycastTarget = false;

            // 6. Subtle Engraved Parchment Horizontal Groove Divider with Center V-Notch
            GameObject divGo = new GameObject("ParchmentDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(parchmentGo.transform, false);
            RectTransform divRt = divGo.GetComponent<RectTransform>();
            divRt.anchorMin = new Vector2(0.5f, 0f);
            divRt.anchorMax = new Vector2(0.5f, 0f);
            divRt.pivot = new Vector2(0.5f, 0f);
            divRt.anchoredPosition = new Vector2(0f, 32f);
            divRt.sizeDelta = new Vector2(368f, 10f);
            Image divImg = divGo.GetComponent<Image>();
            divImg.sprite = s_parchmentDividerSprite;
            divImg.type = Image.Type.Simple;
            divImg.raycastTarget = false;

            // 7. Footer Reward Row ("Ödül: +15g  •  [4-point Star] 10 XP")
            GameObject rewardRowGo = new GameObject("RewardRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rewardRowGo.transform.SetParent(parchmentGo.transform, false);
            RectTransform rewRowRt = rewardRowGo.GetComponent<RectTransform>();
            rewRowRt.anchorMin = new Vector2(0f, 0f);
            rewRowRt.anchorMax = new Vector2(1f, 0f);
            rewRowRt.pivot = new Vector2(0.5f, 0f);
            rewRowRt.anchoredPosition = new Vector2(0f, 7f);
            rewRowRt.sizeDelta = new Vector2(-36f, 24f);

            HorizontalLayoutGroup rewHlg = rewardRowGo.GetComponent<HorizontalLayoutGroup>();
            rewHlg.spacing = 7f;
            rewHlg.childAlignment = TextAnchor.MiddleLeft;
            rewHlg.childControlWidth = true;
            rewHlg.childControlHeight = true;
            rewHlg.childForceExpandWidth = false;
            rewHlg.childForceExpandHeight = false;

            _rewardGoldText = CreateText(
                rewardRowGo.transform,
                "RewardGoldLabel",
                _sharedFont,
                17.5f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.18f);
            _rewardGoldText.textWrappingMode = TextWrappingModes.NoWrap;

            TextMeshProUGUI dotText = CreateText(
                rewardRowGo.transform,
                "RewardDot",
                _sharedFont,
                18f,
                FontStyles.Bold,
                new Color32(66, 33, 12, 255),
                TextAlignmentOptions.Center,
                0.18f);
            dotText.text = "•";
            dotText.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutElement dotLe = dotText.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 14f;

            // 4-Pointed Faceted Golden XP Star Icon
            GameObject starGo = new GameObject("XpStarIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            starGo.transform.SetParent(rewardRowGo.transform, false);
            LayoutElement starLe = starGo.GetComponent<LayoutElement>();
            starLe.preferredWidth = 22f;
            starLe.preferredHeight = 22f;
            starLe.minWidth = 22f;
            starLe.minHeight = 22f;
            Image starImg = starGo.GetComponent<Image>();
            starImg.sprite = s_xpStarSprite;
            starImg.preserveAspect = true;
            starImg.raycastTarget = false;

            _rewardXpText = CreateText(
                rewardRowGo.transform,
                "RewardXpLabel",
                _sharedFont,
                17.5f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.18f);
            _rewardXpText.textWrappingMode = TextWrappingModes.NoWrap;

            // 8. Outer Carved Mitered Wood Frame Overlay (drawn on top with 4 stepped corner brackets & brass rivets)
            GameObject frameGo = new GameObject("CarvedWoodFrameOverlay", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(_cardRoot.transform, false);
            RectTransform frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = Vector2.zero;
            frameRt.anchorMax = Vector2.one;
            frameRt.offsetMin = Vector2.zero;
            frameRt.offsetMax = Vector2.zero;
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = s_woodFrameSprite;
            frameImg.type = Image.Type.Simple;
            frameImg.color = Color.white;
            frameImg.raycastTarget = false;
        }

        private void RefreshDisplay()
        {
            if (_cardRoot == null) return;
            BindQuestManager();

            if (_questManager == null || !_questManager.TryGetActiveQuest(out StarterQuestInfo info))
            {
                _cardRoot.SetActive(false);
                return;
            }

            _cardRoot.SetActive(true);
            int stepNumber = _questManager.CurrentStepIndex + 1;
            int total = _questManager.TotalSteps;
            int prog = _questManager.CurrentProgress;

            if (_headerText != null)
            {
                _headerText.text = $"BÖLÜM {info.ChapterNumber} • GÖREV {stepNumber}/{total}";
            }

            bool levelLocked = !FarmStoryProgression.IsUnlocked(info.RequiredLevel);
            if (_titleText != null)
            {
                _titleText.text = levelLocked ? $"{info.Title} (Sv.{info.RequiredLevel})" : info.Title;
            }

            string countSuffix = info.TargetCount > 1 ? $" ({prog}/{info.TargetCount})" : string.Empty;
            string descBody = levelLocked
                ? $"Önce Sv.{info.RequiredLevel} ol · {info.Description}"
                : info.Description + countSuffix;
            int rowCount = RebuildInlineDescriptionWithKeycaps(descBody);

            if (_descLinesContainer != null)
            {
                _descLinesContainer.sizeDelta = new Vector2(-36f, Mathf.Max(68f, rowCount * 30f));
            }

            if (_rootRect != null)
            {
                float cardHeight = 252f + Mathf.Max(0, rowCount - 1) * 30f;
                _rootRect.sizeDelta = new Vector2(476f, cardHeight);
            }

            if (_rewardGoldText != null)
            {
                _rewardGoldText.text = $"Ödül: +{info.RewardGold}$";
            }

            if (_rewardXpText != null)
            {
                _rewardXpText.text = $"{info.RewardXP} XP";
            }

            if (_progressFill != null)
            {
                float ratio = Mathf.Clamp01((float)prog / Mathf.Max(1, info.TargetCount));
                RectTransform fillRt = _progressFill.rectTransform;
                fillRt.anchorMax = new Vector2(ratio, 1f);
                _progressFill.enabled = ratio > 0.001f;
            }
        }

        /// <summary>
        /// Splits description strings containing bracketed keys (e.g. "Çapa [1] ile çapala, Buğday Tohumu [4] ek")
        /// into rich inline rows combining dark-brown text and sculpted 3D wooden keycap badges, wrapping cleanly
        /// using TMP preferred width measurement. Returns the number of rows created.
        /// </summary>
        private int RebuildInlineDescriptionWithKeycaps(string rawDescription)
        {
            if (_descLinesContainer == null) return 1;

            for (int i = _descLinesContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_descLinesContainer.GetChild(i).gameObject);
            }

            if (string.IsNullOrEmpty(rawDescription)) return 1;

            const float maxLineWidth = 404f;
            const float fontSize = 16.5f;
            const float keycapSize = 27f;
            const float tokenGap = 4.5f;

            MatchCollection matches = KeyTokenRegex.Matches(rawDescription);
            if (matches.Count == 0)
            {
                // Clean native TMP text when there are no keycap badges (flawless kerning & wrapping)
                TextMeshProUGUI plainTmp = CreateText(
                    _descLinesContainer,
                    "DescPlainText",
                    _sharedFont,
                    fontSize,
                    FontStyles.Bold,
                    InkEspresso,
                    TextAlignmentOptions.TopLeft,
                    0.16f);
                plainTmp.text = rawDescription;
                plainTmp.textWrappingMode = TextWrappingModes.Normal;
                Vector2 pref = plainTmp.GetPreferredValues(rawDescription, maxLineWidth, 0f);
                LayoutElement plainLe = plainTmp.gameObject.AddComponent<LayoutElement>();
                plainLe.preferredHeight = Mathf.Max(26f, pref.y + 2f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_descLinesContainer);
                return pref.y > 28f ? 2 : 1;
            }

            var tokens = new List<(bool isKey, string text)>();
            int cursor = 0;
            foreach (Match m in matches)
            {
                if (m.Index > cursor)
                {
                    AddWordTokens(rawDescription.Substring(cursor, m.Index - cursor), tokens);
                }
                tokens.Add((true, m.Groups[1].Value.Trim()));
                cursor = m.Index + m.Length;
            }
            if (cursor < rawDescription.Length)
            {
                AddWordTokens(rawDescription.Substring(cursor), tokens);
            }

            int rowCount = 1;
            Transform currentRow = CreateDescriptionRow(_descLinesContainer);
            float currentWidth = 0f;

            for (int i = 0; i < tokens.Count; i++)
            {
                var tok = tokens[i];
                if (tok.isKey)
                {
                    float keyW = tok.text.Length > 1 ? keycapSize + (tok.text.Length - 1) * 7f : keycapSize;
                    if (currentWidth > 0f && currentWidth + tokenGap + keyW > maxLineWidth)
                    {
                        currentRow = CreateDescriptionRow(_descLinesContainer);
                        rowCount++;
                        currentWidth = 0f;
                    }
                    CreateInlineKeycapBadge(currentRow, tok.text, keycapSize);
                    currentWidth += (currentWidth > 0f ? tokenGap : 0f) + keyW;
                }
                else
                {
                    TextMeshProUGUI wordTmp = CreateText(
                        currentRow,
                        "Word",
                        _sharedFont,
                        fontSize,
                        FontStyles.Bold,
                        InkEspresso,
                        TextAlignmentOptions.MidlineLeft,
                        0.16f);
                    wordTmp.text = tok.text;
                    wordTmp.textWrappingMode = TextWrappingModes.NoWrap;

                    float wordW = wordTmp.GetPreferredValues(tok.text).x;
                    if (wordW <= 1f) wordW = Mathf.Max(10f, tok.text.Length * (fontSize * 0.52f));

                    if (currentWidth > 0f && currentWidth + tokenGap + wordW > maxLineWidth)
                    {
                        currentRow = CreateDescriptionRow(_descLinesContainer);
                        rowCount++;
                        wordTmp.transform.SetParent(currentRow, false);
                        currentWidth = 0f;
                    }

                    currentWidth += (currentWidth > 0f ? tokenGap : 0f) + wordW;
                }
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(_descLinesContainer);
            return rowCount;
        }

        private static void AddWordTokens(string segment, List<(bool isKey, string text)> tokens)
        {
            string[] words = segment.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                tokens.Add((false, words[i]));
            }
        }

        private static Transform CreateDescriptionRow(Transform parent)
        {
            GameObject row = new GameObject("DescRow", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(parent, false);

            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0f, 28f);

            LayoutElement le = row.GetComponent<LayoutElement>();
            le.preferredHeight = 28f;
            le.minHeight = 28f;

            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4.5f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            return row.transform;
        }

        private void CreateInlineKeycapBadge(Transform parent, string keyLabel, float size)
        {
            GameObject badge = new GameObject($"Keycap_{keyLabel}", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badge.transform.SetParent(parent, false);

            float width = keyLabel.Length > 1 ? size + (keyLabel.Length - 1) * 7f : size;
            LayoutElement le = badge.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = size;
            le.minWidth = width;
            le.minHeight = size;

            Image img = badge.GetComponent<Image>();
            img.sprite = s_keycapSprite;
            img.type = Image.Type.Simple;
            img.color = Color.white;
            img.raycastTarget = false;

            TextMeshProUGUI keyTxt = CreateText(
                badge.transform,
                "KeyLabel",
                _sharedFont,
                15f,
                FontStyles.Bold,
                new Color32(252, 236, 204, 255),
                TextAlignmentOptions.Center,
                0.14f);
            keyTxt.text = keyLabel;
            keyTxt.outlineWidth = 0.22f;
            keyTxt.outlineColor = new Color32(24, 11, 4, 255);
            keyTxt.rectTransform.anchorMin = Vector2.zero;
            keyTxt.rectTransform.anchorMax = Vector2.one;
            keyTxt.rectTransform.offsetMin = new Vector2(1f, 1f);
            keyTxt.rectTransform.offsetMax = new Vector2(-1f, -1f);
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
            mat.name = $"{font.name}_QuestBold_{bucket}";
            if (mat.HasProperty(ShaderUtilities.ID_FaceDilate))
            {
                mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
            }
            s_boldMaterials[key] = mat;
            return mat;
        }

        private static TMP_FontAsset ResolveFont()
        {
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return existing != null ? existing.font : TMP_Settings.defaultFontAsset;
        }

        // =========================================================================
        // PROCEDURAL ART SPRITES (Faithful to Reference Quest Card Design)
        // =========================================================================

        private static void EnsureSpritesBuilt()
        {
            if (s_woodFrameSprite != null) return;

            s_woodFrameSprite = CreateMiteredWoodFrameSprite(528, 298, 20, 4);
            s_darkHeaderSprite = CreateDarkWoodHeaderSprite(512, 68);
            s_parchmentSprite = CreateAgedParchmentSprite(512, 240);
            s_wheatEarSprite = CreateWheatEarSprite(64, 64);
            s_keycapSprite = CreateKeycapBadgeSprite(64, 64);
            s_ornateBarFrameSprite = CreateOrnateProgressFrameSprite(512, 56);
            s_amberFillSprite = CreateAmberProgressFillSprite(128, 32);
            s_parchmentDividerSprite = CreateParchmentDividerSprite(512, 14);
            s_xpStarSprite = CreateFourPointXpStarSprite(64, 64);
        }

        /// <summary>
        /// Mitered carved wooden frame with 4 stepped-out overlapping corner L-brackets,
        /// crisp 45-degree diagonal miter seams, wood grain, directional bevels, and brass rivets.
        /// Interior is transparent so the dark wood header & parchment render cleanly behind it.
        /// </summary>
        private static Sprite CreateMiteredWoodFrameSprite(int w, int h, int rail, int bracketProtrude)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            Color32 darkOutline = new Color32(32, 16, 7, 255);
            Color32 woodBase = new Color32(118, 70, 38, 255);
            Color32 woodLight = new Color32(168, 114, 68, 255);
            Color32 woodDark = new Color32(64, 34, 16, 255);
            Color32 bracketBase = new Color32(130, 80, 44, 255);
            Color32 bracketLight = new Color32(182, 126, 76, 255);

            int innerEdge = bracketProtrude + rail; // inner opening edge (24px from texture boundary)
            int armH = innerEdge + 36;              // horizontal arm reach of corner L-bracket
            int armV = innerEdge + 26;              // vertical arm reach of corner L-bracket

            // 4 symmetrical brass rivets centered on the vertical arm of each L-bracket
            float rivetXOffset = bracketProtrude + rail * 0.45f;
            float rivetYOffset = innerEdge + 12f;
            Vector2[] rivets =
            {
                new Vector2(rivetXOffset, rivetYOffset),
                new Vector2(w - 1 - rivetXOffset, rivetYOffset),
                new Vector2(rivetXOffset, h - 1 - rivetYOffset),
                new Vector2(w - 1 - rivetXOffset, h - 1 - rivetYOffset)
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

                    // Soft 3px outer chamfer on the extreme 4 corners
                    if (minX + minY < 4)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Corner L-bracket extends outward all the way to minX=0 / minY=0 and wraps over the rail
                    bool inCornerHorizArm = minY < innerEdge && minX < armH;
                    bool inCornerVertArm = minX < innerEdge && minY < armV;
                    bool inCornerBracket = inCornerHorizArm || inCornerVertArm;

                    // Main straight side rails are inset by `bracketProtrude` from the outer texture edge
                    bool inMainRail =
                        (minX >= bracketProtrude && minX < innerEdge && minY >= bracketProtrude) ||
                        (minY >= bracketProtrude && minY < innerEdge && minX >= bracketProtrude);

                    if (!inCornerBracket && !inMainRail)
                    {
                        // Soft inner shadow cast by the wooden frame onto header & parchment
                        if (minX >= innerEdge && minY >= innerEdge)
                        {
                            int shadowDist = Mathf.Min(minX - innerEdge, minY - innerEdge);
                            if (shadowDist < 8)
                            {
                                byte a = (byte)Mathf.RoundToInt((1f - shadowDist / 8f) * 90f);
                                px[y * w + x] = new Color32(24, 11, 4, a);
                                continue;
                            }
                        }
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // Determine contour lines & miter seams
                    bool onContour = false;
                    if (inCornerBracket)
                    {
                        bool outerEdge = minX < 3 || minY < 3 || (minX + minY < 7);
                        bool innerOpeningEdge = (minX >= innerEdge - 3 && minY >= innerEdge - 3);
                        bool innerHorizEdge = inCornerHorizArm && minY >= innerEdge - 3 && minX >= innerEdge - 3;
                        bool innerVertEdge = inCornerVertArm && minX >= innerEdge - 3 && minY >= innerEdge - 3;
                        bool armEndSeam =
                            (inCornerHorizArm && minX >= armH - 3 && minY < innerEdge) ||
                            (inCornerVertArm && minY >= armV - 3 && minX < innerEdge);
                        bool miterDiag = minX < innerEdge && minY < innerEdge && Mathf.Abs(minX - minY) <= 1;
                        onContour = outerEdge || innerOpeningEdge || innerHorizEdge || innerVertEdge || armEndSeam || miterDiag;
                    }
                    else
                    {
                        bool outerRailEdge =
                            (minX < innerEdge && minX < bracketProtrude + 3) ||
                            (minY < innerEdge && minY < bracketProtrude + 3);
                        bool innerRailEdge =
                            (minX >= innerEdge - 3 && minY >= innerEdge - 3) ||
                            (minX < innerEdge && minX >= innerEdge - 3 && minY >= innerEdge - 3) ||
                            (minY < innerEdge && minY >= innerEdge - 3 && minX >= innerEdge - 3);
                        bool openingSide =
                            (minX >= innerEdge - 3 && minX < innerEdge && minY >= innerEdge) ||
                            (minY >= innerEdge - 3 && minY < innerEdge && minX >= innerEdge);
                        onContour = outerRailEdge || innerRailEdge || openingSide;
                    }

                    if (onContour)
                    {
                        px[y * w + x] = darkOutline;
                        continue;
                    }

                    // Wood grain along rail direction
                    bool horizontalRail = minY < minX;
                    float gCoord = horizontalRail
                        ? (y * 0.45f + Mathf.Sin(x * 0.035f) * 2.1f)
                        : (x * 0.45f + Mathf.Sin(y * 0.035f) * 2.1f);
                    float grain = Mathf.Sin(gCoord) * 9.5f + Mathf.Sin(gCoord * 2.4f) * 4f;

                    Color32 baseC = inCornerBracket ? bracketBase : woodBase;
                    Color32 lightC = inCornerBracket ? bracketLight : woodLight;

                    // Directional 3D wood bevel shading (top-left catches warm light, bottom-right is shaded)
                    float localSpan = inCornerBracket ? innerEdge : rail;
                    float localOffset = inCornerBracket ? 0f : bracketProtrude;
                    float bevel = 0f;
                    if (horizontalRail)
                    {
                        float posAcross = (dyT < dyB)
                            ? Mathf.Clamp01((dyT - localOffset) / localSpan)
                            : Mathf.Clamp01((dyB - localOffset) / localSpan);
                        bevel = (dyT < dyB)
                            ? (posAcross < 0.28f ? 0.58f : (posAcross > 0.72f ? -0.45f : 0f))
                            : (posAcross < 0.28f ? -0.45f : (posAcross > 0.72f ? 0.45f : 0f));
                    }
                    else
                    {
                        float posAcross = (dxL < dxR)
                            ? Mathf.Clamp01((dxL - localOffset) / localSpan)
                            : Mathf.Clamp01((dxR - localOffset) / localSpan);
                        bevel = (dxL < dxR)
                            ? (posAcross < 0.28f ? 0.48f : (posAcross > 0.72f ? -0.40f : 0f))
                            : (posAcross < 0.28f ? -0.45f : (posAcross > 0.72f ? 0.36f : 0f));
                    }

                    Color col = baseC;
                    if (bevel > 0f) col = Color.Lerp(col, lightC, bevel);
                    else if (bevel < 0f) col = Color.Lerp(col, woodDark, -bevel);

                    // Subtle shadow on main rail right next to corner bracket overlap
                    if (!inCornerBracket)
                    {
                        int nearHorizBracket = minX - armH;
                        int nearVertBracket = minY - armV;
                        if ((minY < innerEdge && nearHorizBracket >= 0 && nearHorizBracket < 6) ||
                            (minX < innerEdge && nearVertBracket >= 0 && nearVertBracket < 6))
                        {
                            col = Color.Lerp(col, woodDark, 0.35f);
                        }
                    }

                    float gDelta = grain / 255f;
                    col.r = Mathf.Clamp01(col.r + gDelta);
                    col.g = Mathf.Clamp01(col.g + gDelta * 0.75f);
                    col.b = Mathf.Clamp01(col.b + gDelta * 0.5f);
                    col.a = 1f;
                    px[y * w + x] = col;
                }
            }

            // Draw the 4 domed warm brass rivets on the corner brackets
            for (int r = 0; r < rivets.Length; r++)
            {
                DrawBrassRivet(px, w, h, rivets[r].x, rivets[r].y, 3.8f);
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
                            px[y * w + x] = new Color32(34, 16, 7, 255);
                        }
                        else
                        {
                            float spec = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-1.1f, 1.1f)) / (radius * 1.4f));
                            Color c = Color.Lerp(new Color(0.50f, 0.31f, 0.14f, 1f), new Color(0.96f, 0.80f, 0.48f, 1f), spec);
                            px[y * w + x] = c;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Dark walnut horizontal wood plank header strip with subtle grain and a carved wooden divider molding along the bottom.
        /// </summary>
        private static Sprite CreateDarkWoodHeaderSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    if (y < 2)
                    {
                        px[y * w + x] = new Color32(28, 13, 5, 255);
                        continue;
                    }
                    if (y < 5)
                    {
                        px[y * w + x] = new Color32(84, 48, 24, 255);
                        continue;
                    }
                    if (y < 8)
                    {
                        px[y * w + x] = new Color32(128, 78, 42, 255);
                        continue;
                    }
                    if (y < 10)
                    {
                        px[y * w + x] = new Color32(36, 18, 8, 255);
                        continue;
                    }

                    float g = Mathf.Sin(y * 0.65f + Mathf.Sin(x * 0.025f) * 2.5f) * 0.032f
                            + Mathf.Sin(y * 1.75f + x * 0.01f) * 0.014f;
                    float shade = Mathf.Lerp(0.84f, 1.08f, ny);
                    if (y > h - 7) shade *= 0.68f;

                    Color col = new Color(
                        Mathf.Clamp01(0.28f * shade + g),
                        Mathf.Clamp01(0.15f * shade + g * 0.7f),
                        Mathf.Clamp01(0.08f * shade + g * 0.5f),
                        1f);
                    px[y * w + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Warm aged parchment texture with soft toasted-edge vignette and subtle top shadow under the header molding.
        /// </summary>
        private static Sprite CreateAgedParchmentSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            Color centerCol = new Color(0.95f, 0.84f, 0.63f, 1f);
            Color edgeCol = new Color(0.78f, 0.59f, 0.34f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                float edgeY = Mathf.Min(ny, 1f - ny) * 2f;
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);
                    float edgeX = Mathf.Min(nx, 1f - nx) * 2f;
                    float edgeDist = Mathf.Min(edgeX, edgeY);
                    float vig = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(edgeDist / 0.24f));

                    float mottle = (Mathf.Sin(x * 0.045f + y * 0.03f) * Mathf.Cos(y * 0.055f - x * 0.02f)) * 0.016f;
                    Color c = Color.Lerp(edgeCol, centerCol, vig);

                    if (y > h - 14)
                    {
                        float t = (float)(y - (h - 14)) / 14f;
                        c = Color.Lerp(c, new Color(0.44f, 0.27f, 0.13f, 1f), t * 0.40f);
                    }

                    c.r = Mathf.Clamp01(c.r + mottle);
                    c.g = Mathf.Clamp01(c.g + mottle * 0.85f);
                    c.b = Mathf.Clamp01(c.b + mottle * 0.60f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Tilted golden wheat ear icon (left of "İLK ADIMLAR • GÖREV X/Y").
        /// </summary>
        private static Sprite CreateWheatEarSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            Color32 outline = new Color32(42, 20, 8, 255);
            Color32 goldLight = new Color32(252, 224, 134, 255);
            Color32 goldMid = new Color32(230, 174, 72, 255);
            Color32 goldDark = new Color32(158, 98, 32, 255);

            for (float t = 0f; t <= 1f; t += 0.015f)
            {
                float sx = Mathf.Lerp(9f, 50f, t);
                float sy = Mathf.Lerp(9f, 50f, t);
                DrawFilledCircle(px, w, h, sx, sy, 2.0f, outline);
                DrawFilledCircle(px, w, h, sx, sy, 1.1f, goldMid);
            }

            for (int k = 0; k < 5; k++)
            {
                float t = 0.27f + k * 0.145f;
                float bx = Mathf.Lerp(9f, 50f, t);
                float by = Mathf.Lerp(9f, 50f, t);
                float kSize = Mathf.Lerp(5.0f, 3.8f, k / 4f);

                DrawOrientedKernel(px, w, h, bx - 4.3f, by + 5.3f, kSize * 1.48f, kSize * 0.74f, 68f, outline, goldLight, goldDark);
                DrawOrientedKernel(px, w, h, bx + 5.3f, by - 4.3f, kSize * 1.48f, kSize * 0.74f, 18f, outline, goldLight, goldDark);
            }

            DrawOrientedKernel(px, w, h, 50f, 50f, 6.2f, 2.9f, 45f, outline, goldLight, goldDark);
            for (int a = -1; a <= 1; a++)
            {
                float ang = (45f + a * 18f) * Mathf.Deg2Rad;
                for (float d = 4f; d <= 12f; d += 0.5f)
                {
                    int ax = Mathf.RoundToInt(50f + Mathf.Cos(ang) * d);
                    int ay = Mathf.RoundToInt(50f + Mathf.Sin(ang) * d);
                    if (ax >= 0 && ax < w && ay >= 0 && ay < h) px[ay * w + ax] = goldLight;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DrawOrientedKernel(Color32[] px, int w, int h, float cx, float cy, float rx, float ry, float deg, Color32 outline, Color32 lightCol, Color32 darkCol)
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
                    if (dist <= 1.35f)
                    {
                        if (dist > 0.78f)
                        {
                            px[y * w + x] = outline;
                        }
                        else
                        {
                            float shade = Mathf.Clamp01(0.5f + (ly / ry) * 0.45f);
                            px[y * w + x] = Color.Lerp(darkCol, lightCol, shade);
                        }
                    }
                }
            }
        }

        private static void DrawFilledCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1));
            float r2 = r * r;
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float dy = y - cy;
                    if (dx * dx + dy * dy <= r2) px[y * w + x] = col;
                }
            }
        }

        /// <summary>
        /// 3D carved dark-wood rounded-square keycap badge (for [1], [4], [2], [3], [B], [E]).
        /// </summary>
        private static Sprite CreateKeycapBadgeSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            float radius = 10f;
            float halfW = w * 0.5f - 4f;
            float halfH = h * 0.5f - 4f;
            float cx = w * 0.5f;
            float cy = h * 0.5f + 1f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, radius);
                    if (sd > 0f)
                    {
                        float shadowSd = SignedDistRoundedBox(x - cx, y - (cy - 3f), halfW, halfH, radius);
                        if (shadowSd < 2.8f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - (shadowSd + 1f) / 3.8f) * 115f);
                            px[y * w + x] = new Color32(28, 14, 6, a);
                        }
                        else
                        {
                            px[y * w + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    if (sd > -3.2f)
                    {
                        px[y * w + x] = new Color32(34, 16, 7, 255);
                    }
                    else if (sd > -8.5f)
                    {
                        bool topOrLeft = (y > cy) || (x < cx - (y - cy) * 0.2f);
                        px[y * w + x] = topOrLeft ? new Color32(148, 96, 58, 255) : new Color32(70, 36, 17, 255);
                    }
                    else if (sd > -10.5f)
                    {
                        px[y * w + x] = new Color32(42, 21, 9, 255);
                    }
                    else
                    {
                        float t = Mathf.Clamp01((float)y / h);
                        Color face = Color.Lerp(new Color(0.32f, 0.18f, 0.09f, 1f), new Color(0.45f, 0.27f, 0.15f, 1f), t);
                        px[y * w + x] = face;
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(14, 14, 14, 14));
        }

        /// <summary>
        /// Ornate carved dark-wood progress bar frame with smooth pointed ogee finials on both left & right ends
        /// and a deep recessed interior trough.
        /// </summary>
        private static Sprite CreateOrnateProgressFrameSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float bodyHalfW = w * 0.5f - 22f;
            float bodyHalfH = h * 0.5f - 5f;
            float troughHalfW = w * 0.5f - 28f;
            float troughHalfH = h * 0.5f - 14f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Abs(x - cx);
                    float dy = y - cy;
                    float ady = Mathf.Abs(dy);

                    float sdOuter = EvalOrnateBarOuterSdf(dx, ady, w * 0.5f, bodyHalfW, bodyHalfH);
                    if (sdOuter > 0f)
                    {
                        float shadowSd = EvalOrnateBarOuterSdf(dx, Mathf.Abs(dy + 3f), w * 0.5f, bodyHalfW, bodyHalfH);
                        if (shadowSd < 3.5f && dy < 2f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - (shadowSd + 0.5f) / 4.0f) * 85f);
                            px[y * w + x] = new Color32(34, 16, 6, a);
                        }
                        else
                        {
                            px[y * w + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    float sdTrough = SignedDistRoundedBox(dx, ady, troughHalfW, troughHalfH, troughHalfH);
                    if (sdTrough < 0f)
                    {
                        if (sdTrough > -2.4f)
                        {
                            px[y * w + x] = new Color32(28, 13, 5, 255);
                        }
                        else
                        {
                            float ty = Mathf.Clamp01((dy + troughHalfH) / (2f * troughHalfH));
                            Color troughCol = Color.Lerp(new Color(0.30f, 0.16f, 0.08f, 1f), new Color(0.18f, 0.09f, 0.04f, 1f), ty);
                            px[y * w + x] = troughCol;
                        }
                        continue;
                    }

                    if (sdOuter > -2.6f)
                    {
                        px[y * w + x] = new Color32(30, 14, 6, 255);
                    }
                    else if (sdOuter > -5.2f)
                    {
                        px[y * w + x] = (dy > 0f) ? new Color32(156, 104, 62, 255) : new Color32(60, 30, 14, 255);
                    }
                    else if (sdTrough < 2.4f)
                    {
                        px[y * w + x] = (dy < 0f) ? new Color32(142, 92, 52, 255) : new Color32(50, 24, 11, 255);
                    }
                    else
                    {
                        float woodShade = Mathf.Lerp(0.76f, 1.12f, Mathf.Clamp01((dy + bodyHalfH) / (2f * bodyHalfH)));
                        px[y * w + x] = new Color(
                            Mathf.Clamp01(0.42f * woodShade),
                            Mathf.Clamp01(0.24f * woodShade),
                            Mathf.Clamp01(0.13f * woodShade),
                            1f);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static float EvalOrnateBarOuterSdf(float dx, float ady, float halfTotalW, float bodyHalfW, float bodyHalfH)
        {
            float sdBody = SignedDistRoundedBox(dx, ady, bodyHalfW, bodyHalfH, 13f);

            float tipX = halfTotalW - 3.5f;
            float baseFinX = bodyHalfW - 6f;
            float span = Mathf.Max(1f, tipX - baseFinX);

            float sdFinial;
            if (dx <= tipX)
            {
                float t = Mathf.Clamp01((dx - baseFinX) / span);
                float curveH = bodyHalfH * 0.68f * Mathf.Pow(1f - t, 1.15f);
                float slope = -bodyHalfH * 0.68f * 1.15f * Mathf.Pow(Mathf.Max(0.02f, 1f - t), 0.15f) / span;
                float norm = Mathf.Sqrt(1f + slope * slope);
                sdFinial = (ady - curveH) / norm;
                if (dx < baseFinX)
                {
                    sdFinial = Mathf.Max(sdFinial, baseFinX - dx);
                }
            }
            else
            {
                sdFinial = Mathf.Sqrt((dx - tipX) * (dx - tipX) + ady * ady);
            }

            float k = 3.0f;
            float hBlend = Mathf.Clamp01(0.5f + 0.5f * (sdFinial - sdBody) / k);
            return Mathf.Lerp(sdFinial, sdBody, hBlend) - k * hBlend * (1f - hBlend);
        }

        /// <summary>
        /// Glossy rounded amber-orange progress bar fill capsule matching the warm glowing fill in the reference.
        /// </summary>
        private static Sprite CreateAmberProgressFillSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float halfW = w * 0.5f - 1f;
            float halfH = h * 0.5f - 1f;

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, halfH);
                    if (sd > 0f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (sd > -1.8f)
                    {
                        px[y * w + x] = new Color32(255, 206, 118, 255);
                        continue;
                    }

                    Color bottomCol = new Color(0.74f, 0.35f, 0.08f, 1f);
                    Color midCol = new Color(0.95f, 0.55f, 0.15f, 1f);
                    Color topGlow = new Color(1.00f, 0.81f, 0.40f, 1f);
                    Color c = ny < 0.55f
                        ? Color.Lerp(bottomCol, midCol, ny / 0.55f)
                        : Color.Lerp(midCol, topGlow, (ny - 0.55f) / 0.45f);
                    px[y * w + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(halfH, 4, halfH, 4));
        }

        /// <summary>
        /// Engraved horizontal parchment groove line with subtle downward center V-notch.
        /// </summary>
        private static Sprite CreateParchmentDividerSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            int midX = w / 2;
            int lineY = h - 4;
            int notchHalfW = 10;
            int notchDepth = 5;

            Color32 grooveDark = new Color32(146, 102, 54, 215);
            Color32 grooveLight = new Color32(250, 232, 188, 175);

            for (int x = 3; x < w - 3; x++)
            {
                int distMid = Mathf.Abs(x - midX);
                float edgeFade = Mathf.Clamp01(Mathf.Min(x - 3, (w - 3) - x) / 10f);
                int yCurve = lineY;
                if (distMid < notchHalfW)
                {
                    float nt = 1f - (float)distMid / notchHalfW;
                    yCurve = Mathf.RoundToInt(lineY - nt * notchDepth);
                }

                if (yCurve >= 1 && yCurve < h - 1)
                {
                    Color32 d = grooveDark; d.a = (byte)(d.a * edgeFade);
                    Color32 l = grooveLight; l.a = (byte)(l.a * edgeFade);
                    px[(yCurve + 1) * w + x] = d;
                    px[yCurve * w + x] = d;
                    px[(yCurve - 1) * w + x] = l;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// 4-pointed faceted golden XP star icon with dark brown engraved border (next to "10 XP").
        /// </summary>
        private static Sprite CreateFourPointXpStarSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            float cx = w * 0.5f;
            float cy = h * 0.5f;
            float outerR = w * 0.44f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x - cx) / outerR;
                    float dy = (y - cy) / outerR;
                    float metric = Mathf.Pow(Mathf.Abs(dx), 0.62f) + Mathf.Pow(Mathf.Abs(dy), 0.62f);
                    if (metric > 1.10f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (metric > 0.90f)
                    {
                        px[y * w + x] = new Color32(84, 44, 14, 255);
                        continue;
                    }

                    Color facetCol;
                    if (dx <= 0f && dy >= 0f) facetCol = new Color(1.00f, 0.95f, 0.56f, 1f);
                    else if (dx > 0f && dy >= 0f) facetCol = new Color(0.99f, 0.84f, 0.34f, 1f);
                    else if (dx <= 0f && dy < 0f) facetCol = new Color(0.96f, 0.78f, 0.28f, 1f);
                    else facetCol = new Color(0.88f, 0.60f, 0.16f, 1f);

                    float coreGlow = Mathf.Clamp01(1f - metric * 1.15f);
                    facetCol = Color.Lerp(facetCol, new Color(1f, 0.98f, 0.78f, 1f), coreGlow * 0.45f);
                    px[y * w + x] = facetCol;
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
    }
}
