using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Compact, non-blocking top-right Cozy Rustic Parchment & Gold-Bezel card showing the
    /// active Day-1 onboarding task ("İLK ADIMLAR"), progress counter, and Gold/XP reward.
    /// Automatically hides itself once all starter quests are completed.
    /// </summary>
    public class StarterQuestHUD : MonoBehaviour
    {
        public static StarterQuestHUD Instance { get; private set; }

        private GameObject _cardRoot;
        private TextMeshProUGUI _headerText;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _descText;
        private TextMeshProUGUI _rewardText;
        private Image _progressFill;

        private StarterQuestManager _questManager;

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
        }

        private void BindQuestManager()
        {
            if (_questManager != null) return;
            _questManager = StarterQuestManager.EnsureInstance();
            if (_questManager != null)
            {
                _questManager.OnQuestStateChanged += RefreshDisplay;
            }
        }

        private void BuildCardUI()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            rootRt.anchorMin = new Vector2(1f, 1f);
            rootRt.anchorMax = new Vector2(1f, 1f);
            rootRt.pivot = new Vector2(1f, 1f);
            rootRt.anchoredPosition = new Vector2(-18f, -18f);
            rootRt.sizeDelta = new Vector2(316f, 126f);

            // Outer brass/gold bezel card
            _cardRoot = new GameObject("QuestCardPanel", typeof(RectTransform), typeof(Image), typeof(Outline));
            _cardRoot.transform.SetParent(transform, false);
            RectTransform cardRt = _cardRoot.GetComponent<RectTransform>();
            cardRt.anchorMin = Vector2.zero;
            cardRt.anchorMax = Vector2.one;
            cardRt.offsetMin = Vector2.zero;
            cardRt.offsetMax = Vector2.zero;

            Image cardBg = _cardRoot.GetComponent<Image>();
            cardBg.color = new Color32(246, 232, 198, 240); // Warm cozy parchment
            cardBg.raycastTarget = false;

            Outline cardOutline = _cardRoot.GetComponent<Outline>();
            cardOutline.effectColor = new Color32(94, 58, 28, 255); // Dark wood border
            cardOutline.effectDistance = new Vector2(2.5f, -2.5f);

            TMP_FontAsset sharedFont = ResolveFont();

            // Header bar (dark rustic wood strip)
            GameObject headerGo = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(_cardRoot.transform, false);
            RectTransform headerRt = headerGo.GetComponent<RectTransform>();
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.anchoredPosition = Vector2.zero;
            headerRt.sizeDelta = new Vector2(0f, 28f);
            Image headerImg = headerGo.GetComponent<Image>();
            headerImg.color = new Color32(84, 50, 26, 250);
            headerImg.raycastTarget = false;

            _headerText = CreateText(headerGo.transform, "HeaderLabel", sharedFont, 13f, FontStyles.Bold, new Color32(252, 214, 108, 255), TextAlignmentOptions.MidlineLeft);
            RectTransform hTxtRt = _headerText.GetComponent<RectTransform>();
            hTxtRt.anchorMin = Vector2.zero;
            hTxtRt.anchorMax = Vector2.one;
            hTxtRt.offsetMin = new Vector2(12f, 0f);
            hTxtRt.offsetMax = new Vector2(-12f, 0f);

            // Quest Title
            _titleText = CreateText(_cardRoot.transform, "QuestTitle", sharedFont, 16.5f, FontStyles.Bold, new Color32(58, 34, 16, 255), TextAlignmentOptions.TopLeft);
            RectTransform titleRt = _titleText.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -34f);
            titleRt.sizeDelta = new Vector2(-24f, 24f);

            // Quest Description
            _descText = CreateText(_cardRoot.transform, "QuestDesc", sharedFont, 13.5f, FontStyles.Normal, new Color32(86, 56, 32, 255), TextAlignmentOptions.TopLeft);
            _descText.textWrappingMode = TextWrappingModes.Normal;
            RectTransform descRt = _descText.GetComponent<RectTransform>();
            descRt.anchorMin = new Vector2(0f, 1f);
            descRt.anchorMax = new Vector2(1f, 1f);
            descRt.pivot = new Vector2(0.5f, 1f);
            descRt.anchoredPosition = new Vector2(0f, -58f);
            descRt.sizeDelta = new Vector2(-24f, 36f);

            // Progress bar track
            GameObject trackGo = new GameObject("ProgressTrack", typeof(RectTransform), typeof(Image));
            trackGo.transform.SetParent(_cardRoot.transform, false);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = new Vector2(0f, 0f);
            trackRt.anchorMax = new Vector2(1f, 0f);
            trackRt.pivot = new Vector2(0.5f, 0f);
            trackRt.anchoredPosition = new Vector2(0f, 24f);
            trackRt.sizeDelta = new Vector2(-24f, 7f);
            Image trackImg = trackGo.GetComponent<Image>();
            trackImg.color = new Color32(204, 184, 142, 255);
            trackImg.raycastTarget = false;

            GameObject fillGo = new GameObject("ProgressFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(trackGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            _progressFill = fillGo.GetComponent<Image>();
            _progressFill.color = new Color32(98, 174, 72, 255);
            _progressFill.raycastTarget = false;

            // Reward footer text
            _rewardText = CreateText(_cardRoot.transform, "RewardLabel", sharedFont, 12f, FontStyles.Bold, new Color32(138, 86, 22, 255), TextAlignmentOptions.BottomLeft);
            RectTransform rewRt = _rewardText.GetComponent<RectTransform>();
            rewRt.anchorMin = new Vector2(0f, 0f);
            rewRt.anchorMax = new Vector2(1f, 0f);
            rewRt.pivot = new Vector2(0.5f, 0f);
            rewRt.anchoredPosition = new Vector2(0f, 5f);
            rewRt.sizeDelta = new Vector2(-24f, 18f);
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
                _headerText.text = $"İLK ADIMLAR  •  GÖREV {stepNumber}/{total}";
            }

            if (_titleText != null)
            {
                _titleText.text = info.Title;
            }

            if (_descText != null)
            {
                string countSuffix = info.TargetCount > 1 ? $"  ({prog}/{info.TargetCount})" : string.Empty;
                _descText.text = info.Description + countSuffix;
            }

            if (_rewardText != null)
            {
                _rewardText.text = $"Ödül: +{info.RewardGold}g   •   +{info.RewardXP} XP";
            }

            if (_progressFill != null)
            {
                float ratio = Mathf.Clamp01((float)prog / Mathf.Max(1, info.TargetCount));
                RectTransform fillRt = _progressFill.rectTransform;
                fillRt.anchorMax = new Vector2(ratio, 1f);
            }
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

        private static TMP_FontAsset ResolveFont()
        {
            TextMeshProUGUI existing = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            return existing != null ? existing.font : TMP_Settings.defaultFontAsset;
        }
    }
}
