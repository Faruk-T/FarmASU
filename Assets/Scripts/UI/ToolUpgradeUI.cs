using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Rustic Blacksmith Tool Upgrade Modal ("Demirci Atölyesi — Alet Yükseltme"):
    /// Displays all 5 core tools (Çapa, Sulama Matarası, Orak, Balta, Kazma), their current metallic tier,
    /// next-tier AoE/speed/capacity/durability upgrades, live Gold/Kalas/Cıvata balance, and one-click forging.
    /// </summary>
    public class ToolUpgradeUI : MonoBehaviour, IModalUI
    {
        public static ToolUpgradeUI Instance { get; private set; }

        private static readonly Color32 WoodDarkBg     = new Color32(62, 36, 18, 250);
        private static readonly Color32 WoodHeaderBg   = new Color32(46, 26, 12, 255);
        private static readonly Color32 ParchmentBg    = new Color32(238, 222, 188, 255);
        private static readonly Color32 RowCardBg      = new Color32(248, 238, 214, 255);
        private static readonly Color32 GoldBorder     = new Color32(214, 166, 78, 255);
        private static readonly Color32 InkDark        = new Color32(44, 26, 12, 255);
        private static readonly Color32 InkMuted       = new Color32(102, 74, 48, 255);
        private static readonly Color32 ForgeBtnGreen  = new Color32(52, 134, 62, 255);
        private static readonly Color32 ForgeBtnLocked = new Color32(126, 114, 98, 230);
        private static readonly Color32 CloseBtnRed    = new Color32(154, 46, 36, 255);

        private GameObject _root;
        private TextMeshProUGUI _walletText;
        private TextMeshProUGUI _materialsText;
        private ToolRowRefs[] _rows;

        private sealed class ToolRowRefs
        {
            public string ToolId;
            public Image IconImg;
            public Image TierPillBg;
            public TextMeshProUGUI TierPillText;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI CurrentDescText;
            public TextMeshProUGUI NextBenefitText;
            public TextMeshProUGUI CostText;
            public Button UpgradeBtn;
            public Image UpgradeBtnBg;
            public TextMeshProUGUI UpgradeBtnText;
        }

        public string WindowId => "ToolUpgradeUI";
        public bool IsOpen => _root != null && _root.activeSelf;

        public static ToolUpgradeUI EnsureCreated()
        {
            if (Instance != null) return Instance;
            ToolUpgradeUI existing = FindAnyObjectByType<ToolUpgradeUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = ResolveBestCanvas();
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("ToolUpgradeUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Instance = go.AddComponent<ToolUpgradeUI>();
            Instance.BuildUI();
            go.SetActive(false);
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
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            ToolUpgradeManager.EnsureInstance();
            if (_root == null) BuildUI();
            if (_root != null)
            {
                _root.SetActive(true);
                _root.transform.SetAsLastSibling();
            }
            RefreshAllRows();
        }

        public void Close()
        {
            if (_root != null) _root.SetActive(false);
        }

        private void BuildUI()
        {
            _root = gameObject;
            TMP_FontAsset sharedFont = ResolveFont();

            // Dim scrim behind modal
            Image scrim = _root.AddComponent<Image>();
            scrim.color = new Color32(18, 12, 8, 178);

            // Center beveled wood frame (960 x 628)
            GameObject frame = CreateUI("BlacksmithFrame", _root.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(960f, 628f);
            Image fImg = frame.AddComponent<Image>();
            fImg.color = WoodDarkBg;
            Outline fOut = frame.AddComponent<Outline>();
            fOut.effectColor = GoldBorder;
            fOut.effectDistance = new Vector2(3f, -3f);
            Shadow fSh = frame.AddComponent<Shadow>();
            fSh.effectColor = new Color32(0, 0, 0, 170);
            fSh.effectDistance = new Vector2(0f, -8f);

            // Header bar
            GameObject header = CreateUI("Header", frame.transform);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 72f);
            header.AddComponent<Image>().color = WoodHeaderBg;

            TextMeshProUGUI title = CreateTMP("Title", header.transform, sharedFont,
                "DEMİRCİ ATÖLYESİ — ALET YÜKSELTME", 23f, FontStyles.Bold, new Color32(252, 224, 152, 255), TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(title.rectTransform, new Vector2(0f, 0f), new Vector2(0.58f, 1f), new Vector2(24f, 0f), new Vector2(0f, 0f));

            _walletText = CreateTMP("Wallet", header.transform, sharedFont,
                "Kasa: 0$", 17f, FontStyles.Bold, new Color32(255, 224, 118, 255), TextAlignmentOptions.MidlineRight);
            SetAnchorOffset(_walletText.rectTransform, new Vector2(0.52f, 0.5f), new Vector2(0.83f, 1f), new Vector2(0f, -4f), new Vector2(-10f, -4f));

            _materialsText = CreateTMP("Materials", header.transform, sharedFont,
                "Kalas: 0 • Cıvata: 0", 14f, FontStyles.Bold, new Color32(216, 204, 182, 255), TextAlignmentOptions.MidlineRight);
            SetAnchorOffset(_materialsText.rectTransform, new Vector2(0.52f, 0f), new Vector2(0.83f, 0.52f), new Vector2(0f, 4f), new Vector2(-10f, 2f));

            // Close button
            GameObject closeGo = CreateUI("CloseBtn", header.transform);
            RectTransform cRt = closeGo.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 0.5f);
            cRt.anchorMax = new Vector2(1f, 0.5f);
            cRt.pivot = new Vector2(1f, 0.5f);
            cRt.anchoredPosition = new Vector2(-16f, 0f);
            cRt.sizeDelta = new Vector2(128f, 42f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = CloseBtnRed;
            Outline cOut = closeGo.AddComponent<Outline>();
            cOut.effectColor = GoldBorder;
            cOut.effectDistance = new Vector2(1.5f, -1.5f);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });
            TextMeshProUGUI cLbl = CreateTMP("CloseLabel", closeGo.transform, sharedFont, "Kapat [Esc]", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(cLbl.rectTransform);

            // Inner parchment body
            GameObject body = CreateUI("ParchmentBody", frame.transform);
            SetAnchorOffset(body.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(16f, 16f), new Vector2(-16f, -84f));
            body.AddComponent<Image>().color = ParchmentBg;

            VerticalLayoutGroup vlg = body.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = true;

            string[] ids = ToolUpgradeManager.UpgradableToolIds;
            _rows = new ToolRowRefs[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                _rows[i] = BuildToolRow(body.transform, sharedFont, ids[i]);
            }
        }

        private ToolRowRefs BuildToolRow(Transform parent, TMP_FontAsset font, string toolId)
        {
            ToolRowRefs r = new ToolRowRefs { ToolId = toolId };

            GameObject rowGo = CreateUI($"Row_{toolId}", parent);
            Image rowBg = rowGo.AddComponent<Image>();
            rowBg.color = RowCardBg;
            Outline rOut = rowGo.AddComponent<Outline>();
            rOut.effectColor = new Color32(168, 134, 88, 220);
            rOut.effectDistance = new Vector2(1.5f, -1.5f);

            // Icon frame (left)
            GameObject iconSlot = CreateUI("IconSlot", rowGo.transform);
            RectTransform iRt = iconSlot.GetComponent<RectTransform>();
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(14f, 0f);
            iRt.sizeDelta = new Vector2(68f, 68f);
            iconSlot.AddComponent<Image>().color = new Color32(72, 46, 26, 225);

            GameObject iconChild = CreateUI("Icon", iconSlot.transform);
            SetAnchorOffset(iconChild.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            r.IconImg = iconChild.AddComponent<Image>();
            r.IconImg.preserveAspect = true;
            r.IconImg.raycastTarget = false;

            // Tool title + tier pill
            r.TitleText = CreateTMP("ToolName", rowGo.transform, font, ToolUpgradeManager.GetToolTurkishName(toolId), 19f, FontStyles.Bold, InkDark, TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(r.TitleText.rectTransform, new Vector2(0f, 0.56f), new Vector2(0.32f, 0.94f), new Vector2(96f, 0f), Vector2.zero);

            GameObject pill = CreateUI("TierPill", rowGo.transform);
            RectTransform pRt = pill.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0.14f);
            pRt.anchorMax = new Vector2(0f, 0.50f);
            pRt.pivot = new Vector2(0f, 0.5f);
            pRt.anchoredPosition = new Vector2(96f, 0f);
            pRt.sizeDelta = new Vector2(106f, 0f);
            r.TierPillBg = pill.AddComponent<Image>();
            r.TierPillBg.color = ToolUpgradeManager.GetTierBadgeColor(ToolTier.Standard);
            r.TierPillText = CreateTMP("TierText", pill.transform, font, "Standart", 13f, FontStyles.Bold, new Color32(28, 18, 10, 255), TextAlignmentOptions.Center);
            Stretch(r.TierPillText.rectTransform);

            // Middle column: Current stat & Next tier gain
            r.CurrentDescText = CreateTMP("CurDesc", rowGo.transform, font, "", 13.5f, FontStyles.Normal, InkMuted, TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(r.CurrentDescText.rectTransform, new Vector2(0.24f, 0.54f), new Vector2(0.73f, 0.94f), new Vector2(10f, 0f), new Vector2(-8f, 0f));

            r.NextBenefitText = CreateTMP("NextDesc", rowGo.transform, font, "", 14f, FontStyles.Bold, new Color32(34, 114, 48, 255), TextAlignmentOptions.MidlineLeft);
            SetAnchorOffset(r.NextBenefitText.rectTransform, new Vector2(0.24f, 0.08f), new Vector2(0.73f, 0.54f), new Vector2(10f, 0f), new Vector2(-8f, 0f));

            // Right column: Cost & Forge button
            r.CostText = CreateTMP("CostText", rowGo.transform, font, "", 12.5f, FontStyles.Bold, InkDark, TextAlignmentOptions.Center);
            SetAnchorOffset(r.CostText.rectTransform, new Vector2(0.73f, 0.60f), new Vector2(1f, 0.96f), new Vector2(4f, 0f), new Vector2(-12f, 0f));

            GameObject btnGo = CreateUI("ForgeBtn", rowGo.transform);
            SetAnchorOffset(btnGo.GetComponent<RectTransform>(), new Vector2(0.74f, 0.12f), new Vector2(1f, 0.58f), new Vector2(4f, 0f), new Vector2(-14f, 0f));
            r.UpgradeBtnBg = btnGo.AddComponent<Image>();
            r.UpgradeBtnBg.color = ForgeBtnGreen;
            Outline bOut = btnGo.AddComponent<Outline>();
            bOut.effectColor = new Color32(38, 24, 10, 220);
            bOut.effectDistance = new Vector2(1.5f, -1.5f);
            r.UpgradeBtn = btnGo.AddComponent<Button>();
            r.UpgradeBtn.targetGraphic = r.UpgradeBtnBg;
            string capturedId = toolId;
            r.UpgradeBtn.onClick.AddListener(() => OnClickUpgrade(capturedId));

            r.UpgradeBtnText = CreateTMP("BtnText", btnGo.transform, font, "YÜKSELT", 15f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            Stretch(r.UpgradeBtnText.rectTransform);

            return r;
        }

        private void OnClickUpgrade(string toolId)
        {
            ToolUpgradeManager mgr = ToolUpgradeManager.EnsureInstance();
            if (mgr == null) return;

            if (!mgr.TryUpgradeTool(toolId, out string msg))
            {
                ToastNotificationUI.Show(msg, ToastType.Warning);
            }
            RefreshAllRows();
        }

        private void RefreshAllRows()
        {
            InventoryController inv = FindAnyObjectByType<InventoryController>();
            ItemDatabase db = FruitTreeCatalog.ResolveItemDatabase();
            int gold   = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            int planks = ToolUpgradeManager.CountAvailableMaterial(FarmStorageManager.PlankItemId, inv);
            int bolts  = ToolUpgradeManager.CountAvailableMaterial(FarmStorageManager.BoltItemId, inv);
            int level  = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;

            if (_walletText != null) _walletText.text = $"Kasa: {gold}$  •  Sv.{level}";
            if (_materialsText != null) _materialsText.text = $"Kalas: {planks}  •  Cıvata: {bolts}";

            if (_rows == null) return;
            for (int i = 0; i < _rows.Length; i++)
            {
                ToolRowRefs r = _rows[i];
                if (r == null) continue;

                ToolTier curTier = ToolUpgradeManager.GetTier(r.ToolId);
                ItemDefinition def = db != null ? db.GetItem(r.ToolId) : null;
                if (r.IconImg != null)
                {
                    Sprite sp = def != null ? def.Icon : ItemIconFallbackRegistry.Resolve(r.ToolId, ItemCategory.Tool);
                    r.IconImg.sprite = sp;
                    r.IconImg.enabled = sp != null;
                }

                r.TierPillBg.color = ToolUpgradeManager.GetTierBadgeColor(curTier);
                r.TierPillText.text = ToolUpgradeManager.GetTierDisplayName(curTier);
                r.CurrentDescText.text = $"Mevcut: {ToolUpgradeManager.DescribeCurrentBenefits(r.ToolId, curTier)}";

                if (ToolUpgradeManager.TryGetNextUpgradeSpec(r.ToolId, out ToolUpgradeSpec spec))
                {
                    r.NextBenefitText.text = $"Sonraki ({ToolUpgradeManager.GetTierDisplayName(spec.NextTier)}): {spec.BenefitSummary}";
                    bool lvlOk = GameTestMode.UnlimitedResources || level >= spec.RequiredLevel;
                    bool canAfford = GameTestMode.UnlimitedResources ||
                                     (gold >= spec.GoldCost && planks >= spec.PlankCost && bolts >= spec.BoltCost);

                    string gCol = (gold >= spec.GoldCost || GameTestMode.UnlimitedResources) ? "#1F6E2A" : "#A62820";
                    string pCol = (planks >= spec.PlankCost || GameTestMode.UnlimitedResources) ? "#1F6E2A" : "#A62820";
                    string bCol = (bolts >= spec.BoltCost || GameTestMode.UnlimitedResources) ? "#1F6E2A" : "#A62820";
                    r.CostText.text = $"<color={gCol}>{spec.GoldCost}$</color> • <color={pCol}>{spec.PlankCost} Kalas</color> • <color={bCol}>{spec.BoltCost} Cıvata</color>";

                    r.UpgradeBtn.interactable = true;
                    r.UpgradeBtnBg.color = (lvlOk && canAfford) ? ForgeBtnGreen : ForgeBtnLocked;
                    r.UpgradeBtnText.text = lvlOk
                        ? $"{ToolUpgradeManager.GetTierDisplayName(spec.NextTier).ToUpperInvariant()} YAP"
                        : $"Sv.{spec.RequiredLevel} GEREKLİ";
                }
                else
                {
                    r.NextBenefitText.text = "En yüksek ustalık seviyesine ulaşıldı!";
                    r.CostText.text = "<color=#B8860B>ALTIN USTA</color>";
                    r.UpgradeBtn.interactable = false;
                    r.UpgradeBtnBg.color = new Color32(196, 152, 42, 240);
                    r.UpgradeBtnText.text = "MAKSİMUM";
                }
            }
        }

        private static Canvas ResolveBestCanvas()
        {
            if (ClockAndGoldHUD.Instance != null)
            {
                Canvas c = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
                if (c != null) return c;
            }
            return FindAnyObjectByType<Canvas>();
        }

        private static TMP_FontAsset ResolveFont()
        {
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return refTmp != null ? refTmp.font : null;
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static TextMeshProUGUI CreateTMP(string name, Transform parent, TMP_FontAsset font, string text, float size, FontStyles style, Color color, TextAlignmentOptions align)
        {
            GameObject go = CreateUI(name, parent);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetAnchorOffset(RectTransform rt, Vector2 minA, Vector2 maxA, Vector2 offMin, Vector2 offMax)
        {
            rt.anchorMin = minA;
            rt.anchorMax = maxA;
            rt.offsetMin = offMin;
            rt.offsetMax = offMax;
        }
    }
}
