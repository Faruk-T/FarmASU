using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// A few small flocks crossing the valley. Wings are primitive meshes so no
    /// extra art is required. Chirps are short synthesized calls, quiet and rare.
    /// </summary>
    public class ValleyBirdFlock : MonoBehaviour
    {
        public static ValleyBirdFlock Instance { get; private set; }

        private const int FlockCount = 3;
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
            public float Phase;
            public float Speed;
            public float Radius;
            public float Height;
            public Vector3 PreviousCenter;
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

            Vector3 anchor = _player != null ? _player.position : Vector3.zero;
            int hour = TimeManager.Instance != null ? TimeManager.Instance.Hour : 10;
            bool day = hour >= 6 && hour < 20;

            for (int i = 0; i < _flocks.Length; i++)
            {
                TickFlock(_flocks[i], anchor, day);
            }
        }

        private void TickFlock(Flock flock, Vector3 anchor, bool day)
        {
            float t = Time.time * flock.Speed + flock.Phase;
            float height = day ? flock.Height : flock.Height + 18f;
            Vector3 center = anchor + new Vector3(Mathf.Sin(t) * flock.Radius, height, Mathf.Cos(t * 0.82f) * flock.Radius * 0.72f);
            center.y = height;
            Vector3 heading = center - flock.PreviousCenter;
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.forward;
            flock.PreviousCenter = center;
            flock.Root.position = center;
            flock.Root.rotation = Quaternion.LookRotation(new Vector3(heading.x, 0f, heading.z).normalized, Vector3.up);

            float flap = Mathf.Sin(Time.time * (day ? 11.5f : 2.2f) + flock.Phase) * (day ? 32f : 8f);
            for (int b = 0; b < flock.Birds.Length; b++)
            {
                int side = b == 0 ? 0 : ((b % 2 == 0) ? 1 : -1);
                int rank = (b + 1) / 2;
                Vector3 local = new Vector3(side * rank * 0.85f, Mathf.Sin(Time.time * 2.2f + b + flock.Phase) * 0.18f, -rank * 0.95f);
                flock.Birds[b].localPosition = local;
                flock.LeftWings[b].localRotation = Quaternion.Euler(0f, 0f, 18f + flap);
                flock.RightWings[b].localRotation = Quaternion.Euler(0f, 0f, -18f - flap);
            }

            flock.Root.gameObject.SetActive(true);
        }

        private void SpawnFlocks()
        {
            _flocks = new Flock[FlockCount];
            for (int i = 0; i < FlockCount; i++)
            {
                Flock flock = new Flock
                {
                    Phase = i * 2.1f,
                    Speed = 0.11f + i * 0.025f,
                    Radius = 26f + i * 7f,
                    Height = 14f + i * 3.5f,
                    Birds = new Transform[BirdsPerFlock],
                    LeftWings = new Transform[BirdsPerFlock],
                    RightWings = new Transform[BirdsPerFlock]
                };

                GameObject root = new GameObject("BirdFlock_" + i);
                root.transform.SetParent(transform, false);
                flock.Root = root.transform;

                for (int b = 0; b < BirdsPerFlock; b++)
                {
                    BuildBird(flock, b);
                }

                flock.PreviousCenter = root.transform.position;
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
