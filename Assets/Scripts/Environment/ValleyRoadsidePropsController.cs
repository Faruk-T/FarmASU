using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Living Valley Environmental Storytelling & Rest Landmarks ("Çevre Detayları & Dinlenme Noktaları"):
    /// - 5 Rustic Wooden Rest Benches with warm lanterns ([E] to rest -> +25 Energy, 1-hour cooldown)
    /// - 6 Golden Hay Bale Clusters near meadow clearings
    /// - 5 Weathered Stone Wall Ruins & Directional Wooden Mileposts
    /// - 1 Old Village Stone Fountain ("Eski Köy Çeşmesi") near the village edge
    /// </summary>
    public class ValleyRoadsidePropsController : MonoBehaviour
    {
        public static ValleyRoadsidePropsController Instance { get; private set; }

        private Shader _litShader;
        private Material _woodDark;
        private Material _woodWarm;
        private Material _stoneLight;
        private Material _stoneMoss;
        private Material _hayGold;
        private Material _hayBand;
        private Material _ironDark;
        private Material _waterBlue;
        private Material _lanternGlow;

        public static ValleyRoadsidePropsController EnsureInstance()
        {
            if (Instance != null) return Instance;

            ValleyRoadsidePropsController existing = FindAnyObjectByType<ValleyRoadsidePropsController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[ValleyRoadsidePropsController]");
            Instance = go.AddComponent<ValleyRoadsidePropsController>();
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
            InitMaterials();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            BuildAllRoadsideProps();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _woodDark = MakeMat(new Color(0.34f, 0.21f, 0.11f, 1f), 0.16f);
            _woodWarm = MakeMat(new Color(0.56f, 0.37f, 0.19f, 1f), 0.18f);
            _stoneLight = MakeMat(new Color(0.58f, 0.57f, 0.53f, 1f), 0.14f);
            _stoneMoss = MakeMat(new Color(0.42f, 0.48f, 0.36f, 1f), 0.12f);
            _hayGold = MakeMat(new Color(0.84f, 0.70f, 0.30f, 1f), 0.10f);
            _hayBand = MakeMat(new Color(0.50f, 0.34f, 0.16f, 1f), 0.15f);
            _ironDark = MakeMat(new Color(0.18f, 0.19f, 0.21f, 1f), 0.45f);
            _waterBlue = MakeMat(new Color(0.24f, 0.58f, 0.76f, 0.88f), 0.82f);
            _lanternGlow = MakeMat(new Color(1.0f, 0.82f, 0.42f, 1f), 0.3f);
            if (_lanternGlow.HasProperty("_EmissionColor"))
            {
                _lanternGlow.EnableKeyword("_EMISSION");
                _lanternGlow.SetColor("_EmissionColor", new Color(1.0f, 0.76f, 0.30f) * 1.4f);
            }
        }

        private void BuildAllRoadsideProps()
        {
            // 1. Old Village Stone Fountain near south-east corner of starter village
            SpawnOldStoneFountain(new Vector2(14.5f, -3.5f), 210f);

            // 2. Five Scenic Wooden Rest Benches ([E] Rest -> +25 Energy)
            SpawnRestBench(new Vector2(13.2f, -6.2f), 25f, "Köy Çeşmesi Bankı");
            SpawnRestBench(new Vector2(-21.5f, 10.5f), 95f, "Batı Çayır Bankı");
            SpawnRestBench(new Vector2(-4.5f, 24.5f), 180f, "Kuzey Manzara Bankı");
            SpawnRestBench(new Vector2(26.5f, 16.5f), 255f, "Doğu Koruluk Bankı");
            SpawnRestBench(new Vector2(-32.0f, -24.0f), 40f, "Festival Yolu Bankı");

            // 3. Six Golden Hay Bale Clusters scattered naturally across meadows
            SpawnHayBaleCluster(new Vector2(18.5f, 18.0f), 18f);
            SpawnHayBaleCluster(new Vector2(-24.5f, 22.0f), 74f);
            SpawnHayBaleCluster(new Vector2(28.0f, -12.0f), 130f);
            SpawnHayBaleCluster(new Vector2(-34.0f, -6.0f), 215f);
            SpawnHayBaleCluster(new Vector2(8.0f, 34.0f), 42f);
            SpawnHayBaleCluster(new Vector2(-14.0f, -26.0f), 105f);

            // 4. Five Weathered Stone Wall Ruins & Mileposts
            SpawnStoneWallRuin(new Vector2(-28.0f, 30.0f), 22f);
            SpawnStoneWallRuin(new Vector2(34.0f, 28.0f), 118f);
            SpawnStoneWallRuin(new Vector2(32.0f, -24.0f), 64f);
            SpawnStoneWallRuin(new Vector2(-42.0f, 14.0f), 152f);
            SpawnStoneWallRuin(new Vector2(-22.0f, -32.0f), 32f);

            // 5. Four Wooden Directional Mileposts along key meadow corridors
            SpawnDirectionalMilepost(new Vector2(16.0f, 6.0f), 35f);
            SpawnDirectionalMilepost(new Vector2(-22.0f, -12.0f), 145f);
            SpawnDirectionalMilepost(new Vector2(-4.0f, 27.0f), 10f);
            SpawnDirectionalMilepost(new Vector2(-42.0f, -36.0f), 215f);
        }

        private void SpawnRestBench(Vector2 posXZ, float yaw, string benchName)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject($"RestBench_{benchName}");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Bench legs
            MakeSolid(root.transform, PrimitiveType.Cube, "LegL", new Vector3(-0.78f, 0.24f, 0f), new Vector3(0.12f, 0.48f, 0.50f), _woodDark);
            MakeSolid(root.transform, PrimitiveType.Cube, "LegR", new Vector3(0.78f, 0.24f, 0f), new Vector3(0.12f, 0.48f, 0.50f), _woodDark);
            // Seat planks
            MakeSolid(root.transform, PrimitiveType.Cube, "Seat", new Vector3(0f, 0.50f, 0.02f), new Vector3(1.82f, 0.08f, 0.52f), _woodWarm);
            // Backrest supports & plank
            MakeSolid(root.transform, PrimitiveType.Cube, "BackPostL", new Vector3(-0.76f, 0.78f, -0.22f), new Vector3(0.08f, 0.58f, 0.08f), _woodDark);
            MakeSolid(root.transform, PrimitiveType.Cube, "BackPostR", new Vector3(0.76f, 0.78f, -0.22f), new Vector3(0.08f, 0.58f, 0.08f), _woodDark);
            MakeSolid(root.transform, PrimitiveType.Cube, "BackPlank", new Vector3(0f, 0.88f, -0.20f), new Vector3(1.78f, 0.22f, 0.07f), _woodWarm);

            // Small companion lantern post beside bench
            MakeSolid(root.transform, PrimitiveType.Cylinder, "LanternPost", new Vector3(1.22f, 0.95f, -0.15f), new Vector3(0.09f, 0.95f, 0.09f), _ironDark);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "LanternLamp", new Vector3(1.22f, 1.96f, -0.15f), new Vector3(0.22f, 0.28f, 0.22f), _lanternGlow);

            // Trigger collider for resting interaction
            BoxCollider trig = root.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.7f, 0.25f);
            trig.size = new Vector3(2.4f, 1.6f, 1.8f);

            RestBenchInteractable bench = root.AddComponent<RestBenchInteractable>();
            bench.Configure(benchName);
        }

        private void SpawnHayBaleCluster(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("HayBaleCluster");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreateHayRoll(root.transform, new Vector3(-0.62f, 0.52f, 0f), Quaternion.Euler(90f, 12f, 0f));
            CreateHayRoll(root.transform, new Vector3(0.68f, 0.52f, 0.22f), Quaternion.Euler(90f, -18f, 0f));
            CreateHayRoll(root.transform, new Vector3(0.05f, 1.38f, 0.08f), Quaternion.Euler(90f, 4f, 0f));
        }

        private void CreateHayRoll(Transform parent, Vector3 localPos, Quaternion localRot)
        {
            Transform roll = MakeSolid(parent, PrimitiveType.Cylinder, "HayRoll", localPos, new Vector3(1.05f, 0.62f, 1.05f), _hayGold);
            roll.localRotation = localRot;
            Transform band = MakePartNoCol(roll, PrimitiveType.Cylinder, "HayBand", Vector3.zero, new Vector3(1.03f, 0.14f, 1.03f), _hayBand);
            band.localRotation = Quaternion.identity;
        }

        private void SpawnStoneWallRuin(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("OldStoneWallRuin");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            MakeSolid(root.transform, PrimitiveType.Cube, "WallBaseA", new Vector3(-1.1f, 0.36f, 0f), new Vector3(1.9f, 0.72f, 0.52f), _stoneLight);
            MakeSolid(root.transform, PrimitiveType.Cube, "WallBaseB", new Vector3(0.85f, 0.26f, 0.06f), new Vector3(1.6f, 0.52f, 0.48f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "CapStoneA", new Vector3(-1.45f, 0.78f, -0.02f), new Vector3(0.85f, 0.22f, 0.56f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Sphere, "MossBoulder", new Vector3(2.05f, 0.26f, 0.18f), new Vector3(0.75f, 0.48f, 0.62f), _stoneMoss);
        }

        private void SpawnDirectionalMilepost(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("ValleyMilepost");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            MakeSolid(root.transform, PrimitiveType.Cylinder, "Post", new Vector3(0f, 1.05f, 0f), new Vector3(0.14f, 1.05f, 0.14f), _woodDark);
            Transform armA = MakePartNoCol(root.transform, PrimitiveType.Cube, "ArmA", new Vector3(0.32f, 1.78f, 0f), new Vector3(0.84f, 0.20f, 0.06f), _woodWarm);
            armA.localRotation = Quaternion.Euler(0f, 14f, 0f);
            Transform armB = MakePartNoCol(root.transform, PrimitiveType.Cube, "ArmB", new Vector3(-0.28f, 1.48f, 0f), new Vector3(0.76f, 0.18f, 0.06f), _woodWarm);
            armB.localRotation = Quaternion.Euler(0f, -26f, 0f);
            MakePartNoCol(root.transform, PrimitiveType.Sphere, "BaseStone", new Vector3(0.18f, 0.12f, 0.12f), new Vector3(0.45f, 0.25f, 0.38f), _stoneMoss);
        }

        private void SpawnOldStoneFountain(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("OldVillageStoneFountain");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Stone back arch & trough basin
            MakeSolid(root.transform, PrimitiveType.Cube, "BackWall", new Vector3(0f, 1.05f, -0.58f), new Vector3(1.90f, 2.10f, 0.42f), _stoneLight);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "CapTop", new Vector3(0f, 2.16f, -0.58f), new Vector3(2.12f, 0.22f, 0.56f), _stoneMoss);
            MakeSolid(root.transform, PrimitiveType.Cube, "BasinFront", new Vector3(0f, 0.36f, 0.45f), new Vector3(1.86f, 0.72f, 0.22f), _stoneLight);
            MakeSolid(root.transform, PrimitiveType.Cube, "BasinLeft", new Vector3(-0.84f, 0.36f, -0.05f), new Vector3(0.22f, 0.72f, 1.12f), _stoneLight);
            MakeSolid(root.transform, PrimitiveType.Cube, "BasinRight", new Vector3(0.84f, 0.36f, -0.05f), new Vector3(0.22f, 0.72f, 1.12f), _stoneLight);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "WaterSurface", new Vector3(0f, 0.58f, 0.02f), new Vector3(1.48f, 0.06f, 0.82f), _waterBlue);
            // Iron spout
            Transform spout = MakePartNoCol(root.transform, PrimitiveType.Cylinder, "Spout", new Vector3(0f, 1.18f, -0.26f), new Vector3(0.08f, 0.22f, 0.08f), _ironDark);
            spout.localRotation = Quaternion.Euler(90f, 0f, 0f);
            // Thin water stream
            MakePartNoCol(root.transform, PrimitiveType.Cylinder, "WaterStream", new Vector3(0f, 0.88f, -0.10f), new Vector3(0.04f, 0.30f, 0.04f), _waterBlue);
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

        private static Transform MakeSolid(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go.transform;
        }

        private static Transform MakePartNoCol(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            Transform t = MakeSolid(parent, type, name, localPos, localScale, mat);
            Collider col = t.GetComponent<Collider>();
            if (col != null) Destroy(col);
            return t;
        }
    }

    public class RestBenchInteractable : MonoBehaviour, IInteractable
    {
        private string _benchName = "Ahşap Bank";
        private int _lastRestDay = -1;
        private int _lastRestHour = -1;

        public void Configure(string benchName)
        {
            _benchName = string.IsNullOrEmpty(benchName) ? "Ahşap Bank" : benchName;
        }

        private bool IsOnCooldown()
        {
            TimeManager tm = TimeManager.Instance;
            if (tm == null) return false;
            return _lastRestDay == tm.Day && _lastRestHour == tm.Hour;
        }

        public string InteractionPrompt
        {
            get
            {
                if (IsOnCooldown()) return $"{_benchName} — Az önce dinlendin";
                return $"{_benchName} — Dinlen (+25 Enerji)";
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            PlayerEnergyManager energy = PlayerEnergyManager.EnsureInstance();
            if (energy == null) return;

            if (energy.CurrentEnergyInt >= energy.MaxEnergy)
            {
                ToastNotificationUI.Show("Enerjin zaten tam dolu!", ToastType.Info);
                return;
            }

            if (IsOnCooldown())
            {
                ToastNotificationUI.Show("Bu bankta az önce soluklandın. Biraz sonra tekrar dinlenebilirsin.", ToastType.Info);
                return;
            }

            TimeManager tm = TimeManager.Instance;
            if (tm != null)
            {
                _lastRestDay = tm.Day;
                _lastRestHour = tm.Hour;
            }

            float before = energy.CurrentEnergy;
            energy.RestoreEnergy(25f);
            PlayerActionAnimationController.Play(PlayerActionKind.BenchRest);
            int gained = Mathf.RoundToInt(energy.CurrentEnergy - before);
            ToastNotificationUI.Show($"{_benchName} üzerinde soluklandın! +{gained} Enerji ({energy.CurrentEnergyInt}/{energy.MaxEnergy})", ToastType.Success);
        }
    }
}
