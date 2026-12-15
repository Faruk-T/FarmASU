using FarmASU.Core;
using FarmASU.Farming;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Phase 7 Dynamic Day/Night Atmosphere & Lighting Controller:
    /// - Smoothly orbits the directional Sun light in sync with TimeManager (06:00 Sunrise -> 13:00 Noon -> 19:00 Sunset -> Cozy Moonlight).
    /// - Blends lighting, ambient color, and gentle valley fog with WeatherManager (Sunny / Cloudy / Rainy).
    /// - Automatically turns on warm golden PointLights on placed Lantern Posts during dusk & night!
    /// </summary>
    public class DayNightAtmosphereController : MonoBehaviour
    {
        public static DayNightAtmosphereController Instance { get; private set; }

        private Light _sunLight;
        private TimeManager _timeManager;
        private float _lanternScanTimer;

        public bool IsNightOrDusk { get; private set; }
        public float LastEvaluatedHour { get; private set; } = 12f;

        public static DayNightAtmosphereController EnsureInstance()
        {
            if (Instance != null) return Instance;

            DayNightAtmosphereController existing = FindAnyObjectByType<DayNightAtmosphereController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[DayNightAtmosphereController]");
            Instance = go.AddComponent<DayNightAtmosphereController>();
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
            ResolveReferences();
            ApplyAtmosphereForCurrentTime();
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
            if (_sunLight == null || _timeManager == null)
            {
                ResolveReferences();
            }

            ApplyAtmosphereForCurrentTime();

            _lanternScanTimer += Time.deltaTime;
            if (_lanternScanTimer >= 2.0f)
            {
                _lanternScanTimer = 0f;
                RefreshPlacedLanternLights();
            }
        }

        private void ResolveReferences()
        {
            if (_timeManager == null)
            {
                _timeManager = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            }

            if (_sunLight == null)
            {
                Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i] != null && lights[i].type == LightType.Directional)
                    {
                        _sunLight = lights[i];
                        break;
                    }
                }
            }
        }

        /// <summary>
        /// Pure deterministic lighting evaluation for any hour [0..24) and weather condition (used at runtime & tests).
        /// </summary>
        public static void EvaluateLighting(
            float hourOfDay,
            WeatherKind weather,
            out float sunPitchDeg,
            out float sunYawDeg,
            out Color sunColor,
            out float sunIntensity,
            out Color ambientColor,
            out Color fogColor,
            out bool isNightOrDusk)
        {
            float h = Mathf.Repeat(hourOfDay, 24f);
            isNightOrDusk = h >= 18.25f || h < 6.25f;

            // Warm cozy color palette keyframes
            Color nightSun = new Color(0.56f, 0.68f, 0.94f);
            Color sunriseSun = new Color(1.00f, 0.80f, 0.58f);
            Color noonSun = new Color(1.00f, 0.97f, 0.89f);
            Color sunsetSun = new Color(1.00f, 0.62f, 0.36f);

            Color nightAmb = new Color(0.24f, 0.28f, 0.40f);
            Color sunriseAmb = new Color(0.62f, 0.56f, 0.52f);
            Color noonAmb = new Color(0.72f, 0.76f, 0.78f);
            Color sunsetAmb = new Color(0.60f, 0.45f, 0.40f);

            Color nightFog = new Color(0.14f, 0.17f, 0.27f);
            Color sunriseFog = new Color(0.86f, 0.76f, 0.66f);
            Color noonFog = new Color(0.74f, 0.85f, 0.93f);
            Color sunsetFog = new Color(0.82f, 0.56f, 0.42f);

            if (h >= 5.0f && h < 6.5f)
            {
                // Smooth pre-dawn transition (05:00 -> 06:30) preventing any 1-frame snap at 05:30 AM
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.0f, 6.5f, h));
                sunColor = Color.Lerp(nightSun, sunriseSun, t);
                ambientColor = Color.Lerp(nightAmb, sunriseAmb, t);
                fogColor = Color.Lerp(nightFog, sunriseFog, t);
                sunIntensity = Mathf.Lerp(0.46f, 0.85f, t);
                sunPitchDeg = Mathf.Lerp(32f, 14f, t);
                sunYawDeg = Mathf.Lerp(210f, 75f, t);
            }
            else if (h >= 6.5f && h < 8.5f)
            {
                // Sunrise to morning transition (06:30 -> 08:30)
                float t = Mathf.InverseLerp(6.5f, 8.5f, h);
                sunColor = Color.Lerp(sunriseSun, noonSun, t);
                ambientColor = Color.Lerp(sunriseAmb, noonAmb, t);
                fogColor = Color.Lerp(sunriseFog, noonFog, t);
                sunIntensity = Mathf.Lerp(0.85f, 1.32f, t);
                sunPitchDeg = Mathf.Lerp(14f, 38f, t);
                sunYawDeg = Mathf.Lerp(75f, 125f, t);
            }
            else if (h >= 8.5f && h < 16.5f)
            {
                // Midday bright cozy sunlight (08:30 -> 16:30)
                float t = Mathf.InverseLerp(8.5f, 16.5f, h);
                float arc = Mathf.Sin(t * Mathf.PI); // Peaks at 12:30
                sunColor = noonSun;
                ambientColor = noonAmb;
                fogColor = noonFog;
                sunIntensity = Mathf.Lerp(1.26f, 1.42f, arc);
                sunPitchDeg = Mathf.Lerp(36f, 58f, arc);
                sunYawDeg = Mathf.Lerp(125f, 235f, t);
            }
            else if (h >= 16.5f && h < 19.75f)
            {
                // Golden hour & Sunset (16:30 -> 19:45)
                float t = Mathf.InverseLerp(16.5f, 19.75f, h);
                sunColor = t < 0.65f
                    ? Color.Lerp(noonSun, sunsetSun, t / 0.65f)
                    : Color.Lerp(sunsetSun, nightSun, (t - 0.65f) / 0.35f);
                ambientColor = t < 0.65f
                    ? Color.Lerp(noonAmb, sunsetAmb, t / 0.65f)
                    : Color.Lerp(sunsetAmb, nightAmb, (t - 0.65f) / 0.35f);
                fogColor = t < 0.65f
                    ? Color.Lerp(noonFog, sunsetFog, t / 0.65f)
                    : Color.Lerp(sunsetFog, nightFog, (t - 0.65f) / 0.35f);
                sunIntensity = Mathf.Lerp(1.22f, 0.46f, t);
                sunPitchDeg = Mathf.Lerp(34f, 14f, t);
                sunYawDeg = Mathf.Lerp(235f, 285f, t);
            }
            else
            {
                // Calm moonlit night (19:45 -> 05:30) — kept comfortably readable for cozy night farming!
                sunColor = nightSun;
                ambientColor = nightAmb;
                fogColor = nightFog;
                sunIntensity = 0.46f;
                sunPitchDeg = 32f;
                sunYawDeg = 210f;
            }

            // Weather tint & dimming modulation
            if (weather == WeatherKind.Cloudy)
            {
                sunIntensity *= 0.82f;
                sunColor = Color.Lerp(sunColor, new Color(0.84f, 0.88f, 0.92f), 0.30f);
                fogColor = Color.Lerp(fogColor, new Color(0.68f, 0.72f, 0.78f), 0.35f);
            }
            else if (weather == WeatherKind.Rainy)
            {
                sunIntensity *= 0.66f;
                sunColor = Color.Lerp(sunColor, new Color(0.66f, 0.74f, 0.86f), 0.45f);
                ambientColor = Color.Lerp(ambientColor, new Color(0.42f, 0.48f, 0.56f), 0.40f);
                fogColor = Color.Lerp(fogColor, new Color(0.46f, 0.53f, 0.62f), 0.55f);
            }
        }

        private void ApplyAtmosphereForCurrentTime()
        {
            float hourF = _timeManager != null ? (_timeManager.Hour + _timeManager.Minute / 60f) : 10.5f;
            LastEvaluatedHour = hourF;
            WeatherKind weather = WeatherManager.Instance != null ? WeatherManager.Instance.CurrentWeather : WeatherKind.Sunny;

            EvaluateLighting(
                hourF,
                weather,
                out float pitch,
                out float yaw,
                out Color sunCol,
                out float sunIntensity,
                out Color ambCol,
                out Color fogCol,
                out bool isNight);

            IsNightOrDusk = isNight;

            if (_sunLight != null)
            {
                _sunLight.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
                _sunLight.color = sunCol;
                _sunLight.intensity = sunIntensity;
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambCol * 1.12f;
            RenderSettings.ambientEquatorColor = ambCol * 0.96f;
            RenderSettings.ambientGroundColor = isNight
                ? ambCol * 0.65f
                : Color.Lerp(ambCol * 0.80f, new Color(0.46f, 0.54f, 0.32f), 0.35f);
            RenderSettings.ambientLight = ambCol;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = weather == WeatherKind.Rainy ? 75f : 135f;
            RenderSettings.fogEndDistance = weather == WeatherKind.Rainy ? 310f : 560f;
            RenderSettings.fogColor = fogCol;

            if (Application.isPlaying)
            {
                DynamicSkyCloudController skyClouds = DynamicSkyCloudController.EnsureInstance();
                if (skyClouds != null)
                {
                    Vector3 sunToSky = _sunLight != null
                        ? -_sunLight.transform.forward
                        : -(Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
                    skyClouds.ApplySkyAndClouds(hourF, weather, sunToSky, sunCol, fogCol, Time.deltaTime);
                }
            }
        }

        private void RefreshPlacedLanternLights()
        {
            RemovableStructure[] structures = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < structures.Length; i++)
            {
                RemovableStructure s = structures[i];
                if (s == null) continue;
                if (s.StructureId != "lantern_post_iron" && s.StructureId != "lantern_post") continue;

                Transform bulb = s.transform.Find("CozyLanternGlow");
                Light ptLight;
                if (bulb == null)
                {
                    GameObject lightGo = new GameObject("CozyLanternGlow");
                    lightGo.transform.SetParent(s.transform, false);
                    lightGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
                    ptLight = lightGo.AddComponent<Light>();
                    ptLight.type = LightType.Point;
                    ptLight.color = new Color(1.0f, 0.78f, 0.38f);
                    ptLight.range = 8.5f;
                    ptLight.intensity = 2.6f;
                }
                else
                {
                    ptLight = bulb.GetComponent<Light>();
                }

                if (ptLight != null)
                {
                    ptLight.enabled = IsNightOrDusk;
                }
            }
        }
    }
}
