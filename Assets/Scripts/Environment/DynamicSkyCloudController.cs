using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Professional Unity 6 URP Dynamic Sky & Multi-Layer Cloud Controller powered by Tenkoku's
    /// high-resolution cloud sheets (tex_clouds_a_hires, tex_clouds_b_hires) and Tycho starfield.
    ///
    /// Syncs in real time with:
    /// - TimeManager & DayNightAtmosphereController: continuous 24-hour sky gradients, sun/moon arc,
    ///   sunrise/sunset cloud backlighting & silver lining, and twinkling night stars.
    /// - WeatherManager: smooth cloud coverage, density, overcast tint, and wind drift transitions
    ///   between Sunny, Cloudy, and Rainy weather.
    /// </summary>
    public class DynamicSkyCloudController : MonoBehaviour
    {
        public static DynamicSkyCloudController Instance { get; private set; }

        private const string ResourcesConfigPath = "Environment/DynamicSkyCloudAssetConfig";
        private const string ShaderName = "FarmASU/URP_DynamicSkyClouds";

        private static readonly int CloudTexAId = Shader.PropertyToID("_CloudTexA");
        private static readonly int CloudTexBId = Shader.PropertyToID("_CloudTexB");
        private static readonly int StarTexId = Shader.PropertyToID("_StarTex");
        private static readonly int MoonTexId = Shader.PropertyToID("_MoonTex");

        private static readonly int SkyZenithColorId = Shader.PropertyToID("_SkyZenithColor");
        private static readonly int SkyHorizonColorId = Shader.PropertyToID("_SkyHorizonColor");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");
        private static readonly int HorizonExponentId = Shader.PropertyToID("_HorizonExponent");

        private static readonly int SunDirId = Shader.PropertyToID("_SunDir");
        private static readonly int SunColorId = Shader.PropertyToID("_SunColor");
        private static readonly int SunHaloIntensityId = Shader.PropertyToID("_SunHaloIntensity");
        private static readonly int MoonDirId = Shader.PropertyToID("_MoonDir");
        private static readonly int MoonColorId = Shader.PropertyToID("_MoonColor");
        private static readonly int MoonSizeId = Shader.PropertyToID("_MoonSize");
        private static readonly int NightFactorId = Shader.PropertyToID("_NightFactor");
        private static readonly int StarIntensityId = Shader.PropertyToID("_StarIntensity");

        private static readonly int CloudLightColorId = Shader.PropertyToID("_CloudLightColor");
        private static readonly int CloudShadowColorId = Shader.PropertyToID("_CloudShadowColor");
        private static readonly int CloudSilverLiningColorId = Shader.PropertyToID("_CloudSilverLiningColor");
        private static readonly int CloudCoverageId = Shader.PropertyToID("_CloudCoverage");
        private static readonly int CirrusCoverageId = Shader.PropertyToID("_CirrusCoverage");
        private static readonly int CloudDensityId = Shader.PropertyToID("_CloudDensity");
        private static readonly int CloudScaleId = Shader.PropertyToID("_CloudScale");
        private static readonly int CloudOffsetId = Shader.PropertyToID("_CloudOffset");

        [Header("Cloud Layer Tuning")]
        [SerializeField] private float _cloudScale = 0.27f;
        [SerializeField] private Vector2 _windDirection = new Vector2(0.86f, 0.51f);
        [SerializeField] private float _weatherBlendSpeed = 0.45f;

        private Material _skyMaterial;
        private Material _previousSkybox;
        private bool _isReady;

        private Vector2 _cumulusOffset;
        private Vector2 _cirrusOffset;
        private float _smoothedCoverage = 0.42f;
        private float _smoothedCirrus = 0.38f;
        private float _smoothedDensity = 0.92f;
        private float _smoothedOvercastTint = 0f;
        private float _smoothedWindSpeed = 0.0048f;

        public bool IsActive => _isReady && _skyMaterial != null;

        public static DynamicSkyCloudController EnsureInstance()
        {
            if (Instance != null) return Instance;

            DynamicSkyCloudController existing = FindAnyObjectByType<DynamicSkyCloudController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[DynamicSkyCloudController]");
            Instance = go.AddComponent<DynamicSkyCloudController>();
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
            InitializeSkyboxMaterial();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_skyMaterial != null)
            {
                if (RenderSettings.skybox == _skyMaterial)
                {
                    RenderSettings.skybox = _previousSkybox;
                }
                Destroy(_skyMaterial);
                _skyMaterial = null;
            }
        }

        private void InitializeSkyboxMaterial()
        {
            if (_isReady) return;

            DynamicSkyCloudAssetConfig cfg = Resources.Load<DynamicSkyCloudAssetConfig>(ResourcesConfigPath);
            Shader shader = cfg != null && cfg.SkyCloudShader != null
                ? cfg.SkyCloudShader
                : Shader.Find(ShaderName);

            Texture2D cloudsA = cfg != null ? cfg.CloudsTextureA : null;
            Texture2D cloudsB = cfg != null ? cfg.CloudsTextureB : null;
            Texture2D starTex = cfg != null ? cfg.StarfieldTexture : null;
            Texture2D moonTex = cfg != null ? cfg.MoonTexture : null;

#if UNITY_EDITOR
            if (shader == null)
            {
                shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>(
                    "Assets/Shaders/Environment/FarmASU_URP_DynamicSkyClouds.shader");
            }
            if (cloudsA == null)
            {
                cloudsA = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_clouds_a_hires.psd");
            }
            if (cloudsB == null)
            {
                cloudsB = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_clouds_b_hires.psd");
            }
            if (starTex == null)
            {
                starTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_starmapTycho.psd");
            }
            if (moonTex == null)
            {
                moonTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(
                    "Assets/TENKOKU - DYNAMIC SKY/TEXTURES/tex_moonsphere.psd");
            }
#endif

            if (shader == null || !shader.isSupported)
            {
                Debug.LogWarning("[DynamicSkyCloudController] FarmASU/URP_DynamicSkyClouds shader not found or unsupported.");
                return;
            }

            _previousSkybox = RenderSettings.skybox;
            _skyMaterial = new Material(shader) { name = "Runtime_FarmASU_DynamicSkyClouds" };

            if (cloudsA != null)
            {
                cloudsA.wrapMode = TextureWrapMode.Repeat;
                _skyMaterial.SetTexture(CloudTexAId, cloudsA);
            }
            if (cloudsB != null)
            {
                cloudsB.wrapMode = TextureWrapMode.Repeat;
                _skyMaterial.SetTexture(CloudTexBId, cloudsB);
            }
            if (starTex != null)
            {
                starTex.wrapMode = TextureWrapMode.Repeat;
                _skyMaterial.SetTexture(StarTexId, starTex);
            }
            if (moonTex != null)
            {
                moonTex.wrapMode = TextureWrapMode.Clamp;
                _skyMaterial.SetTexture(MoonTexId, moonTex);
            }

            _skyMaterial.SetFloat(CloudScaleId, _cloudScale);
            RenderSettings.skybox = _skyMaterial;
            _isReady = true;
        }

        /// <summary>
        /// Called every frame by DayNightAtmosphereController with the exact evaluated hour, weather,
        /// directional light direction, and fog color so clouds, sky, and world shadows stay 100% synced.
        /// </summary>
        public void ApplySkyAndClouds(
            float hourOfDay,
            WeatherKind weather,
            Vector3 sunDirectionToSky,
            Color sunColor,
            Color fogColor,
            float deltaTime)
        {
            if (!_isReady)
            {
                InitializeSkyboxMaterial();
                if (!_isReady) return;
            }

            if (RenderSettings.skybox != _skyMaterial)
            {
                RenderSettings.skybox = _skyMaterial;
            }

            // 1. Smoothly blend weather-driven cloud parameters
            float targetCov, targetCirrus, targetDensity, targetOvercast, targetWind;
            switch (weather)
            {
                case WeatherKind.Rainy:
                    targetCov = 0.90f;
                    targetCirrus = 0.72f;
                    targetDensity = 1.24f;
                    targetOvercast = 0.78f;
                    targetWind = 0.0155f;
                    break;
                case WeatherKind.Cloudy:
                    targetCov = 0.68f;
                    targetCirrus = 0.56f;
                    targetDensity = 1.08f;
                    targetOvercast = 0.42f;
                    targetWind = 0.0088f;
                    break;
                default: // Sunny
                    targetCov = 0.42f;
                    targetCirrus = 0.36f;
                    targetDensity = 0.92f;
                    targetOvercast = 0.0f;
                    targetWind = 0.0046f;
                    break;
            }

            float dt = Mathf.Clamp(deltaTime, 0f, 0.25f);
            float blend = 1f - Mathf.Exp(-_weatherBlendSpeed * dt * 4f);
            _smoothedCoverage = Mathf.Lerp(_smoothedCoverage, targetCov, blend);
            _smoothedCirrus = Mathf.Lerp(_smoothedCirrus, targetCirrus, blend);
            _smoothedDensity = Mathf.Lerp(_smoothedDensity, targetDensity, blend);
            _smoothedOvercastTint = Mathf.Lerp(_smoothedOvercastTint, targetOvercast, blend);
            _smoothedWindSpeed = Mathf.Lerp(_smoothedWindSpeed, targetWind, blend);

            // Advance two independent parallax wind layers
            Vector2 dir = _windDirection.sqrMagnitude > 0.001f ? _windDirection.normalized : Vector2.right;
            _cumulusOffset += dir * (_smoothedWindSpeed * dt);
            _cirrusOffset += new Vector2(dir.x * 0.72f - dir.y * 0.25f, dir.y * 0.72f + dir.x * 0.25f) * (_smoothedWindSpeed * 0.48f * dt);
            _cumulusOffset.x = Mathf.Repeat(_cumulusOffset.x, 100f);
            _cumulusOffset.y = Mathf.Repeat(_cumulusOffset.y, 100f);
            _cirrusOffset.x = Mathf.Repeat(_cirrusOffset.x, 100f);
            _cirrusOffset.y = Mathf.Repeat(_cirrusOffset.y, 100f);

            // 2. Evaluate 24-hour Sky & Cloud Palette
            EvaluateSkyPalette(
                hourOfDay,
                out Color zenithCol,
                out Color horizonCol,
                out Color cloudLightCol,
                out Color cloudShadowCol,
                out Color silverLiningCol,
                out float nightFactor,
                out float sunHalo);

            // Blend gently with weather overcast palette
            Color overcastZenith = nightFactor > 0.5f
                ? new Color(0.11f, 0.14f, 0.20f)
                : new Color(0.42f, 0.49f, 0.58f);
            Color overcastCloudLit = nightFactor > 0.5f
                ? new Color(0.24f, 0.28f, 0.36f)
                : new Color(0.76f, 0.80f, 0.85f);
            Color overcastCloudShadow = nightFactor > 0.5f
                ? new Color(0.10f, 0.12f, 0.17f)
                : new Color(0.40f, 0.45f, 0.52f);

            zenithCol = Color.Lerp(zenithCol, overcastZenith, _smoothedOvercastTint * 0.75f);
            horizonCol = Color.Lerp(horizonCol, fogColor, 0.42f + _smoothedOvercastTint * 0.35f);
            cloudLightCol = Color.Lerp(cloudLightCol, overcastCloudLit, _smoothedOvercastTint * 0.72f);
            cloudShadowCol = Color.Lerp(cloudShadowCol, overcastCloudShadow, _smoothedOvercastTint * 0.78f);
            sunHalo *= (1f - _smoothedOvercastTint * 0.65f);

            // Compute a true rising-and-setting celestial Moon arc across the night sky:
            // Rises ~18:30 in the East, peaks high (~48 deg) around 00:30, sets ~06:30 in the West!
            Vector3 safeSun = sunDirectionToSky.sqrMagnitude > 0.001f ? sunDirectionToSky.normalized : new Vector3(0.3f, 0.6f, 0.5f);
            float nightProgress = Mathf.Repeat(hourOfDay - 18.5f, 24f) / 12.0f; // 0 at 18:30, 0.5 at 00:30, 1.0 at 06:30
            float moonElevDeg = nightProgress <= 1.0f
                ? Mathf.Sin(nightProgress * Mathf.PI) * 48f
                : -15f;
            float moonAzimuthDeg = Mathf.Lerp(65f, 295f, Mathf.Clamp01(nightProgress));
            float elevRad = moonElevDeg * Mathf.Deg2Rad;
            float azRad = moonAzimuthDeg * Mathf.Deg2Rad;
            Vector3 moonDir = new Vector3(
                Mathf.Cos(elevRad) * Mathf.Sin(azRad),
                Mathf.Sin(elevRad),
                Mathf.Cos(elevRad) * Mathf.Cos(azRad)).normalized;

            // 3. Push uniforms to native URP Skybox shader
            _skyMaterial.SetColor(SkyZenithColorId, zenithCol);
            _skyMaterial.SetColor(SkyHorizonColorId, horizonCol);
            _skyMaterial.SetColor(GroundColorId, Color.Lerp(fogColor * 0.72f, new Color(0.24f, 0.30f, 0.18f), 1f - nightFactor));
            _skyMaterial.SetFloat(HorizonExponentId, Mathf.Lerp(2.4f, 3.2f, nightFactor));

            _skyMaterial.SetVector(SunDirId, new Vector4(safeSun.x, safeSun.y, safeSun.z, 0f));
            _skyMaterial.SetColor(SunColorId, sunColor);
            _skyMaterial.SetFloat(SunHaloIntensityId, sunHalo);

            _skyMaterial.SetVector(MoonDirId, new Vector4(moonDir.x, moonDir.y, moonDir.z, 0f));
            _skyMaterial.SetColor(MoonColorId, new Color(0.95f, 0.96f, 1.0f));
            _skyMaterial.SetFloat(MoonSizeId, 0.054f);
            _skyMaterial.SetFloat(NightFactorId, nightFactor);
            _skyMaterial.SetFloat(StarIntensityId, Mathf.Lerp(1.15f, 0.12f, _smoothedOvercastTint));

            _skyMaterial.SetColor(CloudLightColorId, cloudLightCol);
            _skyMaterial.SetColor(CloudShadowColorId, cloudShadowCol);
            _skyMaterial.SetColor(CloudSilverLiningColorId, silverLiningCol);
            _skyMaterial.SetFloat(CloudCoverageId, _smoothedCoverage);
            _skyMaterial.SetFloat(CirrusCoverageId, _smoothedCirrus);
            _skyMaterial.SetFloat(CloudDensityId, _smoothedDensity);
            _skyMaterial.SetFloat(CloudScaleId, _cloudScale);
            _skyMaterial.SetVector(CloudOffsetId, new Vector4(_cumulusOffset.x, _cumulusOffset.y, _cirrusOffset.x, _cirrusOffset.y));
        }

        private static void EvaluateSkyPalette(
            float hourOfDay,
            out Color zenith,
            out Color horizon,
            out Color cloudLight,
            out Color cloudShadow,
            out Color silverLining,
            out float nightFactor,
            out float sunHalo)
        {
            float h = Mathf.Repeat(hourOfDay, 24f);

            // Keyframe palettes crafted to harmonize with Valley of Legacy's cozy valley greens & warm wood
            Color nightZenith = new Color(0.05f, 0.08f, 0.17f);
            Color nightHorizon = new Color(0.14f, 0.19f, 0.31f);
            Color nightCloudLit = new Color(0.30f, 0.37f, 0.52f);
            Color nightCloudShd = new Color(0.11f, 0.14f, 0.23f);
            Color nightSilver = new Color(0.55f, 0.68f, 0.92f);

            Color dawnZenith = new Color(0.24f, 0.36f, 0.62f);
            Color dawnHorizon = new Color(0.95f, 0.72f, 0.56f);
            Color dawnCloudLit = new Color(1.00f, 0.86f, 0.74f);
            Color dawnCloudShd = new Color(0.54f, 0.48f, 0.58f);
            Color dawnSilver = new Color(1.00f, 0.76f, 0.44f);

            Color dayZenith = new Color(0.18f, 0.48f, 0.84f);
            Color dayHorizon = new Color(0.68f, 0.85f, 0.96f);
            Color dayCloudLit = new Color(1.00f, 0.99f, 0.96f);
            Color dayCloudShd = new Color(0.62f, 0.72f, 0.83f);
            Color daySilver = new Color(1.00f, 0.96f, 0.86f);

            Color sunsetZenith = new Color(0.22f, 0.28f, 0.54f);
            Color sunsetHorizon = new Color(0.94f, 0.54f, 0.34f);
            Color sunsetCloudLit = new Color(1.00f, 0.72f, 0.46f);
            Color sunsetCloudShd = new Color(0.46f, 0.33f, 0.42f);
            Color sunsetSilver = new Color(1.00f, 0.62f, 0.26f);

            if (h >= 5.0f && h < 7.0f)
            {
                // Night -> Sunrise (05:00 -> 07:00)
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(5.0f, 7.0f, h));
                zenith = Color.Lerp(nightZenith, dawnZenith, t);
                horizon = Color.Lerp(nightHorizon, dawnHorizon, t);
                cloudLight = Color.Lerp(nightCloudLit, dawnCloudLit, t);
                cloudShadow = Color.Lerp(nightCloudShd, dawnCloudShd, t);
                silverLining = Color.Lerp(nightSilver, dawnSilver, t);
                nightFactor = 1f - t;
                sunHalo = Mathf.Lerp(0.15f, 1.15f, t);
            }
            else if (h >= 7.0f && h < 9.5f)
            {
                // Sunrise -> Bright Morning/Day (07:00 -> 09:30)
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(7.0f, 9.5f, h));
                zenith = Color.Lerp(dawnZenith, dayZenith, t);
                horizon = Color.Lerp(dawnHorizon, dayHorizon, t);
                cloudLight = Color.Lerp(dawnCloudLit, dayCloudLit, t);
                cloudShadow = Color.Lerp(dawnCloudShd, dayCloudShd, t);
                silverLining = Color.Lerp(dawnSilver, daySilver, t);
                nightFactor = 0f;
                sunHalo = Mathf.Lerp(1.15f, 0.78f, t);
            }
            else if (h >= 9.5f && h < 16.5f)
            {
                // Midday Azure Sky (09:30 -> 16:30)
                zenith = dayZenith;
                horizon = dayHorizon;
                cloudLight = dayCloudLit;
                cloudShadow = dayCloudShd;
                silverLining = daySilver;
                nightFactor = 0f;
                sunHalo = 0.78f;
            }
            else if (h >= 16.5f && h < 18.75f)
            {
                // Afternoon -> Golden Hour Sunset (16:30 -> 18:45)
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(16.5f, 18.75f, h));
                zenith = Color.Lerp(dayZenith, sunsetZenith, t);
                horizon = Color.Lerp(dayHorizon, sunsetHorizon, t);
                cloudLight = Color.Lerp(dayCloudLit, sunsetCloudLit, t);
                cloudShadow = Color.Lerp(dayCloudShd, sunsetCloudShd, t);
                silverLining = Color.Lerp(daySilver, sunsetSilver, t);
                nightFactor = t * 0.15f;
                sunHalo = Mathf.Lerp(0.78f, 1.35f, t);
            }
            else if (h >= 18.75f && h < 20.5f)
            {
                // Sunset -> Starry Blue Hour Night (18:45 -> 20:30)
                float t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18.75f, 20.5f, h));
                zenith = Color.Lerp(sunsetZenith, nightZenith, t);
                horizon = Color.Lerp(sunsetHorizon, nightHorizon, t);
                cloudLight = Color.Lerp(sunsetCloudLit, nightCloudLit, t);
                cloudShadow = Color.Lerp(sunsetCloudShd, nightCloudShd, t);
                silverLining = Color.Lerp(sunsetSilver, nightSilver, t);
                nightFactor = Mathf.Lerp(0.15f, 1f, t);
                sunHalo = Mathf.Lerp(1.35f, 0.15f, t);
            }
            else
            {
                // Calm Starry Night (20:30 -> 05:00)
                zenith = nightZenith;
                horizon = nightHorizon;
                cloudLight = nightCloudLit;
                cloudShadow = nightCloudShd;
                silverLining = nightSilver;
                nightFactor = 1f;
                sunHalo = 0.15f;
            }
        }
    }
}
