using FarmASU.Core;
using FarmASU.Farming.Animals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// 1:1 Rustic Carved-Wood & Antique-Parchment Doghouse Menu UI:
    /// Uses the exact carved wood frame, paw-crest golden portrait frame (displaying the project's
    /// existing Portrait_KangalDog.png), notched parchment cards, collar/bowl headers, beveled hunger bar,
    /// wooden input box with pencil icon, and nailed/stitched action buttons.
    /// </summary>
    public class DoghouseMenuUI : MonoBehaviour, IModalUI
    {
        public static DoghouseMenuUI Instance { get; private set; }

        public string WindowId => "DoghouseMenu";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        // Reference design dimensions (673 x 522) scaled cleanly to 740 x 574 on 1920x1080
        private const float RefW = 673f;
        private const float RefH = 522f;
        private const float DisplayW = 740f;
        private const float DisplayH = 574f;
        private const string ResPrefix = "UI/VillageRelations/";

        private static readonly Color32 GoldTitle    = new Color32(246, 214, 134, 255);
        private static readonly Color32 InkEspresso  = new Color32(46, 26, 12, 255);
        private static readonly Color32 InkMuted     = new Color32(94, 66, 40, 255);
        private static readonly Color32 HungerGreen  = new Color32(98, 168, 56, 255);
        private static readonly Color32 HungerAmber  = new Color32(212, 134, 44, 255);

        private DoghouseController _activeDoghouse;
        private GameObject _panelRoot;
        private TMP_FontAsset _font;

        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _dogNameDisplayText;
        private TextMeshProUGUI _moodStatusText;
        private Image _hungerBarFill;
        private TextMeshProUGUI _hungerBarLabel;
        private TMP_InputField _nameInputField;
        private Button _feedButton;
        private Image _feedButtonImg;
        private TextMeshProUGUI _feedButtonLabel;

        private Sprite _fedSprite;
        private Sprite _feedGreenSprite;

        public static DoghouseMenuUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            DoghouseMenuUI existing = FindAnyObjectByType<DoghouseMenuUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[DoghouseMenuUI]");
            Instance = go.AddComponent<DoghouseMenuUI>();
            return Instance;
        }

        public static void OpenFor(DoghouseController doghouse)
        {
            if (doghouse == null) return;
            DoghouseMenuUI ui = EnsureCreated();
            ui._activeDoghouse = doghouse;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(ui);
            }
            else
            {
                ui.Open();
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _font = TMP_Settings.defaultFontAsset;
            BuildUI();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Open()
        {
            if (_panelRoot == null) BuildUI();
            _panelRoot.SetActive(true);
            if (_nameInputField != null && _activeDoghouse != null)
            {
                _nameInputField.text = _activeDoghouse.DogName;
            }
            RefreshUI();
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

        private void RefreshUI()
        {
            if (_activeDoghouse == null) return;

            string dogName = _activeDoghouse.DogName;
            float hunger01 = _activeDoghouse.Hunger01;
            int pct = Mathf.RoundToInt(hunger01 * 100f);

            if (_headerTitleText != null) _headerTitleText.text = $"KÖPEK KULÜBESİ • {dogName.ToUpperInvariant()}";
            if (_dogNameDisplayText != null) _dogNameDisplayText.text = dogName;
            if (_moodStatusText != null)
            {
                _moodStatusText.text = hunger01 >= 0.70f
                    ? "Çoban Köpeği • Tok ve Çok Mutlu"
                    : hunger01 >= 0.35f
                        ? "Çoban Köpeği • Neşeli & Nöbette"
                        : "Çoban Köpeği • Acıktı, Mama Bekliyor!";
                _moodStatusText.color = hunger01 < 0.35f ? new Color32(174, 48, 32, 255) : InkMuted;
            }

            if (_hungerBarFill != null)
            {
                float fill = hunger01 > 0f ? Mathf.Max(0.05f, hunger01) : 0f;
                _hungerBarFill.rectTransform.anchorMin = Vector2.zero;
                _hungerBarFill.rectTransform.anchorMax = new Vector2(fill, 1f);
                _hungerBarFill.rectTransform.offsetMin = Vector2.zero;
                _hungerBarFill.rectTransform.offsetMax = Vector2.zero;
                _hungerBarFill.color = hunger01 >= 0.40f ? HungerGreen : HungerAmber;
            }

            if (_hungerBarLabel != null)
            {
                _hungerBarLabel.text = $"Tokluk: %{pct}";
            }

            bool isFull = hunger01 >= 0.96f;
            if (_feedButton != null) _feedButton.interactable = !isFull;
            if (_feedButtonImg != null)
            {
                if (isFull && _fedSprite != null)
                {
                    _feedButtonImg.sprite = _fedSprite;
                    _feedButtonImg.color = Color.white;
                }
                else if (!isFull && _feedGreenSprite != null)
                {
                    _feedButtonImg.sprite = _feedGreenSprite;
                    _feedButtonImg.color = Color.white;
                }
                else
                {
                    _feedButtonImg.color = isFull ? new Color32(142, 126, 86, 255) : new Color32(63, 124, 70, 255);
                }
            }

            if (_feedButtonLabel != null)
            {
                // DogUI_Btn_Fed.png already has the crisp 1:1 "KARNI TOK ✓" label baked in!
                if (isFull && _fedSprite != null)
                {
                    _feedButtonLabel.text = string.Empty;
                }
                else
                {
                    _feedButtonLabel.text = isFull
                        ? "KARNI TOK ✓"
                        : $"KÖPEĞİ BESLE ({DoghouseController.FeedGoldCost}$)";
                }
            }
        }

        private void OnSaveNameClicked()
        {
            if (_activeDoghouse == null || _nameInputField == null) return;
            _activeDoghouse.RenameDog(_nameInputField.text);
            _nameInputField.text = _activeDoghouse.DogName;
            RefreshUI();
        }

        private void OnFeedClicked()
        {
            if (_activeDoghouse == null) return;
            _activeDoghouse.TryFeedDog();
            RefreshUI();
        }

        // =====================================================================
        // 1:1 UI CONSTRUCTION MAPPED PIXEL-EXACT TO DogUI_Panel_Base.png
        // =====================================================================

        private void BuildUI()
        {
            GameObject canvasGo = new GameObject("DoghouseMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);

            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 225;

            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _panelRoot = CreateUI("Backdrop", canvasGo.transform);
            StretchFull(_panelRoot.GetComponent<RectTransform>());
            _panelRoot.AddComponent<Image>().color = new Color32(14, 9, 5, 178);
            Button bgBtn = _panelRoot.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(CloseViaManager);

            // Main 1:1 Panel Frame (740 x 574 = exact 673:522 aspect ratio)
            GameObject frame = CreateUI("DoghousePanelFrame", _panelRoot.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(DisplayW, DisplayH);

            Image baseImg = frame.AddComponent<Image>();
            Sprite baseSprite = LoadResourceSprite(ResPrefix + "DogUI_Panel_Base");
            if (baseSprite != null)
            {
                baseImg.sprite = baseSprite;
                baseImg.preserveAspect = true;
                baseImg.color = Color.white;
            }
            else
            {
                baseImg.color = new Color32(91, 56, 32, 255);
            }
            baseImg.raycastTarget = true;

            Shadow frameShadow = frame.AddComponent<Shadow>();
            frameShadow.effectColor = new Color32(8, 4, 2, 200);
            frameShadow.effectDistance = new Vector2(0f, -10f);

            // 1. Header Row: Dynamic "KÖPEK KULÜBESİ • <NAME>" + Wheat/Paw/Bone Flourish
            GameObject headerRow = CreateUI("HeaderRow", frame.transform);
            SetRefRect(headerRow.GetComponent<RectTransform>(), 32f, 18f, 514f, 64f);
            HorizontalLayoutGroup hHlg = headerRow.AddComponent<HorizontalLayoutGroup>();
            hHlg.childAlignment = TextAnchor.MiddleLeft;
            hHlg.spacing = 10f;
            hHlg.childControlWidth = true;
            hHlg.childControlHeight = true;
            hHlg.childForceExpandWidth = false;
            hHlg.childForceExpandHeight = false;

            _headerTitleText = CreateTMP("HeaderTitle", headerRow.transform, "KÖPEK KULÜBESİ • KARABAŞ", 28f, FontStyles.Bold, GoldTitle, TextAlignmentOptions.MidlineLeft);
            _headerTitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _headerTitleText.enableAutoSizing = true;
            _headerTitleText.fontSizeMin = 18f;
            _headerTitleText.fontSizeMax = 28f;
            LayoutElement titleLe = _headerTitleText.gameObject.AddComponent<LayoutElement>();
            titleLe.flexibleWidth = 0f;
            Shadow titleSh = _headerTitleText.gameObject.AddComponent<Shadow>();
            titleSh.effectColor = new Color32(28, 14, 4, 230);
            titleSh.effectDistance = new Vector2(1.5f, -2f);

            Sprite flourishSpr = LoadResourceSprite(ResPrefix + "DogUI_HeaderFlourish");
            if (flourishSpr != null)
            {
                GameObject flGo = CreateUI("HeaderFlourish", headerRow.transform);
                Image flImg = flGo.AddComponent<Image>();
                flImg.sprite = flourishSpr;
                flImg.preserveAspect = true;
                flImg.raycastTarget = false;
                LayoutElement flLe = flGo.AddComponent<LayoutElement>();
                flLe.minWidth = 86f;
                flLe.preferredWidth = 86f;
                flLe.minHeight = 36f;
                flLe.preferredHeight = 36f;
            }

            // 2. Crimson Close Button ("✕ KAPAT [Esc]") — exact 1:1 sprite
            GameObject closeGo = CreateUI("CloseBtn", frame.transform);
            SetRefRect(closeGo.GetComponent<RectTransform>(), 528f, 15f, 670f, 66f);
            Image closeImg = closeGo.AddComponent<Image>();
            Sprite closeSpr = LoadResourceSprite(ResPrefix + "DogUI_Btn_Close");
            if (closeSpr != null)
            {
                closeImg.sprite = closeSpr;
                closeImg.preserveAspect = true;
                closeImg.color = Color.white;
            }
            else
            {
                closeImg.color = new Color32(158, 53, 42, 255);
                TextMeshProUGUI fbClose = CreateTMP("Label", closeGo.transform, "✕ KAPAT [Esc]", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(fbClose.rectTransform);
            }
            Button closeBtn = closeGo.AddComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            ApplySubtleHoverTint(closeBtn);
            closeBtn.onClick.AddListener(CloseViaManager);

            // 3. Card 1 — Existing Project Kangal Dog Portrait inside the exact ornate golden paw-crest frame!
            Sprite dogSpr = LoadResourceSprite(ResPrefix + "Portrait_KangalDog");
            if (dogSpr != null)
            {
                GameObject portGo = CreateUI("ExistingKangalPortrait", frame.transform);
                SetRefRect(portGo.GetComponent<RectTransform>(), 73f, 126f, 159f, 212f);
                Image dImg = portGo.AddComponent<Image>();
                dImg.sprite = dogSpr;
                dImg.preserveAspect = true;
                dImg.raycastTarget = false;
            }

            // 4. Card 1 — Dog Name + Mood Status + Heart-Paw icon
            _dogNameDisplayText = CreateTMP("DogName", frame.transform, "Karabaş", 30f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.MidlineLeft);
            SetRefRect(_dogNameDisplayText.rectTransform, 184f, 114f, 616f, 150f);

            GameObject moodRow = CreateUI("MoodRow", frame.transform);
            SetRefRect(moodRow.GetComponent<RectTransform>(), 184f, 150f, 616f, 178f);
            HorizontalLayoutGroup mHlg = moodRow.AddComponent<HorizontalLayoutGroup>();
            mHlg.childAlignment = TextAnchor.MiddleLeft;
            mHlg.spacing = 8f;
            mHlg.childControlWidth = true;
            mHlg.childControlHeight = true;
            mHlg.childForceExpandWidth = false;
            mHlg.childForceExpandHeight = false;

            _moodStatusText = CreateTMP("MoodText", moodRow.transform, "Çoban Köpeği • Tok ve Çok Mutlu", 16.5f, FontStyles.Normal, InkMuted, TextAlignmentOptions.MidlineLeft);
            _moodStatusText.textWrappingMode = TextWrappingModes.NoWrap;

            Sprite heartPawSpr = LoadResourceSprite(ResPrefix + "DogUI_HeartPaw");
            if (heartPawSpr != null)
            {
                GameObject hpGo = CreateUI("HeartPawIcon", moodRow.transform);
                Image hpImg = hpGo.AddComponent<Image>();
                hpImg.sprite = heartPawSpr;
                hpImg.preserveAspect = true;
                hpImg.raycastTarget = false;
                LayoutElement hpLe = hpGo.AddComponent<LayoutElement>();
                hpLe.minWidth = 24f;
                hpLe.preferredWidth = 24f;
                hpLe.minHeight = 22f;
                hpLe.preferredHeight = 22f;
            }

            // 5. Card 1 — Beveled Hunger Bar Fill + Left Bowl Icon + Centered "Tokluk: %XX"
            GameObject barArea = CreateUI("HungerBarArea", frame.transform);
            SetRefRect(barArea.GetComponent<RectTransform>(), 192f, 191f, 624f, 212f);

            GameObject barFillGo = CreateUI("Fill", barArea.transform);
            StretchFull(barFillGo.GetComponent<RectTransform>());
            _hungerBarFill = barFillGo.AddComponent<Image>();
            _hungerBarFill.color = HungerGreen;
            _hungerBarFill.raycastTarget = false;

            // Glossy top highlight strip along the green bar (matches reference specular sheen!)
            GameObject barGloss = CreateUI("Gloss", barFillGo.transform);
            RectTransform glRt = barGloss.GetComponent<RectTransform>();
            glRt.anchorMin = new Vector2(0f, 0.52f);
            glRt.anchorMax = new Vector2(1f, 1f);
            glRt.offsetMin = Vector2.zero;
            glRt.offsetMax = Vector2.zero;
            Image glImg = barGloss.AddComponent<Image>();
            glImg.color = new Color32(228, 255, 192, 95);
            glImg.raycastTarget = false;

            Sprite bowlSpr = LoadResourceSprite(ResPrefix + "DogUI_BarBowl");
            if (bowlSpr != null)
            {
                GameObject bowlGo = CreateUI("BarBowlIcon", frame.transform);
                SetRefRect(bowlGo.GetComponent<RectTransform>(), 194f, 189f, 226f, 214f);
                Image bImg = bowlGo.AddComponent<Image>();
                bImg.sprite = bowlSpr;
                bImg.preserveAspect = true;
                bImg.raycastTarget = false;
            }

            _hungerBarLabel = CreateTMP("HungerLabel", barArea.transform, "Tokluk: %80", 16f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(_hungerBarLabel.rectTransform);
            Outline barTxtOut = _hungerBarLabel.gameObject.AddComponent<Outline>();
            barTxtOut.effectColor = new Color32(28, 18, 6, 235);
            barTxtOut.effectDistance = new Vector2(1.2f, -1.2f);

            // 6. Card 2 — Transparent TMP_InputField sitting inside the exact carved wood box (with pencil icon on right!)
            _nameInputField = CreateInputFieldInBase(frame.transform, 74f, 314f, 398f, 350f, "Köpeğinin adını yaz...");
            _nameInputField.characterLimit = 20;
            _nameInputField.onSubmit.AddListener(_ => OnSaveNameClicked());

            // 7. Card 2 — Nailed Wooden "İSMİ KAYDET" Button (exact 1:1 sprite)
            GameObject saveGo = CreateUI("SaveNameBtn", frame.transform);
            SetRefRect(saveGo.GetComponent<RectTransform>(), 456f, 300f, 638f, 364f);
            Image saveImg = saveGo.AddComponent<Image>();
            Sprite saveSpr = LoadResourceSprite(ResPrefix + "DogUI_Btn_Save");
            if (saveSpr != null)
            {
                saveImg.sprite = saveSpr;
                saveImg.preserveAspect = true;
                saveImg.color = Color.white;
            }
            else
            {
                saveImg.color = new Color32(168, 116, 42, 255);
                TextMeshProUGUI fbSave = CreateTMP("Label", saveGo.transform, "İSMİ KAYDET", 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
                StretchFull(fbSave.rectTransform);
            }
            Button saveBtn = saveGo.AddComponent<Button>();
            saveBtn.targetGraphic = saveImg;
            ApplySubtleHoverTint(saveBtn);
            saveBtn.onClick.AddListener(OnSaveNameClicked);

            // 8. Card 3 — Stitched Feed / Fed Button (1:1 DogUI_Btn_Fed when full, stitched green DogUI_Btn_FeedGreen when hungry!)
            _fedSprite = LoadResourceSprite(ResPrefix + "DogUI_Btn_Fed");
            _feedGreenSprite = LoadResourceSprite(ResPrefix + "DogUI_Btn_FeedGreen");

            GameObject feedGo = CreateUI("FeedBtn", frame.transform);
            SetRefRect(feedGo.GetComponent<RectTransform>(), 402f, 438f, 638f, 504f);
            _feedButtonImg = feedGo.AddComponent<Image>();
            _feedButtonImg.preserveAspect = true;
            _feedButtonImg.color = Color.white;
            if (_feedGreenSprite != null) _feedButtonImg.sprite = _feedGreenSprite;

            _feedButton = feedGo.AddComponent<Button>();
            _feedButton.targetGraphic = _feedButtonImg;
            ApplySubtleHoverTint(_feedButton);
            _feedButton.onClick.AddListener(OnFeedClicked);

            _feedButtonLabel = CreateTMP("FeedLabel", feedGo.transform, $"KÖPEĞİ BESLE ({DoghouseController.FeedGoldCost}g)", 18f, FontStyles.Bold, new Color32(255, 248, 232, 255), TextAlignmentOptions.Center);
            StretchFull(_feedButtonLabel.rectTransform, 14f, 6f, 14f, 6f);
            Outline fLblOut = _feedButtonLabel.gameObject.AddComponent<Outline>();
            fLblOut.effectColor = new Color32(24, 42, 16, 220);
            fLblOut.effectDistance = new Vector2(1.2f, -1.2f);

            _panelRoot.SetActive(false);
        }

        private TMP_InputField CreateInputFieldInBase(Transform parent, float x0, float y0, float x1, float y1, string placeholder)
        {
            GameObject go = CreateUI("NameInputField", parent);
            SetRefRect(go.GetComponent<RectTransform>(), x0, y0, x1, y1);
            Image bg = go.AddComponent<Image>();
            bg.color = new Color32(255, 255, 255, 1); // Transparent click hit area over exact base-art wood input box!

            GameObject textArea = CreateUI("TextArea", go.transform);
            StretchFull(textArea.GetComponent<RectTransform>(), 6f, 2f, 6f, 2f);
            textArea.AddComponent<RectMask2D>();

            TextMeshProUGUI phTmp = CreateTMP("Placeholder", textArea.transform, placeholder, 20f, FontStyles.Italic, new Color32(154, 134, 108, 255), TextAlignmentOptions.MidlineLeft);
            StretchFull(phTmp.rectTransform);

            TextMeshProUGUI valTmp = CreateTMP("Text", textArea.transform, "", 22f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.MidlineLeft);
            StretchFull(valTmp.rectTransform);

            TMP_InputField input = go.AddComponent<TMP_InputField>();
            input.textViewport = textArea.GetComponent<RectTransform>();
            input.textComponent = valTmp;
            input.placeholder = phTmp;
            input.targetGraphic = bg;
            input.caretColor = InkEspresso;
            input.selectionColor = new Color32(216, 173, 86, 120);
            return input;
        }

        /// <summary>
        /// Maps a pixel rectangle (x0, y0)-(x1, y1) in top-left image space (673 x 522)
        /// into normalized anchors inside the 1:1 panel frame.
        /// </summary>
        private static void SetRefRect(RectTransform rt, float x0, float y0, float x1, float y1)
        {
            float minX = x0 / RefW;
            float maxX = x1 / RefW;
            float minY = 1f - (y1 / RefH);
            float maxY = 1f - (y0 / RefH);
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void ApplySubtleHoverTint(Button btn)
        {
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color32(255, 246, 224, 255);
            cb.pressedColor = new Color32(212, 200, 180, 255);
            cb.disabledColor = Color.white;
            cb.fadeDuration = 0.08f;
            btn.colors = cb;
        }

        private static Sprite LoadResourceSprite(string resourcePath)
        {
            Sprite s = Resources.Load<Sprite>(resourcePath);
            if (s != null) return s;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;

            tex.filterMode = FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static GameObject CreateUI(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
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

        private static void StretchFull(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
        }
    }
}
