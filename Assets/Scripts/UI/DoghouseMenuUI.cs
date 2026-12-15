using FarmASU.Core;
using FarmASU.Farming.Animals;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Rustic Carved-Walnut & Antique-Parchment Doghouse Menu UI:
    /// Opened when interacting ([E]) with the Doghouse or the Shepherd Dog.
    /// Allows naming/renaming the dog anytime (TMP_InputField) and feeding the dog!
    /// </summary>
    public class DoghouseMenuUI : MonoBehaviour, IModalUI
    {
        public static DoghouseMenuUI Instance { get; private set; }

        public string WindowId => "DoghouseMenu";
        public bool IsOpen => _panelRoot != null && _panelRoot.activeSelf;

        private static readonly Color32 WoodOuterBg     = new Color32(91, 56, 32, 255);
        private static readonly Color32 GoldBorder      = new Color32(216, 173, 86, 255);
        private static readonly Color32 GoldTitle       = new Color32(246, 216, 140, 255);
        private static readonly Color32 ParchmentPage   = new Color32(244, 232, 205, 255);
        private static readonly Color32 CardCream       = new Color32(251, 244, 228, 255);
        private static readonly Color32 CardBorderOuter = new Color32(194, 166, 119, 255);
        private static readonly Color32 CloseBtnBg      = new Color32(158, 53, 42, 255);
        private static readonly Color32 GreenBtnBg      = new Color32(63, 124, 70, 255);
        private static readonly Color32 GoldBtnBg       = new Color32(168, 116, 42, 255);
        private static readonly Color32 InkEspresso     = new Color32(43, 24, 10, 255);
        private static readonly Color32 InkMuted        = new Color32(102, 72, 44, 255);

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
                _moodStatusText.color = hunger01 < 0.35f ? new Color32(172, 52, 34, 255) : InkMuted;
            }

            if (_hungerBarFill != null)
            {
                _hungerBarFill.rectTransform.anchorMin = Vector2.zero;
                _hungerBarFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(hunger01), 1f);
                _hungerBarFill.rectTransform.offsetMin = Vector2.zero;
                _hungerBarFill.rectTransform.offsetMax = Vector2.zero;
                _hungerBarFill.color = hunger01 >= 0.40f
                    ? new Color32(106, 166, 68, 255)
                    : new Color32(208, 128, 42, 255);
            }

            if (_hungerBarLabel != null)
            {
                _hungerBarLabel.text = $"Tokluk: %{pct}";
            }

            bool isFull = hunger01 >= 0.96f;
            if (_feedButton != null) _feedButton.interactable = !isFull;
            if (_feedButtonImg != null)
            {
                _feedButtonImg.color = isFull ? new Color32(138, 126, 108, 230) : GreenBtnBg;
            }
            if (_feedButtonLabel != null)
            {
                _feedButtonLabel.text = isFull
                    ? "KARNİ TOK ★"
                    : $"KÖPEĞİ BESLE ({DoghouseController.FeedGoldCost}g)";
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
            _panelRoot.AddComponent<Image>().color = new Color32(16, 10, 6, 178);
            Button bgBtn = _panelRoot.AddComponent<Button>();
            bgBtn.transition = Selectable.Transition.None;
            bgBtn.onClick.AddListener(CloseViaManager);

            // Outer Carved Walnut Book Frame (640 x 510)
            GameObject frame = CreateUI("WoodFrame", _panelRoot.transform);
            RectTransform fRt = frame.GetComponent<RectTransform>();
            fRt.anchorMin = new Vector2(0.5f, 0.5f);
            fRt.anchorMax = new Vector2(0.5f, 0.5f);
            fRt.pivot = new Vector2(0.5f, 0.5f);
            fRt.sizeDelta = new Vector2(640f, 510f);
            frame.AddComponent<Image>().color = WoodOuterBg;

            Outline fOut = frame.AddComponent<Outline>();
            fOut.effectColor = GoldBorder;
            fOut.effectDistance = new Vector2(3f, -3f);

            Shadow fSh = frame.AddComponent<Shadow>();
            fSh.effectColor = new Color32(10, 5, 2, 200);
            fSh.effectDistance = new Vector2(0f, -8f);

            // Header Title
            _headerTitleText = CreateTMP("Title", frame.transform, "KÖPEK KULÜBESİ", 24f, FontStyles.Bold, GoldTitle, TextAlignmentOptions.MidlineLeft);
            SetTopLeft(_headerTitleText.rectTransform, 26f, -14f, 440f, 42f);

            // Crimson Close Button
            GameObject closeGo = CreateUI("CloseBtn", frame.transform);
            SetTopRight(closeGo.GetComponent<RectTransform>(), -20f, -14f, 132f, 40f);
            Image cImg = closeGo.AddComponent<Image>();
            cImg.color = CloseBtnBg;
            Outline cOut = closeGo.AddComponent<Outline>();
            cOut.effectColor = GoldBorder;
            cOut.effectDistance = new Vector2(1.8f, -1.8f);
            Button cBtn = closeGo.AddComponent<Button>();
            cBtn.targetGraphic = cImg;
            cBtn.onClick.AddListener(CloseViaManager);
            TextMeshProUGUI cTxt = CreateTMP("Label", closeGo.transform, "Kapat [Esc]", 16.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(cTxt.rectTransform);

            // Inner Antique Parchment Page
            GameObject sheet = CreateUI("ParchmentSheet", frame.transform);
            StretchFull(sheet.GetComponent<RectTransform>(), 20f, 20f, 20f, 70f);
            sheet.AddComponent<Image>().color = ParchmentPage;
            Outline sOut = sheet.AddComponent<Outline>();
            sOut.effectColor = new Color32(142, 104, 62, 220);
            sOut.effectDistance = new Vector2(2f, -2f);

            // --- 1. Top Dog Profile Card (Portrait + Name + Hunger Bar) ---
            GameObject profileCard = CreateCard("ProfileCard", sheet.transform, 18f, -18f, 564f, 128f);

            GameObject portGo = CreateUI("DogPortrait", profileCard.transform);
            SetTopLeft(portGo.GetComponent<RectTransform>(), 14f, -14f, 100f, 100f);
            Image pBg = portGo.AddComponent<Image>();
            pBg.color = new Color32(236, 222, 192, 255);
            Outline pOut = portGo.AddComponent<Outline>();
            pOut.effectColor = CardBorderOuter;
            pOut.effectDistance = new Vector2(2f, -2f);

            Sprite dogSpr = LoadResourceSprite("UI/VillageRelations/Portrait_KangalDog");
            if (dogSpr != null)
            {
                GameObject imgGo = CreateUI("Img", portGo.transform);
                StretchFull(imgGo.GetComponent<RectTransform>(), 4f, 4f, 4f, 4f);
                Image dImg = imgGo.AddComponent<Image>();
                dImg.sprite = dogSpr;
                dImg.preserveAspect = true;
                dImg.raycastTarget = false;
            }

            _dogNameDisplayText = CreateTMP("DogName", profileCard.transform, "Karabaş", 26f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.TopLeft);
            SetTopLeft(_dogNameDisplayText.rectTransform, 130f, -16f, 410f, 34f);

            _moodStatusText = CreateTMP("Mood", profileCard.transform, "Çoban Köpeği • Tok ve Çok Mutlu", 15f, FontStyles.Italic, InkMuted, TextAlignmentOptions.TopLeft);
            SetTopLeft(_moodStatusText.rectTransform, 130f, -50f, 410f, 24f);

            // Hunger Bar
            GameObject barTrack = CreateUI("HungerBarTrack", profileCard.transform);
            SetTopLeft(barTrack.GetComponent<RectTransform>(), 130f, -84f, 414f, 26f);
            barTrack.AddComponent<Image>().color = new Color32(224, 210, 178, 255);
            Outline btOut = barTrack.AddComponent<Outline>();
            btOut.effectColor = new Color32(138, 102, 54, 255);
            btOut.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject barFill = CreateUI("Fill", barTrack.transform);
            StretchFull(barFill.GetComponent<RectTransform>());
            _hungerBarFill = barFill.AddComponent<Image>();
            _hungerBarFill.color = new Color32(106, 166, 68, 255);
            _hungerBarFill.raycastTarget = false;

            _hungerBarLabel = CreateTMP("BarLabel", barTrack.transform, "Tokluk: %80", 14f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.Center);
            StretchFull(_hungerBarLabel.rectTransform);

            // --- 2. Rename Card ("KÖPEĞE İSİM KOY / DEĞİŞTİR") ---
            GameObject renameCard = CreateCard("RenameCard", sheet.transform, 18f, -162f, 564f, 118f);
            TextMeshProUGUI renameTitle = CreateTMP("RenameTitle", renameCard.transform, "KÖPEĞE İSİM KOY / DEĞİŞTİR", 16.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.TopLeft);
            SetTopLeft(renameTitle.rectTransform, 16f, -14f, 520f, 26f);

            _nameInputField = CreateInputField(renameCard.transform, 16f, -50f, 356f, 48f, "Köpeğinin adını yaz...");
            _nameInputField.characterLimit = 20;
            _nameInputField.onSubmit.AddListener(_ => OnSaveNameClicked());

            GameObject saveNameGo = CreateUI("SaveNameBtn", renameCard.transform);
            SetTopRight(saveNameGo.GetComponent<RectTransform>(), -16f, -50f, 162f, 48f);
            Image snImg = saveNameGo.AddComponent<Image>();
            snImg.color = GoldBtnBg;
            Outline snOut = saveNameGo.AddComponent<Outline>();
            snOut.effectColor = GoldBorder;
            snOut.effectDistance = new Vector2(1.8f, -1.8f);
            Button snBtn = saveNameGo.AddComponent<Button>();
            snBtn.targetGraphic = snImg;
            snBtn.onClick.AddListener(OnSaveNameClicked);
            TextMeshProUGUI snTxt = CreateTMP("Label", saveNameGo.transform, "İSMİ KAYDET", 16.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(snTxt.rectTransform);

            // --- 3. Feed Card ("BESLEME & BAKIM") ---
            GameObject feedCard = CreateCard("FeedCard", sheet.transform, 18f, -296f, 564f, 114f);
            TextMeshProUGUI feedTitle = CreateTMP("FeedTitle", feedCard.transform, "BESLEME & BAKIM", 16.5f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.TopLeft);
            SetTopLeft(feedTitle.rectTransform, 16f, -12f, 520f, 24f);

            TextMeshProUGUI feedDesc = CreateTMP("FeedDesc", feedCard.transform,
                "Mama verdiğinde köpeğin koşarak kulübeye gelir ve afiyetle karnını doyurur.",
                13.5f, FontStyles.Italic, InkMuted, TextAlignmentOptions.TopLeft);
            SetTopLeft(feedDesc.rectTransform, 16f, -38f, 314f, 60f);

            GameObject feedBtnGo = CreateUI("FeedBtn", feedCard.transform);
            SetTopRight(feedBtnGo.GetComponent<RectTransform>(), -16f, -44f, 214f, 50f);
            _feedButtonImg = feedBtnGo.AddComponent<Image>();
            _feedButtonImg.color = GreenBtnBg;
            Outline fbOut = feedBtnGo.AddComponent<Outline>();
            fbOut.effectColor = GoldBorder;
            fbOut.effectDistance = new Vector2(2f, -2f);
            _feedButton = feedBtnGo.AddComponent<Button>();
            _feedButton.targetGraphic = _feedButtonImg;
            _feedButton.onClick.AddListener(OnFeedClicked);
            _feedButtonLabel = CreateTMP("Label", feedBtnGo.transform, $"KÖPEĞİ BESLE ({DoghouseController.FeedGoldCost}g)", 16.5f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            StretchFull(_feedButtonLabel.rectTransform);

            _panelRoot.SetActive(false);
        }

        private GameObject CreateCard(string name, Transform parent, float x, float y, float w, float h)
        {
            GameObject card = CreateUI(name, parent);
            SetTopLeft(card.GetComponent<RectTransform>(), x, y, w, h);
            card.AddComponent<Image>().color = CardCream;
            Outline o = card.AddComponent<Outline>();
            o.effectColor = CardBorderOuter;
            o.effectDistance = new Vector2(1.8f, -1.8f);
            return card;
        }

        private TMP_InputField CreateInputField(Transform parent, float x, float y, float w, float h, string placeholder)
        {
            GameObject go = CreateUI("NameInputField", parent);
            SetTopLeft(go.GetComponent<RectTransform>(), x, y, w, h);
            Image bg = go.AddComponent<Image>();
            bg.color = Color.white;
            Outline o = go.AddComponent<Outline>();
            o.effectColor = new Color32(158, 122, 74, 255);
            o.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject textArea = CreateUI("TextArea", go.transform);
            StretchFull(textArea.GetComponent<RectTransform>(), 12f, 6f, 12f, 6f);
            textArea.AddComponent<RectMask2D>();

            TextMeshProUGUI phTmp = CreateTMP("Placeholder", textArea.transform, placeholder, 17f, FontStyles.Italic, new Color32(154, 134, 108, 255), TextAlignmentOptions.MidlineLeft);
            StretchFull(phTmp.rectTransform);

            TextMeshProUGUI valTmp = CreateTMP("Text", textArea.transform, "", 18f, FontStyles.Bold, InkEspresso, TextAlignmentOptions.MidlineLeft);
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
    }
}
