using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Small flocks wandering organically to randomized 3D waypoints across the valley sky,
    /// with smooth banked turns, subtle altitude swoops, and varied individual wing flaps.
    /// </summary>
    public class ValleyBirdFlock : MonoBehaviour
    {
        public static ValleyBirdFlock Instance { get; private set; }

        private const int FlockCount = 4;
        private const int BirdsPerFlock = 6;

        private Flock[] _flocks;
        private Material _bodyMat;
        private Transform _player;

        private sealed class Flock
        {
            public Transform Root;
            public Transform[] Birds;
            public Transform[] LeftWings;
            public Transform[] RightWings;
            public Vector3[] BaseOffsets;
            public float[] BirdPhase;
            public float[] BirdFlapRate;
            public Vector3 Position;
            public Vector3 Velocity;
            public Vector3 TargetWaypoint;
            public float CruiseSpeed;
            public float TurnRate;
            public float WaypointTimer;
            public float BankAngle;
            public float NoiseSeed;
        }

        public static ValleyBirdFlock EnsureInstance()
        {
            if (Instance != null) return Instance;
            ValleyBirdFlock existing = FindAnyObjectByType<ValleyBirdFlock>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ValleyBirdFlock]");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ValleyBirdFlock>();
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
            BuildMaterialsAndChirps();
            SpawnFlocks();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_flocks == null) return;
            if (_player == null)
            {
                FarmASU.Player.PlayerController player = FindAnyObjectByType<FarmASU.Player.PlayerController>();
                if (player != null) _player = player.transform;
            }

            Vector3 anchor = _player != null ? _player.position : new Vector3(-3f, 0f, 6f);
            int hour = TimeManager.Instance != null ? TimeManager.Instance.Hour : 10;
            bool day = hour >= 6 && hour < 20;
            float dt = Mathf.Clamp(Time.deltaTime, 0f, 0.1f);

            for (int i = 0; i < _flocks.Length; i++)
            {
                TickFlock(_flocks[i], anchor, day, dt);
            }
        }

        private void TickFlock(Flock flock, Vector3 anchor, bool day, float dt)
        {
            flock.WaypointTimer -= dt;
            Vector3 toTarget = flock.TargetWaypoint - flock.Position;
            float distToTarget = toTarget.magnitude;

            if (distToTarget < 7.5f || flock.WaypointTimer <= 0f)
            {
                PickNextRandomWaypoint(flock, anchor, day);
                toTarget = flock.TargetWaypoint - flock.Position;
            }

            // Smooth steering toward the current random 3D waypoint with subtle Perlin wander
            float t = Time.time;
            float wanderYaw = (Mathf.PerlinNoise(flock.NoiseSeed, t * 0.22f) - 0.5f) * 0.55f;
            float wanderPitch = (Mathf.PerlinNoise(flock.NoiseSeed + 19.3f, t * 0.18f) - 0.5f) * 2.2f;

            Vector3 desiredDir = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : flock.Velocity.normalized;
            desiredDir = Quaternion.Euler(0f, wanderYaw * Mathf.Rad2Deg, 0f) * desiredDir;
            desiredDir.y = Mathf.Clamp(desiredDir.y + wanderPitch * 0.08f, -0.35f, 0.35f);
            desiredDir.Normalize();

            float targetSpeed = day ? flock.CruiseSpeed : flock.CruiseSpeed * 0.65f;
            Vector3 curDir = flock.Velocity.sqrMagnitude > 0.001f ? flock.Velocity.normalized : desiredDir;
            Vector3 newDir = Vector3.Slerp(curDir, desiredDir, Mathf.Clamp01(flock.TurnRate * dt)).normalized;

            // Compute gentle bank roll into turns
            Vector3 cross = Vector3.Cross(curDir, newDir);
            float targetBank = Mathf.Clamp(-cross.y * 140f, -26f, 26f);
            flock.BankAngle = Mathf.Lerp(flock.BankAngle, targetBank, dt * 3.5f);

            flock.Velocity = newDir * targetSpeed;
            flock.Position += flock.Velocity * dt;

            // Keep flock within comfortable altitude band
            float minY = day ? 11.5f : 26f;
            float maxY = day ? 30.0f : 44f;
            flock.Position.y = Mathf.Clamp(flock.Position.y, minY, maxY);

            flock.Root.position = flock.Position;
            Quaternion lookRot = Quaternion.LookRotation(newDir, Vector3.up);
            flock.Root.rotation = lookRot * Quaternion.Euler(0f, 0f, flock.BankAngle);

            // Animate individual birds with organic offset drift and independent wing-flap timing
            for (int b = 0; b < flock.Birds.Length; b++)
            {
                float bp = flock.BirdPhase[b];
                float driftX = (Mathf.PerlinNoise(flock.NoiseSeed + b * 3.1f, t * 0.35f) - 0.5f) * 1.15f;
                float driftY = Mathf.Sin(t * 1.9f + bp) * 0.32f;
                float driftZ = (Mathf.PerlinNoise(flock.NoiseSeed + b * 7.7f, t * 0.30f) - 0.5f) * 0.95f;
                flock.Birds[b].localPosition = flock.BaseOffsets[b] + new Vector3(driftX, driftY, driftZ);

                // Alternate brief gliding pauses with active flapping
                float glideWave = Mathf.Sin(t * 0.55f + bp * 0.7f);
                float flapAmp = day ? (glideWave > -0.35f ? 34f : 7f) : 9f;
                float flapFreq = day ? flock.BirdFlapRate[b] : 2.4f;
                float flap = Mathf.Sin(t * flapFreq + bp) * flapAmp;

                flock.LeftWings[b].localRotation = Quaternion.Euler(0f, 0f, 16f + flap);
                flock.RightWings[b].localRotation = Quaternion.Euler(0f, 0f, -16f - flap);
            }

            flock.Root.gameObject.SetActive(true);
        }

        private void PickNextRandomWaypoint(Flock flock, Vector3 anchor, bool day)
        {
            // Pick a fresh random direction and distance across the valley sky (far from current spot)
            Vector3 bestCandidate = anchor + new Vector3(0f, day ? 18f : 34f, 35f);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = Random.Range(22f, 78f);
                float height = day ? Random.Range(12.5f, 28.5f) : Random.Range(28f, 42f);
                Vector3 candidate = new Vector3(
                    anchor.x + Mathf.Cos(angle) * dist,
                    height,
                    anchor.z + Mathf.Sin(angle) * dist);

                bestCandidate = candidate;
                if ((candidate - flock.Position).sqrMagnitude >= 28f * 28f)
                {
                    break;
                }
            }

            flock.TargetWaypoint = bestCandidate;
            flock.CruiseSpeed = Random.Range(6.2f, 10.4f);
            flock.TurnRate = Random.Range(0.75f, 1.35f);
            flock.WaypointTimer = Random.Range(9f, 17f);
        }

        private void SpawnFlocks()
        {
            _flocks = new Flock[FlockCount];
            Vector3 startAnchor = new Vector3(-3f, 0f, 6f);

            for (int i = 0; i < FlockCount; i++)
            {
                float initAngle = Random.Range(0f, Mathf.PI * 2f);
                float initDist = Random.Range(18f, 56f);
                Vector3 initPos = new Vector3(
                    startAnchor.x + Mathf.Cos(initAngle) * initDist,
                    Random.Range(14f, 26f),
                    startAnchor.z + Mathf.Sin(initAngle) * initDist);

                Flock flock = new Flock
                {
                    Position = initPos,
                    Velocity = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(6.5f, 9.5f),
                    CruiseSpeed = Random.Range(6.5f, 10.0f),
                    TurnRate = Random.Range(0.8f, 1.3f),
                    NoiseSeed = Random.Range(1f, 500f),
                    Birds = new Transform[BirdsPerFlock],
                    LeftWings = new Transform[BirdsPerFlock],
                    RightWings = new Transform[BirdsPerFlock],
                    BaseOffsets = new Vector3[BirdsPerFlock],
                    BirdPhase = new float[BirdsPerFlock],
                    BirdFlapRate = new float[BirdsPerFlock]
                };

                GameObject root = new GameObject("BirdFlock_" + i);
                root.transform.SetParent(transform, false);
                root.transform.position = initPos;
                flock.Root = root.transform;

                for (int b = 0; b < BirdsPerFlock; b++)
                {
                    BuildBird(flock, b);
                    int side = b == 0 ? 0 : ((b % 2 == 0) ? 1 : -1);
                    int rank = (b + 1) / 2;
                    flock.BaseOffsets[b] = new Vector3(
                        side * rank * Random.Range(0.75f, 1.15f),
                        Random.Range(-0.45f, 0.45f),
                        -rank * Random.Range(0.80f, 1.20f));
                    flock.BirdPhase[b] = Random.Range(0f, Mathf.PI * 2f);
                    flock.BirdFlapRate[b] = Random.Range(9.5f, 13.5f);
                }

                PickNextRandomWaypoint(flock, startAnchor, day: true);
                _flocks[i] = flock;
            }
        }

        private void BuildBird(Flock flock, int index)
        {
            GameObject bird = new GameObject("Bird");
            bird.transform.SetParent(flock.Root, false);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(bird.transform, false);
            body.transform.localScale = new Vector3(0.09f, 0.16f, 0.09f);
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.GetComponent<MeshRenderer>().sharedMaterial = _bodyMat;

            flock.LeftWings[index] = MakeWing(bird.transform, "WingL", -1f);
            flock.RightWings[index] = MakeWing(bird.transform, "WingR", 1f);
            flock.Birds[index] = bird.transform;
        }

        private Transform MakeWing(Transform parent, string name, float side)
        {
            GameObject wing = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wing.name = name;
            Destroy(wing.GetComponent<Collider>());
            wing.transform.SetParent(parent, false);
            wing.transform.localScale = new Vector3(0.38f, 0.025f, 0.14f);
            wing.transform.localPosition = new Vector3(side * 0.22f, 0.02f, 0.02f);
            wing.GetComponent<MeshRenderer>().sharedMaterial = _bodyMat;
            return wing.transform;
        }

        private void BuildMaterialsAndChirps()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                            ?? Shader.Find("Standard")
                            ?? Shader.Find("Sprites/Default");
            _bodyMat = new Material(shader);
            if (_bodyMat.HasProperty("_BaseColor")) _bodyMat.SetColor("_BaseColor", new Color(0.16f, 0.12f, 0.10f, 1f));
            if (_bodyMat.HasProperty("_Color")) _bodyMat.color = new Color(0.16f, 0.12f, 0.10f, 1f);
        }
    }
}
