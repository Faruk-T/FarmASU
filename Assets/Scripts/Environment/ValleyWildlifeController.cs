using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Living Valley Wildlife ("Yaşayan Yaban Hayatı"):
    /// - 9 Meadow Rabbits hopping, nibbling grass, and playfully scampering when approached.
    /// - 5 Woodland Deer (stags with antlers & does) grazing and trotting gracefully in outer woods.
    /// - 3 Daytime V-formation Bird Flocks soaring & flapping high over the valley.
    /// Zero per-frame heap allocations; grounds cleanly on Terrain via SoilPlotPlacer.
    /// </summary>
    public class ValleyWildlifeController : MonoBehaviour
    {
        public static ValleyWildlifeController Instance { get; private set; }

        private sealed class RabbitAgent
        {
            public Transform Root;
            public Transform BodyPivot;
            public Transform HeadPivot;
            public Vector3 HomeCenter;
            public Vector3 TargetPos;
            public float StateTimer;
            public float HopPhase;
            public bool IsMoving;
            public bool IsFleeing;
        }

        private sealed class DeerAgent
        {
            public Transform Root;
            public Transform NeckPivot;
            public Transform[] Legs; // FL, FR, BL, BR
            public Vector3 HomeCenter;
            public Vector3 TargetPos;
            public float StateTimer;
            public float WalkPhase;
            public bool IsMoving;
            public bool IsFleeing;
        }

        private sealed class BirdFlock
        {
            public Transform Root;
            public Transform[] LeftWings;
            public Transform[] RightWings;
            public float[] PhaseOffsets;
            public Vector3 OrbitCenter;
            public float OrbitRadius;
            public float Altitude;
            public float AngularSpeed;
            public float Angle;
        }

        private readonly List<RabbitAgent> _rabbits = new List<RabbitAgent>(10);
        private readonly List<DeerAgent> _deer = new List<DeerAgent>(6);
        private readonly List<BirdFlock> _flocks = new List<BirdFlock>(3);

        private Transform _playerTransform;
        private float _nextPlayerLookupTime;
        private Shader _litShader;

        public static ValleyWildlifeController EnsureInstance()
        {
            if (Instance != null) return Instance;

            ValleyWildlifeController existing = FindAnyObjectByType<ValleyWildlifeController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ValleyWildlifeController]");
            Instance = go.AddComponent<ValleyWildlifeController>();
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
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            SpawnAllWildlife();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void SpawnAllWildlife()
        {
            // 9 Meadow Rabbits in scenic Ring 1-2 open meadows (outside starter buildings)
            Vector2[] rabbitHomes =
            {
                new Vector2(20f, 14f),
                new Vector2(24f, -6f),
                new Vector2(-24f, 16f),
                new Vector2(-26f, -12f),
                new Vector2(4f, 28f),
                new Vector2(-12f, -20f),
                new Vector2(34f, 22f),
                new Vector2(-36f, 4f),
                new Vector2(14f, -28f)
            };

            Color[] rabbitCoats =
            {
                new Color(0.66f, 0.52f, 0.38f, 1f),
                new Color(0.82f, 0.76f, 0.68f, 1f),
                new Color(0.54f, 0.48f, 0.42f, 1f)
            };

            Material whiteMat = MakeMat(new Color(0.96f, 0.95f, 0.92f, 1f), 0.15f);
            Material darkEyeMat = MakeMat(new Color(0.10f, 0.08f, 0.07f, 1f), 0.65f);
            Material pinkEarMat = MakeMat(new Color(0.88f, 0.66f, 0.64f, 1f), 0.2f);

            for (int i = 0; i < rabbitHomes.Length; i++)
            {
                Material coat = MakeMat(rabbitCoats[i % rabbitCoats.Length], 0.12f);
                SpawnRabbit(rabbitHomes[i], coat, whiteMat, pinkEarMat, darkEyeMat, i);
            }

            // 5 Woodland Deer in Ring 2-4 forest edges
            Vector2[] deerHomes =
            {
                new Vector2(-42f, 34f),
                new Vector2(44f, 36f),
                new Vector2(-48f, -24f),
                new Vector2(48f, -22f),
                new Vector2(6f, 52f)
            };

            Material deerCoatA = MakeMat(new Color(0.58f, 0.37f, 0.20f, 1f), 0.18f);
            Material deerCoatB = MakeMat(new Color(0.66f, 0.46f, 0.27f, 1f), 0.18f);
            Material deerBelly = MakeMat(new Color(0.88f, 0.82f, 0.72f, 1f), 0.14f);
            Material antlerMat = MakeMat(new Color(0.74f, 0.67f, 0.56f, 1f), 0.25f);

            for (int i = 0; i < deerHomes.Length; i++)
            {
                bool hasAntlers = (i % 2 == 0);
                SpawnDeer(deerHomes[i], i % 2 == 0 ? deerCoatA : deerCoatB, deerBelly, antlerMat, darkEyeMat, hasAntlers, i);
            }

            // 3 Daytime V-formation Bird Flocks soaring overhead
            Material birdMat = MakeMat(new Color(0.24f, 0.22f, 0.20f, 1f), 0.25f);
            Material birdWingMat = MakeMat(new Color(0.36f, 0.33f, 0.29f, 1f), 0.20f);
            SpawnBirdFlock(new Vector3(-6f, 0f, 8f), radius: 38f, altitude: 28f, angularSpeed: 0.18f, birdCount: 5, birdMat, birdWingMat, 0);
            SpawnBirdFlock(new Vector3(18f, 0f, -14f), radius: 48f, altitude: 35f, angularSpeed: -0.14f, birdCount: 4, birdMat, birdWingMat, 1);
            SpawnBirdFlock(new Vector3(-24f, 0f, 26f), radius: 56f, altitude: 41f, angularSpeed: 0.11f, birdCount: 5, birdMat, birdWingMat, 2);
        }

        private void SpawnRabbit(Vector2 homeXZ, Material coatMat, Material whiteMat, Material pinkMat, Material eyeMat, int index)
        {
            Vector3 pos = SampleGround(homeXZ.x, homeXZ.y);
            GameObject root = new GameObject($"WildRabbit_{index}");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            GameObject bodyPivot = new GameObject("BodyPivot");
            bodyPivot.transform.SetParent(root.transform, false);

            // Plump rabbit body
            MakePart(bodyPivot.transform, PrimitiveType.Sphere, "Body", new Vector3(0f, 0.18f, 0f), new Vector3(0.26f, 0.22f, 0.36f), coatMat);
            // Fluffy cotton tail
            MakePart(bodyPivot.transform, PrimitiveType.Sphere, "Tail", new Vector3(0f, 0.18f, -0.19f), new Vector3(0.11f, 0.11f, 0.11f), whiteMat);
            // Hind paws
            MakePart(bodyPivot.transform, PrimitiveType.Sphere, "PawL", new Vector3(-0.10f, 0.06f, -0.06f), new Vector3(0.09f, 0.08f, 0.16f), coatMat);
            MakePart(bodyPivot.transform, PrimitiveType.Sphere, "PawR", new Vector3(0.10f, 0.06f, -0.06f), new Vector3(0.09f, 0.08f, 0.16f), coatMat);

            // Head pivot
            GameObject headPivot = new GameObject("HeadPivot");
            headPivot.transform.SetParent(bodyPivot.transform, false);
            headPivot.transform.localPosition = new Vector3(0f, 0.27f, 0.16f);

            MakePart(headPivot.transform, PrimitiveType.Sphere, "Head", Vector3.zero, new Vector3(0.19f, 0.17f, 0.21f), coatMat);
            MakePart(headPivot.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.075f, 0.02f, 0.065f), new Vector3(0.032f, 0.032f, 0.032f), eyeMat);
            MakePart(headPivot.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.075f, 0.02f, 0.065f), new Vector3(0.032f, 0.032f, 0.032f), eyeMat);

            // Long tilted ears
            Transform earL = MakePart(headPivot.transform, PrimitiveType.Capsule, "EarL", new Vector3(-0.055f, 0.15f, -0.02f), new Vector3(0.045f, 0.11f, 0.035f), coatMat);
            earL.localRotation = Quaternion.Euler(-14f, 0f, 12f);
            Transform earR = MakePart(headPivot.transform, PrimitiveType.Capsule, "EarR", new Vector3(0.055f, 0.15f, -0.02f), new Vector3(0.045f, 0.11f, 0.035f), coatMat);
            earR.localRotation = Quaternion.Euler(-14f, 0f, -12f);
            MakePart(headPivot.transform, PrimitiveType.Sphere, "Nose", new Vector3(0f, -0.01f, 0.105f), new Vector3(0.035f, 0.028f, 0.028f), pinkMat);

            _rabbits.Add(new RabbitAgent
            {
                Root = root.transform,
                BodyPivot = bodyPivot.transform,
                HeadPivot = headPivot.transform,
                HomeCenter = pos,
                TargetPos = pos,
                StateTimer = Random.Range(1.2f, 4.0f),
                IsMoving = false,
                IsFleeing = false
            });
        }

        private void SpawnDeer(Vector2 homeXZ, Material coatMat, Material bellyMat, Material antlerMat, Material eyeMat, bool hasAntlers, int index)
        {
            Vector3 pos = SampleGround(homeXZ.x, homeXZ.y);
            GameObject root = new GameObject($"WoodlandDeer_{index}");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;

            // Torso & pale underbelly
            MakePart(root.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.02f, 0f), new Vector3(0.56f, 0.68f, 0.56f), coatMat)
                .localRotation = Quaternion.Euler(90f, 0f, 0f);
            MakePart(root.transform, PrimitiveType.Sphere, "Belly", new Vector3(0f, 0.88f, 0f), new Vector3(0.46f, 0.30f, 0.92f), bellyMat);
            MakePart(root.transform, PrimitiveType.Sphere, "Tail", new Vector3(0f, 1.06f, -0.68f), new Vector3(0.16f, 0.18f, 0.22f), bellyMat);

            // 4 Legs (pivoted at hip/shoulder)
            Transform[] legs = new Transform[4];
            Vector3[] legAnchors =
            {
                new Vector3(-0.18f, 0.88f, 0.40f),
                new Vector3(0.18f, 0.88f, 0.40f),
                new Vector3(-0.18f, 0.88f, -0.40f),
                new Vector3(0.18f, 0.88f, -0.40f)
            };
            for (int l = 0; l < 4; l++)
            {
                GameObject legPivot = new GameObject($"LegPivot_{l}");
                legPivot.transform.SetParent(root.transform, false);
                legPivot.transform.localPosition = legAnchors[l];
                MakePart(legPivot.transform, PrimitiveType.Cylinder, "LegMesh", new Vector3(0f, -0.44f, 0f), new Vector3(0.10f, 0.44f, 0.10f), coatMat);
                legs[l] = legPivot.transform;
            }

            // Graceful neck + head pivot
            GameObject neckPivot = new GameObject("NeckPivot");
            neckPivot.transform.SetParent(root.transform, false);
            neckPivot.transform.localPosition = new Vector3(0f, 1.12f, 0.52f);

            Transform neck = MakePart(neckPivot.transform, PrimitiveType.Cylinder, "Neck", new Vector3(0f, 0.28f, 0.10f), new Vector3(0.20f, 0.34f, 0.22f), coatMat);
            neck.localRotation = Quaternion.Euler(22f, 0f, 0f);

            MakePart(neckPivot.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 0.58f, 0.26f), new Vector3(0.26f, 0.24f, 0.36f), coatMat);
            MakePart(neckPivot.transform, PrimitiveType.Sphere, "Snout", new Vector3(0f, 0.53f, 0.44f), new Vector3(0.14f, 0.12f, 0.18f), bellyMat);
            MakePart(neckPivot.transform, PrimitiveType.Sphere, "EyeL", new Vector3(-0.11f, 0.61f, 0.31f), new Vector3(0.045f, 0.045f, 0.045f), eyeMat);
            MakePart(neckPivot.transform, PrimitiveType.Sphere, "EyeR", new Vector3(0.11f, 0.61f, 0.31f), new Vector3(0.045f, 0.045f, 0.045f), eyeMat);

            Transform earL = MakePart(neckPivot.transform, PrimitiveType.Capsule, "EarL", new Vector3(-0.15f, 0.72f, 0.18f), new Vector3(0.06f, 0.11f, 0.04f), coatMat);
            earL.localRotation = Quaternion.Euler(0f, 0f, 38f);
            Transform earR = MakePart(neckPivot.transform, PrimitiveType.Capsule, "EarR", new Vector3(0.15f, 0.72f, 0.18f), new Vector3(0.06f, 0.11f, 0.04f), coatMat);
            earR.localRotation = Quaternion.Euler(0f, 0f, -38f);

            if (hasAntlers)
            {
                Transform aL = MakePart(neckPivot.transform, PrimitiveType.Cylinder, "AntlerL", new Vector3(-0.12f, 0.86f, 0.20f), new Vector3(0.032f, 0.24f, 0.032f), antlerMat);
                aL.localRotation = Quaternion.Euler(-12f, 0f, 24f);
                Transform aL2 = MakePart(neckPivot.transform, PrimitiveType.Cylinder, "AntlerL2", new Vector3(-0.22f, 0.96f, 0.24f), new Vector3(0.024f, 0.13f, 0.024f), antlerMat);
                aL2.localRotation = Quaternion.Euler(18f, 0f, 44f);

                Transform aR = MakePart(neckPivot.transform, PrimitiveType.Cylinder, "AntlerR", new Vector3(0.12f, 0.86f, 0.20f), new Vector3(0.032f, 0.24f, 0.032f), antlerMat);
                aR.localRotation = Quaternion.Euler(-12f, 0f, -24f);
                Transform aR2 = MakePart(neckPivot.transform, PrimitiveType.Cylinder, "AntlerR2", new Vector3(0.22f, 0.96f, 0.24f), new Vector3(0.024f, 0.13f, 0.024f), antlerMat);
                aR2.localRotation = Quaternion.Euler(18f, 0f, -44f);
            }

            _deer.Add(new DeerAgent
            {
                Root = root.transform,
                NeckPivot = neckPivot.transform,
                Legs = legs,
                HomeCenter = pos,
                TargetPos = pos,
                StateTimer = Random.Range(2.5f, 6.0f),
                IsMoving = false,
                IsFleeing = false
            });
        }

        private void SpawnBirdFlock(Vector3 center, float radius, float altitude, float angularSpeed, int birdCount, Material bodyMat, Material wingMat, int flockIdx)
        {
            GameObject flockRoot = new GameObject($"SkyBirdFlock_{flockIdx}");
            flockRoot.transform.SetParent(transform, false);

            Transform[] leftWings = new Transform[birdCount];
            Transform[] rightWings = new Transform[birdCount];
            float[] phases = new float[birdCount];

            for (int i = 0; i < birdCount; i++)
            {
                int side = (i % 2 == 0) ? 1 : -1;
                int rank = (i + 1) / 2;
                Vector3 localOffset = i == 0
                    ? Vector3.zero
                    : new Vector3(side * rank * 1.45f, Random.Range(-0.25f, 0.25f), -rank * 1.35f);

                GameObject bird = new GameObject($"Bird_{i}");
                bird.transform.SetParent(flockRoot.transform, false);
                bird.transform.localPosition = localOffset;

                MakePart(bird.transform, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.24f, 0.18f, 0.52f), bodyMat);

                GameObject lwPivot = new GameObject("WingL");
                lwPivot.transform.SetParent(bird.transform, false);
                lwPivot.transform.localPosition = new Vector3(-0.10f, 0.02f, 0f);
                MakePart(lwPivot.transform, PrimitiveType.Cube, "FeatherL", new Vector3(-0.34f, 0f, -0.04f), new Vector3(0.68f, 0.03f, 0.24f), wingMat);

                GameObject rwPivot = new GameObject("WingR");
                rwPivot.transform.SetParent(bird.transform, false);
                rwPivot.transform.localPosition = new Vector3(0.10f, 0.02f, 0f);
                MakePart(rwPivot.transform, PrimitiveType.Cube, "FeatherR", new Vector3(0.34f, 0f, -0.04f), new Vector3(0.68f, 0.03f, 0.24f), wingMat);

                leftWings[i] = lwPivot.transform;
                rightWings[i] = rwPivot.transform;
                phases[i] = i * 0.85f;
            }

            _flocks.Add(new BirdFlock
            {
                Root = flockRoot.transform,
                LeftWings = leftWings,
                RightWings = rightWings,
                PhaseOffsets = phases,
                OrbitCenter = center,
                OrbitRadius = radius,
                Altitude = altitude,
                AngularSpeed = angularSpeed,
                Angle = flockIdx * 2.1f
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            Vector3 threatPos = GetPlayerOrTruckPosition(out bool hasThreat);

            UpdateRabbits(dt, threatPos, hasThreat);
            UpdateDeer(dt, threatPos, hasThreat);
            UpdateBirdFlocks(dt);
        }

        private Vector3 GetPlayerOrTruckPosition(out bool valid)
        {
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
            {
                valid = true;
                return FarmTruckVehicleController.ActiveTruck.transform.position;
            }

            if (_playerTransform == null && Time.unscaledTime >= _nextPlayerLookupTime)
            {
                _nextPlayerLookupTime = Time.unscaledTime + 1.0f;
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) _playerTransform = pc.transform;
            }

            if (_playerTransform != null)
            {
                valid = true;
                return _playerTransform.position;
            }

            valid = false;
            return Vector3.zero;
        }

        private void UpdateRabbits(float dt, Vector3 threatPos, bool hasThreat)
        {
            for (int i = 0; i < _rabbits.Count; i++)
            {
                RabbitAgent r = _rabbits[i];
                if (r.Root == null) continue;

                Vector3 pos = r.Root.position;
                if (hasThreat)
                {
                    Vector3 away = pos - threatPos;
                    away.y = 0f;
                    float distSq = away.sqrMagnitude;
                    if (distSq < 6.5f * 6.5f && !r.IsFleeing)
                    {
                        Vector3 dir = distSq > 0.01f ? away.normalized : Vector3.forward;
                        r.TargetPos = SampleGround(pos.x + dir.x * 10.5f, pos.z + dir.z * 10.5f);
                        r.IsFleeing = true;
                        r.IsMoving = true;
                        r.StateTimer = 3.2f;
                    }
                }

                if (r.IsMoving)
                {
                    Vector3 toTarget = r.TargetPos - pos;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    float speed = r.IsFleeing ? 4.6f : 1.75f;

                    if (dist < 0.35f || r.StateTimer <= 0f)
                    {
                        r.IsMoving = false;
                        r.IsFleeing = false;
                        r.StateTimer = Random.Range(2.2f, 5.5f);
                        r.BodyPivot.localPosition = Vector3.zero;
                    }
                    else
                    {
                        Vector3 step = toTarget.normalized * Mathf.Min(dist, speed * dt);
                        Vector3 next = SampleGround(pos.x + step.x, pos.z + step.z);
                        r.Root.position = next;

                        Quaternion look = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                        r.Root.rotation = Quaternion.Slerp(r.Root.rotation, look, dt * 8f);

                        r.HopPhase += dt * (r.IsFleeing ? 15f : 9f);
                        float hopY = Mathf.Abs(Mathf.Sin(r.HopPhase)) * (r.IsFleeing ? 0.36f : 0.22f);
                        r.BodyPivot.localPosition = new Vector3(0f, hopY, 0f);
                        r.HeadPivot.localRotation = Quaternion.identity;
                        r.StateTimer -= dt;
                    }
                }
                else
                {
                    // Gentle grass-nibbling head bob
                    float nibble = Mathf.Sin(Time.time * 5.2f + i) * 14f + 18f;
                    r.HeadPivot.localRotation = Quaternion.Euler(nibble, 0f, 0f);
                    r.StateTimer -= dt;
                    if (r.StateTimer <= 0f)
                    {
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        float rad = Random.Range(2.5f, 8.5f);
                        r.TargetPos = SampleGround(r.HomeCenter.x + Mathf.Cos(ang) * rad, r.HomeCenter.z + Mathf.Sin(ang) * rad);
                        r.IsMoving = true;
                        r.StateTimer = 6.0f;
                    }
                }
            }
        }

        private void UpdateDeer(float dt, Vector3 threatPos, bool hasThreat)
        {
            for (int i = 0; i < _deer.Count; i++)
            {
                DeerAgent d = _deer[i];
                if (d.Root == null) continue;

                Vector3 pos = d.Root.position;
                if (hasThreat)
                {
                    Vector3 away = pos - threatPos;
                    away.y = 0f;
                    float distSq = away.sqrMagnitude;
                    if (distSq < 11.0f * 11.0f && !d.IsFleeing)
                    {
                        Vector3 dir = distSq > 0.01f ? away.normalized : Vector3.forward;
                        float tx = Mathf.Clamp(pos.x + dir.x * 16f, -72f, 66f);
                        float tz = Mathf.Clamp(pos.z + dir.z * 16f, -64f, 75f);
                        d.TargetPos = SampleGround(tx, tz);
                        d.IsFleeing = true;
                        d.IsMoving = true;
                        d.StateTimer = 5.0f;
                    }
                }

                if (d.IsMoving)
                {
                    Vector3 toTarget = d.TargetPos - pos;
                    toTarget.y = 0f;
                    float dist = toTarget.magnitude;
                    float speed = d.IsFleeing ? 5.2f : 1.55f;

                    if (dist < 0.6f || d.StateTimer <= 0f)
                    {
                        d.IsMoving = false;
                        d.IsFleeing = false;
                        d.StateTimer = Random.Range(4.0f, 9.0f);
                        for (int l = 0; l < 4; l++) d.Legs[l].localRotation = Quaternion.identity;
                    }
                    else
                    {
                        Vector3 step = toTarget.normalized * Mathf.Min(dist, speed * dt);
                        d.Root.position = SampleGround(pos.x + step.x, pos.z + step.z);

                        Quaternion look = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                        d.Root.rotation = Quaternion.Slerp(d.Root.rotation, look, dt * 4.5f);

                        d.WalkPhase += dt * (d.IsFleeing ? 12f : 5.2f);
                        float swing = Mathf.Sin(d.WalkPhase) * (d.IsFleeing ? 28f : 16f);
                        d.Legs[0].localRotation = Quaternion.Euler(swing, 0f, 0f);
                        d.Legs[3].localRotation = Quaternion.Euler(swing, 0f, 0f);
                        d.Legs[1].localRotation = Quaternion.Euler(-swing, 0f, 0f);
                        d.Legs[2].localRotation = Quaternion.Euler(-swing, 0f, 0f);

                        d.NeckPivot.localRotation = Quaternion.Slerp(d.NeckPivot.localRotation, Quaternion.identity, dt * 5f);
                        d.StateTimer -= dt;
                    }
                }
                else
                {
                    // Calm grazing posture
                    float grazeAngle = 46f + Mathf.Sin(Time.time * 2.1f + i) * 7f;
                    d.NeckPivot.localRotation = Quaternion.Slerp(d.NeckPivot.localRotation, Quaternion.Euler(grazeAngle, 0f, 0f), dt * 2.5f);
                    d.StateTimer -= dt;
                    if (d.StateTimer <= 0f)
                    {
                        float ang = Random.Range(0f, Mathf.PI * 2f);
                        float rad = Random.Range(4.5f, 12.5f);
                        float tx = Mathf.Clamp(d.HomeCenter.x + Mathf.Cos(ang) * rad, -72f, 66f);
                        float tz = Mathf.Clamp(d.HomeCenter.z + Mathf.Sin(ang) * rad, -64f, 75f);
                        d.TargetPos = SampleGround(tx, tz);
                        d.IsMoving = true;
                        d.StateTimer = 10.0f;
                    }
                }
            }
        }

        private void UpdateBirdFlocks(float dt)
        {
            TimeManager tm = TimeManager.Instance;
            bool isDaytime = tm == null || (tm.Hour >= 6 && tm.Hour < 20);

            for (int i = 0; i < _flocks.Count; i++)
            {
                BirdFlock f = _flocks[i];
                if (f.Root == null) continue;
                if (f.Root.gameObject.activeSelf != isDaytime)
                {
                    f.Root.gameObject.SetActive(isDaytime);
                }
                if (!isDaytime) continue;

                f.Angle += f.AngularSpeed * dt;
                float x = f.OrbitCenter.x + Mathf.Cos(f.Angle) * f.OrbitRadius;
                float z = f.OrbitCenter.z + Mathf.Sin(f.Angle) * f.OrbitRadius;
                float y = f.Altitude + Mathf.Sin(f.Angle * 2f) * 1.8f;

                Vector3 prev = f.Root.position;
                Vector3 next = new Vector3(x, y, z);
                f.Root.position = next;

                Vector3 dir = next - prev;
                if (dir.sqrMagnitude > 0.0001f)
                {
                    f.Root.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }

                for (int b = 0; b < f.LeftWings.Length; b++)
                {
                    float flap = Mathf.Sin(Time.time * 6.5f + f.PhaseOffsets[b]) * 30f;
                    f.LeftWings[b].localRotation = Quaternion.Euler(0f, 0f, flap);
                    f.RightWings[b].localRotation = Quaternion.Euler(0f, 0f, -flap);
                }
            }
        }

        private static Vector3 SampleGround(float x, float z)
        {
            Vector3 probe = new Vector3(x, 20f, z);
            SoilPlotPlacer.SampleGroundPointAndNormal(probe, out Vector3 grounded, out _);
            return grounded;
        }

        private Material MakeMat(Color color, float smoothness)
        {
            Material m = new Material(_litShader);
            m.color = color;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Transform MakePart(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go.transform;
        }
    }
}
