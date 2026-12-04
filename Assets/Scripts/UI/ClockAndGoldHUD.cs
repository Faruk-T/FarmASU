using System;
using FarmASU.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Top-right Cozy Rustic Farm HUD showing Time ("06:00"), Sun/Moon icon,
    /// Day & Season ("Gün 1 / BAHAR"), and Gold counter ("500g").
    /// Clicking the clock card in sandbox mode advances 1 hour for quick previewing.
    /// </summary>
    public class ClockAndGoldHUD : MonoBehaviour, IPointerClickHandler
    {
        public static ClockAndGoldHUD Instance { get; private set; }

        private static readonly string[] SeasonNames = { "BAHAR", "YAZ", "GÜZ", "KIŞ" };
        private const int DaysPerSeason = 28;

        [Header("Text References")]
        [SerializeField] private TextMeshProUGUI _timeText;
        [SerializeField] private TextMeshProUGUI _dayText;
        [SerializeField] private TextMeshProUGUI _goldText;

        [Header("Icon References")]
        [SerializeField] private Image _dayPhaseIcon;
        [SerializeField] private Image _goldIcon;
        [SerializeField] private Sprite _sunSprite;
        [SerializeField] private Sprite _moonSprite;

        [Header("Gold State")]
        [SerializeField] private int _currentGold = 500;

        private TimeManager _timeManager;
        private FarmProgressionManager _progression;
        private Image _xpFillImage;
        private TextMeshProUGUI _levelXpText;
        private int _previewDay = 1;
        private int _previewHour = 6;
        private int _previewMinute = 0;
        private int _lastDisplayedMinute = -1;
        private int _lastDisplayedHour = -1;
        private int _lastDisplayedDay = -1;

        public int CurrentGold => _currentGold;
        public event Action<int> OnGoldChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        private void Start()
        {
            if (GameTestMode.UnlimitedResources && _currentGold < 99999)
            {
                _currentGold = 99999;
            }
            BindTimeManager();
            BindProgressionManager();
            EnsureLevelXpBar();
            RefreshTimeDisplay(force: true);
            RefreshGoldDisplay();
            RefreshProgressionDisplay();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_timeManager != null)
            {
                _timeManager.OnMinuteChanged -= HandleMinuteChanged;
                _timeManager.OnHourChanged -= HandleHourChanged;
                _timeManager.OnDayChanged -= HandleDayChanged;
            }

            if (_progression != null)
            {
                _progression.OnXPChanged -= HandleXPChanged;
            }
        }

        private void Update()
        {
            if (_timeManager == null)
            {
                BindTimeManager();
                if (_timeManager != null)
                {
                    RefreshTimeDisplay(force: true);
                }
            }
        }

        public void SetGold(int amount)
        {
            _currentGold = Mathf.Max(0, amount);
            RefreshGoldDisplay();
            OnGoldChanged?.Invoke(_currentGold);
        }

        public void AddGold(int delta)
        {
            SetGold(_currentGold + delta);
        }

        public void SetClockPreview(int day, int hour, int minute)
        {
            _previewDay = Mathf.Max(1, day);
            _previewHour = Mathf.Clamp(hour, 0, 23);
            _previewMinute = Mathf.Clamp(minute, 0, 59);
            ApplyTimeValues(_previewDay, _previewHour, _previewMinute);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;

            SleepSummaryUI sleepUI = SleepSummaryUI.Instance != null
                ? SleepSummaryUI.Instance
                : FindAnyObjectByType<SleepSummaryUI>(FindObjectsInactive.Include);

            if (sleepUI != null)
            {
                sleepUI.TriggerSleepSequence();
                return;
            }

            if (_timeManager != null)
            {
                _timeManager.AdvanceRealSeconds(60f);
                RefreshTimeDisplay(force: true);
            }
            else
            {
                int nextHour = _previewHour + 2;
                int nextDay = _previewDay;
                if (nextHour >= 24)
                {
                    nextHour -= 24;
                    nextDay++;
                }
                SetClockPreview(nextDay, nextHour, _previewMinute);
            }
        }

        private void BindTimeManager()
        {
            _timeManager = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            if (_timeManager == null) return;

            _timeManager.OnMinuteChanged -= HandleMinuteChanged;
            _timeManager.OnHourChanged -= HandleHourChanged;
            _timeManager.OnDayChanged -= HandleDayChanged;

            _timeManager.OnMinuteChanged += HandleMinuteChanged;
            _timeManager.OnHourChanged += HandleHourChanged;
            _timeManager.OnDayChanged += HandleDayChanged;
        }

        private void HandleMinuteChanged(int minute, int hour) => RefreshTimeDisplay(force: false);
        private void HandleHourChanged(int hour, int day) => RefreshTimeDisplay(force: false);
        private void HandleDayChanged(int day) => RefreshTimeDisplay(force: true);

        private void RefreshTimeDisplay(bool force)
        {
            if (_timeManager == null)
            {
                if (force)
                {
                    ApplyTimeValues(_previewDay, _previewHour, _previewMinute);
                }
                return;
            }

            int day = _timeManager.Day;
            int hour = _timeManager.Hour;
            int minute = _timeManager.Minute;

            if (!force && day == _lastDisplayedDay && hour == _lastDisplayedHour && minute == _lastDisplayedMinute)
            {
                return;
            }

            ApplyTimeValues(day, hour, minute);
        }

        private void ApplyTimeValues(int day, int hour, int minute)
        {
            _lastDisplayedDay = day;
            _lastDisplayedHour = hour;
            _lastDisplayedMinute = minute;

            int seasonIndex = ((Mathf.Max(1, day) - 1) / DaysPerSeason) % SeasonNames.Length;
            int dayInSeason = ((Mathf.Max(1, day) - 1) % DaysPerSeason) + 1;
            string season = SeasonNames[seasonIndex];

            if (_dayText != null)
            {
                _dayText.text = $"Gün {dayInSeason} / {season}";
            }

            if (_timeText != null)
            {
                _timeText.text = $"{hour:00}:{minute:00}";
            }

            UpdateDayPhaseVisuals(hour);
        }

        private void UpdateDayPhaseVisuals(int hour)
        {
            bool isDaytime = hour >= 6 && hour < 20;

            if (_dayPhaseIcon != null)
            {
                if (isDaytime && _sunSprite != null)
                {
                    _dayPhaseIcon.sprite = _sunSprite;
                    _dayPhaseIcon.color = Color.white;
                }
                else if (!isDaytime && _moonSprite != null)
                {
                    _dayPhaseIcon.sprite = _moonSprite;
                    _dayPhaseIcon.color = Color.white;
                }
                else
                {
                    _dayPhaseIcon.color = isDaytime ? UITheme.HarvestGold : UITheme.WaterBlue;
                }
            }
        }

        private void RefreshGoldDisplay()
        {
            if (_goldText != null)
            {
                _goldText.text = $"{_currentGold}g";
            }

            if (_goldIcon != null)
            {
                _goldIcon.color = Color.white;
            }
        }

        private void BindProgressionManager()
        {
            _progression = FarmProgressionManager.EnsureInstance();
            if (_progression == null) return;

            _progression.OnXPChanged -= HandleXPChanged;
            _progression.OnXPChanged += HandleXPChanged;
        }

        private void HandleXPChanged(int level, int currentXp, int requiredXp)
        {
            RefreshProgressionDisplay();
        }

        private void EnsureLevelXpBar()
        {
            if (_levelXpText != null) return;

            RectTransform hostRect = GetComponent<RectTransform>();
            if (hostRect == null) return;

            GameObject barObj = new GameObject("FarmLevelXPBar", typeof(RectTransform), typeof(Image));
            barObj.transform.SetParent(transform, false);

            RectTransform barRect = barObj.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -6f);
            barRect.sizeDelta = new Vector2(0f, 26f);

            Image bgImg = barObj.GetComponent<Image>();
            bgImg.color = new Color32(45, 31, 20, 235);
            bgImg.raycastTarget = false;

            GameObject fillObj = new GameObject("XPFill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(barObj.transform, false);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);

            _xpFillImage = fillObj.GetComponent<Image>();
            _xpFillImage.color = new Color32(66, 152, 224, 240);
            _xpFillImage.raycastTarget = false;

            GameObject txtObj = new GameObject("LevelXPText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(barObj.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(6f, 0f);
            txtRect.offsetMax = new Vector2(-6f, 0f);

            _levelXpText = txtObj.GetComponent<TextMeshProUGUI>();
            if (_dayText != null && _dayText.font != null)
            {
                _levelXpText.font = _dayText.font;
            }
            _levelXpText.alignment = TextAlignmentOptions.Center;
            _levelXpText.fontStyle = FontStyles.Bold;
            _levelXpText.enableAutoSizing = true;
            _levelXpText.fontSizeMin = 10f;
            _levelXpText.fontSizeMax = 14f;
            _levelXpText.color = Color.white;
            _levelXpText.raycastTarget = false;
        }

        private void RefreshProgressionDisplay()
        {
            if (_progression == null) return;

            if (_levelXpText != null)
            {
                _levelXpText.text = $"Sv.{_progression.Level}  •  {_progression.CurrentXP}/{_progression.RequiredXPForNextLevel} XP";
            }

            if (_xpFillImage != null)
            {
                RectTransform fillRect = _xpFillImage.rectTransform;
                fillRect.anchorMax = new Vector2(_progression.LevelProgress01, 1f);
            }
        }
    }
}
