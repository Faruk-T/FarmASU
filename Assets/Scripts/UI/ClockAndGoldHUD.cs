using System;
using FarmASU.Core;
using FarmASU.Environment;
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
        [SerializeField] private int _currentGold = 150;

        private TimeManager _timeManager;
        private FarmProgressionManager _progression;
        private WeatherManager _weatherManager;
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
            BindWeatherManager();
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

            if (_weatherManager != null)
            {
                _weatherManager.OnWeatherChanged -= HandleWeatherChanged;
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

            if (_weatherManager == null && WeatherManager.Instance != null)
            {
                BindWeatherManager();
                RefreshTimeDisplay(force: true);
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
            _timeManager.OnTimeRestored -= HandleTimeRestored;

            _timeManager.OnMinuteChanged += HandleMinuteChanged;
            _timeManager.OnHourChanged += HandleHourChanged;
            _timeManager.OnDayChanged += HandleDayChanged;
            _timeManager.OnTimeRestored += HandleTimeRestored;
        }

        private void BindWeatherManager()
        {
            _weatherManager = WeatherManager.Instance != null ? WeatherManager.Instance : FindAnyObjectByType<WeatherManager>();
            if (_weatherManager == null) return;
            _weatherManager.OnWeatherChanged -= HandleWeatherChanged;
            _weatherManager.OnWeatherChanged += HandleWeatherChanged;
        }

        private void HandleWeatherChanged(WeatherKind kind) => RefreshTimeDisplay(force: true);

        private void HandleMinuteChanged(int minute, int hour) => RefreshTimeDisplay(force: false);
        private void HandleHourChanged(int hour, int day) => RefreshTimeDisplay(force: false);
        private void HandleDayChanged(int day) => RefreshTimeDisplay(force: true);
        private void HandleTimeRestored() => RefreshTimeDisplay(force: true);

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
                string weatherLabel = _weatherManager != null ? _weatherManager.CurrentWeatherLabel : "Güneşli";
                StyleSeasonLine();
                _dayText.text = $"<color=#3C2412>{season}  ·  {dayInSeason}. GÜN</color>    <color=#8A5A24>{weatherLabel}</color>";
            }

            if (_timeText != null)
            {
                _timeText.text = $"{hour:00}:{minute:00}";
            }

            UpdateDayPhaseVisuals(hour);
        }

        private bool _seasonLineStyled;

        private void StyleSeasonLine()
        {
            if (_dayText == null) return;
            _dayText.richText = true;
            _dayText.alignment = TextAlignmentOptions.Center;
            _dayText.fontSize = 15f;
            _dayText.fontStyle = FontStyles.Bold;
            _dayText.characterSpacing = 0.6f;
            _dayText.lineSpacing = 0f;
            _dayText.textWrappingMode = TextWrappingModes.NoWrap;
            _dayText.overflowMode = TextOverflowModes.Overflow;
            if (_seasonLineStyled) return;
            _seasonLineStyled = true;

            RectTransform rt = _dayText.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, 16f);
            rt.sizeDelta = new Vector2(-8f, 22f);
        }

        private static Sprite s_cloudSprite;
        private static Sprite s_rainSprite;

        private void UpdateDayPhaseVisuals(int hour)
        {
            bool isDaytime = hour >= 6 && hour < 20;
            WeatherKind weather = _weatherManager != null ? _weatherManager.CurrentWeather : WeatherKind.Sunny;

            if (_dayPhaseIcon != null)
            {
                EnsureWeatherIconSprites();
                if (weather == WeatherKind.Rainy && s_rainSprite != null)
                {
                    _dayPhaseIcon.sprite = s_rainSprite;
                    _dayPhaseIcon.color = Color.white;
                }
                else if (weather == WeatherKind.Cloudy && s_cloudSprite != null)
                {
                    _dayPhaseIcon.sprite = s_cloudSprite;
                    _dayPhaseIcon.color = Color.white;
                }
                else if (isDaytime && _sunSprite != null)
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

        private static void EnsureWeatherIconSprites()
        {
            if (s_cloudSprite == null) s_cloudSprite = BuildCloudSprite(raining: false);
            if (s_rainSprite == null) s_rainSprite = BuildCloudSprite(raining: true);
        }

        private static Sprite BuildCloudSprite(bool raining)
        {
            const int s = 64;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float nx = x / (float)(s - 1);
                    float ny = y / (float)(s - 1);
                    bool cloud = InBlob(nx, ny, 0.38f, 0.62f, 0.22f, 0.16f)
                                 || InBlob(nx, ny, 0.55f, 0.70f, 0.18f, 0.14f)
                                 || InBlob(nx, ny, 0.62f, 0.58f, 0.20f, 0.15f);
                    bool drop = raining && ny < 0.42f && ((x + y * 3) % 11 == 0) && ny > 0.08f;
                    if (cloud) pixels[y * s + x] = new Color(0.93f, 0.95f, 0.98f, 1f);
                    else if (drop) pixels[y * s + x] = new Color(0.45f, 0.68f, 0.95f, 0.95f);
                    else pixels[y * s + x] = Color.clear;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, s, s), new Vector2(0.5f, 0.5f), 100f);
        }

        private static bool InBlob(float x, float y, float cx, float cy, float rx, float ry)
        {
            float dx = (x - cx) / rx;
            float dy = (y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        private void RefreshGoldDisplay()
        {
            if (_goldText != null)
            {
                _goldText.text = $"{_currentGold}$";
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

        private static Sprite s_xpBezelSprite;
        private static Sprite s_xpFillSprite;

        private void EnsureLevelXpBar()
        {
            if (_levelXpText != null) return;

            RectTransform hostRect = GetComponent<RectTransform>();
            if (hostRect == null) return;

            EnsureRusticXpSprites();

            // Outer brass-bezel rounded capsule bar matching the Cozy Rustic Clock & Gold card
            GameObject barObj = new GameObject("FarmLevelXPBar", typeof(RectTransform), typeof(Image));
            barObj.transform.SetParent(transform, false);

            RectTransform barRect = barObj.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -16f);
            barRect.sizeDelta = new Vector2(0f, 30f);

            Image bgImg = barObj.GetComponent<Image>();
            bgImg.sprite = s_xpBezelSprite;
            bgImg.type = Image.Type.Sliced;
            bgImg.color = Color.white;
            bgImg.raycastTarget = false;

            // Inner track mask so the sage-green fill stays neatly inside the brass bezel
            GameObject trackMask = new GameObject("XPTrackMask", typeof(RectTransform), typeof(RectMask2D));
            trackMask.transform.SetParent(barObj.transform, false);
            RectTransform maskRect = trackMask.GetComponent<RectTransform>();
            maskRect.anchorMin = Vector2.zero;
            maskRect.anchorMax = Vector2.one;
            maskRect.offsetMin = new Vector2(4f, 4f);
            maskRect.offsetMax = new Vector2(-4f, -4f);

            GameObject fillObj = new GameObject("XPFill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(trackMask.transform, false);
            RectTransform fillRect = fillObj.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            _xpFillImage = fillObj.GetComponent<Image>();
            _xpFillImage.sprite = s_xpFillSprite;
            _xpFillImage.type = Image.Type.Sliced;
            _xpFillImage.color = Color.white;
            _xpFillImage.raycastTarget = false;

            // Crisp centered white label ("Sv.1 • 0/20 XP") with subtle dark shadow
            GameObject txtObj = new GameObject("LevelXPText", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(Shadow));
            txtObj.transform.SetParent(barObj.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(10f, 1f);
            txtRect.offsetMax = new Vector2(-10f, -1f);

            _levelXpText = txtObj.GetComponent<TextMeshProUGUI>();
            if (_dayText != null && _dayText.font != null)
            {
                _levelXpText.font = _dayText.font;
            }
            _levelXpText.alignment = TextAlignmentOptions.Center;
            _levelXpText.fontStyle = FontStyles.Bold;
            _levelXpText.enableAutoSizing = true;
            _levelXpText.fontSizeMin = 11f;
            _levelXpText.fontSizeMax = 16f;
            _levelXpText.color = new Color32(252, 249, 240, 255);
            _levelXpText.raycastTarget = false;

            Shadow shadow = txtObj.GetComponent<Shadow>();
            shadow.effectColor = new Color32(20, 26, 18, 210);
            shadow.effectDistance = new Vector2(1f, -1.2f);
        }

        private static void EnsureRusticXpSprites()
        {
            if (s_xpBezelSprite == null)
            {
                s_xpBezelSprite = BuildCapsuleSprite(
                    width: 128,
                    height: 44,
                    borderWidth: 5.5f,
                    outerStroke: new Color32(58, 36, 18, 255),
                    bezelTop: new Color32(236, 206, 138, 255),
                    bezelBottom: new Color32(138, 96, 46, 255),
                    innerTop: new Color32(43, 58, 45, 255),
                    innerBottom: new Color32(56, 74, 57, 255));
            }

            if (s_xpFillSprite == null)
            {
                s_xpFillSprite = BuildCapsuleSprite(
                    width: 96,
                    height: 36,
                    borderWidth: 1.5f,
                    outerStroke: new Color32(84, 104, 72, 255),
                    bezelTop: new Color32(142, 166, 122, 255),
                    bezelBottom: new Color32(102, 126, 86, 255),
                    innerTop: new Color32(126, 150, 108, 255),
                    innerBottom: new Color32(108, 132, 92, 255));
            }
        }

        private static Sprite BuildCapsuleSprite(
            int width,
            int height,
            float borderWidth,
            Color outerStroke,
            Color bezelTop,
            Color bezelBottom,
            Color innerTop,
            Color innerBottom)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            float radius = (height - 2f) * 0.5f;
            float cxLeft = radius + 1f;
            float cxRight = width - radius - 1f;
            float cy = (height - 1f) * 0.5f;

            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (float)y / Mathf.Max(1, height - 1);
                Color bezelCol = Color.Lerp(bezelBottom, bezelTop, v);
                Color innerCol = Color.Lerp(innerBottom, innerTop, v);

                for (int x = 0; x < width; x++)
                {
                    float clampedX = Mathf.Clamp(x, cxLeft, cxRight);
                    float dx = x - clampedX;
                    float dy = y - cy;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float sdf = dist - radius; // <= 0 inside capsule

                    if (sdf > 1.0f)
                    {
                        pixels[y * width + x] = Color.clear;
                        continue;
                    }

                    float alpha = Mathf.Clamp01(0.5f - sdf);
                    Color col;
                    if (sdf > -1.6f)
                    {
                        col = outerStroke;
                    }
                    else if (sdf > -borderWidth)
                    {
                        col = bezelCol;
                    }
                    else if (sdf > -(borderWidth + 1.4f))
                    {
                        col = Color.Lerp(innerCol, outerStroke, 0.55f);
                    }
                    else
                    {
                        col = innerCol;
                    }

                    col.a *= alpha;
                    pixels[y * width + x] = col;
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            float sliceX = radius + 2f;
            return Sprite.Create(
                tex,
                new Rect(0f, 0f, width, height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(sliceX, 4f, sliceX, 4f));
        }

        private void RefreshProgressionDisplay()
        {
            if (_progression == null) return;

            if (_levelXpText != null)
            {
                _levelXpText.text = $"Sv.{_progression.Level} • {_progression.CurrentXP}/{_progression.RequiredXPForNextLevel} XP";
            }

            if (_xpFillImage != null)
            {
                float pct = _progression.LevelProgress01;
                RectTransform fillRect = _xpFillImage.rectTransform;
                fillRect.anchorMax = new Vector2(pct, 1f);
                _xpFillImage.enabled = pct > 0.001f;
            }
        }
    }
}
