using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Phase 6 Cozy Audio & Visual Feedback polish:
    /// - Lightweight synthesized SFX (Level-Up chime fanfare, Coin sparkle, Harvest pluck, Water shimmer, Build knock)
    ///   requiring zero external audio files.
    /// - Clean 3D burst particles at world positions (harvest leaves/gold, water droplets, build dust, level-up stars).
    /// </summary>
    public class FarmAudioAndVfxFeedback : MonoBehaviour
    {
        public static FarmAudioAndVfxFeedback Instance { get; private set; }

        private AudioSource _sfxSource;
        private AudioClip _levelUpClip;
        private AudioClip _coinClip;
        private AudioClip _harvestClip;
        private AudioClip _waterClip;
        private AudioClip _buildClip;
        private Material _particleMat;

        public static FarmAudioAndVfxFeedback EnsureInstance()
        {
            if (Instance != null) return Instance;

            FarmAudioAndVfxFeedback existing = FindAnyObjectByType<FarmAudioAndVfxFeedback>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FarmAudioAndVfxFeedback]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<FarmAudioAndVfxFeedback>();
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
            _sfxSource = gameObject.AddComponent<AudioSource>();
            _sfxSource.playOnAwake = false;
            _sfxSource.spatialBlend = 0f;
            _sfxSource.volume = 0.55f;

            BuildProceduralClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static void PlayLevelUpCelebration()
        {
            if (!Application.isPlaying) return;
            FarmAudioAndVfxFeedback fx = EnsureInstance();
            fx.PlayClip(fx._levelUpClip, 0.70f);

            PlayerController player = FindAnyObjectByType<PlayerController>();
            if (player != null)
            {
                fx.SpawnParticleBurst(player.transform.position + Vector3.up * 1.1f, new Color(1f, 0.84f, 0.25f, 1f), 26, 3.2f, 0.95f);
            }
        }

        public static void PlayCoinReward()
        {
            if (!Application.isPlaying) return;
            FarmAudioAndVfxFeedback fx = EnsureInstance();
            fx.PlayClip(fx._coinClip, 0.50f);
        }

        public static void PlayHarvestFeedback(Vector3 worldPos)
        {
            if (!Application.isPlaying) return;
            FarmAudioAndVfxFeedback fx = EnsureInstance();
            fx.PlayClip(fx._harvestClip, 0.52f);
            fx.SpawnParticleBurst(worldPos + Vector3.up * 0.45f, new Color(0.95f, 0.82f, 0.28f, 1f), 14, 2.1f, 0.65f);
        }

        public static void PlayWaterFeedback(Vector3 worldPos)
        {
            if (!Application.isPlaying) return;
            FarmAudioAndVfxFeedback fx = EnsureInstance();
            fx.PlayClip(fx._waterClip, 0.45f);
            fx.SpawnParticleBurst(worldPos + Vector3.up * 0.35f, new Color(0.32f, 0.72f, 0.98f, 0.95f), 12, 1.6f, 0.55f);
        }

        public static void PlayBuildFeedback(Vector3 worldPos)
        {
            if (!Application.isPlaying) return;
            FarmAudioAndVfxFeedback fx = EnsureInstance();
            fx.PlayClip(fx._buildClip, 0.48f);
            fx.SpawnParticleBurst(worldPos + Vector3.up * 0.30f, new Color(0.86f, 0.76f, 0.56f, 0.9f), 12, 1.8f, 0.50f);
        }

        private void PlayClip(AudioClip clip, float volume)
        {
            if (_sfxSource != null && clip != null)
            {
                float scaled = volume * SettingsUI.SfxVolume;
                if (scaled > 0.001f)
                {
                    _sfxSource.PlayOneShot(clip, scaled);
                }
            }
        }

        private void SpawnParticleBurst(Vector3 pos, Color color, int count, float speed, float lifetime)
        {
            GameObject go = new GameObject("CozyVfxBurst");
            go.transform.position = pos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.duration = Mathf.Max(0.35f, lifetime);
            main.loop = false;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
            main.startColor = color;
            main.gravityModifier = 0.75f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.35f;

            ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                if (_particleMat == null)
                {
                    Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                               ?? Shader.Find("Particles/Standard Unlit")
                               ?? Shader.Find("Sprites/Default");
                    _particleMat = new Material(s);
                }
                rend.sharedMaterial = _particleMat;
            }

            ps.Play();
            Destroy(go, lifetime + 0.5f);
        }

        private void BuildProceduralClips()
        {
            // Rising cozy major-chord chime arpeggio: C5 -> E5 -> G5 -> C6
            _levelUpClip = CreateSequenceClip("Sfx_LevelUp", new[] { 523.25f, 659.25f, 783.99f, 1046.50f }, 0.11f, 0.34f);
            // Double sparkle coin chime: B5 -> E6
            _coinClip = CreateSequenceClip("Sfx_Coin", new[] { 987.77f, 1318.51f }, 0.065f, 0.18f);
            // Bright cheerful harvest pluck: G5 -> B5
            _harvestClip = CreateSequenceClip("Sfx_Harvest", new[] { 783.99f, 987.77f }, 0.045f, 0.12f);
            // Soft water shimmer: D5 -> G5 -> A5
            _waterClip = CreateSequenceClip("Sfx_Water", new[] { 587.33f, 783.99f, 880.00f }, 0.038f, 0.10f);
            // Warm wooden knock: A3 -> D4
            _buildClip = CreateSequenceClip("Sfx_Build", new[] { 220.00f, 293.66f }, 0.040f, 0.09f);
        }

        private static AudioClip CreateSequenceClip(string clipName, float[] freqs, float noteStepSeconds, float noteDecaySeconds)
        {
            const int sampleRate = 22050;
            float totalDuration = (freqs.Length - 1) * noteStepSeconds + noteDecaySeconds + 0.05f;
            int totalSamples = Mathf.Max(256, Mathf.CeilToInt(totalDuration * sampleRate));
            float[] data = new float[totalSamples];

            for (int n = 0; n < freqs.Length; n++)
            {
                int startSample = Mathf.FloorToInt(n * noteStepSeconds * sampleRate);
                int lenSamples = Mathf.CeilToInt(noteDecaySeconds * sampleRate);
                float freq = freqs[n];

                for (int i = 0; i < lenSamples && (startSample + i) < totalSamples; i++)
                {
                    float t = i / (float)sampleRate;
                    float env = Mathf.Exp(-t * (6.5f / Mathf.Max(0.08f, noteDecaySeconds)));
                    float attack = Mathf.Clamp01(t / 0.006f);
                    float wave = (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.72f
                                + Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.22f) * env * attack;
                    data[startSample + i] = Mathf.Clamp(data[startSample + i] + wave * 0.45f, -0.95f, 0.95f);
                }
            }

            AudioClip clip = AudioClip.Create(clipName, totalSamples, 1, sampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
