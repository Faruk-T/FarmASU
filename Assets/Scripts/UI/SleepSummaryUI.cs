using System.Collections;
using FarmASU.Core;
using FarmASU.Farming;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// End-of-Day / Sleep Summary Modal ("GÜNÜN ÖZETİ") implementing IModalUI.
    /// Fades screen softly, advances TimeManager to 06:00 next day, displays growing crops and
    /// daily earned/spent/net gold, and starts the new day on "Yeni Güne Başla".
    /// </summary>
    public class SleepSummaryUI : MonoBehaviour, IModalUI
    {
        public static SleepSummaryUI Instance { get; private set; }

        [Header("Window Chrome")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private CanvasGroup _fadeBackdropGroup;
        [SerializeField] private CanvasGroup _cardGroup;
        [SerializeField] private Button _closeButton;
        [SerializeField] private Button _startNewDayButton;

        [Header("Summary Text Fields")]
        [SerializeField] private TextMeshProUGUI _dayCompletedText;
        [SerializeField] private TextMeshProUGUI _growingCropsValueText;
        [SerializeField] private TextMeshProUGUI _earnedGoldValueText;
        [SerializeField] private TextMeshProUGUI _spentGoldValueText;
        [SerializeField] private TextMeshProUGUI _netGoldValueText;

        [Header("Transition & Sandbox Shortcut")]
        [SerializeField] private float _fadeDuration = 0.4f;
        [SerializeField] private bool _allowNKeyPreview = true;

        private int _dailyEarnedGold;
        private int _dailySpentGold;
        private int _lastTrackedGold;
        private bool _hasTrackedGold;
        private bool _isTransitioning;
        private bool _isInitialized;
        private int _currentDisplayDay = 1;

        public string WindowId => "SleepSummary";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            InitializeIfNeeded();
        }

        private void Start()
        {
            InitializeIfNeeded();
            BindGoldTracking();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.OnGoldChanged -= HandleGoldChanged;
            }
        }

        private void Update()
        {
            if (!_allowNKeyPreview || _isTransitioning) return;
            if (SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind) return;
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.nKey.wasPressedThisFrame)
            {
                TriggerSleepSequence();
            }
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(StartNewDayClicked);
            }

            if (_startNewDayButton != null)
            {
                _startNewDayButton.onClick.RemoveAllListeners();
                _startNewDayButton.onClick.AddListener(StartNewDayClicked);
            }
        }

        private void BindGoldTracking()
        {
            if (ClockAndGoldHUD.Instance == null) return;

            _lastTrackedGold = ClockAndGoldHUD.Instance.CurrentGold;
            _hasTrackedGold = true;
            ClockAndGoldHUD.Instance.OnGoldChanged -= HandleGoldChanged;
            ClockAndGoldHUD.Instance.OnGoldChanged += HandleGoldChanged;
        }

        private void HandleGoldChanged(int newGold)
        {
            if (!_hasTrackedGold)
            {
                _lastTrackedGold = newGold;
                _hasTrackedGold = true;
                return;
            }

            int delta = newGold - _lastTrackedGold;
            _lastTrackedGold = newGold;

            if (delta > 0) _dailyEarnedGold += delta;
            else if (delta < 0) _dailySpentGold += -delta;
        }

        public void RecordGoldEarned(int amount)
        {
            if (amount > 0) _dailyEarnedGold += amount;
        }

        public void RecordGoldSpent(int amount)
        {
            if (amount > 0) _dailySpentGold += amount;
        }

        /// <summary>
        /// Runs the smooth night fade, advances TimeManager to 06:00 next day, and opens the summary card.
        /// </summary>
        public void TriggerSleepSequence()
        {
            if (_isTransitioning || IsOpen) return;
            StartCoroutine(SleepTransitionRoutine());
        }

        /// <summary>
        /// Opens the summary card immediately with explicit values (useful for tests or custom triggers).
        /// </summary>
        public void ShowSummary(int completedDay, int growingCropsCount, int earnedGold, int spentGold)
        {
            InitializeIfNeeded();
            _currentDisplayDay = Mathf.Max(1, completedDay);

            ApplySummaryTexts(_currentDisplayDay, growingCropsCount, earnedGold, spentGold);

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            if (_fadeBackdropGroup != null) _fadeBackdropGroup.alpha = 1f;
            if (_cardGroup != null) _cardGroup.alpha = 1f;

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.Pause();
            }

            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(this);
            }
        }

        public void Open()
        {
            InitializeIfNeeded();

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            if (_fadeBackdropGroup != null) _fadeBackdropGroup.alpha = 1f;
            if (_cardGroup != null) _cardGroup.alpha = 1f;
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
            else gameObject.SetActive(false);

            _dailyEarnedGold = 0;
            _dailySpentGold = 0;

            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.Resume();
            }
        }

        public void StartNewDayClicked()
        {
            int nextDay = _currentDisplayDay + 1;

            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }

            if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }

            if (TimeManager.Instance != null && TimeManager.Instance.IsPaused)
            {
                TimeManager.Instance.Resume();
            }

            ToastNotificationUI.Show($"Gün {nextDay} Başladı!", ToastType.Info);
        }

        private IEnumerator SleepTransitionRoutine()
        {
            _isTransitioning = true;
            InitializeIfNeeded();

            int completedDay = TimeManager.Instance != null ? TimeManager.Instance.Day : _currentDisplayDay;
            int growingCrops = CountGrowingCropsInScene();

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            if (_cardGroup != null) _cardGroup.alpha = 0f;
            if (_fadeBackdropGroup != null) _fadeBackdropGroup.alpha = 0f;

            // 1. Fade screen smoothly to night backdrop
            float t = 0f;
            float dur = Mathf.Max(0.1f, _fadeDuration);
            while (t < dur)
            {
                t += Time.unscaledDeltaTime;
                if (_fadeBackdropGroup != null)
                {
                    _fadeBackdropGroup.alpha = Mathf.Clamp01(t / dur);
                }
                yield return null;
            }

            // 2. Advance calendar to next day 06:00 and trigger OnDayChanged for all watered crops
            int nextDay = completedDay + 1;
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.Pause();
                TimeManager.Instance.AdvanceToNextDay(6, 0);
            }
            else if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.SetClockPreview(nextDay, 6, 0);
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.SetClockPreview(nextDay, 6, 0);
            }

            _currentDisplayDay = completedDay;
            ApplySummaryTexts(completedDay, growingCrops, _dailyEarnedGold, _dailySpentGold);

            // 3. Open modal and fade card in
            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(this);
            }

            t = 0f;
            float cardDur = 0.25f;
            while (t < cardDur)
            {
                t += Time.unscaledDeltaTime;
                if (_cardGroup != null)
                {
                    _cardGroup.alpha = Mathf.Clamp01(t / cardDur);
                }
                yield return null;
            }

            if (_cardGroup != null) _cardGroup.alpha = 1f;
            _isTransitioning = false;
        }

        private void ApplySummaryTexts(int completedDay, int growingCrops, int earned, int spent)
        {
            if (_dayCompletedText != null)
            {
                _dayCompletedText.text = $"Gün {completedDay} Tamamlandı";
            }

            if (_growingCropsValueText != null)
            {
                _growingCropsValueText.text = $"+{Mathf.Max(0, growingCrops)}";
            }

            if (_earnedGoldValueText != null)
            {
                _earnedGoldValueText.text = $"+{Mathf.Max(0, earned)}g";
                _earnedGoldValueText.color = UITheme.LeafGreen;
            }

            if (_spentGoldValueText != null)
            {
                _spentGoldValueText.text = $"-{Mathf.Max(0, spent)}g";
                _spentGoldValueText.color = UITheme.WarningRed;
            }

            if (_netGoldValueText != null)
            {
                int net = earned - spent;
                _netGoldValueText.text = net >= 0 ? $"+{net}g" : $"-{Mathf.Abs(net)}g";
                _netGoldValueText.color = UITheme.TextOnParchment;
            }
        }

        private static int CountGrowingCropsInScene()
        {
            int count = 0;

            FarmSoilPlot[] farmPlots = FindObjectsByType<FarmSoilPlot>(FindObjectsSortMode.None);
            if (farmPlots.Length > 0)
            {
                foreach (FarmSoilPlot fp in farmPlots)
                {
                    if (fp != null && fp.HasPlantedCrop && fp.IsWatered && !fp.IsMature)
                    {
                        count++;
                    }
                }
                return count;
            }

            DemoInteractablePlot[] demoPlots = FindObjectsByType<DemoInteractablePlot>(FindObjectsSortMode.None);
            foreach (DemoInteractablePlot p in demoPlots)
            {
                if (p != null && p.HasPlantedCrop) count++;
            }

            CropVisualizer[] crops = FindObjectsByType<CropVisualizer>(FindObjectsSortMode.None);
            foreach (CropVisualizer c in crops)
            {
                if (c != null && c.CurrentStage > 0) count++;
            }

            return count;
        }
    }
}
