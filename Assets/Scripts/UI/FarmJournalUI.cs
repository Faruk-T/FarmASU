using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Environment;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Phase 9 Cozy Rustic Farm Journal & Achievements Modal ([J] hotkey):
    /// - Tab 1: BAŞARIMLAR (10 milestone cards with live progress bars, gold/XP rewards, and unlocked checkmarks)
    /// - Tab 2: İSTATİSTİKLER (Lifetime farm ledger: harvests, plantings, builds, orders, villager sales, total gold)
    /// </summary>
    public class FarmJournalUI : MonoBehaviour, IModalUI
    {
        public static FarmJournalUI Instance { get; private set; }

        private class AchievementRowRefs
        {
            public string Id;
            public Image CardBg;
            public TextMeshProUGUI TitleText;
            public TextMeshProUGUI DescText;
            public TextMeshProUGUI ProgressText;
            public TextMeshProUGUI RewardText;
            public Image ProgressFill;
        }

        private GameObject _modalRoot;
        private GameObject _achievementsPanel;
        private GameObject _statsPanel;
        private Image _achTabBg;
        private Image _statsTabBg;
        private TextMeshProUGUI _headerCountText;
        private TextMeshProUGUI _statsBodyText;
        private readonly List<AchievementRowRefs> _rows = new List<AchievementRowRefs>();

        private bool _isOpen;
        private bool _showingStatsTab;

        public string WindowId => "FarmJournalUI";
        public bool IsOpen => _isOpen;

        public static FarmJournalUI EnsureCreated()
        {
            if (Instance != null) return Instance;

            FarmJournalUI existing = FindAnyObjectByType<FarmJournalUI>(FindObjectsInactive.Include);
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

            GameObject go = new GameObject("FarmJournalUI", typeof(RectTransform));
            go.transform.SetParent(hostCanvas.transform, false);
            Instance = go.AddComponent<FarmJournalUI>();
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
            if (FarmJournalAndAchievementsManager.Instance != null)
            {
                FarmJournalAndAchievementsManager.Instance.OnJournalUpdated -= RefreshContent;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || !kb.jKey.wasPressedThisFrame) return;

            bool rebinding = (SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) ||
                             (KeybindingsModalUI.Instance != null && KeybindingsModalUI.Instance.IsWaitingForRebind);
            if (rebinding) return;

            if (_isOpen)
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            }
            else if (UIManager.Instance == null || !UIManager.Instance.IsAnyModalOpen)
            {
                OpenJournal();
            }
        }

        public void OpenJournal()
        {
            if (UIManager.Instance != null) UIManager.Instance.OpenModal(this);
            else Open();
        }

        public void Open()
        {
            FarmJournalAndAchievementsManager mgr = FarmJournalAndAchievementsManager.EnsureInstance();
            mgr.OnJournalUpdated -= RefreshContent;
            mgr.OnJournalUpdated += RefreshContent;

            _isOpen = true;
            transform.SetAsLastSibling();
            if (_modalRoot != null)
            {
                _modalRoot.transform.SetAsLastSibling();
                _modalRoot.SetActive(true);
            }
            SelectTab(showStats: false);
            RefreshContent();
        }

        public void Close()
        {
            _isOpen = false;
            if (_modalRoot != null) _modalRoot.SetActive(false);
        }

        private void SelectTab(bool showStats)
        {
            _showingStatsTab = showStats;
            if (_achievementsPanel != null) _achievementsPanel.SetActive(!showStats);
            if (_statsPanel != null) _statsPanel.SetActive(showStats);

            Color activeCol = new Color32(236, 186, 78, 255);
            Color idleCol = new Color32(120, 82, 46, 255);
            if (_achTabBg != null) _achTabBg.color = !showStats ? activeCol : idleCol;
            if (_statsTabBg != null) _statsTabBg.color = showStats ? activeCol : idleCol;
        }

        private void RefreshContent()
        {
            FarmJournalAndAchievementsManager mgr = FarmJournalAndAchievementsManager.EnsureInstance();
            if (mgr == null) return;

            if (_headerCountText != null)
            {
                _headerCountText.text = $"Açılan Başarım: {mgr.UnlockedCount}/{mgr.TotalAchievements}   •   [J / Esc: Kapat]";
            }

            FarmAchievementDef[] defs = FarmJournalAndAchievementsManager.GetAllDefinitions();
            for (int i = 0; i < _rows.Count && i < defs.Length; i++)
            {
                AchievementRowRefs row = _rows[i];
                FarmAchievementDef def = defs[i];
                bool unlocked = mgr.IsUnlocked(def.Id);
                int curr = Mathf.Min(def.TargetValue, mgr.GetCurrentValueFor(def.Id));
                float ratio = unlocked ? 1f : Mathf.Clamp01((float)curr / Mathf.Max(1, def.TargetValue));

                if (row.CardBg != null)
                {
                    row.CardBg.color = unlocked
                        ? new Color32(226, 244, 206, 255)
                        : new Color32(246, 234, 202, 248);
                }

                if (row.TitleText != null)
                {
                    row.TitleText.text = unlocked ? $"+  {def.Title}" : def.Title;
                    row.TitleText.color = unlocked ? new Color32(34, 96, 36, 255) : new Color32(62, 38, 18, 255);
                }

                if (row.DescText != null)
                {
                    row.DescText.text = def.Description;
                }

                if (row.ProgressText != null)
                {
                    row.ProgressText.text = unlocked ? "TAMAMLANDI" : $"{curr} / {def.TargetValue}";
                    row.ProgressText.color = unlocked ? new Color32(38, 112, 42, 255) : new Color32(110, 72, 34, 255);
                }

                if (row.RewardText != null)
                {
                    row.RewardText.text = $"+{def.RewardGold}g • +{def.RewardXP} XP";
                }

                if (row.ProgressFill != null)
                {
                    row.ProgressFill.rectTransform.anchorMax = new Vector2(ratio, 1f);
                    row.ProgressFill.color = unlocked ? new Color32(66, 152, 62, 255) : new Color32(216, 156, 46, 255);
                }
            }

            if (_statsBodyText != null)
            {
                FarmLifetimeStats st = mgr.Stats;
                int level = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
                int maxPlots = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.MaxSoilPlots : 6;
                int day = TimeManager.Instance != null ? TimeManager.Instance.Day : 1;
                string weather = WeatherManager.Instance != null ? WeatherManager.Instance.CurrentWeatherLabel : "Güneşli";
                int currentGold = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance.CurrentGold : 0;

                _statsBodyText.text =
                    $"<b>Çiftlik Seviyesi:</b>  Seviye {level}  (Maks. {maxPlots} tarla parseli)\n" +
                    $"<b>Aktif Gün & Hava:</b>  {day}. Gün  •  {weather}\n" +
                    $"<b>Mevcut Altın:</b>  {currentGold}g\n\n" +
                    $"<b>Toplam Kazanılan Altın:</b>  {st.TotalGoldEarned}g\n" +
                    $"<b>Toplam Ekilen Tohum:</b>  {st.TotalCropsPlanted}\n" +
                    $"<b>Toplam Hasat Edilen Ekin:</b>  {st.TotalCropsHarvested}\n" +
                    $"<b>İnşa Edilen Yapı & Çit:</b>  {st.TotalStructuresBuilt}\n" +
                    $"<b>Teslim Edilen Siparişler:</b>  {st.TotalOrdersCompleted}\n" +
                    $"<b>Köy Ziyaretçilerine Satış:</b>  {st.TotalVillagerSales}\n" +
                    $"<b>Açılan Başarımlar:</b>  {mgr.UnlockedCount} / {mgr.TotalAchievements}";
            }
        }

        private void BuildUI()
        {
            RectTransform rootRt = GetComponent<RectTransform>();
            Stretch(rootRt, 0f, 0f, 0f, 0f);
            TMP_FontAsset font = ResolveFont();

            _modalRoot = new GameObject("FarmJournalModalRoot", typeof(RectTransform), typeof(Image));
            _modalRoot.transform.SetParent(transform, false);
            Stretch(_modalRoot.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);
            _modalRoot.GetComponent<Image>().color = new Color32(14, 10, 7, 182);

            GameObject frame = new GameObject("JournalFrame", typeof(RectTransform), typeof(Image), typeof(Outline));
            frame.transform.SetParent(_modalRoot.transform, false);
            RectTransform frameRt = frame.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0.5f, 0.5f);
            frameRt.anchorMax = new Vector2(0.5f, 0.5f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.sizeDelta = new Vector2(920f, 610f);
            frame.GetComponent<Image>().color = new Color32(92, 58, 30, 252);
            Outline frameOut = frame.GetComponent<Outline>();
            frameOut.effectColor = new Color32(236, 186, 78, 255);
            frameOut.effectDistance = new Vector2(3f, -3f);

            // Title & Count
            TextMeshProUGUI titleTmp = CreateText(frame.transform, "Title", font, 24f, FontStyles.Bold, new Color32(252, 224, 132, 255), TextAlignmentOptions.MidlineLeft);
            titleTmp.text = "ÇİFTLİK DEFTERİ & BAŞARIMLAR";
            RectTransform tRt = titleTmp.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(0.55f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(22f, -12f);
            tRt.sizeDelta = new Vector2(0f, 40f);

            _headerCountText = CreateText(frame.transform, "Count", font, 14f, FontStyles.Bold, new Color32(240, 224, 188, 255), TextAlignmentOptions.MidlineRight);
            RectTransform cRt = _headerCountText.rectTransform;
            cRt.anchorMin = new Vector2(0.52f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-110f, -14f);
            cRt.sizeDelta = new Vector2(0f, 36f);

            Button closeBtn = CreateButton(frame.transform, "CloseBtn", "Kapat", font, 14f, new Color32(156, 52, 42, 255), Color.white, out _);
            RectTransform clRt = closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 1f);
            clRt.anchorMax = new Vector2(1f, 1f);
            clRt.pivot = new Vector2(1f, 1f);
            clRt.anchoredPosition = new Vector2(-18f, -14f);
            clRt.sizeDelta = new Vector2(82f, 36f);
            closeBtn.onClick.AddListener(() =>
            {
                if (UIManager.Instance != null) UIManager.Instance.CloseModal(this);
                else Close();
            });

            // Tabs Row
            Button achTab = CreateButton(frame.transform, "AchTab", "BAŞARIMLAR", font, 15f, new Color32(236, 186, 78, 255), new Color32(48, 28, 12, 255), out _achTabBg);
            RectTransform atRt = achTab.GetComponent<RectTransform>();
            atRt.anchorMin = new Vector2(0f, 1f);
            atRt.anchorMax = new Vector2(0f, 1f);
            atRt.pivot = new Vector2(0f, 1f);
            atRt.anchoredPosition = new Vector2(22f, -58f);
            atRt.sizeDelta = new Vector2(180f, 36f);
            achTab.onClick.AddListener(() => SelectTab(false));

            Button statsTab = CreateButton(frame.transform, "StatsTab", "İSTATİSTİKLER", font, 15f, new Color32(120, 82, 46, 255), new Color32(48, 28, 12, 255), out _statsTabBg);
            RectTransform stRt = statsTab.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0f, 1f);
            stRt.anchorMax = new Vector2(0f, 1f);
            stRt.pivot = new Vector2(0f, 1f);
            stRt.anchoredPosition = new Vector2(212f, -58f);
            stRt.sizeDelta = new Vector2(180f, 36f);
            statsTab.onClick.AddListener(() => SelectTab(true));

            // Inner parchment body
            GameObject body = new GameObject("BodyArea", typeof(RectTransform), typeof(Image));
            body.transform.SetParent(frame.transform, false);
            Stretch(body.GetComponent<RectTransform>(), 18f, 18f, 18f, 102f);
            body.GetComponent<Image>().color = new Color32(126, 86, 48, 255);

            // Panel 1: Achievements 2x5 Grid
            _achievementsPanel = new GameObject("AchievementsGrid", typeof(RectTransform));
            _achievementsPanel.transform.SetParent(body.transform, false);
            Stretch(_achievementsPanel.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            GridLayoutGroup grid = _achievementsPanel.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(422f, 84f);
            grid.spacing = new Vector2(14f, 12f);
            grid.padding = new RectOffset(14, 14, 12, 12);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;

            FarmAchievementDef[] defs = FarmJournalAndAchievementsManager.GetAllDefinitions();
            for (int i = 0; i < defs.Length; i++)
            {
                _rows.Add(BuildAchievementRow(_achievementsPanel.transform, defs[i], font));
            }

            // Panel 2: Lifetime Statistics Parchment Ledger
            _statsPanel = new GameObject("StatsLedger", typeof(RectTransform), typeof(Image), typeof(Outline));
            _statsPanel.transform.SetParent(body.transform, false);
            Stretch(_statsPanel.GetComponent<RectTransform>(), 24f, 20f, 24f, 20f);
            _statsPanel.GetComponent<Image>().color = new Color32(248, 236, 206, 255);
            Outline sOut = _statsPanel.GetComponent<Outline>();
            sOut.effectColor = new Color32(94, 58, 28, 240);
            sOut.effectDistance = new Vector2(2f, -2f);

            _statsBodyText = CreateText(_statsPanel.transform, "StatsText", font, 19f, FontStyles.Normal, new Color32(56, 34, 16, 255), TextAlignmentOptions.TopLeft);
            _statsBodyText.lineSpacing = 12f;
            Stretch(_statsBodyText.rectTransform, 32f, 24f, 32f, 24f);
            _statsPanel.SetActive(false);
        }

        private AchievementRowRefs BuildAchievementRow(Transform parent, FarmAchievementDef def, TMP_FontAsset font)
        {
            GameObject card = new GameObject($"Ach_{def.Id}", typeof(RectTransform), typeof(Image), typeof(Outline));
            card.transform.SetParent(parent, false);
            Image bg = card.GetComponent<Image>();
            bg.color = new Color32(246, 234, 202, 248);
            Outline outline = card.GetComponent<Outline>();
            outline.effectColor = new Color32(84, 52, 24, 220);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            TextMeshProUGUI titleTmp = CreateText(card.transform, "Title", font, 15.5f, FontStyles.Bold, new Color32(62, 38, 18, 255), TextAlignmentOptions.TopLeft);
            RectTransform tRt = titleTmp.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(0.65f, 1f);
            tRt.pivot = new Vector2(0f, 1f);
            tRt.anchoredPosition = new Vector2(12f, -8f);
            tRt.sizeDelta = new Vector2(0f, 22f);

            TextMeshProUGUI rewTmp = CreateText(card.transform, "Reward", font, 12.5f, FontStyles.Bold, new Color32(154, 96, 18, 255), TextAlignmentOptions.TopRight);
            RectTransform rRt = rewTmp.rectTransform;
            rRt.anchorMin = new Vector2(0.62f, 1f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.pivot = new Vector2(1f, 1f);
            rRt.anchoredPosition = new Vector2(-12f, -10f);
            rRt.sizeDelta = new Vector2(0f, 20f);

            TextMeshProUGUI descTmp = CreateText(card.transform, "Desc", font, 12.5f, FontStyles.Normal, new Color32(96, 64, 34, 255), TextAlignmentOptions.TopLeft);
            RectTransform dRt = descTmp.rectTransform;
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(0.5f, 1f);
            dRt.anchoredPosition = new Vector2(0f, -32f);
            dRt.sizeDelta = new Vector2(-24f, 20f);

            // Progress bar track
            GameObject track = new GameObject("Track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(card.transform, false);
            RectTransform trRt = track.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 0f);
            trRt.anchorMax = new Vector2(0.68f, 0f);
            trRt.pivot = new Vector2(0f, 0f);
            trRt.anchoredPosition = new Vector2(12f, 12f);
            trRt.sizeDelta = new Vector2(0f, 9f);
            track.GetComponent<Image>().color = new Color32(204, 184, 144, 255);

            GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform flRt = fill.GetComponent<RectTransform>();
            flRt.anchorMin = Vector2.zero;
            flRt.anchorMax = new Vector2(0f, 1f);
            flRt.offsetMin = Vector2.zero;
            flRt.offsetMax = Vector2.zero;
            Image fillImg = fill.GetComponent<Image>();
            fillImg.color = new Color32(216, 156, 46, 255);

            TextMeshProUGUI progTmp = CreateText(card.transform, "Progress", font, 12f, FontStyles.Bold, new Color32(110, 72, 34, 255), TextAlignmentOptions.BottomRight);
            RectTransform pRt = progTmp.rectTransform;
            pRt.anchorMin = new Vector2(0.70f, 0f);
            pRt.anchorMax = new Vector2(1f, 0f);
            pRt.pivot = new Vector2(1f, 0f);
            pRt.anchoredPosition = new Vector2(-12f, 8f);
            pRt.sizeDelta = new Vector2(0f, 18f);

            return new AchievementRowRefs
            {
                Id = def.Id,
                CardBg = bg,
                TitleText = titleTmp,
                DescText = descTmp,
                ProgressText = progTmp,
                RewardText = rewTmp,
                ProgressFill = fillImg
            };
        }

        private static Button CreateButton(Transform parent, string name, string label, TMP_FontAsset font, float size, Color bgColor, Color txtColor, out Image bgImg)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            bgImg = go.GetComponent<Image>();
            bgImg.color = bgColor;
            Button btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;

            TextMeshProUGUI tmp = CreateText(go.transform, "Label", font, size, FontStyles.Bold, txtColor, TextAlignmentOptions.Center);
            Stretch(tmp.rectTransform, 4f, 2f, 4f, 2f);
            tmp.text = label;
            return btn;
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
