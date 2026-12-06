using System.Collections.Generic;
using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Modern AAA Level-Up Celebration Screen ("SEVİYE ATLADIN! — LEVEL X"):
    /// Pops up smoothly when the player levels up, showcasing the new Level medallion,
    /// Gold bonus, Soil Plot capacity increase, and every newly unlocked crop, animal,
    /// production machine, and Order Board tier.
    /// </summary>
    public class LevelUpCelebrationUI : MonoBehaviour, IModalUI
    {
        public static LevelUpCelebrationUI Instance { get; private set; }

        private readonly Queue<FarmLevelRewardInfo> _pendingQueue = new Queue<FarmLevelRewardInfo>();

        private GameObject _modalRoot;
        private CanvasGroup _canvasGroup;
        private RectTransform _cardRect;
        private RectTransform _sunburstRect;
        private TextMeshProUGUI _levelNumberText;
        private TextMeshProUGUI _levelSubtitleText;
        private TextMeshProUGUI _goldBonusText;
        private TextMeshProUGUI _soilBonusText;
        private TextMeshProUGUI _unlocksListText;
        private Button _continueButton;

        private bool _isOpen;
        private float _animElapsed;

        public string WindowId => "LevelUpCelebrationUI";
        public bool IsOpen => _isOpen;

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

            // Smooth fade-in + spring pop animation (modern game feel)
            if (_canvasGroup != null)
            {
                _canvasGroup.alpha = Mathf.Clamp01(_animElapsed / 0.22f);
            }

            if (_cardRect != null)
            {
                float t = Mathf.Clamp01(_animElapsed / 0.34f);
                // Overshoot ease-out back curve
                float inv = t - 1f;
                float scale = 1f + inv * inv * (2.6f * inv + 1.6f);
                scale = Mathf.Lerp(0.84f, 1.0f, Mathf.Clamp(scale, 0f, 1.08f));
                _cardRect.localScale = Vector3.one * scale;
            }

            if (_sunburstRect != null)
            {
                _sunburstRect.Rotate(0f, 0f, -22f * Time.unscaledDeltaTime);
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && _animElapsed > 0.35f && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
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

            // Trigger celebratory fanfare + golden particle burst around the player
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

            if (_pendingQueue.Count > 0)
            {
                ShowNextInQueue();
            }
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
        }

        private void PopulateCard(FarmLevelRewardInfo info)
        {
            if (_levelNumberText != null)
            {
                _levelNumberText.text = $"LEVEL {info.NewLevel}";
            }

            if (_levelSubtitleText != null)
            {
                _levelSubtitleText.text = $"★  SEVİYE {info.NewLevel} OLDUN!  ★";
            }

            if (_goldBonusText != null)
            {
                _goldBonusText.text = $"+{info.GoldBonus}g\nALTIN ÖDÜLÜ";
            }

            if (_soilBonusText != null)
            {
                int gained = Mathf.Max(0, info.NewSoilLimit - info.PreviousSoilLimit);
                _soilBonusText.text = $"+{gained} PARSEL\nTARLA ({info.PreviousSoilLimit} → {info.NewSoilLimit})";
            }

            if (_unlocksListText != null)
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                if (info.Unlocks != null)
                {
                    for (int i = 0; i < info.Unlocks.Length; i++)
                    {
                        if (i > 0) sb.Append('\n');
                        sb.Append($"<color=#C47A12>✦</color>  {info.Unlocks[i]}");
                    }
                }
                _unlocksListText.text = sb.ToString();
            }
        }

        private void BuildUI()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero;
            rootRt.anchorMax = Vector2.one;
            rootRt.offsetMin = Vector2.zero;
            rootRt.offsetMax = Vector2.zero;

            TMP_FontAsset font = ResolveFont();

            // Fullscreen dark warm backdrop
            _modalRoot = new GameObject("LevelUpModalRoot", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _modalRoot.transform.SetParent(transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color32(12, 9, 6, 198);
            _canvasGroup = _modalRoot.GetComponent<CanvasGroup>();

            // Rotating subtle golden glow diamond behind the card header
            GameObject burstGo = new GameObject("GoldenSunburst", typeof(RectTransform), typeof(Image));
            burstGo.transform.SetParent(_modalRoot.transform, false);
            _sunburstRect = burstGo.GetComponent<RectTransform>();
            _sunburstRect.anchorMin = new Vector2(0.5f, 0.5f);
            _sunburstRect.anchorMax = new Vector2(0.5f, 0.5f);
            _sunburstRect.pivot = new Vector2(0.5f, 0.5f);
            _sunburstRect.anchoredPosition = new Vector2(0f, 195f);
            _sunburstRect.sizeDelta = new Vector2(180f, 180f);
            Image burstImg = burstGo.GetComponent<Image>();
            burstImg.color = new Color32(252, 206, 84, 58);
            burstImg.raycastTarget = false;

            // Main Celebration Card
            GameObject cardGo = new GameObject("CelebrationCard", typeof(RectTransform), typeof(Image), typeof(Outline));
            cardGo.transform.SetParent(_modalRoot.transform, false);
            _cardRect = cardGo.GetComponent<RectTransform>();
            _cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            _cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            _cardRect.pivot = new Vector2(0.5f, 0.5f);
            _cardRect.sizeDelta = new Vector2(610f, 470f);
            cardGo.GetComponent<Image>().color = new Color32(248, 236, 206, 255);
            Outline cardOut = cardGo.GetComponent<Outline>();
            cardOut.effectColor = new Color32(236, 186, 72, 255);
            cardOut.effectDistance = new Vector2(4f, -4f);

            // Top Royal Dark-Wood Ribbon Banner
            GameObject bannerGo = new GameObject("TopRibbon", typeof(RectTransform), typeof(Image));
            bannerGo.transform.SetParent(cardGo.transform, false);
            RectTransform bRt = bannerGo.GetComponent<RectTransform>();
            bRt.anchorMin = new Vector2(0f, 1f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.pivot = new Vector2(0.5f, 1f);
            bRt.anchoredPosition = Vector2.zero;
            bRt.sizeDelta = new Vector2(0f, 114f);
            bannerGo.GetComponent<Image>().color = new Color32(76, 46, 22, 255);

            _levelSubtitleText = CreateText(bannerGo.transform, "Subtitle", font, 16f, FontStyles.Bold, new Color32(252, 214, 104, 255), TextAlignmentOptions.Center);
            RectTransform subRt = _levelSubtitleText.rectTransform;
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0.5f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -12f);
            subRt.sizeDelta = new Vector2(-24f, 28f);

            _levelNumberText = CreateText(bannerGo.transform, "LevelHeadline", font, 46f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            RectTransform lvRt = _levelNumberText.rectTransform;
            lvRt.anchorMin = new Vector2(0f, 0f);
            lvRt.anchorMax = new Vector2(1f, 0f);
            lvRt.pivot = new Vector2(0.5f, 0f);
            lvRt.anchoredPosition = new Vector2(0f, 14f);
            lvRt.sizeDelta = new Vector2(-24f, 60f);

            // Bonus Pills Row (Gold Reward + Soil Plot Cap)
            GameObject goldPill = CreatePill(cardGo.transform, "GoldBonusPill", new Vector2(-142f, -162f), new Vector2(262f, 66f), new Color32(252, 226, 152, 255), new Color32(196, 134, 28, 255));
            _goldBonusText = CreateText(goldPill.transform, "GoldText", font, 16.5f, FontStyles.Bold, new Color32(104, 62, 12, 255), TextAlignmentOptions.Center);
            Stretch(_goldBonusText.rectTransform, 8f, 4f, 8f, 4f);

            GameObject soilPill = CreatePill(cardGo.transform, "SoilBonusPill", new Vector2(142f, -162f), new Vector2(262f, 66f), new Color32(214, 238, 194, 255), new Color32(66, 134, 58, 255));
            _soilBonusText = CreateText(soilPill.transform, "SoilText", font, 16.5f, FontStyles.Bold, new Color32(34, 78, 30, 255), TextAlignmentOptions.Center);
            Stretch(_soilBonusText.rectTransform, 8f, 4f, 8f, 4f);

            // "YENİ AÇILANLAR & ARTILAR" section header
            TextMeshProUGUI sectionTitle = CreateText(cardGo.transform, "UnlocksHeader", font, 14.5f, FontStyles.Bold, new Color32(118, 72, 30, 255), TextAlignmentOptions.MidlineLeft);
            sectionTitle.text = "YENİ AÇILANLAR & ARTILAR";
            RectTransform shRt = sectionTitle.rectTransform;
            shRt.anchorMin = new Vector2(0f, 1f);
            shRt.anchorMax = new Vector2(1f, 1f);
            shRt.pivot = new Vector2(0.5f, 1f);
            shRt.anchoredPosition = new Vector2(0f, -214f);
            shRt.sizeDelta = new Vector2(-64f, 24f);

            // Unlocks Parchment Box
            GameObject listBox = new GameObject("UnlocksListBox", typeof(RectTransform), typeof(Image), typeof(Outline));
            listBox.transform.SetParent(cardGo.transform, false);
            RectTransform lbRt = listBox.GetComponent<RectTransform>();
            lbRt.anchorMin = new Vector2(0.5f, 1f);
            lbRt.anchorMax = new Vector2(0.5f, 1f);
            lbRt.pivot = new Vector2(0.5f, 1f);
            lbRt.anchoredPosition = new Vector2(0f, -242f);
            lbRt.sizeDelta = new Vector2(546f, 138f);
            listBox.GetComponent<Image>().color = new Color32(240, 224, 188, 255);
            Outline lbOut = listBox.GetComponent<Outline>();
            lbOut.effectColor = new Color32(182, 146, 94, 220);
            lbOut.effectDistance = new Vector2(1.5f, -1.5f);

            _unlocksListText = CreateText(listBox.transform, "UnlocksListText", font, 15.5f, FontStyles.Bold, new Color32(54, 34, 16, 255), TextAlignmentOptions.TopLeft);
            _unlocksListText.textWrappingMode = TextWrappingModes.Normal;
            _unlocksListText.lineSpacing = 8f;
            Stretch(_unlocksListText.rectTransform, 18f, 12f, 18f, 12f);

            // Primary Continue Button
            GameObject btnGo = new GameObject("ContinueBtn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(Outline));
            btnGo.transform.SetParent(cardGo.transform, false);
            RectTransform btnRt = btnGo.GetComponent<RectTransform>();
            btnRt.anchorMin = new Vector2(0.5f, 0f);
            btnRt.anchorMax = new Vector2(0.5f, 0f);
            btnRt.pivot = new Vector2(0.5f, 0f);
            btnRt.anchoredPosition = new Vector2(0f, 22f);
            btnRt.sizeDelta = new Vector2(280f, 50f);
            Image btnBg = btnGo.GetComponent<Image>();
            btnBg.color = new Color32(62, 144, 58, 255);
            Outline btnOut = btnGo.GetComponent<Outline>();
            btnOut.effectColor = new Color32(242, 200, 96, 255);
            btnOut.effectDistance = new Vector2(2f, -2f);

            _continueButton = btnGo.GetComponent<Button>();
            _continueButton.targetGraphic = btnBg;
            _continueButton.onClick.AddListener(DismissCurrent);

            TextMeshProUGUI btnLbl = CreateText(btnGo.transform, "Label", font, 17f, FontStyles.Bold, Color.white, TextAlignmentOptions.Center);
            btnLbl.text = "HARİKA! DEVAM ET";
            Stretch(btnLbl.rectTransform, 8f, 4f, 8f, 4f);
        }

        private static GameObject CreatePill(Transform parent, string name, Vector2 pos, Vector2 size, Color bg, Color border)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            Outline outline = go.GetComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(2f, -2f);
            return go;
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
