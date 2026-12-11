using FarmASU.Core;
using FarmASU.Environment;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Rustic parchment & wood confirmation modal for repairing the abandoned farm pickup truck
    /// found inside the distant locked expansion grove (tile_4_3).
    /// </summary>
    public class RuinedCarRepairUI : MonoBehaviour, IModalUI
    {
        public static RuinedCarRepairUI Instance { get; private set; }

        public string WindowId => "RuinedCarRepair";
        public bool IsOpen => _rootPanel != null && _rootPanel.activeSelf;

        private GameObject _rootPanel;
        private Image _carIconImage;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _descText;
        private TextMeshProUGUI _costText;
        private TextMeshProUGUI _statusText;
        private TextMeshProUGUI _repairButtonLabel;
        private Button _repairButton;
        private Image _repairButtonBg;

        private RuinedCarInteractable _activeCar;

        public static RuinedCarRepairUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            RuinedCarRepairUI existing = FindAnyObjectByType<RuinedCarRepairUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Canvas hostCanvas = FindHostCanvas();
            if (hostCanvas == null) return null;

            GameObject go = new GameObject("RuinedCarRepairUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            RuinedCarRepairUI ui = go.AddComponent<RuinedCarRepairUI>();
            ui.BuildUI();
            Instance = ui;
            return ui;
        }

        private static Canvas FindHostCanvas()
        {
            if (ClockAndGoldHUD.Instance != null)
            {
                Canvas hudCanvas = ClockAndGoldHUD.Instance.GetComponentInParent<Canvas>();
                if (hudCanvas != null && hudCanvas.gameObject.activeInHierarchy && hudCanvas.enabled && hudCanvas.renderMode != RenderMode.WorldSpace)
                {
                    return hudCanvas;
                }
            }

            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            Canvas best = null;
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas c = canvases[i];
                if (c == null || !c.isRootCanvas || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (c.name.Contains("Cinematic") || c.name.Contains("Intro")) continue;
                if (best == null || c.sortingOrder >= best.sortingOrder) best = c;
            }
            return best ?? FindAnyObjectByType<Canvas>(FindObjectsInactive.Exclude);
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

        public void OpenForCar(RuinedCarInteractable car)
        {
            if (_rootPanel == null) BuildUI();
            _activeCar = car;
            RefreshContent();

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
            if (_rootPanel == null) BuildUI();
            _rootPanel.SetActive(true);
            transform.SetAsLastSibling();
            RefreshContent();
        }

        public void Close()
        {
            if (_rootPanel != null) _rootPanel.SetActive(false);
        }

        private void CloseViaManager()
        {
            if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
            else Close();
        }

        private void OnRepairClicked()
        {
            if (_activeCar == null)
            {
                CloseViaManager();
                return;
            }

            if (!_activeCar.CanAffordRepair(out _))
            {
                _activeCar.TryRepair(); // Shows warning toast
                RefreshContent();
                return;
            }

            RuinedCarInteractable car = _activeCar;
            _activeCar = null;

            // Close the repair modal FIRST so UIManager's modal stack is completely clean
            // before TryRepair() swaps the truck and starts the 3D restoration mini-cinematic.
            CloseViaManager();
            car.TryRepair();
        }

        private void RefreshContent()
        {
            if (_activeCar == null) return;

            if (_carIconImage != null)
            {
                RuinedCarAssetConfig cfg = Resources.Load<RuinedCarAssetConfig>("Environment/RuinedCarAssetConfig");
                Sprite icon = cfg != null ? cfg.CarIcon : null;
                _carIconImage.sprite = icon;
                _carIconImage.enabled = icon != null;
            }

            int cost = _activeCar.RepairGoldCost;
            int currentGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;
            bool affordable = _activeCar.CanAffordRepair(out string blockReason);

            if (_titleText != null)
                _titleText.text = "HARABE ÇİFTLİK KAMYONETİ";

            if (_descText != null)
                _descText.text =
                    "Uzak koruda yıllardır terk edilmiş klasik bir çiftlik kamyoneti buldun. " +
                    "Motoru, şasisi ve ön camı ağır hasarlı; kapsamlı bir restorasyonla yepyeni hale getirilebilir.\n\n" +
                    "<color=#2D6A32><b>Tamir edildiğinde yepyeni kamyonet aktif olur ve [E] ile binip çiftlikte sürebilirsin!</b></color>";

            if (_costText != null)
            {
                string goldColor = (affordable || GameTestMode.UnlimitedResources) ? "#2D6A32" : "#A62C22";
                _costText.text = GameTestMode.UnlimitedResources
                    ? $"Tamir Maliyeti: <b>{cost:N0} Altın</b>  <color=#2D6A32>(Test Modu: Ücretsiz)</color>"
                    : $"Tamir Maliyeti: <b>{cost:N0} Altın</b>   ·   Mevcut Altının: <color={goldColor}><b>{currentGold:N0}g</b></color>";
            }

            if (_statusText != null)
            {
                _statusText.text = affordable
                    ? "<color=#2D6A32>Kamyoneti hemen tamir etmeye hazırsın!</color>"
                    : $"<color=#A62C22>{blockReason}</color>";
            }

            if (_repairButton != null)
            {
                _repairButton.interactable = affordable;
            }

            if (_repairButtonBg != null)
            {
                _repairButtonBg.color = affordable
                    ? new Color32(62, 134, 58, 255)
                    : new Color32(126, 112, 98, 220);
            }

            if (_repairButtonLabel != null)
            {
                _repairButtonLabel.text = $"Tamir Et ({cost:N0}g)";
            }
        }

        private void BuildUI()
        {
            TMP_FontAsset sharedFont = null;
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (refTmp != null) sharedFont = refTmp.font;

            _rootPanel = new GameObject("RuinedCarRepairBackdrop", typeof(RectTransform), typeof(Image));
            _rootPanel.transform.SetParent(transform, false);
            RectTransform bgRt = _rootPanel.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            _rootPanel.GetComponent<Image>().color = new Color32(12, 9, 6, 185);

            // Outer carved-wood frame
            GameObject card = new GameObject("WoodFrame", typeof(RectTransform), typeof(Image));
            card.transform.SetParent(_rootPanel.transform, false);
            RectTransform cardRt = card.GetComponent<RectTransform>();
            cardRt.anchorMin = new Vector2(0.5f, 0.5f);
            cardRt.anchorMax = new Vector2(0.5f, 0.5f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            cardRt.sizeDelta = new Vector2(620f, 470f);
            card.GetComponent<Image>().color = new Color32(84, 54, 30, 255);
            Outline frameOut = card.AddComponent<Outline>();
            frameOut.effectColor = new Color32(218, 174, 76, 240);
            frameOut.effectDistance = new Vector2(2.5f, -2.5f);

            // Inner parchment sheet
            GameObject sheet = new GameObject("ParchmentSheet", typeof(RectTransform), typeof(Image));
            sheet.transform.SetParent(card.transform, false);
            RectTransform sheetRt = sheet.GetComponent<RectTransform>();
            sheetRt.anchorMin = Vector2.zero;
            sheetRt.anchorMax = Vector2.one;
            sheetRt.offsetMin = new Vector2(18f, 18f);
            sheetRt.offsetMax = new Vector2(-18f, -62f);
            sheet.GetComponent<Image>().color = new Color32(242, 229, 199, 255);

            // Title bar
            _titleText = CreateText(card.transform, "Title", sharedFont, 24f, FontStyles.Bold, new Color32(255, 244, 214, 255), TextAlignmentOptions.Center);
            RectTransform titleRt = _titleText.rectTransform;
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -12f);
            titleRt.sizeDelta = new Vector2(-90f, 40f);

            // Close [X] button
            Button closeX = CreateButton(card.transform, "CloseBtn", "X", sharedFont, new Color32(174, 52, 42, 255), out _, out _);
            RectTransform closeRt = closeX.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-12f, -11f);
            closeRt.sizeDelta = new Vector2(38f, 38f);
            closeX.onClick.AddListener(CloseViaManager);

            // Truck icon box on left
            GameObject iconFrame = new GameObject("CarIconFrame", typeof(RectTransform), typeof(Image));
            iconFrame.transform.SetParent(sheet.transform, false);
            RectTransform ifRt = iconFrame.GetComponent<RectTransform>();
            ifRt.anchorMin = new Vector2(0f, 1f);
            ifRt.anchorMax = new Vector2(0f, 1f);
            ifRt.pivot = new Vector2(0f, 1f);
            ifRt.anchoredPosition = new Vector2(22f, -22f);
            ifRt.sizeDelta = new Vector2(176f, 176f);
            iconFrame.GetComponent<Image>().color = new Color32(222, 206, 172, 255);
            Outline ifOut = iconFrame.AddComponent<Outline>();
            ifOut.effectColor = new Color32(142, 104, 62, 220);
            ifOut.effectDistance = new Vector2(2f, -2f);

            GameObject iconGo = new GameObject("CarIcon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(iconFrame.transform, false);
            RectTransform iconRt = iconGo.GetComponent<RectTransform>();
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(8f, 8f);
            iconRt.offsetMax = new Vector2(-8f, -8f);
            _carIconImage = iconGo.GetComponent<Image>();
            _carIconImage.preserveAspect = true;
            _carIconImage.raycastTarget = false;

            // Description text on right of icon
            _descText = CreateText(sheet.transform, "Desc", sharedFont, 16f, FontStyles.Normal, new Color32(58, 40, 24, 255), TextAlignmentOptions.TopLeft);
            _descText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform descRt = _descText.rectTransform;
            descRt.anchorMin = new Vector2(0f, 1f);
            descRt.anchorMax = new Vector2(1f, 1f);
            descRt.pivot = new Vector2(0f, 1f);
            descRt.anchoredPosition = new Vector2(216f, -24f);
            descRt.sizeDelta = new Vector2(-238f, 184f);

            // Cost banner
            GameObject costBox = new GameObject("CostBanner", typeof(RectTransform), typeof(Image));
            costBox.transform.SetParent(sheet.transform, false);
            RectTransform cbRt = costBox.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0f, 0f);
            cbRt.anchorMax = new Vector2(1f, 0f);
            cbRt.pivot = new Vector2(0.5f, 0f);
            cbRt.anchoredPosition = new Vector2(0f, 118f);
            cbRt.sizeDelta = new Vector2(-44f, 48f);
            costBox.GetComponent<Image>().color = new Color32(226, 210, 174, 255);

            _costText = CreateText(costBox.transform, "CostText", sharedFont, 17f, FontStyles.Normal, new Color32(54, 36, 18, 255), TextAlignmentOptions.Center);
            RectTransform ctRt = _costText.rectTransform;
            ctRt.anchorMin = Vector2.zero;
            ctRt.anchorMax = Vector2.one;
            ctRt.offsetMin = new Vector2(10f, 4f);
            ctRt.offsetMax = new Vector2(-10f, -4f);

            // Status hint line
            _statusText = CreateText(sheet.transform, "StatusText", sharedFont, 15f, FontStyles.Bold, new Color32(58, 40, 24, 255), TextAlignmentOptions.Center);
            RectTransform stRt = _statusText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 0f);
            stRt.anchorMax = new Vector2(1f, 0f);
            stRt.pivot = new Vector2(0.5f, 0f);
            stRt.anchoredPosition = new Vector2(0f, 80f);
            stRt.sizeDelta = new Vector2(-44f, 30f);

            // Action buttons (Repair + Cancel)
            _repairButton = CreateButton(sheet.transform, "RepairBtn", "Tamir Et", sharedFont, new Color32(62, 134, 58, 255), out _repairButtonBg, out _repairButtonLabel);
            RectTransform repRt = _repairButton.GetComponent<RectTransform>();
            repRt.anchorMin = new Vector2(0.5f, 0f);
            repRt.anchorMax = new Vector2(0.5f, 0f);
            repRt.pivot = new Vector2(1f, 0f);
            repRt.anchoredPosition = new Vector2(-12f, 20f);
            repRt.sizeDelta = new Vector2(246f, 46f);
            _repairButton.onClick.AddListener(OnRepairClicked);

            Button cancelBtn = CreateButton(sheet.transform, "CancelBtn", "Vazgeç", sharedFont, new Color32(142, 74, 52, 255), out _, out _);
            RectTransform canRt = cancelBtn.GetComponent<RectTransform>();
            canRt.anchorMin = new Vector2(0.5f, 0f);
            canRt.anchorMax = new Vector2(0.5f, 0f);
            canRt.pivot = new Vector2(0f, 0f);
            canRt.anchoredPosition = new Vector2(12f, 20f);
            canRt.sizeDelta = new Vector2(170f, 46f);
            cancelBtn.onClick.AddListener(CloseViaManager);

            _rootPanel.SetActive(false);
        }

        private static TextMeshProUGUI CreateText(Transform parent, string name, TMP_FontAsset font, float size, FontStyles style, Color color, TextAlignmentOptions align)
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

        private static Button CreateButton(Transform parent, string name, string label, TMP_FontAsset font, Color bgColor, out Image bg, out TextMeshProUGUI labelTmp)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bg = go.GetComponent<Image>();
            bg.color = bgColor;
            Outline outline = go.AddComponent<Outline>();
            outline.effectColor = new Color32(236, 196, 108, 220);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            labelTmp = CreateText(go.transform, "Label", font, 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform lrt = labelTmp.rectTransform;
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(8f, 2f);
            lrt.offsetMax = new Vector2(-8f, -2f);

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            return btn;
        }
    }
}
