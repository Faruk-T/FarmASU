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
            RefreshTimeDisplay(force: true);
            RefreshGoldDisplay();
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
                _dayText.text = $"{season} · {dayInSeason}. Gün";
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
    }
}
