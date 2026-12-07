using FarmASU.Farming;
using FarmASU.Farming.Animals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy carved-wood & parchment action card opened when pressing [E] on a Cow ("İnek").
    /// Hosted on its own dedicated ScreenSpaceOverlay Canvas (sortingOrder = 150) so it is always
    /// clearly visible & clickable and always unlocks gameplay controls cleanly on close.
    /// </summary>
    public class CowInteractionMenuUI : MonoBehaviour, IModalUI
    {
        public static CowInteractionMenuUI Instance { get; private set; }

        private Canvas _ownCanvas;
        private GameObject _backdropRoot;
        private GameObject _panelRoot;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _statusText;
        private Button _barnActionBtn;
        private TextMeshProUGUI _barnActionLabel;
        private Button _milkActionBtn;
        private TextMeshProUGUI _milkActionLabel;
        private Button _closeBtn;
        private TMP_FontAsset _sharedFont;

        private CowBarnAI _activeCow;
        private bool _isOpen;

        public string WindowId => "cow_interaction_menu";
        public bool IsOpen => _isOpen;

        public static void OpenFor(CowBarnAI cow)
        {
            if (cow == null) return;
            CowInteractionMenuUI ui = EnsureInstance();
            if (ui == null) return;
            ui._activeCow = cow;
            ui.RefreshLabels();

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(ui);
            }
            else
            {
                ui.Open();
            }
        }

        public static CowInteractionMenuUI EnsureInstance()
        {
            if (Instance != null) return Instance;

            // Always host on a dedicated ScreenSpaceOverlay Canvas (never hijack a World-Space Canvas!)
            GameObject canvasGo = new GameObject("CowInteractionMenuCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 150;

            CanvasScaler cs = canvasGo.GetComponent<CanvasScaler>();
            cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            cs.referenceResolution = new Vector2(1920f, 1080f);
            cs.matchWidthOrHeight = 0.5f;

            if (FindAnyObjectByType<EventSystem>() == null)
            {
                GameObject esGo = new GameObject("EventSystem", typeof(EventSystem));
                esGo.AddComponent<StandaloneInputModule>();
            }

            GameObject go = new GameObject("CowInteractionMenuUI", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            Instance = go.AddComponent<CowInteractionMenuUI>();
            Instance._ownCanvas = canvas;
            Instance.BuildUI();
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

        private void BuildUI()
        {
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            _sharedFont = refTmp != null ? refTmp.font : TMP_Settings.defaultFontAsset;

            // Dim clickable backdrop (clicking outside the card closes cleanly!)
            _backdropRoot = new GameObject("Backdrop", typeof(RectTransform), typeof(Image), typeof(Button));
            _backdropRoot.transform.SetParent(transform, false);
            Stretch(_backdropRoot.GetComponent<RectTransform>(), 0f, 0f);
            _backdropRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.38f);
            _backdropRoot.GetComponent<Button>().onClick.AddListener(CloseViaManager);

            // Dark warm carved-wood outer frame
            _panelRoot = new GameObject("CardFrame", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(_backdropRoot.transform, false);
            RectTransform frameRt = _panelRoot.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.sizeDelta = new Vector2(430f, 310f);
            _panelRoot.GetComponent<Image>().color = new Color32(82, 49, 27, 255);

            // Inner parchment body
            GameObject parchment = new GameObject("ParchmentBody", typeof(RectTransform), typeof(Image));
            parchment.transform.SetParent(_panelRoot.transform, false);
            Stretch(parchment.GetComponent<RectTransform>(), 10f, 10f);
            parchment.GetComponent<Image>().color = new Color32(236, 214, 174, 255);

            // Title bar
            GameObject header = new GameObject("Header", typeof(RectTransform), typeof(Image));
            header.transform.SetParent(parchment.transform, false);
            RectTransform hRt = header.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 54f);
            header.GetComponent<Image>().color = new Color32(106, 65, 36, 255);

            _titleText = CreateLabel(header.transform, "Title", "Holstein İneği", 24, FontStyles.Bold, new Color32(252, 232, 188, 255));
            Stretch(_titleText.rectTransform, 12f, 4f);

            // Status subtitle
            _statusText = CreateLabel(parchment.transform, "Status", "Dışarıda otlakta", 17, FontStyles.Italic, new Color32(84, 54, 30, 255));
            RectTransform stRt = _statusText.rectTransform;
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(1f, 1f);
            stRt.pivot = new Vector2(0.5f, 1f);
            stRt.anchoredPosition = new Vector2(0f, -64f);
            stRt.sizeDelta = new Vector2(-24f, 34f);

            // Button 1: Ahıra Gönder / Dışarı Çıkar
            _barnActionBtn = CreateButton(parchment.transform, "BarnActionBtn", new Vector2(0f, -112f), new Color32(72, 134, 62, 255), out _barnActionLabel);
            _barnActionBtn.onClick.AddListener(OnClickBarnAction);

            // Button 2: Besle / Süt Sağ
            _milkActionBtn = CreateButton(parchment.transform, "MilkActionBtn", new Vector2(0f, -172f), new Color32(168, 114, 46, 255), out _milkActionLabel);
            _milkActionBtn.onClick.AddListener(OnClickMilkAction);

            // Button 3: Kapat
            _closeBtn = CreateButton(parchment.transform, "CloseBtn", new Vector2(0f, -232f), new Color32(142, 62, 48, 255), out TextMeshProUGUI closeLbl);
            closeLbl.text = "Kapat";
            _closeBtn.onClick.AddListener(CloseViaManager);

            _backdropRoot.SetActive(false);
        }

        private void RefreshLabels()
        {
            if (_activeCow == null || _titleText == null) return;

            _titleText.text = "Holstein İneği";
            _statusText.text = $"Durum: {_activeCow.StatusSummary}";

            if (_activeCow.IsInsideBarn)
            {
                _barnActionLabel.text = "Ahırdan Dışarı Çıkar";
            }
            else if (_activeCow.IsMovingToBarn)
            {
                _barnActionLabel.text = "Ahıra Yönlendir (Tekrar)";
            }
            else
            {
                _barnActionLabel.text = "Ahıra Gönder";
            }

            FarmAnimalPen pen = _activeCow.MilkPen;
            if (pen != null)
            {
                if (pen.ReadyCount > 0)
                {
                    _milkActionLabel.text = "Süt Sağ (+1 İnek Sütü)";
                }
                else if (pen.HungryCount > 0)
                {
                    _milkActionLabel.text = "Besle (İnek Yemi)";
                }
                else
                {
                    string rem = FarmSoilPlot.FormatRemainingTime(pen.GetShortestRemainingSeconds());
                    _milkActionLabel.text = $"Süt Üretimde ({rem})";
                }
            }
            else
            {
                _milkActionLabel.text = "Besle / Süt Sağ";
            }
        }

        private void OnClickBarnAction()
        {
            CowBarnAI cow = _activeCow;
            CloseViaManager();
            if (cow == null) return;

            if (cow.IsInsideBarn)
            {
                cow.CommandExitBarn();
            }
            else
            {
                cow.CommandSendToBarn();
            }
        }

        private void OnClickMilkAction()
        {
            CowBarnAI cow = _activeCow;
            CloseViaManager();
            if (cow != null)
            {
                cow.TriggerFeedOrMilk(null);
            }
        }

        private void CloseViaManager()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        public void Open()
        {
            if (_backdropRoot == null) BuildUI();
            _isOpen = true;
            if (_ownCanvas != null) _ownCanvas.enabled = true;
            _backdropRoot.SetActive(true);
            transform.SetAsLastSibling();
            RefreshLabels();
        }

        public void Close()
        {
            _isOpen = false;
            if (_backdropRoot != null) _backdropRoot.SetActive(false);
        }

        private Button CreateButton(Transform parent, string name, Vector2 anchoredPos, Color32 bgCol, out TextMeshProUGUI label)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(356f, 48f);

            Image img = go.GetComponent<Image>();
            img.color = bgCol;

            Button btn = go.GetComponent<Button>();
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            cb.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            btn.colors = cb;

            label = CreateLabel(go.transform, "Label", name, 19, FontStyles.Bold, new Color32(252, 246, 232, 255));
            Stretch(label.rectTransform, 10f, 2f);
            return btn;
        }

        private TextMeshProUGUI CreateLabel(Transform parent, string name, string text, float size, FontStyles style, Color32 col)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            if (_sharedFont != null) tmp.font = _sharedFont;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.color = col;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void Stretch(RectTransform rt, float padX, float padY)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(padX, padY);
            rt.offsetMax = new Vector2(-padX, -padY);
        }
    }
}
