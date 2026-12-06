using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Phase 5 Cozy Rustic 6-Card Order Board UI ("SİPARİŞ PANOSU"):
    /// Displays 6 village order cards with live Inventory+Silo+Barn stock checks,
    /// Gold + XP rewards, [TESLİM ET] delivery, and [ÇÖPE AT] with live 90s refresh timers.
    /// </summary>
    public class OrderBoardUI : MonoBehaviour, IModalUI
    {
        public static OrderBoardUI Instance { get; private set; }

        private class OrderCardRefs
        {
            public GameObject Root;
            public TextMeshProUGUI CustomerText;
            public TextMeshProUGUI FlavorText;
            public TextMeshProUGUI RequirementsText;
            public TextMeshProUGUI RewardText;
            public Button DeliverButton;
            public Image DeliverBg;
            public TextMeshProUGUI DeliverLabel;
            public Button TrashButton;
            public GameObject CooldownOverlay;
            public TextMeshProUGUI CooldownText;
        }

        private GameObject _modalRoot;
        private TextMeshProUGUI _completedBadgeText;
        private readonly OrderCardRefs[] _cards = new OrderCardRefs[OrderBoardManager.OrderSlotCount];
        private bool _isOpen;
        private float _cooldownUiTimer;

        public string WindowId => "OrderBoardUI";
        public bool IsOpen => _isOpen;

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

            // Update countdown labels smoothly once per 0.25s while board is open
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
            mgr.OnOrdersChanged -= RefreshAllCards;
            mgr.OnOrdersChanged += RefreshAllCards;

            _isOpen = true;
            if (_modalRoot != null) _modalRoot.SetActive(true);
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

                if (card.RequirementsText != null)
                {
                    System.Text.StringBuilder sb = new System.Text.StringBuilder();
                    for (int r = 0; r < order.Requirements.Length; r++)
                    {
                        FarmOrderRequirement req = order.Requirements[r];
                        if (req == null) continue;
                        int owned = mgr.GetTotalOwnedCount(req.ItemId);
                        bool ok = GameTestMode.UnlimitedResources || owned >= req.RequiredCount;
                        string hex = ok ? "#2C6B2F" : "#9E2A22";
                        string mark = ok ? "✓" : "•";
                        if (r > 0) sb.Append('\n');
                        sb.Append($"<color={hex}>{mark} {req.DisplayName}: {owned}/{req.RequiredCount}</color>");
                    }
                    card.RequirementsText.text = sb.ToString();
                }

                if (card.RewardText != null)
                {
                    card.RewardText.text = $"Ödül: +{order.RewardGold}g   •   +{order.RewardXP} XP";
                }

                if (card.DeliverButton != null)
                {
                    card.DeliverButton.interactable = allReady;
                }
                if (card.DeliverBg != null)
                {
                    card.DeliverBg.color = allReady
                        ? new Color32(62, 134, 58, 255)
                        : new Color32(138, 126, 108, 235);
                }
                if (card.DeliverLabel != null)
                {
                    card.DeliverLabel.text = allReady ? "TESLİM ET" : "EKSİK";
                }
                if (card.TrashButton != null)
                {
                    card.TrashButton.interactable = true;
                }
            }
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
            RectTransform rootRt = GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            TMP_FontAsset font = ResolveFont();

            // Dim fullscreen backdrop
            _modalRoot = new GameObject("OrderBoardModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            RectTransform bgRt = _modalRoot.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _modalRoot.GetComponent<Image>().color = new Color32(16, 12, 8, 178);

            // Main Wooden Notice Board Frame
            GameObject boardGo = new GameObject("WoodenBoardFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
            boardGo.transform.SetParent(_modalRoot.transform, false);
            RectTransform boardRt = boardGo.GetComponent<RectTransform>();
            boardRt.anchorMin = new Vector2(0.5f, 0.5f);
            boardRt.anchorMax = new Vector2(0.5f, 0.5f);
            boardRt.pivot = new Vector2(0.5f, 0.5f);
            boardRt.sizeDelta = new Vector2(960f, 610f);
            boardGo.GetComponent<Image>().color = new Color32(96, 62, 34, 252);
            Outline boardOut = boardGo.GetComponent<Outline>();
            boardOut.effectColor = new Color32(232, 184, 86, 255);
            boardOut.effectDistance = new Vector2(3f, -3f);

            // Inner corkboard surface
            GameObject corkGo = new GameObject("CorkSurface", typeof(RectTransform), typeof(Image));
            corkGo.transform.SetParent(boardGo.transform, false);
            RectTransform corkRt = corkGo.GetComponent<RectTransform>();
            corkRt.anchorMin = Vector2.zero;
            corkRt.anchorMax = Vector2.one;
            corkRt.offsetMin = new Vector2(18f, 18f);
            corkRt.offsetMax = new Vector2(-18f, -68f);
            corkGo.GetComponent<Image>().color = new Color32(132, 92, 54, 255);

            // Header bar
            TextMeshProUGUI titleTmp = CreateText(boardGo.transform, "BoardTitle", font, 26f, FontStyles.Bold, new Color32(252, 224, 132, 255), TextAlignmentOptions.MidlineLeft);
            titleTmp.text = "SİPARİŞ PANOSU";
            RectTransform tRt = titleTmp.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(0.55f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(24f, -14f);
            tRt.sizeDelta = new Vector2(0f, 44f);

            _completedBadgeText = CreateText(boardGo.transform, "CompletedBadge", font, 16f, FontStyles.Bold, new Color32(240, 226, 192, 255), TextAlignmentOptions.MidlineRight);
            RectTransform cRt = _completedBadgeText.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.55f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-118f, -16f);
            cRt.sizeDelta = new Vector2(-20f, 40f);

            // Close button
            Button closeBtn = CreateButton(boardGo.transform, "CloseBtn", "Kapat [Esc]", font, 14f, new Color32(156, 52, 42, 255), Color.white, out _, out _);
            RectTransform closeRt = closeBtn.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-18f, -16f);
            closeRt.sizeDelta = new Vector2(92f, 38f);
            closeBtn.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });

            // 3x2 Grid of Order Cards
            GridLayoutGroup grid = corkGo.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(288f, 240f);
            grid.spacing = new Vector2(16f, 16f);
            grid.padding = new RectOffset(14, 14, 14, 14);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;

            for (int i = 0; i < _cards.Length; i++)
            {
                _cards[i] = BuildOrderCard(corkGo.transform, i, font);
            }
        }

        private OrderCardRefs BuildOrderCard(Transform parent, int slotIndex, TMP_FontAsset font)
        {
            GameObject cardGo = new GameObject($"OrderCard_{slotIndex}", typeof(RectTransform), typeof(Image), typeof(Outline));
            cardGo.transform.SetParent(parent, false);
            cardGo.GetComponent<Image>().color = new Color32(248, 236, 206, 252);
            Outline outline = cardGo.GetComponent<Outline>();
            outline.effectColor = new Color32(84, 52, 24, 245);
            outline.effectDistance = new Vector2(2f, -2f);

            // Customer Header Strip
            GameObject headerGo = new GameObject("Header", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(cardGo.transform, false);
            RectTransform hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = Vector2.zero;
            hRt.sizeDelta = new Vector2(0f, 34f);
            headerGo.GetComponent<Image>().color = new Color32(86, 54, 28, 255);

            TextMeshProUGUI custTmp = CreateText(headerGo.transform, "CustomerName", font, 15.5f, FontStyles.Bold, new Color32(252, 224, 134, 255), TextAlignmentOptions.Center);
            Stretch(custTmp.rectTransform, 8f, 0f, 8f, 0f);

            // Flavor note
            TextMeshProUGUI flavorTmp = CreateText(cardGo.transform, "FlavorNote", font, 12f, FontStyles.Italic, new Color32(104, 72, 42, 255), TextAlignmentOptions.TopLeft);
            flavorTmp.textWrappingMode = TextWrappingModes.Normal;
            RectTransform fRt = flavorTmp.rectTransform;
            fRt.anchorMin = new Vector2(0f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0.5f, 1f);
            fRt.anchoredPosition = new Vector2(0f, -40f);
            fRt.sizeDelta = new Vector2(-20f, 32f);

            // Requirements list
            TextMeshProUGUI reqTmp = CreateText(cardGo.transform, "Requirements", font, 14.5f, FontStyles.Bold, new Color32(50, 32, 16, 255), TextAlignmentOptions.TopLeft);
            reqTmp.textWrappingMode = TextWrappingModes.Normal;
            RectTransform rRt = reqTmp.rectTransform;
            rRt.anchorMin = new Vector2(0f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(0.5f, 1f);
            rRt.anchoredPosition = new Vector2(0f, -76f);
            rRt.sizeDelta = new Vector2(-20f, 76f);

            // Reward banner
            TextMeshProUGUI rewTmp = CreateText(cardGo.transform, "Reward", font, 13.5f, FontStyles.Bold, new Color32(154, 96, 18, 255), TextAlignmentOptions.Center);
            RectTransform wRt = rewTmp.rectTransform;
            wRt.anchorMin = new Vector2(0f, 0f);
            wRt.anchorMax = new Vector2(1f, 0f);
            wRt.pivot = new Vector2(0.5f, 0f);
            wRt.anchoredPosition = new Vector2(0f, 52f);
            wRt.sizeDelta = new Vector2(-16f, 24f);

            // Action buttons row
            int capturedSlot = slotIndex;
            Button deliverBtn = CreateButton(cardGo.transform, "DeliverBtn", "TESLİM ET", font, 14f, new Color32(62, 134, 58, 255), Color.white, out Image deliverBg, out TextMeshProUGUI deliverLbl);
            RectTransform dRt = deliverBtn.GetComponent<RectTransform>();
            dRt.anchorMin = new Vector2(0f, 0f);
            dRt.anchorMax = new Vector2(0.64f, 0f);
            dRt.pivot = new Vector2(0f, 0f);
            dRt.anchoredPosition = new Vector2(10f, 10f);
            dRt.sizeDelta = new Vector2(-14f, 36f);
            deliverBtn.onClick.AddListener(() => OrderBoardManager.EnsureInstance().TryFulfillOrder(capturedSlot));

            Button trashBtn = CreateButton(cardGo.transform, "TrashBtn", "ÇÖPE AT", font, 12.5f, new Color32(152, 66, 48, 255), Color.white, out _, out _);
            RectTransform trRt = trashBtn.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0.64f, 0f);
            trRt.anchorMax = new Vector2(1f, 0f);
            trRt.pivot = new Vector2(0f, 0f);
            trRt.anchoredPosition = new Vector2(4f, 10f);
            trRt.sizeDelta = new Vector2(-14f, 36f);
            trashBtn.onClick.AddListener(() => OrderBoardManager.EnsureInstance().TrashOrder(capturedSlot));

            // Cooldown overlay when trashed
            GameObject cdGo = new GameObject("CooldownOverlay", typeof(RectTransform), typeof(Image));
            cdGo.transform.SetParent(cardGo.transform, false);
            Stretch(cdGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            cdGo.GetComponent<Image>().color = new Color32(62, 44, 28, 232);
            TextMeshProUGUI cdTmp = CreateText(cdGo.transform, "CooldownText", font, 16f, FontStyles.Bold, new Color32(252, 224, 138, 255), TextAlignmentOptions.Center);
            Stretch(cdTmp.rectTransform, 14f, 14f, 14f, 14f);
            cdGo.SetActive(false);

            return new OrderCardRefs
            {
                Root = cardGo,
                CustomerText = custTmp,
                FlavorText = flavorTmp,
                RequirementsText = reqTmp,
                RewardText = rewTmp,
                DeliverButton = deliverBtn,
                DeliverBg = deliverBg,
                DeliverLabel = deliverLbl,
                TrashButton = trashBtn,
                CooldownOverlay = cdGo,
                CooldownText = cdTmp
            };
        }

        private static Button CreateButton(
            Transform parent,
            string name,
            string label,
            TMP_FontAsset font,
            float fontSize,
            Color bgColor,
            Color txtColor,
            out Image bgImg,
            out TextMeshProUGUI tmp)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.color = bgColor;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;

            tmp = CreateText(go.transform, "Label", font, fontSize, FontStyles.Bold, txtColor, TextAlignmentOptions.Center);
            Stretch(tmp.rectTransform, 4f, 2f, 4f, 2f);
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
            TextAlignmentOptions align)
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
            return tmp;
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
    }
}
