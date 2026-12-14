using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Phase 3 Surface-Aware Footsteps & Rain Ambience ("Dinamik Adım Sesleri & Yağmur Ambiyansı"):
    /// - Synthesizes natural, lightweight footstep audio tailored to the ground surface underfoot:
    ///   * Meadow Grass: soft lush grass swish + step
    ///   * Tilled Farm Soil: earthy crunch
    ///   * Building Wood Floor / Porch: warm resonant wood thump
    /// - Smoothly fades in cozy rain patter ambience + occasional distant soft thunder during Rainy weather.
    /// Zero external audio assets required.
    /// </summary>
    public class FarmFootstepAndWeatherAudio : MonoBehaviour
    {
        public static FarmFootstepAndWeatherAudio Instance { get; private set; }

        private AudioSource _footstepSource;
        private AudioSource _rainSource;
        private AudioSource _thunderSource;

        private static AudioClip s_grassStepClip;
        private static AudioClip s_soilStepClip;
        private static AudioClip s_woodStepClip;
        private static AudioClip s_rainLoopClip;
        private static AudioClip s_thunderClip;

        private PlayerController _player;
        private CharacterController _playerCC;
        private Vector3 _lastPlayerPos;
        private bool _hasLastPos;
        private float _strideAccum;
        private float _nextThunderTime;

        public static FarmFootstepAndWeatherAudio EnsureInstance()
        {
            if (Instance != null) return Instance;

            FarmFootstepAndWeatherAudio existing = FindAnyObjectByType<FarmFootstepAndWeatherAudio>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FarmFootstepAndWeatherAudio]");
            Instance = go.AddComponent<FarmFootstepAndWeatherAudio>();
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

            _footstepSource = gameObject.AddComponent<AudioSource>();
            _footstepSource.playOnAwake = false;
            _footstepSource.spatialBlend = 0f;
            _footstepSource.volume = 0.24f;

            _rainSource = gameObject.AddComponent<AudioSource>();
            _rainSource.playOnAwake = false;
            _rainSource.loop = true;
            _rainSource.spatialBlend = 0f;
            _rainSource.volume = 0f;

            _thunderSource = gameObject.AddComponent<AudioSource>();
            _thunderSource.playOnAwake = false;
            _thunderSource.spatialBlend = 0f;
            _thunderSource.volume = 0.30f;

            EnsureClipsBuilt();
            _nextThunderTime = Time.time + Random.Range(18f, 34f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            UpdateFootsteps();
            UpdateRainAmbience();
        }

        private void UpdateFootsteps()
        {
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerController>();
                if (_player != null)
                {
                    _playerCC = _player.GetComponent<CharacterController>();
                    _lastPlayerPos = _player.transform.position;
                    _hasLastPos = true;
                }
                return;
            }

            if (_player.IsInVehicle || _player.IsInputLocked)
            {
                _lastPlayerPos = _player.transform.position;
                _strideAccum = 0f;
                return;
            }

            Vector3 curPos = _player.transform.position;
            if (!_hasLastPos)
            {
                _lastPlayerPos = curPos;
                _hasLastPos = true;
                return;
            }

            Vector3 delta = curPos - _lastPlayerPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            _lastPlayerPos = curPos;

            bool grounded = _playerCC == null || _playerCC.isGrounded;
            if (!grounded || dist < 0.002f || dist > 2.5f)
            {
                if (!grounded) _strideAccum = 0f;
                return;
            }

            _strideAccum += dist;
            const float strideMeters = 1.62f;
            if (_strideAccum >= strideMeters)
            {
                _strideAccum -= strideMeters;
                PlaySurfaceStep(curPos);
            }
        }

        private void PlaySurfaceStep(Vector3 footWorldPos)
        {
            if (_footstepSource == null) return;

            AudioClip clip = s_grassStepClip;
            float vol = 0.22f;

            Ray down = new Ray(footWorldPos + Vector3.up * 0.45f, Vector3.down);
            if (Physics.Raycast(down, out RaycastHit hit, 1.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !(hit.collider is TerrainCollider))
                {
                    if (hit.collider.GetComponentInParent<FarmSoilPlot>() != null)
                    {
                        clip = s_soilStepClip;
                        vol = 0.26f;
                    }
                    else
                    {
                        clip = s_woodStepClip;
                        vol = 0.28f;
                    }
                }
            }

            if (clip == null) return;
            float sfxScale = Mathf.Clamp01(SettingsUI.SfxVolume) * 2.0f; // 0.5 default -> 1.0x
            _footstepSource.pitch = Random.Range(0.88f, 1.14f);
            _footstepSource.PlayOneShot(clip, vol * sfxScale);
        }

        private void UpdateRainAmbience()
        {
            WeatherManager wm = WeatherManager.Instance;
            bool isRaining = wm != null && wm.CurrentWeather == WeatherKind.Rainy;

            if (isRaining && !_rainSource.isPlaying && s_rainLoopClip != null)
            {
                _rainSource.clip = s_rainLoopClip;
                _rainSource.Play();
            }

            float ambientScale = Mathf.Clamp01(SettingsUI.AmbientVolume) * 2.2f;
            float targetVol = isRaining ? (0.22f * ambientScale) : 0f;
            _rainSource.volume = Mathf.MoveTowards(_rainSource.volume, targetVol, Time.unscaledDeltaTime * 0.14f);

            if (!isRaining && _rainSource.isPlaying && _rainSource.volume <= 0.005f)
            {
                _rainSource.Stop();
            }

            if (isRaining && Time.time >= _nextThunderTime)
            {
                _nextThunderTime = Time.time + Random.Range(24f, 44f);
                if (s_thunderClip != null && _thunderSource != null)
                {
                    _thunderSource.pitch = Random.Range(0.82f, 1.08f);
                    _thunderSource.PlayOneShot(s_thunderClip, Random.Range(0.22f, 0.36f) * ambientScale);
                }
            }
        }

        // =========================================================================
        // PROCEDURAL SURFACE & WEATHER AUDIO SYNTHESIS
        // =========================================================================

        private static void EnsureClipsBuilt()
        {
            if (s_grassStepClip == null) s_grassStepClip = BuildStepClip("GrassStep", 0.14f, 95f, 0.55f, 11);
            if (s_soilStepClip == null) s_soilStepClip = BuildStepClip("SoilStep", 0.12f, 130f, 0.72f, 23);
            if (s_woodStepClip == null) s_woodStepClip = BuildWoodStepClip();
            if (s_rainLoopClip == null) s_rainLoopClip = BuildRainLoopClip();
            if (s_thunderClip == null) s_thunderClip = BuildThunderClip();
        }

        private static AudioClip BuildStepClip(string name, float dur, float thumpFreq, float noiseMix, int seed)
        {
            const int sr = 22050;
            int total = (int)(sr * dur);
            float[] data = new float[total];
            System.Random rng = new System.Random(seed);
            float lp = 0f;

            for (int i = 0; i < total; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Min(1f, t / 0.012f) * Mathf.Exp(-t * 28f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.72f + white * 0.28f;
                float thump = Mathf.Sin(2f * Mathf.PI * thumpFreq * t) * Mathf.Exp(-t * 40f);
                data[i] = Mathf.Clamp((lp * noiseMix + thump * (1f - noiseMix)) * env * 0.85f, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create(name, total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildWoodStepClip()
        {
            const int sr = 22050;
            int total = (int)(sr * 0.13f);
            float[] data = new float[total];
            System.Random rng = new System.Random(37);

            for (int i = 0; i < total; i++)
            {
                float t = i / (float)sr;
                float env = Mathf.Min(1f, t / 0.005f) * Mathf.Exp(-t * 36f);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float knock = Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.55f
                            + Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.28f
                            + white * 0.18f;
                data[i] = Mathf.Clamp(knock * env * 0.85f, -0.9f, 0.9f);
            }

            AudioClip clip = AudioClip.Create("WoodStep", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildRainLoopClip()
        {
            const int sr = 22050;
            const float dur = 4.0f;
            int total = (int)(sr * dur);
            float[] data = new float[total];
            System.Random rng = new System.Random(71);
            float pink = 0f;

            for (int i = 0; i < total; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                pink = pink * 0.84f + white * 0.16f;
                float droplet = rng.NextDouble() > 0.996 ? white * 0.22f : 0f;
                data[i] = Mathf.Clamp((pink * 0.45f + droplet) * 0.7f, -0.8f, 0.8f);
            }

            AudioClip clip = AudioClip.Create("RainAmbienceLoop", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildThunderClip()
        {
            const int sr = 22050;
            const float dur = 3.2f;
            int total = (int)(sr * dur);
            float[] data = new float[total];
            System.Random rng = new System.Random(93);
            float lp = 0f;

            for (int i = 0; i < total; i++)
            {
                float t = i / (float)sr;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp = lp * 0.955f + white * 0.045f;
                float swell = Mathf.Sin(Mathf.Clamp01(t / 0.55f) * Mathf.PI * 0.5f) * Mathf.Exp(-Mathf.Max(0f, t - 0.35f) * 1.15f);
                float rumble = Mathf.Sin(2f * Mathf.PI * 46f * t) * 0.25f + lp * 2.6f;
                data[i] = Mathf.Clamp(rumble * swell * 0.75f, -0.85f, 0.85f);
            }

            AudioClip clip = AudioClip.Create("DistantThunder", total, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
