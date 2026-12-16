using System;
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
    /// Carved medieval wood & pinned parchment 6-Card Order Board UI ("SİPARİŞ PANOSU"):
    /// - Mitered rustic wood notice-board frame with 4 stepped-out L-brackets & brass rivets
    /// - Dark walnut header bar with "SİPARİŞ PANOSU", "Teslim Edilen: X" counter & terracotta "Kapat [Esc]" button
    /// - Dark wooden plank backing with 3x2 grid of weathered aged-parchment order sheets
    /// - Each order card features a dark-wood customer header plaque pinned with 2 metallic tacks,
    ///   italic flavor note, per-item requirement rows (wheat ear / checkmark / dot icons + dark label + green/red count),
    ///   reward line ("Ödül: +38g • [4-point golden star]+11 XP"), and beveled green/gray/red action buttons.
    /// </summary>
    public class OrderBoardUI : MonoBehaviour, IModalUI
    {
        public static OrderBoardUI Instance { get; private set; }

        private static readonly Color32 InkEspresso = new Color32(46, 22, 8, 255);
        private static readonly Color32 InkFlavor = new Color32(66, 36, 16, 255);
        private static readonly Color32 CountReadyGreen = new Color32(34, 118, 38, 255);
        private static readonly Color32 CountMissingRed = new Color32(174, 34, 24, 255);
        private static readonly Color32 HeaderGold = new Color32(250, 206, 118, 255);

        private class OrderCardRefs
        {
            public GameObject Root;
            public TextMeshProUGUI CustomerText;
            public TextMeshProUGUI FlavorText;
            public RectTransform RequirementsContainer;
            public TextMeshProUGUI RewardGoldText;
            public TextMeshProUGUI RewardXpText;
            public Button DeliverButton;
            public Image DeliverBg;
            public TextMeshProUGUI DeliverLabel;
            public Button TrashButton;
            public GameObject CooldownOverlay;
            public TextMeshProUGUI CooldownText;
        }

        private GameObject _modalRoot;
        private TextMeshProUGUI _completedBadgeText;
        private TMP_FontAsset _sharedFont;
        private readonly OrderCardRefs[] _cards = new OrderCardRefs[OrderBoardManager.OrderSlotCount];
        private bool _isOpen;
        private float _cooldownUiTimer;

        public string WindowId => "OrderBoardUI";
        public bool IsOpen => _isOpen;

        // Cached SDF bold materials
        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials = new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached procedural sprites
        private static Sprite s_boardWoodFrameSprite;
        private static Sprite s_boardHeaderSprite;
        private static Sprite s_darkPlankBackSprite;
        private static Sprite s_orderParchmentSprite;
        private static Sprite s_cardPlaqueSprite;
        private static Sprite s_btnGreenSprite;
        private static Sprite s_btnGraySprite;
        private static Sprite s_btnRedSprite;
        private static Sprite s_closeRedSprite;
        private static Sprite s_xpStarSprite;
        private static Sprite s_miniWheatSprite;
        private static Sprite s_checkmarkSprite;
        private static Sprite s_dotBulletSprite;

        public static OrderBoardUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            OrderBoardUI existing = FindAnyObjectByType<OrderBoardUI>(FindObjectsInactive.Include);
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

            GameObject go = new GameObject("OrderBoardUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<OrderBoardUI>();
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

            if (OrderBoardManager.Instance != null)
            {
                OrderBoardManager.Instance.OnOrdersChanged -= RefreshAllCards;
            }
        }

        private void Update()
        {
            if (!_isOpen) return;

            _cooldownUiTimer += Time.unscaledDeltaTime;
            if (_cooldownUiTimer >= 0.25f)
            {
                _cooldownUiTimer = 0f;
                RefreshCooldownTimersOnly();
            }
        }

        public void OpenBoard()
        {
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
            OrderBoardManager mgr = OrderBoardManager.EnsureInstance();
            mgr.EnsureBoardHasPlayableOrders(notify: false);
            mgr.OnOrdersChanged -= RefreshAllCards;
            mgr.OnOrdersChanged += RefreshAllCards;

            _isOpen = true;
            transform.SetAsLastSibling();
            if (_modalRoot != null)
            {
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);
            }
            RefreshAllCards();
        }

        public void Close()
        {
            _isOpen = false;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        public void RefreshAllCards()
        {
            OrderBoardManager mgr = OrderBoardManager.EnsureInstance();
            if (mgr == null) return;

            if (_completedBadgeText != null)
            {
                _completedBadgeText.text = $"Teslim Edilen: {mgr.TotalCompletedOrders}";
            }

            for (int i = 0; i < _cards.Length; i++)
            {
                OrderCardRefs card = _cards[i];
                if (card == null) continue;

                FarmOrderEntry order = mgr.GetOrder(i);
                if (order == null || order.IsOnCooldown)
                {
                    if (card.CooldownOverlay != null) card.CooldownOverlay.SetActive(true);
                    if (card.CooldownText != null && order != null)
                    {
                        card.CooldownText.text = $"Yeni Sipariş Geliyor\n{FormatSeconds(order.CooldownRemainingSeconds)}";
                    }
                    if (card.DeliverButton != null) card.DeliverButton.interactable = false;
                    if (card.TrashButton != null) card.TrashButton.interactable = false;
                    continue;
                }

                if (card.CooldownOverlay != null) card.CooldownOverlay.SetActive(false);

                if (card.CustomerText != null) card.CustomerText.text = order.CustomerName;
                if (card.FlavorText != null) card.FlavorText.text = order.FlavorNote;

                bool allReady = mgr.CanFulfillOrder(i);

                RebuildCardRequirements(card.RequirementsContainer, order, mgr);

                if (card.RewardGoldText != null)
                {
                    card.RewardGoldText.text = $"Ödül: +{order.RewardGold}g";
                }
                if (card.RewardXpText != null)
                {
                    card.RewardXpText.text = $"+{order.RewardXP} XP";
                }

                if (card.DeliverButton != null)
                {
                    card.DeliverButton.interactable = allReady;
                }
                if (card.DeliverBg != null)
                {
                    card.DeliverBg.sprite = allReady ? s_btnGreenSprite : s_btnGraySprite;
                    card.DeliverBg.color = Color.white;
                }
                if (card.DeliverLabel != null)
                {
                    card.DeliverLabel.text = allReady ? "TESLİM ET" : "EKSİK";
                    card.DeliverLabel.color = allReady
                        ? new Color32(252, 240, 206, 255)
                        : new Color32(236, 228, 214, 240);
                }
                if (card.TrashButton != null)
                {
                    card.TrashButton.interactable = true;
                }
            }
        }

        private void RebuildCardRequirements(RectTransform container, FarmOrderEntry order, OrderBoardManager mgr)
        {
            if (container == null) return;

            for (int i = container.childCount - 1; i >= 0; i--)
            {
                Destroy(container.GetChild(i).gameObject);
            }

            if (order == null || order.Requirements == null) return;

            for (int r = 0; r < order.Requirements.Length; r++)
            {
                FarmOrderRequirement req = order.Requirements[r];
                if (req == null) continue;

                int owned = mgr.GetTotalOwnedCount(req.ItemId);
                bool ok = GameTestMode.UnlimitedResources || owned >= req.RequiredCount;

                GameObject row = new GameObject($"ReqRow_{r}", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
                row.transform.SetParent(container, false);
                LayoutElement rowLe = row.GetComponent<LayoutElement>();
                rowLe.preferredHeight = 23f;
                rowLe.minHeight = 23f;

                HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
                hlg.spacing = 6f;
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true;
                hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                // Icon: Wheat ear for wheat items; Checkmark when ready; Dot bullet when missing
                bool isWheatItem = IsWheatLikeItem(req.ItemId, req.DisplayName);
                Sprite iconSprite = isWheatItem ? s_miniWheatSprite : (ok ? s_checkmarkSprite : s_dotBulletSprite);

                GameObject iconGo = new GameObject("ReqIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                iconGo.transform.SetParent(row.transform, false);
                LayoutElement iconLe = iconGo.GetComponent<LayoutElement>();
                float iconSize = isWheatItem ? 18f : 14f;
                iconLe.preferredWidth = 18f;
                iconLe.preferredHeight = iconSize;
                iconLe.minWidth = 18f;
                iconLe.minHeight = iconSize;
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = iconSprite;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                // Item name in bold dark espresso + count colored green (ready) or crimson red (missing)
                TextMeshProUGUI itemNameTxt = CreateText(
                    row.transform,
                    "ReqName",
                    _sharedFont,
                    15.5f,
                    FontStyles.Bold,
                    InkEspresso,
                    TextAlignmentOptions.MidlineLeft,
                    0.13f);
                itemNameTxt.text = $"{req.DisplayName}:";
                itemNameTxt.textWrappingMode = TextWrappingModes.NoWrap;

                TextMeshProUGUI countTxt = CreateText(
                    row.transform,
                    "ReqCount",
                    _sharedFont,
                    15.5f,
                    FontStyles.Bold,
                    ok ? CountReadyGreen : CountMissingRed,
                    TextAlignmentOptions.MidlineLeft,
                    0.16f);
                countTxt.text = $"{owned}/{req.RequiredCount}";
                countTxt.textWrappingMode = TextWrappingModes.NoWrap;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate(container);
        }

        private static bool IsWheatLikeItem(string itemId, string displayName)
        {
            if (!string.IsNullOrEmpty(itemId) && itemId.IndexOf("wheat", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(displayName) && displayName.IndexOf("Buğday", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private void RefreshCooldownTimersOnly()
        {
            OrderBoardManager mgr = OrderBoardManager.Instance;
            if (mgr == null) return;

            for (int i = 0; i < _cards.Length; i++)
            {
                OrderCardRefs card = _cards[i];
                if (card == null || card.CooldownOverlay == null || !card.CooldownOverlay.activeSelf) continue;

                FarmOrderEntry order = mgr.GetOrder(i);
                if (order != null && order.IsOnCooldown && card.CooldownText != null)
                {
                    card.CooldownText.text = $"Yeni Sipariş Geliyor\n{FormatSeconds(order.CooldownRemainingSeconds)}";
                }
            }
        }

        private static string FormatSeconds(float seconds)
        {
            int total = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{total / 60:00}:{total % 60:00}";
        }

        private void BuildUI()
        {
            EnsureSpritesBuilt();
            _sharedFont = ResolveFont();

            RectTransform rootRt = GetComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);

            // Dim fullscreen backdrop
            _modalRoot = new GameObject("OrderBoardModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color32(14, 10, 7, 192);

            // Main Carved Wooden Notice Board Container
            GameObject boardGo = new GameObject("WoodenBoardFrame", typeof(RectTransform));
            boardGo.transform.SetParent(_modalRoot.transform, false);
            RectTransform boardRt = boardGo.GetComponent<RectTransform>();
            boardRt.anchorMin = new Vector2(0.5f, 0.5f);
            boardRt.anchorMax = new Vector2(0.5f, 0.5f);
            boardRt.pivot = new Vector2(0.5f, 0.5f);
            boardRt.sizeDelta = new Vector2(1018f, 626f);

            // Soft drop shadow behind board
            GameObject shadowGo = new GameObject("BoardDropShadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(boardGo.transform, false);
            RectTransform shadRt = shadowGo.GetComponent<RectTransform>();
            shadRt.anchorMin = Vector2.zero;
            shadRt.anchorMax = Vector2.one;
            shadRt.offsetMin = new Vector2(10f, -12f);
            shadRt.offsetMax = new Vector2(10f, -6f);
            Image shadImg = shadowGo.GetComponent<Image>();
            shadImg.color = new Color32(6, 4, 2, 160);
            shadImg.raycastTarget = false;

            // Interior clipped inside the carved wooden frame
            GameObject interiorGo = new GameObject("BoardInterior", typeof(RectTransform));
            interiorGo.transform.SetParent(boardGo.transform, false);
            Stretch(interiorGo.GetComponent<RectTransform>(), 22f, 22f, 22f, 22f);

            // Dark Wooden Plank Backing behind the 6 parchment cards
            GameObject backingGo = new GameObject("DarkPlankBacking", typeof(RectTransform), typeof(Image));
            backingGo.transform.SetParent(interiorGo.transform, false);
            Stretch(backingGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 58f);
            Image backingImg = backingGo.GetComponent<Image>();
            backingImg.sprite = s_darkPlankBackSprite;
            backingImg.type = Image.Type.Simple;
            backingImg.raycastTarget = false;

            // Top Dark Walnut Header Strip
            GameObject headerGo = new GameObject("BoardHeaderStrip", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(interiorGo.transform, false);
            RectTransform hdrRt = headerGo.GetComponent<RectTransform>();
            hdrRt.anchorMin = new Vector2(0f, 1f);
            hdrRt.anchorMax = new Vector2(1f, 1f);
            hdrRt.pivot = new Vector2(0.5f, 1f);
            hdrRt.anchoredPosition = Vector2.zero;
            hdrRt.sizeDelta = new Vector2(0f, 62f);
            Image hdrImg = headerGo.GetComponent<Image>();
            hdrImg.sprite = s_boardHeaderSprite;
            hdrImg.type = Image.Type.Simple;
            hdrImg.raycastTarget = false;

            // Title: "SİPARİŞ PANOSU"
            TextMeshProUGUI titleTmp = CreateText(
                headerGo.transform,
                "BoardTitle",
                _sharedFont,
                29f,
                FontStyles.Bold,
                HeaderGold,
                TextAlignmentOptions.MidlineLeft,
                0.20f);
            titleTmp.text = "SİPARİŞ PANOSU";
            titleTmp.outlineWidth = 0.20f;
            titleTmp.outlineColor = new Color32(24, 11, 4, 255);
            RectTransform tRt = titleTmp.rectTransform;
            tRt.anchorMin = new Vector2(0f, 0f);
            tRt.anchorMax = new Vector2(0.55f, 1f);
            tRt.offsetMin = new Vector2(18f, 6f);
            tRt.offsetMax = new Vector2(0f, -2f);

            // Completed Counter: "Teslim Edilen: 0"
            _completedBadgeText = CreateText(
                headerGo.transform,
                "CompletedBadge",
                _sharedFont,
                17.5f,
                FontStyles.Bold,
                new Color32(246, 224, 174, 255),
                TextAlignmentOptions.MidlineRight,
                0.15f);
            _completedBadgeText.outlineWidth = 0.16f;
            _completedBadgeText.outlineColor = new Color32(26, 12, 4, 255);
            RectTransform cRt = _completedBadgeText.rectTransform;
            cRt.anchorMin = new Vector2(0.50f, 0f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.offsetMin = new Vector2(0f, 6f);
            cRt.offsetMax = new Vector2(-128f, -2f);

            // Close Button: "Kapat [Esc]"
            Button closeBtn = CreateStyledButton(
                headerGo.transform,
                "CloseBtn",
                "Kapat [Esc]",
                _sharedFont,
                14.5f,
                s_closeRedSprite,
                new Color32(252, 238, 208, 255),
                out _,
                out _);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 0.5f);
            closeRt.anchorMax = new Vector2(1f, 0.5f);
            closeRt.pivot = new Vector2(1f, 0.5f);
            closeRt.anchoredPosition = new Vector2(-14f, 3f);
            closeRt.sizeDelta = new Vector2(104f, 36f);
            closeBtn.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });

            // 3x2 Grid of Pinned Aged-Parchment Order Cards
            GridLayoutGroup grid = backingGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(304f, 242f);
            grid.spacing = new Vector2(14f, 12f);
            grid.padding = new RectOffset(17, 17, 14, 14);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;

            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i] = BuildOrderCard(backingGo.transform, i, _sharedFont);
            }

            // Outer Carved Mitered Wood Frame Overlay (drawn on top with 4 stepped corner brackets & brass rivets)
            GameObject frameGo = new GameObject("CarvedWoodBoardFrameOverlay", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(boardGo.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = s_boardWoodFrameSprite;
            frameImg.type = Image.Type.Simple;
            frameImg.raycastTarget = false;
        }

        private OrderCardRefs BuildOrderCard(Transform parent, int slotIndex, TMP_FontAsset font)
        {
            // Aged Parchment Order Note Sheet
            GameObject cardGo = new GameObject($"OrderCard_{slotIndex}", typeof(RectTransform), typeof(Image));
            cardGo.transform.SetParent(parent, false);
            Image cardBg = cardGo.GetComponent<Image>();
            cardBg.sprite = s_orderParchmentSprite;
            cardBg.type = Image.Type.Simple;
            cardBg.raycastTarget = false;

            // Dark-Wood Customer Header Plaque with 2 metallic pin tacks
            GameObject headerGo = new GameObject("CustomerPlaque", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(cardGo.transform, false);
            RectTransform hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(0f, -6f);
            hRt.sizeDelta = new Vector2(-12f, 38f);
            Image headerImg = headerGo.GetComponent<Image>();
            headerImg.sprite = s_cardPlaqueSprite;
            headerImg.type = Image.Type.Simple;
            headerImg.raycastTarget = false;

            TextMeshProUGUI custTmp = CreateText(
                headerGo.transform,
                "CustomerName",
                font,
                18f,
                FontStyles.Bold,
                new Color32(252, 224, 152, 255),
                TextAlignmentOptions.Center,
                0.15f);
            custTmp.outlineWidth = 0.16f;
            custTmp.outlineColor = new Color32(26, 12, 4, 255);
            Stretch(custTmp.rectTransform, 16f, 2f, 16f, 2f);

            // Italic Flavor Note
            TextMeshProUGUI flavorTmp = CreateText(
                cardGo.transform,
                "FlavorNote",
                font,
                13.5f,
                FontStyles.Italic,
                InkFlavor,
                TextAlignmentOptions.TopLeft,
                0.08f);
            flavorTmp.textWrappingMode = TextWrappingModes.Normal;
            RectTransform fRt = flavorTmp.rectTransform;
            fRt.anchorMin = new Vector2(0f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0.5f, 1f);
            fRt.anchoredPosition = new Vector2(0f, -49f);
            fRt.sizeDelta = new Vector2(-24f, 32f);

            // Requirements Rows Container (structured icon + dark item label + green/red count)
            GameObject reqsGo = new GameObject("RequirementsRows", typeof(RectTransform), typeof(VerticalLayoutGroup));
            reqsGo.transform.SetParent(cardGo.transform, false);
            RectTransform reqsRt = reqsGo.GetComponent<RectTransform>();
            reqsRt.anchorMin = new Vector2(0f, 1f);
            reqsRt.anchorMax = new Vector2(1f, 1f);
            reqsRt.pivot = new Vector2(0.5f, 1f);
            reqsRt.anchoredPosition = new Vector2(0f, -79f);
            reqsRt.sizeDelta = new Vector2(-24f, 74f);
            VerticalLayoutGroup reqsVlg = reqsGo.GetComponent<VerticalLayoutGroup>();
            reqsVlg.spacing = 3f;
            reqsVlg.childAlignment = TextAnchor.UpperLeft;
            reqsVlg.childControlWidth = true;
            reqsVlg.childControlHeight = true;
            reqsVlg.childForceExpandWidth = true;
            reqsVlg.childForceExpandHeight = false;

            // Centered Reward Row: "Ödül: +38g • [4-point Gold Star] +11 XP"
            GameObject rewRowGo = new GameObject("RewardRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            rewRowGo.transform.SetParent(cardGo.transform, false);
            RectTransform rewRt = rewRowGo.GetComponent<RectTransform>();
            rewRt.anchorMin = new Vector2(0f, 0f);
            rewRt.anchorMax = new Vector2(1f, 0f);
            rewRt.pivot = new Vector2(0.5f, 0f);
            rewRt.anchoredPosition = new Vector2(0f, 52f);
            rewRt.sizeDelta = new Vector2(-18f, 24f);

            HorizontalLayoutGroup rewHlg = rewRowGo.GetComponent<HorizontalLayoutGroup>();
            rewHlg.spacing = 5f;
            rewHlg.childAlignment = TextAnchor.MiddleCenter;
            rewHlg.childControlWidth = true;
            rewHlg.childControlHeight = true;
            rewHlg.childForceExpandWidth = false;
            rewHlg.childForceExpandHeight = false;

            TextMeshProUGUI rewGoldTmp = CreateText(
                rewRowGo.transform,
                "RewardGold",
                font,
                16f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.15f);
            rewGoldTmp.textWrappingMode = TextWrappingModes.NoWrap;

            TextMeshProUGUI dotTmp = CreateText(
                rewRowGo.transform,
                "RewardDot",
                font,
                16f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.Center,
                0.15f);
            dotTmp.text = "•";
            dotTmp.textWrappingMode = TextWrappingModes.NoWrap;
            LayoutElement dotLe = dotTmp.gameObject.AddComponent<LayoutElement>();
            dotLe.preferredWidth = 10f;

            GameObject starGo = new GameObject("XpStarIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            starGo.transform.SetParent(rewRowGo.transform, false);
            LayoutElement starLe = starGo.GetComponent<LayoutElement>();
            starLe.preferredWidth = 20f;
            starLe.preferredHeight = 20f;
            starLe.minWidth = 20f;
            starLe.minHeight = 20f;
            Image starImg = starGo.GetComponent<Image>();
            starImg.sprite = s_xpStarSprite;
            starImg.preserveAspect = true;
            starImg.raycastTarget = false;

            TextMeshProUGUI rewXpTmp = CreateText(
                rewRowGo.transform,
                "RewardXp",
                font,
                16f,
                FontStyles.Bold,
                InkEspresso,
                TextAlignmentOptions.MidlineLeft,
                0.15f);
            rewXpTmp.textWrappingMode = TextWrappingModes.NoWrap;

            // Bottom Action Buttons Row: [TESLİM ET / EKSİK] + [ÇÖPE AT]
            int capturedSlot = slotIndex;
            Button deliverBtn = CreateStyledButton(
                cardGo.transform,
                "DeliverBtn",
                "TESLİM ET",
                font,
                15f,
                s_btnGreenSprite,
                new Color32(252, 240, 206, 255),
                out Image deliverBg,
                out TextMeshProUGUI deliverLbl);
            RectTransform dRt = deliverBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(0.60f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.anchoredPosition = new Vector2(11f, 11f);
            dRt.sizeDelta = new Vector2(-14f, 36f);
            deliverBtn.onClick.AddListener(() => OrderBoardManager.EnsureInstance().TryFulfillOrder(capturedSlot));

            Button trashBtn = CreateStyledButton(
                cardGo.transform,
                "TrashBtn",
                "ÇÖPE AT",
                font,
                14f,
                s_btnRedSprite,
                new Color32(252, 238, 208, 255),
                out _,
                out _);
            RectTransform trRt = trashBtn.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0.60f, 0f);
            trRt.anchorMax = new Vector2(1f, 0f);
            trRt.pivot = new Vector2(0f, 0f);
            trRt.anchoredPosition = new Vector2(3f, 11f);
            trRt.sizeDelta = new Vector2(-14f, 36f);
            trashBtn.onClick.AddListener(() => OrderBoardManager.EnsureInstance().TrashOrder(capturedSlot));

            // Cooldown Overlay when trashed
            GameObject cdGo = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
            cdGo.transform.SetParent(cardGo.transform, false);
            Stretch(cdGo.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
            cdGo.GetComponent<Image>().color = new Color32(46, 28, 15, 238);
            TextMeshProUGUI cdTmp = CreateText(
                cdGo.transform,
                "CooldownText",
                font,
                17f,
                FontStyles.Bold,
                new Color32(252, 224, 148, 255),
                TextAlignmentOptions.Center,
                0.15f);
            cdTmp.outlineWidth = 0.16f;
            cdTmp.outlineColor = new Color32(24, 11, 4, 255);
            Stretch(cdTmp.rectTransform, 14f, 14f, 14f, 14f);
            cdGo.SetActive(false);

            return new OrderCardRefs
            {
                Root = cardGo,
                CustomerText = custTmp,
                FlavorText = flavorTmp,
                RequirementsContainer = reqsRt,
                RewardGoldText = rewGoldTmp,
                RewardXpText = rewXpTmp,
                DeliverButton = deliverBtn,
                DeliverBg = deliverBg,
                DeliverLabel = deliverLbl,
                TrashButton = trashBtn,
                CooldownOverlay = cdGo,
                CooldownText = cdTmp
            };
        }

        private static Button CreateStyledButton(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            float fontSize,
            Sprite bgSprite,
            Color txtColor,
            out Image bgImg,
            out TextMeshProUGUI tmp)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.sprite = bgSprite;
            bgImg.type = Image.Type.Simple;
            bgImg.color = Color.white;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.04f, 1f);
            cb.pressedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
            cb.disabledColor = new Color(0.95f, 0.95f, 0.95f, 1f);
            btn.colors = cb;

            tmp = CreateText(go.transform, "Label", font, fontSize, FontStyles.Bold, txtColor, TextAlignmentOptions.Center, 0.14f);
            tmp.outlineWidth = 0.18f;
            tmp.outlineColor = new Color32(26, 14, 6, 240);
            Stretch(tmp.rectTransform, 6f, 2f, 6f, 2f);
            tmp.text = label;
            return btn;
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
            mat.name = $"{font.name}_OrderBoardBold_{bucket}";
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
        // PROCEDURAL ART SPRITES (Faithful to Order Board Reference)
        // =========================================================================

        private static void EnsureSpritesBuilt()
        {
            if (s_boardWoodFrameSprite != null) return;

            s_boardWoodFrameSprite = CreateMiteredWoodFrameSprite(1018, 626, 22, 4);
            s_boardHeaderSprite = CreateDarkWoodHeaderSprite(960, 68);
            s_darkPlankBackSprite = CreateDarkWoodPlankBackingSprite(512, 320);
            s_orderParchmentSprite = CreateOrderParchmentSheetSprite(320, 256);
            s_cardPlaqueSprite = CreateCardHeaderPlaqueSprite(304, 42);
            s_btnGreenSprite = CreateBeveledButtonSprite(200, 44,
                new Color(0.35f, 0.57f, 0.24f, 1f),
                new Color(0.20f, 0.39f, 0.14f, 1f),
                new Color(0.56f, 0.78f, 0.42f, 1f));
            s_btnGraySprite = CreateBeveledButtonSprite(200, 44,
                new Color(0.56f, 0.55f, 0.53f, 1f),
                new Color(0.38f, 0.37f, 0.36f, 1f),
                new Color(0.74f, 0.73f, 0.70f, 1f));
            s_btnRedSprite = CreateBeveledButtonSprite(140, 44,
                new Color(0.62f, 0.24f, 0.16f, 1f),
                new Color(0.42f, 0.13f, 0.09f, 1f),
                new Color(0.82f, 0.42f, 0.30f, 1f));
            s_closeRedSprite = CreateBeveledButtonSprite(128, 44,
                new Color(0.58f, 0.21f, 0.15f, 1f),
                new Color(0.38f, 0.12f, 0.08f, 1f),
                new Color(0.80f, 0.38f, 0.28f, 1f));
            s_xpStarSprite = CreateFourPointXpStarSprite(48, 48);
            s_miniWheatSprite = CreateMiniWheatSprite(40, 40);
            s_checkmarkSprite = CreateCheckmarkSprite(32, 32);
            s_dotBulletSprite = CreateDotBulletSprite(24, 24);
        }

        private static Sprite CreateMiteredWoodFrameSprite(int w, int h, int rail, int protrude)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            Color32 darkOutline = new Color32(28, 14, 6, 255);
            Color32 woodBase = new Color32(116, 68, 37, 255);
            Color32 woodLight = new Color32(168, 114, 68, 255);
            Color32 woodDark = new Color32(60, 31, 14, 255);
            Color32 bracketBase = new Color32(128, 78, 43, 255);
            Color32 bracketLight = new Color32(182, 126, 76, 255);

            int innerEdge = protrude + rail;
            int armH = innerEdge + 46;
            int armV = innerEdge + 40;

            float rivetX = protrude + rail * 0.44f;
            float rivetY = innerEdge + 16f;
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

                    if (minX + minY < 4)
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
                            if (sDist < 9)
                            {
                                byte a = (byte)Mathf.RoundToInt((1f - sDist / 9f) * 95f);
                                px[y * w + x] = new Color32(18, 9, 4, a);
                                continue;
                            }
                        }
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    bool onContour;
                    if (inCorner)
                    {
                        bool outerE = minX < 3 || minY < 3 || (minX + minY < 7);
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
                        ? (y * 0.42f + Mathf.Sin(x * 0.028f) * 2.2f)
                        : (x * 0.42f + Mathf.Sin(y * 0.028f) * 2.2f);
                    float grain = Mathf.Sin(gCoord) * 9f + Mathf.Sin(gCoord * 2.2f) * 3.8f;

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
                            col = Color.Lerp(col, woodDark, 0.35f);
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
                DrawRivet(px, w, h, rivets[r].x, rivets[r].y, 4.2f,
                    new Color(0.50f, 0.33f, 0.16f, 1f),
                    new Color(0.94f, 0.80f, 0.52f, 1f));
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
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
                    if (y < 2) { px[y * w + x] = new Color32(22, 10, 4, 255); continue; }
                    if (y < 5) { px[y * w + x] = new Color32(78, 44, 22, 255); continue; }
                    if (y < 8) { px[y * w + x] = new Color32(118, 70, 36, 255); continue; }
                    if (y < 10) { px[y * w + x] = new Color32(28, 13, 6, 255); continue; }

                    float g = Mathf.Sin(y * 0.6f + Mathf.Sin(x * 0.015f) * 2.5f) * 0.028f;
                    float shade = Mathf.Lerp(0.84f, 1.08f, ny);
                    if (y > h - 6) shade *= 0.68f;

                    px[y * w + x] = new Color(
                        Mathf.Clamp01(0.26f * shade + g),
                        Mathf.Clamp01(0.14f * shade + g * 0.7f),
                        Mathf.Clamp01(0.08f * shade + g * 0.5f),
                        1f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateDarkWoodPlankBackingSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            int plankH = h / 5;

            for (int y = 0; y < h; y++)
            {
                int localY = y % plankH;
                bool plankSeam = localY < 2;
                for (int x = 0; x < w; x++)
                {
                    if (plankSeam)
                    {
                        px[y * w + x] = new Color32(24, 12, 5, 255);
                        continue;
                    }

                    float g = Mathf.Sin(y * 0.55f + Mathf.Sin(x * 0.025f) * 2.6f) * 0.024f
                            + Mathf.Sin(y * 1.45f + x * 0.01f) * 0.010f;
                    float nx = Mathf.Abs((float)x / (w - 1) - 0.5f) * 2f;
                    float ny = Mathf.Abs((float)y / (h - 1) - 0.5f) * 2f;
                    float vig = 1f - 0.24f * Mathf.Clamp01(Mathf.Max(nx, ny));

                    px[y * w + x] = new Color(
                        Mathf.Clamp01((0.23f + g) * vig),
                        Mathf.Clamp01((0.13f + g * 0.7f) * vig),
                        Mathf.Clamp01((0.07f + g * 0.5f) * vig),
                        1f);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateOrderParchmentSheetSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];

            Color centerCol = new Color(0.95f, 0.85f, 0.65f, 1f);
            Color edgeCol = new Color(0.78f, 0.59f, 0.35f, 1f);

            for (int y = 0; y < h; y++)
            {
                float ny = (float)y / (h - 1);
                for (int x = 0; x < w; x++)
                {
                    float nx = (float)x / (w - 1);

                    // Subtle weathered paper edge & soft bottom-right drop shadow onto dark wood backing
                    int padL = 2;
                    int padR = 5;
                    int padB = 5;
                    int padT = 2;

                    // Tiny authentic paper edge nick along bottom/top edges
                    bool nick = (y < padB + 4 && Mathf.Abs(x - w * 0.76f) < 3) || (y > h - padT - 4 && Mathf.Abs(x - w * 0.28f) < 2);

                    bool insidePaper = x >= padL && x <= w - 1 - padR && y >= padB && y <= h - 1 - padT && !nick;
                    if (!insidePaper)
                    {
                        // Soft drop shadow offset right & down
                        bool inShadow = x >= padL + 3 && x <= w - 1 && y >= 0 && y <= h - 1 - padT - 2;
                        if (inShadow)
                        {
                            px[y * w + x] = new Color32(12, 6, 3, 140);
                        }
                        else
                        {
                            px[y * w + x] = new Color32(0, 0, 0, 0);
                        }
                        continue;
                    }

                    bool onEdge = x < padL + 2 || x > w - 1 - padR - 2 || y < padB + 2 || y > h - 1 - padT - 2;
                    if (onEdge)
                    {
                        px[y * w + x] = new Color32(72, 42, 18, 255);
                        continue;
                    }

                    float edgeX = Mathf.Min(nx, 1f - nx) * 2f;
                    float edgeY = Mathf.Min(ny, 1f - ny) * 2f;
                    float vig = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Min(edgeX, edgeY) / 0.28f));

                    float mottle = (Mathf.Sin(x * 0.05f + y * 0.035f) * Mathf.Cos(y * 0.055f - x * 0.025f)) * 0.017f;
                    Color c = Color.Lerp(edgeCol, centerCol, vig);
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

        private static Sprite CreateCardHeaderPlaqueSprite(int w, int h)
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
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, 5f);
                    if (sd > 0f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (sd > -2.2f)
                    {
                        px[y * w + x] = new Color32(28, 13, 5, 255);
                    }
                    else if (sd > -4.4f)
                    {
                        px[y * w + x] = (y > cy) ? new Color32(126, 78, 42, 255) : new Color32(58, 30, 14, 255);
                    }
                    else
                    {
                        float g = Mathf.Sin(y * 0.7f + Mathf.Sin(x * 0.03f) * 2f) * 0.025f;
                        float s = Mathf.Lerp(0.84f, 1.08f, ny);
                        px[y * w + x] = new Color(
                            Mathf.Clamp01(0.32f * s + g),
                            Mathf.Clamp01(0.18f * s + g * 0.7f),
                            Mathf.Clamp01(0.10f * s + g * 0.5f),
                            1f);
                    }
                }
            }

            // Two small dark-steel mounting pin tacks at top-left & top-right corners (matching reference!)
            DrawRivet(px, w, h, 10f, h - 9f, 3.2f,
                new Color(0.28f, 0.24f, 0.20f, 1f),
                new Color(0.82f, 0.78f, 0.72f, 1f));
            DrawRivet(px, w, h, w - 11f, h - 9f, 3.2f,
                new Color(0.28f, 0.24f, 0.20f, 1f),
                new Color(0.82f, 0.78f, 0.72f, 1f));

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateBeveledButtonSprite(int w, int h, Color topCol, Color botCol, Color rimLight)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            float cx = w * 0.5f;
            float cy = h * 0.5f + 1f;
            float halfW = w * 0.5f - 2f;
            float halfH = h * 0.5f - 3f;

            for (int y = 0; y < h; y++)
            {
                float ny = Mathf.Clamp01((float)y / (h - 1));
                for (int x = 0; x < w; x++)
                {
                    float sd = SignedDistRoundedBox(x - cx, y - cy, halfW, halfH, 7f);
                    if (sd > 0f)
                    {
                        float sdShad = SignedDistRoundedBox(x - cx, y - (cy - 2.5f), halfW, halfH, 7f);
                        if (sdShad < 2.5f)
                        {
                            byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(1f - (sdShad + 0.5f) / 3f) * 95f);
                            px[y * w + x] = new Color32(28, 14, 6, a);
                        }
                        else px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    if (sd > -2.4f)
                    {
                        px[y * w + x] = new Color32(34, 17, 8, 255);
                    }
                    else if (sd > -4.6f)
                    {
                        px[y * w + x] = (y > cy) ? rimLight : Color.Lerp(botCol, Color.black, 0.35f);
                    }
                    else
                    {
                        px[y * w + x] = Color.Lerp(botCol, topCol, ny);
                    }
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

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
                    if (metric > 1.12f)
                    {
                        px[y * w + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }
                    if (metric > 0.90f)
                    {
                        px[y * w + x] = new Color32(84, 44, 14, 255);
                        continue;
                    }

                    Color facet;
                    if (dx <= 0f && dy >= 0f) facet = new Color(1.00f, 0.95f, 0.56f, 1f);
                    else if (dx > 0f && dy >= 0f) facet = new Color(0.99f, 0.84f, 0.34f, 1f);
                    else if (dx <= 0f && dy < 0f) facet = new Color(0.96f, 0.78f, 0.28f, 1f);
                    else facet = new Color(0.88f, 0.60f, 0.16f, 1f);

                    float glow = Mathf.Clamp01(1f - metric * 1.15f);
                    px[y * w + x] = Color.Lerp(facet, new Color(1f, 0.98f, 0.78f, 1f), glow * 0.45f);
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateMiniWheatSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            Color32 outline = new Color32(58, 30, 10, 255);
            Color32 goldLight = new Color32(244, 198, 92, 255);
            Color32 goldDark = new Color32(154, 96, 28, 255);

            for (float t = 0f; t <= 1f; t += 0.02f)
            {
                float sx = Mathf.Lerp(6f, 32f, t);
                float sy = Mathf.Lerp(6f, 32f, t);
                DrawCircle(px, w, h, sx, sy, 1.5f, outline);
            }

            for (int k = 0; k < 4; k++)
            {
                float t = 0.28f + k * 0.18f;
                float bx = Mathf.Lerp(6f, 32f, t);
                float by = Mathf.Lerp(6f, 32f, t);
                DrawKernel(px, w, h, bx - 3.0f, by + 3.5f, 4.4f, 2.2f, 68f, outline, goldLight, goldDark);
                DrawKernel(px, w, h, bx + 3.5f, by - 3.0f, 4.4f, 2.2f, 18f, outline, goldLight, goldDark);
            }
            DrawKernel(px, w, h, 32f, 32f, 4.4f, 2.1f, 45f, outline, goldLight, goldDark);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateCheckmarkSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);

            Color32 col = new Color32(68, 38, 16, 255);
            DrawThickSegment(px, w, h, new Vector2(5f, 15f), new Vector2(12f, 8f), 2.6f, col);
            DrawThickSegment(px, w, h, new Vector2(12f, 8f), new Vector2(27f, 24f), 2.6f, col);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateDotBulletSprite(int w, int h)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color32[] px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);
            DrawCircle(px, w, h, w * 0.5f, h * 0.5f, 3.6f, new Color32(58, 30, 12, 255));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void DrawRivet(Color32[] px, int w, int h, float cx, float cy, float radius, Color darkC, Color specC)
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
                            px[y * w + x] = new Color32(28, 14, 6, 255);
                        }
                        else
                        {
                            float spec = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(dx, dy), new Vector2(-1.0f, 1.0f)) / (radius * 1.4f));
                            px[y * w + x] = Color.Lerp(darkC, specC, spec);
                        }
                    }
                }
            }
        }

        private static void DrawCircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 col)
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

        private static void DrawKernel(Color32[] px, int w, int h, float cx, float cy, float rx, float ry, float deg, Color32 outline, Color32 lightCol, Color32 darkCol)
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
                        px[y * w + x] = dist > 0.76f
                            ? outline
                            : (Color32)Color.Lerp(darkCol, lightCol, Mathf.Clamp01(0.5f + (ly / ry) * 0.45f));
                    }
                }
            }
        }

        private static void DrawThickSegment(Color32[] px, int w, int h, Vector2 a, Vector2 b, float radius, Color32 col)
        {
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(1e-5f, Vector2.Dot(ab, ab));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - radius - 1));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + radius + 1));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - radius - 1));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + radius + 1));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x, y);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
                    float d = Vector2.Distance(p, a + ab * t);
                    if (d <= radius) px[y * w + x] = col;
                }
            }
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
