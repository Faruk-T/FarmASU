using System;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmASU.Environment
{
    public enum WeatherKind
    {
        Sunny = 0,
        Cloudy = 1,
        Rainy = 2
    }

    /// <summary>
    /// Phase 7 Dynamic Weather Manager:
    /// - Rolls daily weather on each new day (Day 1 always starts Sunny; Day 2+: 55% Sunny, 25% Cloudy, 20% Rainy).
    /// - Spawns a lightweight 3D rain particle curtain following above the camera during Rainy days.
    /// - Automatically waters all tilled FarmSoilPlots during Rain (no watering can needed on rainy days!).
    /// - Supports [F8] quick weather preview toggle (Sunny -> Cloudy -> Rainy) during playtesting.
    /// </summary>
    public class WeatherManager : MonoBehaviour
    {
        public static WeatherManager Instance { get; private set; }

        [SerializeField] private WeatherKind _currentWeather = WeatherKind.Sunny;
        [SerializeField] private bool _enableDebugToggleKey = true;

        private TimeManager _timeManager;
        private ParticleSystem _rainParticles;
        private Material _rainMaterial;
        private float _rainWaterTickTimer;

        public WeatherKind CurrentWeather => _currentWeather;
        public bool IsRaining => _currentWeather == WeatherKind.Rainy;

        public event Action<WeatherKind> OnWeatherChanged;

        public static WeatherManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            WeatherManager existing = FindAnyObjectByType<WeatherManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[WeatherManager]");
            Instance = go.AddComponent<WeatherManager>();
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

        private void Start()
        {
            BindTimeManager();
            EnsureRainParticleRig();
            ApplyWeatherVisuals();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_timeManager != null)
            {
                _timeManager.OnDayChanged -= HandleDayChanged;
            }
            if (_rainMaterial != null)
            {
                if (Application.isPlaying) Destroy(_rainMaterial);
                else DestroyImmediate(_rainMaterial);
                _rainMaterial = null;
            }
        }

        private void Update()
        {
            if (_timeManager == null) BindTimeManager();

            // [F8] quick weather preview cycle when no modal is blocking input
            if (_enableDebugToggleKey && Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
            {
                bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
                if (!modalOpen)
                {
                    WeatherKind next = (WeatherKind)(((int)_currentWeather + 1) % 3);
                    SetWeather(next, showToast: true);
                }
            }

            if (_rainParticles != null && IsRaining)
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 flatForward = cam.transform.forward;
                    flatForward.y = 0f;
                    if (flatForward.sqrMagnitude < 0.01f) flatForward = Vector3.forward;
                    flatForward.Normalize();
                    // Volume sits over the visible ground, not in a thin band above the camera.
                    Vector3 center = cam.transform.position + flatForward * 18f + Vector3.up * 9f;
                    _rainParticles.transform.SetPositionAndRotation(center, Quaternion.identity);
                }

                _rainWaterTickTimer += Time.deltaTime;
                if (_rainWaterTickTimer >= 1.5f)
                {
                    _rainWaterTickTimer = 0f;
                    AutoWaterAllPlotsByRain();
                }
            }
        }

        public static string GetTurkishLabel(WeatherKind kind)
        {
            switch (kind)
            {
                case WeatherKind.Cloudy: return "Bulutlu";
                case WeatherKind.Rainy: return "Yağmurlu";
                default: return "Güneşli";
            }
        }

        public string CurrentWeatherLabel => GetTurkishLabel(_currentWeather);

        public void SetWeather(WeatherKind kind, bool showToast = false)
        {
            bool changed = _currentWeather != kind;
            _currentWeather = kind;
            ApplyWeatherVisuals();

            if (IsRaining)
            {
                int wateredCount = AutoWaterAllPlotsByRain();
                if (showToast && Application.isPlaying)
                {
                    string extra = wateredCount > 0 ? $" ({wateredCount} tarla otomatik sulandı!)" : " Tarlaların otomatik sulanıyor.";
                    ToastNotificationUI.Show($"Yağmur başladı!{extra}", ToastType.Info);
                }
            }
            else if (showToast && changed && Application.isPlaying)
            {
                ToastNotificationUI.Show($"Hava durumu: {GetTurkishLabel(kind)}", ToastType.Info);
            }

            if (changed)
            {
                OnWeatherChanged?.Invoke(_currentWeather);
            }
        }

        public void LoadState(int savedWeatherInt)
        {
            int clamped = Mathf.Clamp(savedWeatherInt, 0, 2);
            SetWeather((WeatherKind)clamped, showToast: false);
        }

        public WeatherKind RollWeatherForDay(int dayNumber)
        {
            if (dayNumber <= 1) return WeatherKind.Sunny;

            float roll = UnityEngine.Random.value;
            if (roll < 0.55f) return WeatherKind.Sunny;
            if (roll < 0.80f) return WeatherKind.Cloudy;
            return WeatherKind.Rainy;
        }

        public int AutoWaterAllPlotsByRain()
        {
            if (!IsRaining) return 0;

            FarmSoilPlot[] plots = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            int watered = 0;
            for (int i = 0; i < plots.Length; i++)
            {
                if (plots[i] != null && plots[i].WaterFromRain())
                {
                    watered++;
                }
            }
            return watered;
        }

        private void HandleDayChanged(int newDay)
        {
            WeatherKind next = RollWeatherForDay(newDay);
            SetWeather(next, showToast: true);
        }

        private void BindTimeManager()
        {
            if (_timeManager != null) return;
            _timeManager = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            if (_timeManager != null)
            {
                _timeManager.OnDayChanged -= HandleDayChanged;
                _timeManager.OnDayChanged += HandleDayChanged;
            }
        }

        private void EnsureRainParticleRig()
        {
            if (_rainParticles != null || !Application.isPlaying) return;

            GameObject rainGo = new GameObject("CozyRainParticles");
            rainGo.transform.SetParent(transform, false);

            _rainParticles = rainGo.AddComponent<ParticleSystem>();
            _rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = _rainParticles.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 1.7f);
            main.startSpeed = 0.15f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
            main.startColor = new Color(0.74f, 0.86f, 0.98f, 0.7f);
            main.maxParticles = 2800;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule em = _rainParticles.emission;
            em.rateOverTime = 1100f;

            ParticleSystem.ShapeModule shape = _rainParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(56f, 24f, 56f);
            shape.randomDirectionAmount = 0f;

            ParticleSystem.VelocityOverLifetimeModule vel = _rainParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.3f, 1.5f);
            vel.y = new ParticleSystem.MinMaxCurve(-24f, -17f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.5f);

            ParticleSystemRenderer rend = rainGo.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.renderMode = ParticleSystemRenderMode.Stretch;
                rend.velocityScale = 0.06f;
                rend.lengthScale = 2.8f;
                rend.cameraVelocityScale = 0f;

                if (_rainMaterial == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                               ?? Shader.Find("Particles/Standard Unlit")
                               ?? Shader.Find("Sprites/Default");
                    _rainMaterial = new Material(s);
                }
                rend.sharedMaterial = _rainMaterial;
            }
        }

        private void ApplyWeatherVisuals()
        {
            if (_rainParticles == null) return;

            if (IsRaining)
            {
                if (!_rainParticles.isPlaying) _rainParticles.Play();
            }
            else
            {
                if (_rainParticles.isPlaying) _rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
