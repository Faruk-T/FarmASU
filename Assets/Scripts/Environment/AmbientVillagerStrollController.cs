using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Living Valley Strolling Locals ("Gezen Köy Sakinleri"):
    /// - 4 friendly locals strolling along scenic meadow routes (fountain, benches, mileposts) during daytime.
    /// - Animated arm/leg stride, natural pauses to admire the valley, and humorous Turkish village greetings on [E].
    /// </summary>
    public class AmbientVillagerStrollController : MonoBehaviour
    {
        public static AmbientVillagerStrollController Instance { get; private set; }

        private sealed class StrollingVillager
        {
            public Transform Root;
            public Transform LegL;
            public Transform LegR;
            public Transform ArmL;
            public Transform ArmR;
            public Vector3[] Waypoints;
            public int WaypointIndex;
            public float PauseTimer;
            public float StridePhase;
            public float WalkSpeed;
        }

        private readonly List<StrollingVillager> _villagers = new List<StrollingVillager>(4);
        private Shader _litShader;

        public static AmbientVillagerStrollController EnsureInstance()
        {
            if (Instance != null) return Instance;

            AmbientVillagerStrollController existing = FindAnyObjectByType<AmbientVillagerStrollController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[AmbientVillagerStrollController]");
            Instance = go.AddComponent<AmbientVillagerStrollController>();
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
            SpawnStrollingVillagers();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void SpawnStrollingVillagers()
        {
            SpawnOne(
                "Çoban Ali",
                new Color(0.28f, 0.48f, 0.30f, 1f),
                new Color(0.68f, 0.56f, 0.34f, 1f),
                1.55f,
                new[]
                {
                    new Vector2(15.5f, -5.5f),
                    new Vector2(22.5f, 8.5f),
                    new Vector2(25.0f, 17.5f),
                    new Vector2(16.5f, 12.0f)
                },
                new[]
                {
                    "Çoban Ali: \"Heey hemşerim, koyunlar senin çiftliği görünce otlamayı bıraktı, kıskandılar herhal!\"",
                    "Çoban Ali: \"Yorulunca şu banklara çök iki dakika, belin doğrulur valla!\"",
                    "Çoban Ali: \"Tavşanlar yine çayıra inmiş, yaklaşınca toz duman kaçıyolar keratalar!\""
                });

            SpawnOne(
                "Teyze Emine",
                new Color(0.72f, 0.30f, 0.32f, 1f),
                new Color(0.92f, 0.86f, 0.72f, 1f),
                1.35f,
                new[]
                {
                    new Vector2(12.5f, -7.5f),
                    new Vector2(-4.0f, -13.5f),
                    new Vector2(-21.5f, -8.5f),
                    new Vector2(-19.5f, 9.5f)
                },
                new[]
                {
                    "Teyze Emine: \"Ayy yavrum aç karnına tarla mı sürülür? [G]'ye bas da bi ekmek at ağzına!\"",
                    "Teyze Emine: \"Eski çeşmenin suyu buz gibi akıyo, bi nefeslen geçerken.\"",
                    "Teyze Emine: \"Fırından mis gibi turta kokusu geliyo, tüm köy duydu valla!\""
                });

            SpawnOne(
                "Genç Kerem",
                new Color(0.26f, 0.42f, 0.68f, 1f),
                new Color(0.42f, 0.28f, 0.16f, 1f),
                1.85f,
                new[]
                {
                    new Vector2(-5.5f, 23.5f),
                    new Vector2(10.5f, 25.5f),
                    new Vector2(18.5f, 16.5f),
                    new Vector2(-18.5f, 22.5f)
                },
                new[]
                {
                    "Genç Kerem: \"Abi kamyoneti tamir ettin mi? Festival yolunda toz attırırsın ha!\"",
                    "Genç Kerem: \"Kuzey ormanında geyikler gördüm az önce, çok havalılar!\"",
                    "Genç Kerem: \"Kümesi büyütürsen köyün en büyük yumurta kralı sen olursun!\""
                });

            SpawnOne(
                "Nalbant Yusuf",
                new Color(0.46f, 0.34f, 0.22f, 1f),
                new Color(0.26f, 0.24f, 0.22f, 1f),
                1.45f,
                new[]
                {
                    new Vector2(-22.5f, -14.0f),
                    new Vector2(-31.5f, -22.5f),
                    new Vector2(-16.5f, -25.0f),
                    new Vector2(-8.0f, -15.0f)
                },
                new[]
                {
                    "Nalbant Yusuf: \"Kalasla cıvatayı eksik etme usta, sağlam ahır sağlam malzemeden olur!\"",
                    "Nalbant Yusuf: \"Kazmayı taşa vururken enerjine dikkat et, belini incitme sonra.\"",
                    "Nalbant Yusuf: \"Festival günleri şu güney yolu şenlik yerine dönüyo, kaçırma!\""
                });
        }

        private void SpawnOne(string villagerName, Color tunicColor, Color hatColor, float walkSpeed, Vector2[] routeXZ, string[] chatLines)
        {
            Vector3[] waypoints = new Vector3[routeXZ.Length];
            for (int i = 0; i < routeXZ.Length; i++)
            {
                waypoints[i] = SampleGround(routeXZ[i].x, routeXZ[i].y);
            }

            GameObject root = new GameObject($"StrollingVillager_{villagerName}");
            root.transform.SetParent(transform, false);
            root.transform.position = waypoints[0];

            Material tunicMat = MakeMat(tunicColor, 0.16f);
            Material pantsMat = MakeMat(new Color(0.26f, 0.24f, 0.22f, 1f), 0.15f);
            Material skinMat = MakeMat(new Color(0.88f, 0.72f, 0.58f, 1f), 0.18f);
            Material hatMat = MakeMat(hatColor, 0.14f);

            // Legs
            GameObject legLPivot = new GameObject("LegL");
            legLPivot.transform.SetParent(root.transform, false);
            legLPivot.transform.localPosition = new Vector3(-0.14f, 0.72f, 0f);
            MakePart(legLPivot.transform, PrimitiveType.Capsule, "Mesh", new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.36f, 0.18f), pantsMat);

            GameObject legRPivot = new GameObject("LegR");
            legRPivot.transform.SetParent(root.transform, false);
            legRPivot.transform.localPosition = new Vector3(0.14f, 0.72f, 0f);
            MakePart(legRPivot.transform, PrimitiveType.Capsule, "Mesh", new Vector3(0f, -0.34f, 0f), new Vector3(0.18f, 0.36f, 0.18f), pantsMat);

            // Torso
            MakePart(root.transform, PrimitiveType.Capsule, "Torso", new Vector3(0f, 1.05f, 0f), new Vector3(0.46f, 0.42f, 0.32f), tunicMat);

            // Arms
            GameObject armLPivot = new GameObject("ArmL");
            armLPivot.transform.SetParent(root.transform, false);
            armLPivot.transform.localPosition = new Vector3(-0.30f, 1.26f, 0f);
            MakePart(armLPivot.transform, PrimitiveType.Capsule, "Mesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.14f, 0.28f, 0.14f), tunicMat);

            GameObject armRPivot = new GameObject("ArmR");
            armRPivot.transform.SetParent(root.transform, false);
            armRPivot.transform.localPosition = new Vector3(0.30f, 1.26f, 0f);
            MakePart(armRPivot.transform, PrimitiveType.Capsule, "Mesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.14f, 0.28f, 0.14f), tunicMat);

            // Head + rustic hat
            MakePart(root.transform, PrimitiveType.Sphere, "Head", new Vector3(0f, 1.56f, 0f), new Vector3(0.32f, 0.34f, 0.32f), skinMat);
            MakePart(root.transform, PrimitiveType.Cylinder, "HatBrim", new Vector3(0f, 1.71f, 0f), new Vector3(0.54f, 0.04f, 0.54f), hatMat);
            MakePart(root.transform, PrimitiveType.Cylinder, "HatCrown", new Vector3(0f, 1.80f, 0f), new Vector3(0.32f, 0.10f, 0.32f), hatMat);

            // Interaction trigger for friendly village chatter
            BoxCollider trig = root.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.95f, 0f);
            trig.size = new Vector3(1.15f, 1.95f, 1.15f);

            StrollingVillagerChatInteractable chat = root.AddComponent<StrollingVillagerChatInteractable>();
            chat.Configure(villagerName, chatLines);

            _villagers.Add(new StrollingVillager
            {
                Root = root.transform,
                LegL = legLPivot.transform,
                LegR = legRPivot.transform,
                ArmL = armLPivot.transform,
                ArmR = armRPivot.transform,
                Waypoints = waypoints,
                WaypointIndex = 1 % waypoints.Length,
                PauseTimer = Random.Range(0.5f, 2.5f),
                WalkSpeed = walkSpeed
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            TimeManager tm = TimeManager.Instance;
            bool isAwakeHours = tm == null || (tm.Hour >= 7 && tm.Hour < 21);

            for (int i = 0; i < _villagers.Count; i++)
            {
                StrollingVillager v = _villagers[i];
                if (v.Root == null) continue;

                if (v.Root.gameObject.activeSelf != isAwakeHours)
                {
                    v.Root.gameObject.SetActive(isAwakeHours);
                }
                if (!isAwakeHours) continue;

                if (v.PauseTimer > 0f)
                {
                    v.PauseTimer -= dt;
                    v.LegL.localRotation = Quaternion.Slerp(v.LegL.localRotation, Quaternion.identity, dt * 6f);
                    v.LegR.localRotation = Quaternion.Slerp(v.LegR.localRotation, Quaternion.identity, dt * 6f);
                    v.ArmL.localRotation = Quaternion.Slerp(v.ArmL.localRotation, Quaternion.identity, dt * 6f);
                    v.ArmR.localRotation = Quaternion.Slerp(v.ArmR.localRotation, Quaternion.identity, dt * 6f);
                    continue;
                }

                Vector3 target = v.Waypoints[v.WaypointIndex];
                Vector3 pos = v.Root.position;
                Vector3 toTarget = target - pos;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                if (dist < 0.45f)
                {
                    v.WaypointIndex = (v.WaypointIndex + 1) % v.Waypoints.Length;
                    v.PauseTimer = Random.Range(3.0f, 7.5f);
                }
                else
                {
                    Vector3 step = toTarget.normalized * Mathf.Min(dist, v.WalkSpeed * dt);
                    v.Root.position = SampleGround(pos.x + step.x, pos.z + step.z);

                    Quaternion look = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                    v.Root.rotation = Quaternion.Slerp(v.Root.rotation, look, dt * 5f);

                    v.StridePhase += dt * 6.5f;
                    float swing = Mathf.Sin(v.StridePhase) * 24f;
                    v.LegL.localRotation = Quaternion.Euler(swing, 0f, 0f);
                    v.LegR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
                    v.ArmL.localRotation = Quaternion.Euler(-swing * 0.75f, 0f, 0f);
                    v.ArmR.localRotation = Quaternion.Euler(swing * 0.75f, 0f, 0f);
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

    public class StrollingVillagerChatInteractable : MonoBehaviour, IInteractable
    {
        private string _villagerName = "Köylü";
        private string[] _lines;
        private int _cursor;

        public string VillagerName => _villagerName;

        public void Configure(string villagerName, string[] lines)
        {
            _villagerName = string.IsNullOrEmpty(villagerName) ? "Köylü" : villagerName;
            _lines = lines;
            _cursor = 0;
        }

        public string InteractionPrompt => $"{_villagerName} ile Sohbet Et";

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            FarmASU.Player.PlayerActionAnimationController.Play(FarmASU.Player.PlayerActionKind.Talking);
            if (_lines == null || _lines.Length == 0)
            {
                ToastNotificationUI.Show($"{_villagerName}: \"Kolay gelsin komşu!\"", ToastType.Info);
                return;
            }

            string msg = _lines[_cursor % _lines.Length];
            _cursor++;
            ToastNotificationUI.Show(msg, ToastType.Info);
        }
    }
}
