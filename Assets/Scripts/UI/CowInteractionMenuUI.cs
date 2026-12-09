using System.Collections.Generic;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy carved-wood & cream-parchment interaction modal for Holstein Cows ("Holstein İneği").
    /// Features:
    /// - Carved wooden header with golden corner flourishes, wheat sprigs & glossy red [X] close button
    /// - Warm cream parchment body with delicate corner curls & cow-on-pasture status pill
    /// - 4 sculpted beveled buttons:
    ///     1. Meadow Green: [Barn] Ahıra Gönder / Ahırdan Dışarı Çıkar
    ///     2. Golden Amber: [Feed Sack] Besle (İnek Yemi)
    ///     3. Golden Amber: [Milk Churn] Sağ
    ///     4. Terracotta:   Kapat
    /// </summary>
    public class CowInteractionMenuUI : MonoBehaviour, IModalUI
    {
        public static CowInteractionMenuUI Instance { get; private set; }

        private static readonly Color32 InkTitleWhite = new Color32(255, 252, 244, 255);
        private static readonly Color32 InkStatusBrown = new Color32(74, 48, 28, 255);
        private static readonly Color32 TitleOutline = new Color32(58, 30, 12, 230);
        private static readonly Color32 BtnTextOutline = new Color32(36, 22, 10, 195);

        private Canvas _ownCanvas;
        private GameObject _backdropRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _cardRootRt;

        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _statusText;
        private Button _barnActionBtn;
        private TextMeshProUGUI _barnActionLabel;
        private Button _feedActionBtn;
        private TextMeshProUGUI _feedActionLabel;
        private Button _milkActionBtn;
        private TextMeshProUGUI _milkActionLabel;
        private Button _closeBtn;
        private TMP_FontAsset _sharedFont;

        private CowBarnAI _activeCow;
        private bool _isOpen;
        private float _animTime;
        private float _refreshTimer;

        public string WindowId => "cow_interaction_menu";
        public bool IsOpen => _isOpen;

        private static readonly Dictionary<(TMP_FontAsset, int), Material> s_boldMaterials =
            new Dictionary<(TMP_FontAsset, int), Material>();

        // Cached procedural sprites
        private static Sprite s_shadowSprite;
        private static Sprite s_cardFrameSprite;
        private static Sprite s_headerWoodSprite;
        private static Sprite s_closeRedSprite;
        private static Sprite s_wheatLeftSprite;
        private static Sprite s_wheatRightSprite;
        private static Sprite s_statusPillSprite;
        private static Sprite s_btnGreenSprite;
        private static Sprite s_btnAmberSprite;
        private static Sprite s_btnTerracottaSprite;
        private static Sprite s_cowPastureIcon;
        private static Sprite s_barnIcon;
        private static Sprite s_feedSackIcon;
        private static Sprite s_milkChurnIcon;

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

            GameObject canvasGo = new GameObject("CowInteractionMenuCanvas",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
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
            Stretch(go.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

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

        private void Update()
        {
            if (!_isOpen) return;

            _animTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(_animTime / 0.16f);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);

            if (_canvasGroup != null) _canvasGroup.alpha = ease;
            if (_cardRootRt != null)
            {
                float s = Mathf.Lerp(0.94f, 1f, ease);
                _cardRootRt.localScale = new Vector3(s, s, 1f);
            }

            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                RefreshLabels();
            }
        }

        private void BuildUI()
        {
            EnsureSpritesBuilt();
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            _sharedFont = refTmp != null ? refTmp.font : TMP_Settings.defaultFontAsset;

            // Subtle dim clickable backdrop (clicking outside closes cleanly)
            _backdropRoot = new GameObject("Backdrop",
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(CanvasGroup));
            _backdropRoot.transform.SetParent(transform, false);
            Stretch(_backdropRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _backdropRoot.GetComponent<Image>().color = new Color32(12, 10, 6, 98);
            Button bdBtn = _backdropRoot.GetComponent<Button>();
            bdBtn.transition = Selectable.Transition.None;
            bdBtn.onClick.AddListener(CloseViaManager);
            _canvasGroup = _backdropRoot.GetComponent<CanvasGroup>();

            // Centered Card Container (650 x 518)
            GameObject cardRoot = new GameObject("CardRoot", typeof(RectTransform));
            cardRoot.transform.SetParent(_backdropRoot.transform, false);
            _cardRootRt = cardRoot.GetComponent<RectTransform>();
            _cardRootRt.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRootRt.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRootRt.pivot = new Vector2(0.5f, 0.5f);
            _cardRootRt.sizeDelta = new Vector2(650f, 518f);

            // Soft drop shadow behind card
            GameObject shadowGo = new GameObject("DropShadow", typeof(RectTransform), typeof(Image));
            shadowGo.transform.SetParent(cardRoot.transform, false);
            Stretch(shadowGo.GetComponent<RectTransform>(), -20f, -24f, -20f, -14f);
            Image shadowImg = shadowGo.GetComponent<Image>();
            shadowImg.sprite = s_shadowSprite;
            shadowImg.type = Image.Type.Sliced;
            shadowImg.raycastTarget = false;

            // Main Carved-Wood Outer Frame + Cream Parchment Body
            GameObject frameGo = new GameObject("WoodParchmentCard", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(cardRoot.transform, false);
            Stretch(frameGo.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            Image frameImg = frameGo.GetComponent<Image>();
            frameImg.sprite = s_cardFrameSprite;
            frameImg.type = Image.Type.Sliced;
            frameImg.raycastTarget = true; // Absorbs clicks inside card

            // Carved-Wood Top Header Bar
            GameObject headerGo = new GameObject("WoodHeader", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(frameGo.transform, false);
            RectTransform hRt = headerGo.GetComponent<RectTransform>();
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.sizeDelta = new Vector2(0f, 84f);
            hRt.anchoredPosition = Vector2.zero;
            Image hImg = headerGo.GetComponent<Image>();
            hImg.sprite = s_headerWoodSprite;
            hImg.type = Image.Type.Sliced;
            hImg.raycastTarget = true;

            // Header Title Row: [WheatLeft] Holstein İneği [WheatRight]
            GameObject titleRow = new GameObject("TitleRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            titleRow.transform.SetParent(headerGo.transform, false);
            Stretch(titleRow.GetComponent<RectTransform>(), 56f, 10f, 56f, 6f);
            HorizontalLayoutGroup tHlg = titleRow.GetComponent<HorizontalLayoutGroup>();
            tHlg.spacing = 12f;
            tHlg.childAlignment = TextAnchor.MiddleCenter;
            tHlg.childControlWidth = true;
            tHlg.childControlHeight = true;
            tHlg.childForceExpandWidth = false;
            tHlg.childForceExpandHeight = false;

            CreateIcon(titleRow.transform, "WheatLeft", s_wheatLeftSprite, 34f, 22f);

            _titleText = CreateLabel(titleRow.transform, "Title", "Holstein İneği", 31f, FontStyles.Bold, InkTitleWhite, 0.14f);
            _titleText.outlineWidth = 0.14f;
            _titleText.outlineColor = TitleOutline;
            Shadow tShad = _titleText.gameObject.AddComponent<Shadow>();
            tShad.effectColor = new Color32(42, 20, 6, 175);
            tShad.effectDistance = new Vector2(0f, -2f);

            CreateIcon(titleRow.transform, "WheatRight", s_wheatRightSprite, 34f, 22f);

            // Top-Right Red Rounded Square [X] Button
            GameObject closeXGo = new GameObject("HeaderCloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeXGo.transform.SetParent(headerGo.transform, false);
            RectTransform xRt = closeXGo.GetComponent<RectTransform>();
            xRt.anchorMin = new Vector2(1f, 0.5f);
            xRt.anchorMax = new Vector2(1f, 0.5f);
            xRt.pivot = new Vector2(1f, 0.5f);
            xRt.anchoredPosition = new Vector2(-18f, 2f);
            xRt.sizeDelta = new Vector2(44f, 44f);
            Image xImg = closeXGo.GetComponent<Image>();
            xImg.sprite = s_closeRedSprite;
            xImg.type = Image.Type.Simple;
            Button xBtn = closeXGo.GetComponent<Button>();
            xBtn.targetGraphic = xImg;
            ApplyButtonTint(xBtn);
            xBtn.onClick.AddListener(CloseViaManager);

            // Body Content Stack inside parchment cavity
            GameObject bodyGo = new GameObject("BodyStack", typeof(RectTransform), typeof(VerticalLayoutGroup));
            bodyGo.transform.SetParent(frameGo.transform, false);
            Stretch(bodyGo.GetComponent<RectTransform>(), 42f, 34f, 42f, 102f);

            VerticalLayoutGroup vlg = bodyGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 14f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            // Status Pill Banner: [Cow on Pasture] Durum: Dışarıda otlakta
            GameObject statusGo = new GameObject("StatusPill",
                typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            statusGo.transform.SetParent(bodyGo.transform, false);
            LayoutElement stLe = statusGo.GetComponent<LayoutElement>();
            stLe.minHeight = 52f;
            stLe.preferredHeight = 52f;
            Image stImg = statusGo.GetComponent<Image>();
            stImg.sprite = s_statusPillSprite;
            stImg.type = Image.Type.Sliced;
            stImg.raycastTarget = false;

            HorizontalLayoutGroup stHlg = statusGo.GetComponent<HorizontalLayoutGroup>();
            stHlg.spacing = 10f;
            stHlg.padding = new RectOffset(16, 16, 4, 4);
            stHlg.childAlignment = TextAnchor.MiddleCenter;
            stHlg.childControlWidth = true;
            stHlg.childControlHeight = true;
            stHlg.childForceExpandWidth = false;
            stHlg.childForceExpandHeight = false;

            CreateIcon(statusGo.transform, "CowIcon", s_cowPastureIcon, 32f, 32f);
            _statusText = CreateLabel(statusGo.transform, "StatusText", "Durum: Dışarıda otlakta", 21f, FontStyles.Italic, InkStatusBrown, 0f);

            // Small extra breathing space between status banner and buttons
            GameObject gapGo = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
            gapGo.transform.SetParent(bodyGo.transform, false);
            gapGo.GetComponent<LayoutElement>().preferredHeight = 2f;

            // Button 1 (Green): [Barn] Ahıra Gönder
            _barnActionBtn = CreateActionButton(bodyGo.transform, "BarnActionBtn", s_btnGreenSprite, s_barnIcon,
                "Ahıra Gönder", out _barnActionLabel, OnClickBarnAction);

            // Button 2 (Amber): [Feed Sack] Besle (İnek Yemi)
            _feedActionBtn = CreateActionButton(bodyGo.transform, "FeedActionBtn", s_btnAmberSprite, s_feedSackIcon,
                "Besle (İnek Yemi)", out _feedActionLabel, OnClickFeedAction);

            // Button 3 (Amber): [Milk Churn] Sağ
            _milkActionBtn = CreateActionButton(bodyGo.transform, "MilkActionBtn", s_btnAmberSprite, s_milkChurnIcon,
                "Sağ", out _milkActionLabel, OnClickMilkAction);

            // Button 4 (Terracotta): Kapat
            _closeBtn = CreateActionButton(bodyGo.transform, "CloseBtn", s_btnTerracottaSprite, null,
                "Kapat", out _, CloseViaManager);

            _backdropRoot.SetActive(false);
        }

        private Button CreateActionButton(
            Transform parent,
            string name,
            Sprite bgSprite,
            Sprite iconSprite,
            string defaultLabel,
            out TextMeshProUGUI labelTmp,
            UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minHeight = 62f;
            le.preferredHeight = 62f;

            Image bg = go.GetComponent<Image>();
            bg.sprite = bgSprite;
            bg.type = Image.Type.Sliced;
            bg.color = Color.white;

            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bg;
            ApplyButtonTint(btn);
            btn.onClick.AddListener(onClick);

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            content.transform.SetParent(go.transform, false);
            Stretch(content.GetComponent<RectTransform>(), 16f, 6f, 16f, 4f);

            HorizontalLayoutGroup hlg = content.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            if (iconSprite != null)
            {
                CreateIcon(content.transform, "Icon", iconSprite, 32f, 32f);
            }

            labelTmp = CreateLabel(content.transform, "Label", defaultLabel, 24f, FontStyles.Bold, InkTitleWhite, 0.12f);
            labelTmp.outlineWidth = 0.12f;
            labelTmp.outlineColor = BtnTextOutline;

            Shadow sh = labelTmp.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color32(28, 16, 6, 145);
            sh.effectDistance = new Vector2(0f, -1.5f);

            return btn;
        }

        private void RefreshLabels()
        {
            if (_activeCow == null || _titleText == null) return;

            _titleText.text = _activeCow.DisplayTitle;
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

            string feedLbl = $"Besle ({_activeCow.FeedDisplayName})";
            string harvestVerb = _activeCow.HarvestVerb;
            string productName = _activeCow.ProductDisplayName;

            FarmAnimalPen pen = _activeCow.MilkPen;
            if (pen != null)
            {
                _feedActionLabel.text = feedLbl;
                if (pen.ReadyCount > 0)
                {
                    _milkActionLabel.text = $"{harvestVerb} (+1 {productName})";
                }
                else if (pen.HungryCount > 0)
                {
                    _milkActionLabel.text = harvestVerb;
                }
                else
                {
                    string rem = FarmSoilPlot.FormatRemainingTime(pen.GetShortestRemainingSeconds());
                    _milkActionLabel.text = $"{harvestVerb} ({rem})";
                }
            }
            else
            {
                _feedActionLabel.text = feedLbl;
                _milkActionLabel.text = harvestVerb;
            }
        }

        private void OnClickBarnAction()
        {
            CowBarnAI cow = _activeCow;
            CloseViaManager();
            if (cow == null) return;

            if (cow.IsInsideBarn) cow.CommandExitBarn();
            else cow.CommandSendToBarn();
        }

        private void OnClickFeedAction()
        {
            CowBarnAI cow = _activeCow;
            CloseViaManager();
            if (cow != null) cow.TriggerFeedOnly();
        }

        private void OnClickMilkAction()
        {
            CowBarnAI cow = _activeCow;
            CloseViaManager();
            if (cow != null) cow.TriggerMilkOnly();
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
            _animTime = 0f;
            _refreshTimer = 0f;
            if (_ownCanvas != null) _ownCanvas.enabled = true;
            _backdropRoot.SetActive(true);
            transform.SetAsLastSibling();
            if (_canvasGroup != null) _canvasGroup.alpha = 0f;
            if (_cardRootRt != null) _cardRootRt.localScale = new Vector3(0.94f, 0.94f, 1f);
            RefreshLabels();
        }

        public void Close()
        {
            _isOpen = false;
            if (_backdropRoot != null) _backdropRoot.SetActive(false);
        }

        private static void ApplyButtonTint(Button btn)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.07f, 1.07f, 1.03f, 1f);
            cb.pressedColor = new Color(0.87f, 0.87f, 0.87f, 1f);
            cb.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.9f);
            btn.colors = cb;
        }

        private static Image CreateIcon(Transform parent, string name, Sprite sprite, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.minWidth = w;
            le.preferredWidth = w;
            le.minHeight = h;
            le.preferredHeight = h;
            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private TextMeshProUGUI CreateLabel(Transform parent, string name, string text, float size, FontStyles style, Color32 col, float faceDilate)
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

            if (faceDilate > 0.001f && tmp.font != null && tmp.font.material != null)
            {
                int bucket = Mathf.RoundToInt(faceDilate * 100f);
                var key = (tmp.font, bucket);
                if (!s_boldMaterials.TryGetValue(key, out Material mat) || mat == null)
                {
                    mat = new Material(tmp.font.material) { name = $"{tmp.font.name}_CowMenuBold_{bucket}" };
                    if (mat.HasProperty(ShaderUtilities.ID_FaceDilate)) mat.SetFloat(ShaderUtilities.ID_FaceDilate, faceDilate);
                    s_boldMaterials[key] = mat;
                }
                tmp.fontSharedMaterial = mat;
            }

            return tmp;
        }

        private static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        // =========================================================================
        // PROCEDURAL COZY RUSTIC SPRITES & ILLUSTRATED COW INTERACTION ICONS
        // =========================================================================

        private static void EnsureSpritesBuilt()
        {
            if (s_cardFrameSprite != null) return;

            s_shadowSprite = CreateSoftShadowSprite(128, 128, 34);
            s_cardFrameSprite = CreateWoodParchmentCardSprite(240, 240, 44);
            s_headerWoodSprite = CreateWoodHeaderSprite(260, 86, 44);
            s_closeRedSprite = CreateRedCloseSquareSprite(64);
            s_wheatLeftSprite = CreateWheatSprigSprite(72, 48, flipRight: false);
            s_wheatRightSprite = CreateWheatSprigSprite(72, 48, flipRight: true);
            s_statusPillSprite = CreateStatusPillSprite(128, 56, 16);

            s_btnGreenSprite = CreateBeveledButtonSprite(144, 64, 22,
                new Color32(84, 162, 74, 255),
                new Color32(50, 118, 49, 255),
                new Color32(126, 200, 112, 255),
                new Color32(34, 82, 33, 255),
                new Color32(36, 74, 34, 255));

            s_btnAmberSprite = CreateBeveledButtonSprite(144, 64, 22,
                new Color32(236, 174, 68, 255),
                new Color32(204, 134, 36, 255),
                new Color32(252, 206, 116, 255),
                new Color32(154, 96, 20, 255),
                new Color32(122, 74, 18, 255));

            s_btnTerracottaSprite = CreateBeveledButtonSprite(144, 64, 22,
                new Color32(182, 92, 62, 255),
                new Color32(142, 64, 40, 255),
                new Color32(212, 124, 92, 255),
                new Color32(98, 42, 24, 255),
                new Color32(82, 34, 20, 255));

            s_cowPastureIcon = CreateCowPastureIconSprite(64);
            s_barnIcon = CreateBarnIconSprite(64);
            s_feedSackIcon = CreateFeedSackIconSprite(64);
            s_milkChurnIcon = CreateMilkChurnIconSprite(64);
        }

        private static Texture2D CreateTex(int w, int h) =>
            new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

        private static float SdfRoundedBox(float px, float py, float bx, float by, float r)
        {
            float qx = Mathf.Abs(px) - (bx - r);
            float qy = Mathf.Abs(py) - (by - r);
            return Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                   + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        private static Sprite CreateSoftShadowSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float hw = w * 0.5f - 22f, hh = h * 0.5f - 22f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, hw, hh, 16f);
                    float a = sd <= 0f ? 0.44f : Mathf.Clamp01(1f - sd / 22f);
                    px[y * w + x] = new Color32(10, 6, 3, (byte)Mathf.RoundToInt(a * a * 0.44f * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateWoodParchmentCardSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float outHW = w * 0.5f - 1.5f, outHH = h * 0.5f - 1.5f;
            float inHW = outHW - 11.5f, inHH = outHH - 11.5f;
            float hairHW = inHW - 7.5f, hairHH = inHH - 7.5f;

            Color outline = new Color32(74, 40, 18, 255);
            Color woodLight = new Color32(178, 122, 74, 255);
            Color woodMid = new Color32(148, 93, 52, 255);
            Color woodDark = new Color32(112, 67, 34, 255);
            Color parchCenter = new Color32(252, 248, 238, 255);
            Color parchEdge = new Color32(241, 231, 210, 255);
            Color hairline = new Color32(215, 195, 162, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float sdOut = SdfRoundedBox(dx, dy, outHW, outHH, 16f);
                    if (sdOut > 1.0f) { px[y * w + x] = default; continue; }

                    float alpha = Mathf.Clamp01(0.5f - sdOut);
                    float sdIn = SdfRoundedBox(dx, dy, inHW, inHH, 10f);
                    Color col;
                    if (sdOut > -2.5f)
                    {
                        col = outline;
                    }
                    else if (sdIn > 0f)
                    {
                        bool horiz = Mathf.Abs(dy) > inHH - 2f;
                        float g = Mathf.Sin((horiz ? y : x) * 0.6f + Mathf.Sin((horiz ? x : y) * 0.14f) * 1.5f) * 0.5f + 0.5f;
                        col = Color.Lerp(woodDark, woodMid, 0.35f + g * 0.65f);
                        if (sdOut > -5.0f) col = Color.Lerp(col, woodLight, 0.42f);
                        if (sdIn < 2.2f) col = Color.Lerp(outline, col, sdIn / 2.2f);
                    }
                    else
                    {
                        float ew = Mathf.Clamp01((-sdIn) / 16f);
                        col = Color.Lerp(parchEdge, parchCenter, ew);
                        float sdHair = SdfRoundedBox(dx, dy, hairHW, hairHH, 7f);
                        if (Mathf.Abs(sdHair) < 1.15f)
                        {
                            col = Color.Lerp(col, hairline, (1f - Mathf.Abs(sdHair) / 1.15f) * 0.85f);
                        }
                        // Delicate tiny corner curls at bottom-left & bottom-right parchment corners
                        if (y < 32)
                        {
                            float lx = x < w * 0.5f ? (x - 19f) : ((w - 1 - x) - 19f);
                            float ly = y - 19f;
                            if (lx >= -1f && lx <= 12f && ly >= -1f && ly <= 12f)
                            {
                                float dCurl = Mathf.Abs(Vector2.Distance(new Vector2(lx, ly), new Vector2(5.5f, 5.5f)) - 4.2f);
                                if (dCurl < 1.1f) col = Color.Lerp(col, hairline, 0.75f);
                            }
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

        private static Sprite CreateWoodHeaderSprite(int w, int h, int borderX)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            int padBot = 5;
            float cx = (w - 1) * 0.5f;
            float cy = padBot + (h - padBot - 1) * 0.5f;
            float hw = w * 0.5f - 1.5f;
            float hh = (h - padBot) * 0.5f - 1.2f;

            Color outline = new Color32(72, 38, 16, 255);
            Color woodTop = new Color32(174, 114, 66, 255);
            Color woodBot = new Color32(130, 76, 38, 255);
            Color woodRim = new Color32(204, 146, 94, 255);
            Color woodDeep = new Color32(94, 52, 24, 255);
            Color goldAccent = new Color32(232, 184, 108, 255);

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    // Rounded top corners, crisper bottom join
                    float r = dy > 0f ? 15f : 4f;
                    float sd = SdfRoundedBox(dx, dy, hw, hh, r);
                    if (sd > 1.0f)
                    {
                        if (y < padBot + 4 && Mathf.Abs(dx) < hw - 2f)
                        {
                            float sa = Mathf.Clamp01(y / (float)(padBot + 3));
                            px[y * w + x] = new Color32(34, 18, 6, (byte)Mathf.RoundToInt(sa * 78f));
                        }
                        else px[y * w + x] = default;
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;
                    if (sd > -2.5f) col = outline;
                    else
                    {
                        float ny = Mathf.Clamp01((y - padBot) / (float)(h - padBot));
                        float grain = Mathf.Sin(y * 0.58f + Mathf.Sin(x * 0.07f) * 2.4f) * 0.5f + 0.5f;
                        col = Color.Lerp(woodBot, woodTop, ny * 0.65f + grain * 0.35f);
                        if (sd > -5.2f && dy > 0f) col = Color.Lerp(col, woodRim, 0.42f);
                        if (y < padBot + 5) col = Color.Lerp(woodDeep, col, (y - padBot) / 5f);

                        // Subtle golden corner scroll flourish on top-left & top-right
                        if (y > h - 28)
                        {
                            float lx = x < w * 0.5f ? (x - 8f) : ((w - 1 - x) - 8f);
                            float ly = (h - 1 - y) - 8f;
                            if (lx >= 0f && lx <= 16f && ly >= 0f && ly <= 16f)
                            {
                                float d1 = Mathf.Abs(Vector2.Distance(new Vector2(lx, ly), new Vector2(12f, 12f)) - 10.5f);
                                float d2 = Vector2.Distance(new Vector2(lx, ly), new Vector2(4.5f, 4.5f));
                                if (d1 < 1.3f || d2 < 2.1f)
                                {
                                    col = Color.Lerp(col, goldAccent, 0.72f);
                                }
                            }
                        }
                    }
                    col.a = alpha;
                    px[y * w + x] = (Color32)col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(borderX, 24, borderX, 28));
        }

        private static Sprite CreateRedCloseSquareSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];
            float c = (s - 1) * 0.5f;
            float hw = s * 0.44f;

            Color outline = new Color32(98, 28, 20, 255);
            Color topCol = new Color32(226, 84, 68, 255);
            Color botCol = new Color32(174, 44, 34, 255);
            Color rimHi = new Color32(246, 134, 118, 255);

            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = x - c, dy = y - c;
                    float sd = SdfRoundedBox(dx, dy, hw, hw, 10f);
                    if (sd > 1.0f) { px[y * s + x] = default; continue; }
                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;
                    if (sd > -2.6f) col = outline;
                    else if (sd > -5.0f && dy > 0f) col = rimHi;
                    else col = Color.Lerp(botCol, topCol, Mathf.Clamp01((y - 6f) / (s - 12f)));
                    col.a = alpha;
                    px[y * s + x] = (Color32)col;
                }
            }

            // Crisp white X
            Color32 white = new Color32(255, 250, 245, 255);
            DrawThickSegment(px, s, s, new Vector2(21f, 21f), new Vector2(43f, 43f), 3.3f, white);
            DrawThickSegment(px, s, s, new Vector2(43f, 21f), new Vector2(21f, 43f), 3.3f, white);

            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateWheatSprigSprite(int w, int h, bool flipRight)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];

            Color32 stem = new Color32(218, 162, 78, 255);
            Color32 light = new Color32(248, 214, 134, 255);
            Color32 dark = new Color32(204, 148, 66, 255);
            Color32 outline = new Color32(98, 56, 20, 215);

            for (float t = 0f; t <= 1f; t += 0.015f)
            {
                float sx = Mathf.Lerp(64f, 14f, t);
                float sy = Mathf.Lerp(12f, 34f, t) - Mathf.Sin(t * Mathf.PI) * 4.5f;
                DrawAACircle(px, w, h, sx, sy, 1.7f, stem);
            }
            for (int i = 0; i < 4; i++)
            {
                float t = 0.22f + i * 0.21f;
                float bx = Mathf.Lerp(64f, 14f, t);
                float by = Mathf.Lerp(12f, 34f, t) - Mathf.Sin(t * Mathf.PI) * 4.5f;
                DrawKernel(px, w, h, bx - 1.5f, by + 5.8f, 6.4f, 2.9f, 122f, outline, light, dark);
                DrawKernel(px, w, h, bx - 5.8f, by - 3.6f, 6.4f, 2.9f, 188f, outline, light, dark);
            }
            DrawKernel(px, w, h, 11f, 35f, 6.8f, 2.9f, 152f, outline, light, dark);

            if (flipRight) FlipHorizontal(px, w, h);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        private static Sprite CreateStatusPillSprite(int w, int h, int border)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            float cx = (w - 1) * 0.5f, cy = (h - 1) * 0.5f;
            float hw = w * 0.5f - 1.5f, hh = h * 0.5f - 1.5f;

            Color fill = new Color32(243, 232, 211, 255);
            Color rim = new Color32(226, 210, 180, 255);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, hw, hh, 10f);
                    if (sd > 0.8f) { px[y * w + x] = default; continue; }
                    Color col = sd > -1.8f ? rim : fill;
                    col.a = Mathf.Clamp01(0.5f - sd);
                    px[y * w + x] = (Color32)col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        private static Sprite CreateBeveledButtonSprite(int w, int h, int border,
            Color32 topFill, Color32 botFill, Color32 topRim, Color32 botBevel, Color32 outline)
        {
            Texture2D tex = CreateTex(w, h);
            Color32[] px = new Color32[w * h];
            int padBot = 5;
            float cx = (w - 1) * 0.5f;
            float cy = padBot + (h - padBot - 1) * 0.5f;
            float hw = w * 0.5f - 2f;
            float hh = (h - padBot) * 0.5f - 1.5f;

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float sd = SdfRoundedBox(dx, dy, hw, hh, 10.5f);
                    if (sd > 1.0f)
                    {
                        float sdShad = SdfRoundedBox(dx, dy + 3.0f, hw - 1f, hh, 10.5f);
                        if (sdShad < 3.0f && y < cy)
                        {
                            float sa = Mathf.Clamp01(1f - (sdShad + 0.5f) / 3.6f);
                            px[y * w + x] = new Color32(28, 16, 8, (byte)Mathf.RoundToInt(sa * sa * 90f));
                        }
                        else px[y * w + x] = default;
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sd);
                    Color col;
                    if (sd > -2.3f) col = outline;
                    else if (sd > -4.6f && dy > 0f) col = topRim;
                    else if (sd > -6.0f && dy < -hh + 8f) col = botBevel;
                    else col = Color.Lerp(botFill, topFill, Mathf.Clamp01((y - padBot) / (float)(h - padBot)));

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
        /// Cute Holstein black-and-white cow standing on green meadow pasture hills.
        /// </summary>
        private static Sprite CreateCowPastureIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(58, 38, 22, 255);
            Color32 grassLight = new Color32(130, 184, 78, 255);
            Color32 grassDark = new Color32(88, 146, 52, 255);
            Color32 cowWhite = new Color32(248, 245, 238, 255);
            Color32 cowSpot = new Color32(54, 44, 38, 255);
            Color32 muzzlePink = new Color32(238, 188, 174, 255);

            // Green pasture meadow mound at bottom
            for (int y = 6; y <= 26; y++)
            {
                for (int x = 6; x <= 58; x++)
                {
                    float hill = 21f + Mathf.Sin((x - 6f) * 0.12f) * 3.5f;
                    if (y <= hill)
                    {
                        px[y * s + x] = y > hill - 4f ? grassLight : grassDark;
                    }
                }
            }

            // Cow legs
            FillBox(px, s, s, 22, 16, 26, 30, cowWhite);
            FillBox(px, s, s, 29, 16, 33, 30, cowWhite);
            FillBox(px, s, s, 41, 16, 45, 30, cowWhite);
            FillBox(px, s, s, 47, 16, 51, 30, cowWhite);

            // Cow body
            FillRoundedRect(px, s, s, 20f, 26f, 53f, 45f, 6f, cowWhite, outline, 2.0f);
            // Black Holstein patches
            DrawAACircle(px, s, s, 30f, 38f, 6.2f, cowSpot);
            DrawAACircle(px, s, s, 44f, 34f, 5.2f, cowSpot);

            // Cow head on left
            FillRoundedRect(px, s, s, 10f, 32f, 25f, 47f, 5f, cowWhite, outline, 2.0f);
            FillRoundedRect(px, s, s, 9f, 31f, 18f, 38f, 3f, muzzlePink, outline, 1.5f);
            DrawAACircle(px, s, s, 18f, 42f, 2.0f, cowSpot); // eye
            // Ears
            DrawAACircle(px, s, s, 23f, 47f, 3.0f, cowSpot);

            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Cozy cream-and-wood barn silhouette with pitched roof & dark doorway ("Ahıra Gönder").
        /// </summary>
        private static Sprite CreateBarnIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(58, 36, 18, 255);
            Color32 wall = new Color32(246, 236, 212, 255);
            Color32 roof = new Color32(138, 86, 46, 255);
            Color32 door = new Color32(94, 58, 30, 255);
            Color32 loft = new Color32(72, 44, 22, 255);

            // Barn wall
            FillBox(px, s, s, 14, 12, 50, 38, wall);
            // Gable triangle
            for (int y = 37; y <= 52; y++)
            {
                float t = (y - 37f) / 15f;
                int half = Mathf.RoundToInt((1f - t) * 20f);
                FillBox(px, s, s, 32 - half, y, 32 + half, y, wall);
            }
            // Roof outline rafters
            DrawThickSegment(px, s, s, new Vector2(9f, 36f), new Vector2(32f, 54f), 3.6f, roof);
            DrawThickSegment(px, s, s, new Vector2(55f, 36f), new Vector2(32f, 54f), 3.6f, roof);

            // Doorway + loft window
            FillBox(px, s, s, 23, 12, 41, 30, door);
            FillBox(px, s, s, 28, 36, 36, 43, loft);
            // Cross beams on barn door
            DrawThickSegment(px, s, s, new Vector2(24f, 13f), new Vector2(40f, 29f), 1.3f, wall);
            DrawThickSegment(px, s, s, new Vector2(40f, 13f), new Vector2(24f, 29f), 1.3f, wall);

            ApplyOuterOutline(px, s, s, outline, 2);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Tied burlap feed sack filled with golden grain ("Besle (İnek Yemi)").
        /// </summary>
        private static Sprite CreateFeedSackIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(72, 44, 18, 255);
            Color32 sackLight = new Color32(224, 192, 136, 255);
            Color32 sackDark = new Color32(186, 148, 92, 255);
            Color32 grain = new Color32(252, 232, 152, 255);
            Color32 rope = new Color32(138, 86, 42, 255);

            // Grain mound peeking out top
            DrawAACircle(px, s, s, 32f, 45f, 11f, grain);
            // Plump sack body
            FillRoundedRect(px, s, s, 14f, 10f, 50f, 42f, 12f, sackLight, outline, 2.2f);
            // Bottom shade
            FillRoundedRect(px, s, s, 16f, 11f, 48f, 20f, 8f, sackDark, sackDark, 0f);
            // Rope tie collar
            DrawThickSegment(px, s, s, new Vector2(18f, 39f), new Vector2(46f, 39f), 3.0f, rope);

            ApplyOuterOutline(px, s, s, outline, 2);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// Classic silver dairy milk churn with lid, handles & front grip ("Sağ").
        /// </summary>
        private static Sprite CreateMilkChurnIconSprite(int s)
        {
            Texture2D tex = CreateTex(s, s);
            Color32[] px = new Color32[s * s];

            Color32 outline = new Color32(52, 62, 74, 255);
            Color32 steelLight = new Color32(230, 238, 246, 255);
            Color32 steelMid = new Color32(184, 198, 212, 255);
            Color32 steelDark = new Color32(136, 152, 168, 255);
            Color32 woodGrip = new Color32(184, 118, 62, 255);

            // Side handles
            DrawThickSegment(px, s, s, new Vector2(16f, 36f), new Vector2(16f, 45f), 2.5f, outline);
            DrawThickSegment(px, s, s, new Vector2(48f, 36f), new Vector2(48f, 45f), 2.5f, outline);

            // Churn cylinder body
            FillRoundedRect(px, s, s, 18f, 10f, 46f, 40f, 6f, steelMid, outline, 2.2f);
            // Specular highlight strip on left
            FillBox(px, s, s, 22, 13, 29, 37, steelLight);
            // Shading strip on right
            FillBox(px, s, s, 39, 13, 44, 37, steelDark);
            // Tapered neck & lid
            FillRoundedRect(px, s, s, 21f, 39f, 43f, 48f, 3f, steelLight, outline, 2.0f);
            FillRoundedRect(px, s, s, 19f, 47f, 45f, 54f, 3f, steelMid, outline, 2.0f);
            // Warm wooden front handle clasp
            FillRoundedRect(px, s, s, 24f, 23f, 40f, 30f, 3f, woodGrip, outline, 1.5f);

            ApplyOuterOutline(px, s, s, outline, 1);
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        // Pixel drawing helpers
        private static void FillBox(Color32[] px, int w, int h, int x0, int y0, int x1, int y1, Color32 col)
        {
            x0 = Mathf.Clamp(x0, 0, w - 1); x1 = Mathf.Clamp(x1, 0, w - 1);
            y0 = Mathf.Clamp(y0, 0, h - 1); y1 = Mathf.Clamp(y1, 0, h - 1);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    px[y * w + x] = col;
        }

        private static void FillRoundedRect(Color32[] px, int w, int h,
            float x0, float y0, float x1, float y1, float r, Color32 fill, Color32 outline, float outW)
        {
            float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
            float hw = (x1 - x0) * 0.5f, hh = (y1 - y0) * 0.5f;
            int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0 - 2)), ix1 = Mathf.Min(w - 1, Mathf.CeilToInt(x1 + 2));
            int iy0 = Mathf.Max(0, Mathf.FloorToInt(y0 - 2)), iy1 = Mathf.Min(h - 1, Mathf.CeilToInt(y1 + 2));
            for (int y = iy0; y <= iy1; y++)
            {
                for (int x = ix0; x <= ix1; x++)
                {
                    float sd = SdfRoundedBox(x - cx, y - cy, hw, hh, r);
                    if (sd <= 0.5f) px[y * w + x] = (outW > 0f && sd > -outW) ? outline : fill;
                }
            }
        }

        private static void DrawAACircle(Color32[] px, int w, int h, float cx, float cy, float r, Color32 col)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1.5f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1.5f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1.5f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1.5f));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float a = Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)));
                    if (a > 0.01f) BlendPixel(px, y * w + x, col, a);
                }
            }
        }

        private static void DrawKernel(Color32[] px, int w, int h,
            float cx, float cy, float rx, float ry, float deg, Color32 outline, Color32 lightCol, Color32 darkCol)
        {
            float rad = -deg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            int pad = Mathf.CeilToInt(Mathf.Max(rx, ry) + 2f);
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - pad)); y <= Mathf.Min(h - 1, Mathf.CeilToInt(cy + pad)); y++)
            {
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - pad)); x <= Mathf.Min(w - 1, Mathf.CeilToInt(cx + pad)); x++)
                {
                    float dx = x - cx, dy = y - cy;
                    float lx = dx * cos - dy * sin;
                    float ly = dx * sin + dy * cos;
                    float d = (lx * lx) / (rx * rx) + (ly * ly) / (ry * ry);
                    if (d <= 1.32f)
                    {
                        Color32 c = d > 0.80f ? outline : (Color32)Color.Lerp(darkCol, lightCol, Mathf.Clamp01(0.55f + (ly / ry) * 0.45f));
                        BlendPixel(px, y * w + x, c, Mathf.Clamp01((1.32f - d) * 5f));
                    }
                }
            }
        }

        private static void DrawThickSegment(Color32[] px, int w, int h, Vector2 a, Vector2 b, float r, Color32 col)
        {
            Vector2 ab = b - a;
            float lenSq = Mathf.Max(1e-5f, Vector2.Dot(ab, ab));
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 1.5f));
            int x1 = Mathf.Min(w - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 1.5f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 1.5f));
            int y1 = Mathf.Min(h - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 1.5f));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float t = Mathf.Clamp01(Vector2.Dot(new Vector2(x, y) - a, ab) / lenSq);
                    float alpha = Mathf.Clamp01(r + 0.5f - Vector2.Distance(new Vector2(x, y), a + ab * t));
                    if (alpha > 0.01f) BlendPixel(px, y * w + x, col, alpha);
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
                    bool near = false;
                    for (int oy = -thickness; oy <= thickness && !near; oy++)
                    {
                        int ny = y + oy;
                        if (ny < 0 || ny >= h) continue;
                        for (int ox = -thickness; ox <= thickness; ox++)
                        {
                            int nx = x + ox;
                            if (nx < 0 || nx >= w) continue;
                            if (ox * ox + oy * oy <= thickness * thickness + 1 && src[ny * w + nx].a > 120)
                            {
                                near = true;
                                break;
                            }
                        }
                    }
                    if (near) px[y * w + x] = outlineCol;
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

        private static void BlendPixel(Color32[] px, int idx, Color32 src, float scale)
        {
            float sa = (src.a / 255f) * scale;
            if (sa <= 0.001f) return;
            Color32 dst = px[idx];
            float da = dst.a / 255f;
            float outA = sa + da * (1f - sa);
            if (outA <= 0.001f) return;
            px[idx] = new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.r * sa + dst.r * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.g * sa + dst.g * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt((src.b * sa + dst.b * da * (1f - sa)) / outA), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(outA * 255f), 0, 255));
        }
    }
}
