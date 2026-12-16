using System.Collections.Generic;
using FarmASU.Production;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Phase 3 Live Chimney Smoke ("Canlı Baca Dumanı"):
    /// - Automatically attaches a curling warm smoke ParticleSystem to every ProductionMachine
    ///   (Fırın, Şeker Değirmeni, Mandıra, Yem Değirmeni) at its chimney or roof top.
    /// - Emits soft drifting smoke puffs ONLY while machine.IsWorking is true, and smoothly stops when idle!
    /// </summary>
    public class ProductionChimneySmokeController : MonoBehaviour
    {
        public static ProductionChimneySmokeController Instance { get; private set; }

        private struct ChimneyBinding
        {
            public ProductionMachine Machine;
            public ParticleSystem Smoke;
            public bool LastWorking;
            public bool LastBroken;
        }

        private readonly Dictionary<ProductionMachine, ChimneyBinding> _bindings = new Dictionary<ProductionMachine, ChimneyBinding>();
        private readonly List<ProductionMachine> _keyBuffer = new List<ProductionMachine>(16);
        private readonly List<ProductionMachine> _deadKeys = new List<ProductionMachine>();
        private Material _sharedSmokeMat;
        private float _nextScanTime;

        public static ProductionChimneySmokeController EnsureInstance()
        {
            if (Instance != null) return Instance;

            ProductionChimneySmokeController existing = FindAnyObjectByType<ProductionChimneySmokeController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ProductionChimneySmokeController]");
            Instance = go.AddComponent<ProductionChimneySmokeController>();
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

            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (sh != null)
            {
                _sharedSmokeMat = new Material(sh);
                _sharedSmokeMat.color = new Color(0.92f, 0.90f, 0.86f, 0.52f);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= _nextScanTime)
            {
                _nextScanTime = Time.unscaledTime + 1.4f;
                ScanProductionMachines();
            }

            _deadKeys.Clear();
            _keyBuffer.Clear();
            foreach (ProductionMachine k in _bindings.Keys) _keyBuffer.Add(k);
            for (int i = 0; i < _keyBuffer.Count; i++)
            {
                ProductionMachine key = _keyBuffer[i];
                ChimneyBinding b = _bindings[key];
                if (b.Machine == null || b.Smoke == null)
                {
                    _deadKeys.Add(key);
                    continue;
                }

                bool working = b.Machine.IsWorking;
                bool broken = b.Machine.IsBroken;
                if (working != b.LastWorking || broken != b.LastBroken)
                {
                    b.LastWorking = working;
                    b.LastBroken = broken;
                    _bindings[key] = b;

                    ApplySmokeVisualState(b.Smoke, working, broken);
                }
            }

            for (int i = 0; i < _deadKeys.Count; i++)
            {
                _bindings.Remove(_deadKeys[i]);
            }
        }

        private void ScanProductionMachines()
        {
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                ProductionMachine m = machines[i];
                if (m == null || _bindings.ContainsKey(m)) continue;

                Vector3 chimneyWorldPos = ResolveChimneyWorldPosition(m.transform);
                ParticleSystem smoke = CreateChimneySmoke(m.transform, chimneyWorldPos);
                bool working = m.IsWorking;
                bool broken = m.IsBroken;
                ApplySmokeVisualState(smoke, working, broken);

                _bindings[m] = new ChimneyBinding
                {
                    Machine = m,
                    Smoke = smoke,
                    LastWorking = working,
                    LastBroken = broken
                };
            }
        }

        private static Vector3 ResolveChimneyWorldPosition(Transform root)
        {
            // Look for an actual chimney mesh child first
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds totalBounds = new Bounds(root.position + Vector3.up * 2f, Vector3.one);
            bool hasBounds = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;

                string n = r.gameObject.name.ToLowerInvariant();
                if (n.Contains("chimney") || n.Contains("baca") || n.Contains("flue") || n.Contains("stack"))
                {
                    return new Vector3(r.bounds.center.x, r.bounds.max.y + 0.08f, r.bounds.center.z);
                }

                if (!hasBounds) { totalBounds = r.bounds; hasBounds = true; }
                else totalBounds.Encapsulate(r.bounds);
            }

            // Clean fallback: slightly off-center roof crest
            return new Vector3(totalBounds.center.x, totalBounds.max.y + 0.08f, totalBounds.center.z);
        }

        private ParticleSystem CreateChimneySmoke(Transform parent, Vector3 worldPos)
        {
            GameObject go = new GameObject("LiveChimneySmoke");
            go.transform.SetParent(parent, true);
            go.transform.position = worldPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.95f, 0.92f, 0.88f, 0.44f),
                new Color(0.84f, 0.82f, 0.78f, 0.30f));
            main.gravityModifier = -0.14f;
            main.maxParticles = 20;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 3.2f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.16f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            ParticleSystem.SizeOverLifetimeModule sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.55f, 1.45f),
                new Keyframe(1f, 2.15f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.9f, 0.9f, 0.9f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.65f, 0.18f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(0.10f, 0.30f);

            ParticleSystemRenderer psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null && _sharedSmokeMat != null)
            {
                psr.sharedMaterial = _sharedSmokeMat;
            }

            return ps;
        }

        private static void ApplySmokeVisualState(ParticleSystem smoke, bool working, bool broken)
        {
            if (smoke == null) return;
            bool shouldEmit = working || broken;

            ParticleSystem.MainModule main = smoke.main;
            ParticleSystem.EmissionModule em = smoke.emission;
            em.enabled = shouldEmit;

            if (broken)
            {
                // Thick dark soot smoke visually signals a broken machine from across the valley (no toast spam!)
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.14f, 0.13f, 0.13f, 0.78f),
                    new Color(0.28f, 0.24f, 0.22f, 0.56f));
                main.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.54f);
                em.rateOverTime = 6.5f;
            }
            else
            {
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.95f, 0.92f, 0.88f, 0.44f),
                    new Color(0.84f, 0.82f, 0.78f, 0.30f));
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
                em.rateOverTime = 3.2f;
            }

            if (shouldEmit && !smoke.isPlaying) smoke.Play();
            else if (!shouldEmit && smoke.isPlaying) smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
