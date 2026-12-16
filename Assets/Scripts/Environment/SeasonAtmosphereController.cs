using FarmASU.Core;
using FarmASU.Player;
using UnityEngine;

namespace FarmASU.Environment
{
    public enum FarmSeason
    {
        Spring = 0, // BAHAR
        Summer = 1, // YAZ
        Autumn = 2, // GÜZ
        Winter = 3  // KIŞ
    }

    /// <summary>
    /// Phase 1 Seasonal Atmosphere System ("Mevsim Atmosferi"):
    /// - Automatically reads the 28-day calendar season from TimeManager (Bahar / Yaz / Güz / Kış)
    /// - Live-tints the interactive meadow grass palette (emerald Spring, sun-rich Summer, amber Autumn, frosted Winter)
    /// - Spawns lightweight ambient particle systems around the player:
    ///   * Spring: subtle drifting blossom petals
    ///   * Autumn: drifting golden-russet autumn leaves
    ///   * Winter: gentle falling snow
    /// - Supports instant Season Preview from the Editor Time & Sky window.
    /// </summary>
    public class SeasonAtmosphereController : MonoBehaviour
    {
        private const int DaysPerSeason = 28;

        public static SeasonAtmosphereController Instance { get; private set; }

        public FarmSeason ActiveSeason { get; private set; } = FarmSeason.Spring;

        private bool _hasManualOverride;
        private FarmSeason _manualSeason;
        private int _lastAppliedDay = -1;
        private bool _hasAppliedOnce;

        private Transform _followTarget;
        private ParticleSystem _seasonalParticles;
        private ParticleSystemRenderer _particleRenderer;
        private Material _particleMat;

        public static SeasonAtmosphereController EnsureInstance()
        {
            if (Instance != null) return Instance;

            SeasonAtmosphereController existing = FindAnyObjectByType<SeasonAtmosphereController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[SeasonAtmosphereController]");
            Instance = go.AddComponent<SeasonAtmosphereController>();
            return Instance;
        }

        public static FarmSeason GetSeasonForDay(int day)
        {
            int idx = ((Mathf.Max(1, day) - 1) / DaysPerSeason) % 4;
            return (FarmSeason)idx;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            BuildSeasonalParticleSystem();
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
            UpdateFollowTarget();

            TimeManager tm = TimeManager.Instance;
            int currentDay = tm != null ? tm.Day : 1;
            FarmSeason desired = _hasManualOverride ? _manualSeason : GetSeasonForDay(currentDay);

            if (!_hasAppliedOnce || desired != ActiveSeason || (!_hasManualOverride && currentDay != _lastAppliedDay))
            {
                _lastAppliedDay = currentDay;
                ApplySeason(desired);
            }
        }

        /// <summary>
        /// Forces a specific season immediately (for Editor preview or testing) and also jumps TimeManager's day
        /// into that season so the HUD clock matches.
        /// </summary>
        public void SetSeasonPreview(FarmSeason season, bool syncCalendarDay = true)
        {
            _hasManualOverride = true;
            _manualSeason = season;

            if (syncCalendarDay)
            {
                TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
                if (tm != null)
                {
                    int targetDay = (int)season * DaysPerSeason + 1;
                    tm.SetTimeAndNotify(targetDay, tm.Hour, tm.Minute);
                }
            }

            ApplySeason(season);
        }

        public void ClearSeasonPreview()
        {
            _hasManualOverride = false;
            _hasAppliedOnce = false;
        }

        private void ApplySeason(FarmSeason season)
        {
            _hasAppliedOnce = true;
            ActiveSeason = season;

            InteractiveGrassSystem grass = FindAnyObjectByType<InteractiveGrassSystem>(FindObjectsInactive.Exclude);
            switch (season)
            {
                case FarmSeason.Spring:
                    grass?.ApplySeasonPalette(
                        baseBottom: new Color(0.18f, 0.28f, 0.10f, 1f),
                        baseTop: new Color(0.46f, 0.64f, 0.21f, 1f),
                        accentBottom: new Color(0.21f, 0.31f, 0.11f, 1f),
                        accentTop: new Color(0.60f, 0.74f, 0.26f, 1f),
                        shadowTint: new Color(0.50f, 0.59f, 0.43f, 1f));
                    ConfigureParticles(
                        enabled: true,
                        rate: 1.2f,
                        colorA: new Color(1.0f, 0.86f, 0.90f, 0.68f),
                        colorB: new Color(1.0f, 0.96f, 0.94f, 0.62f),
                        sizeMin: 0.024f,
                        sizeMax: 0.045f,
                        fallSpeed: 0.95f,
                        windDrift: 1.1f);
                    break;

                case FarmSeason.Summer:
                    grass?.ApplySeasonPalette(
                        baseBottom: new Color(0.20f, 0.30f, 0.09f, 1f),
                        baseTop: new Color(0.54f, 0.66f, 0.18f, 1f),
                        accentBottom: new Color(0.24f, 0.33f, 0.10f, 1f),
                        accentTop: new Color(0.68f, 0.74f, 0.22f, 1f),
                        shadowTint: new Color(0.52f, 0.58f, 0.38f, 1f));
                    ConfigureParticles(false, 0f, Color.clear, Color.clear, 0.1f, 0.1f, 1f, 0f);
                    break;

                case FarmSeason.Autumn:
                    grass?.ApplySeasonPalette(
                        baseBottom: new Color(0.32f, 0.20f, 0.09f, 1f),
                        baseTop: new Color(0.72f, 0.45f, 0.16f, 1f),
                        accentBottom: new Color(0.38f, 0.22f, 0.08f, 1f),
                        accentTop: new Color(0.84f, 0.56f, 0.18f, 1f),
                        shadowTint: new Color(0.56f, 0.45f, 0.34f, 1f));
                    ConfigureParticles(
                        enabled: true,
                        rate: 2.2f,
                        colorA: new Color(0.88f, 0.42f, 0.14f, 0.78f),
                        colorB: new Color(0.94f, 0.68f, 0.18f, 0.74f),
                        sizeMin: 0.045f,
                        sizeMax: 0.085f,
                        fallSpeed: 1.35f,
                        windDrift: 1.65f);
                    break;

                case FarmSeason.Winter:
                    grass?.ApplySeasonPalette(
                        baseBottom: new Color(0.38f, 0.46f, 0.44f, 1f),
                        baseTop: new Color(0.76f, 0.83f, 0.84f, 1f),
                        accentBottom: new Color(0.44f, 0.52f, 0.50f, 1f),
                        accentTop: new Color(0.86f, 0.91f, 0.93f, 1f),
                        shadowTint: new Color(0.62f, 0.70f, 0.78f, 1f));
                    ConfigureParticles(
                        enabled: true,
                        rate: 8f,
                        colorA: new Color(0.96f, 0.98f, 1.0f, 0.78f),
                        colorB: new Color(0.86f, 0.92f, 1.0f, 0.70f),
                        sizeMin: 0.025f,
                        sizeMax: 0.055f,
                        fallSpeed: 1.85f,
                        windDrift: 0.70f);
                    break;
            }
        }

        private void UpdateFollowTarget()
        {
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
            {
                _followTarget = FarmTruckVehicleController.ActiveTruck.transform;
            }
            else if (_followTarget == null)
            {
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _followTarget = pc.transform;
            }

            if (_followTarget != null && _seasonalParticles != null)
            {
                _seasonalParticles.transform.position = _followTarget.position + Vector3.up * 11.5f;
            }
        }

        private void BuildSeasonalParticleSystem()
        {
            GameObject psGo = new GameObject("SeasonalAmbientParticles");
            psGo.transform.SetParent(transform, false);

            _seasonalParticles = psGo.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = _seasonalParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 9.5f);
            main.maxParticles = 48;

            ParticleSystem.ShapeModule shape = _seasonalParticles.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(34f, 2f, 34f);

            ParticleSystem.VelocityOverLifetimeModule vel = _seasonalParticles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;

            _particleRenderer = psGo.GetComponent<ParticleSystemRenderer>();
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                _particleMat = new Material(sh);
                _particleRenderer.sharedMaterial = _particleMat;
            }
        }

        private void ConfigureParticles(
            bool enabled,
            float rate,
            Color colorA,
            Color colorB,
            float sizeMin,
            float sizeMax,
            float fallSpeed,
            float windDrift)
        {
            if (_seasonalParticles == null) return;

            ParticleSystem.EmissionModule em = _seasonalParticles.emission;
            em.rateOverTime = enabled ? rate : 0f;

            if (!enabled)
            {
                _seasonalParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                return;
            }

            ParticleSystem.MainModule main = _seasonalParticles.main;
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin, sizeMax);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);

            ParticleSystem.VelocityOverLifetimeModule vel = _seasonalParticles.velocityOverLifetime;
            vel.x = new ParticleSystem.MinMaxCurve(windDrift * 0.5f, windDrift);
            vel.y = new ParticleSystem.MinMaxCurve(-fallSpeed * 1.15f, -fallSpeed * 0.85f);
            vel.z = new ParticleSystem.MinMaxCurve(-windDrift * 0.4f, windDrift * 0.4f);

            if (!_seasonalParticles.isPlaying)
            {
                _seasonalParticles.Play();
            }
        }
    }
}
