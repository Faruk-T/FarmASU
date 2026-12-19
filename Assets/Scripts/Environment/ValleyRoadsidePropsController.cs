using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Living Valley Environmental Storytelling & Rest Landmarks ("Çevre Detayları & Dinlenme Noktaları"):
    /// - 5 Rustic 3D Wooden Rest Benches (Aletheia bench + iron lantern post, [E] to rest -> +25 Energy)
    /// - 6 Rich 3D Hay Bale, Cart, Wheelbarrow & Crate Meadow Vignettes
    /// - 5 Weathered Stone Wall Ruins with 3D mossy stones & flower accents
    /// - 4 Wooden Directional Mileposts with glowing hanging lanterns
    /// - 1 Upgraded Multi-Tier Old Village Stone Fountain ("Eski Köy Çeşmesi") with flowing water particles & planters
    /// </summary>
    public class ValleyRoadsidePropsController : MonoBehaviour
    {
        public static ValleyRoadsidePropsController Instance { get; private set; }

        private VillageBeautificationAssetConfig _assets;
        private Shader _litShader;
        private Material _woodDark;
        private Material _woodWarm;
        private Material _stoneLight;
        private Material _stoneMoss;
        private Material _hayGold;
        private Material _hayBand;
        private Material _ironDark;
        private Material _waterBlue;
        private Material _waterFoam;
        private Material _lanternGlow;

        private readonly List<Transform> _fountainWaterSurfaces = new List<Transform>();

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
            _assets = VillageBeautificationAssetConfig.Load();
            InitMaterials();
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            StartCoroutine(BuildAfterWorldReady());
        }

        private System.Collections.IEnumerator BuildAfterWorldReady()
        {
            yield return new WaitForSeconds(0.22f);
            BuildAllRoadsideProps();
        }

        private void Update()
        {
            if (_fountainWaterSurfaces.Count == 0) return;
            float t = Time.time;
            for (int i = 0; i < _fountainWaterSurfaces.Count; i++)
            {
                Transform surf = _fountainWaterSurfaces[i];
                if (surf == null) continue;
                Vector3 lp = surf.localPosition;
                lp.y = 0.57f + Mathf.Sin(t * 2.8f + i) * 0.012f;
                surf.localPosition = lp;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _woodDark = MakeMat(new Color(0.32f, 0.20f, 0.11f, 1f), 0.16f);
            _woodWarm = MakeMat(new Color(0.56f, 0.37f, 0.19f, 1f), 0.18f);
            _stoneLight = MakeMat(new Color(0.60f, 0.58f, 0.53f, 1f), 0.14f);
            _stoneMoss = MakeMat(new Color(0.41f, 0.49f, 0.35f, 1f), 0.12f);
            _hayGold = MakeMat(new Color(0.84f, 0.70f, 0.30f, 1f), 0.10f);
            _hayBand = MakeMat(new Color(0.50f, 0.34f, 0.16f, 1f), 0.15f);
            _ironDark = MakeMat(new Color(0.18f, 0.19f, 0.21f, 1f), 0.48f);
            _waterBlue = MakeMat(new Color(0.22f, 0.62f, 0.80f, 0.90f), 0.88f);
            _waterFoam = MakeMat(new Color(0.84f, 0.95f, 1.0f, 0.90f), 0.75f);
            _lanternGlow = MakeMat(new Color(1.0f, 0.84f, 0.44f, 1f), 0.35f);
            if (_lanternGlow.HasProperty("_EmissionColor"))
            {
                _lanternGlow.EnableKeyword("_EMISSION");
                _lanternGlow.SetColor("_EmissionColor", new Color(1.0f, 0.76f, 0.30f) * 1.45f);
            }
        }

        private void BuildAllRoadsideProps()
        {
            // 1. Upgraded Old Village Stone Fountain near south-east corner of starter village
            SpawnOldStoneFountain(new Vector2(14.5f, -3.5f), 210f);

            // 2. Five Scenic 3D Wooden Rest Benches ([E] Rest -> +25 Energy)
            SpawnRestBench(new Vector2(13.2f, -6.2f), 25f, "Köy Çeşmesi Bankı");
            SpawnRestBench(new Vector2(-21.5f, 10.5f), 95f, "Batı Çayır Bankı");
            SpawnRestBench(new Vector2(-4.5f, 24.5f), 180f, "Kuzey Manzara Bankı");
            SpawnRestBench(new Vector2(26.5f, 16.5f), 255f, "Doğu Koruluk Bankı");
            SpawnRestBench(new Vector2(-32.0f, -24.0f), 40f, "Festival Yolu Bankı");

            // 3. Six Rich 3D Hay Bale, Cart & Crate Clusters scattered naturally across meadows
            SpawnHayBaleCluster(new Vector2(18.5f, 18.0f), 18f, variantIndex: 0);
            SpawnHayBaleCluster(new Vector2(-24.5f, 22.0f), 74f, variantIndex: 1);
            SpawnHayBaleCluster(new Vector2(28.0f, -12.0f), 130f, variantIndex: 2);
            SpawnHayBaleCluster(new Vector2(-34.0f, -6.0f), 215f, variantIndex: 3);
            SpawnHayBaleCluster(new Vector2(8.0f, 34.0f), 42f, variantIndex: 4);
            SpawnHayBaleCluster(new Vector2(-14.0f, -26.0f), 105f, variantIndex: 5);

            // 4. Five Weathered Stone Wall Ruins with 3D mossy stones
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

            // Keep small grass-free stone pad right beneath the bench
            InteractiveGrassSystem.RegisterStaticGrassExclusion(pos, 1.55f);

            // Flat 3D stone slab under the bench
            if (_assets != null && _assets.StonePathTilePrefab != null)
            {
                VillageBeautificationAssetConfig.SpawnFlatPropBySpan(
                    _assets.StonePathTilePrefab, root.transform, "BenchPad",
                    pos, yaw, targetSpanXZ: 2.35f, heightMultiplier: 0.45f, yOffset: 0.01f);
            }

            // Genuine 3D Bench prefab (fallback to rustic primitives if missing)
            if (_assets != null && _assets.BenchPrefab != null)
            {
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.BenchPrefab, root.transform, "Bench3D",
                    pos, yaw, targetHeight: 0.96f, addBoxCollider: true, castShadows: true);
            }
            else
            {
                MakeSolid(root.transform, PrimitiveType.Cube, "LegL", new Vector3(-0.78f, 0.24f, 0f), new Vector3(0.12f, 0.48f, 0.50f), _woodDark);
                MakeSolid(root.transform, PrimitiveType.Cube, "LegR", new Vector3(0.78f, 0.24f, 0f), new Vector3(0.12f, 0.48f, 0.50f), _woodDark);
                MakeSolid(root.transform, PrimitiveType.Cube, "Seat", new Vector3(0f, 0.50f, 0.02f), new Vector3(1.82f, 0.08f, 0.52f), _woodWarm);
                MakeSolid(root.transform, PrimitiveType.Cube, "BackPlank", new Vector3(0f, 0.88f, -0.20f), new Vector3(1.78f, 0.22f, 0.07f), _woodWarm);
            }

            // Companion 3D iron lantern post beside bench
            Vector3 lanternWorldPos = root.transform.TransformPoint(new Vector3(1.32f, 0f, -0.18f));
            lanternWorldPos = SampleGround(lanternWorldPos.x, lanternWorldPos.z);
            if (_assets != null && _assets.LanternPostIronPrefab != null)
            {
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.LanternPostIronPrefab, root.transform, "BenchLantern3D",
                    lanternWorldPos, yaw + 20f, targetHeight: 2.55f, addBoxCollider: true, castShadows: true);
            }
            else
            {
                MakeSolid(root.transform, PrimitiveType.Cylinder, "LanternPost", new Vector3(1.22f, 0.95f, -0.15f), new Vector3(0.09f, 0.95f, 0.09f), _ironDark);
                MakePartNoCol(root.transform, PrimitiveType.Cube, "LanternLamp", new Vector3(1.22f, 1.96f, -0.15f), new Vector3(0.22f, 0.28f, 0.22f), _lanternGlow);
            }

            // Trigger collider for resting interaction
            BoxCollider trig = root.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 0.7f, 0.25f);
            trig.size = new Vector3(2.4f, 1.6f, 1.8f);

            RestBenchInteractable bench = root.AddComponent<RestBenchInteractable>();
            bench.Configure(benchName);
        }

        private void SpawnHayBaleCluster(Vector2 posXZ, float yaw, int variantIndex)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            if (VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(pos, padding: 1.85f))
            {
                return;
            }

            GameObject root = new GameObject($"HayBaleCluster_{variantIndex}");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            InteractiveGrassSystem.RegisterStaticGrassExclusion(pos, 1.85f);

            bool has3DStraw = _assets != null && (_assets.Straw01Prefab != null || _assets.Straw02Prefab != null);
            if (has3DStraw)
            {
                GameObject strawA = _assets.Straw01Prefab ?? _assets.Straw02Prefab;
                GameObject strawB = _assets.Straw02Prefab ?? _assets.Straw01Prefab;

                Vector3 pA = SampleGround(root.transform.TransformPoint(new Vector3(-0.72f, 0f, 0.05f)));
                Vector3 pB = SampleGround(root.transform.TransformPoint(new Vector3(0.66f, 0f, 0.24f)));

                if (!VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(pA, padding: 1.1f))
                {
                    GameObject hayA = VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                        strawA, root.transform, "Straw3D_A", pA, yaw + 14f, targetHeight: 0.92f, addBoxCollider: true, castShadows: true);
                    ClearableHayBaleInteractable.AttachTo(hayA);
                }

                if (!VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(pB, padding: 1.1f))
                {
                    GameObject hayB = VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                        strawB, root.transform, "Straw3D_B", pB, yaw - 24f, targetHeight: 0.86f, addBoxCollider: true, castShadows: true);
                    ClearableHayBaleInteractable.AttachTo(hayB);
                }

                // Storytelling companion 3D prop (alternating wooden farm cart, wheelbarrow, crates & burlap sacks)
                Vector3 sidePos = SampleGround(root.transform.TransformPoint(new Vector3(0.15f, 0f, -1.25f)));
                if (!VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(sidePos, padding: 1.1f))
                {
                    if (variantIndex % 3 == 0 && _assets.CartPrefab != null)
                    {
                        VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                            _assets.CartPrefab, root.transform, "WoodenCart3D", sidePos, yaw + 32f, targetHeight: 1.28f, addBoxCollider: true, castShadows: true);
                    }
                    else if (variantIndex % 3 == 1 && _assets.WheelbarrowPrefab != null)
                    {
                        VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                            _assets.WheelbarrowPrefab, root.transform, "Wheelbarrow3D", sidePos, yaw - 35f, targetHeight: 0.86f, addBoxCollider: true, castShadows: false);
                    }
                    else if (_assets.VegetableCratePrefab != null)
                    {
                        VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                            _assets.VegetableCratePrefab, root.transform, "Crate3D", sidePos, yaw + 18f, targetHeight: 0.62f, addBoxCollider: true, castShadows: false);
                        if (_assets.SackPrefab != null)
                        {
                            Vector3 sackPos = SampleGround(root.transform.TransformPoint(new Vector3(0.95f, 0f, -0.95f)));
                            if (!VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(sackPos, padding: 1.0f))
                            {
                                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                                    _assets.SackPrefab, root.transform, "Sack3D", sackPos, yaw - 12f, targetHeight: 0.76f, addBoxCollider: false, castShadows: false);
                            }
                        }
                    }
                }
            }
            else
            {
                CreateHayRoll(root.transform, new Vector3(-0.62f, 0.52f, 0f), Quaternion.Euler(90f, 12f, 0f));
                CreateHayRoll(root.transform, new Vector3(0.68f, 0.52f, 0.22f), Quaternion.Euler(90f, -18f, 0f));
                CreateHayRoll(root.transform, new Vector3(0.05f, 1.38f, 0.08f), Quaternion.Euler(90f, 4f, 0f));
            }
        }

        private void CreateHayRoll(Transform parent, Vector3 localPos, Quaternion localRot)
        {
            Transform roll = MakeSolid(parent, PrimitiveType.Cylinder, "HayRoll", localPos, new Vector3(1.05f, 0.62f, 1.05f), _hayGold);
            roll.localRotation = localRot;
            Transform band = MakePartNoCol(roll, PrimitiveType.Cylinder, "HayBand", Vector3.zero, new Vector3(1.03f, 0.14f, 1.03f), _hayBand);
            band.localRotation = Quaternion.identity;
            ClearableHayBaleInteractable.AttachTo(roll.gameObject);
        }

        private void SpawnStoneWallRuin(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("OldStoneWallRuin");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Layered rustic low stone wall with bevel capstones + 3D stone cluster + optional wooden fence segment
            MakeSolid(root.transform, PrimitiveType.Cube, "WallBaseA", new Vector3(-1.1f, 0.34f, 0f), new Vector3(1.9f, 0.68f, 0.50f), _stoneLight);
            MakeSolid(root.transform, PrimitiveType.Cube, "WallBaseB", new Vector3(0.85f, 0.25f, 0.06f), new Vector3(1.6f, 0.50f, 0.46f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "CapStoneA", new Vector3(-1.45f, 0.74f, -0.02f), new Vector3(0.92f, 0.18f, 0.56f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "CapStoneB", new Vector3(-0.42f, 0.72f, 0.01f), new Vector3(0.76f, 0.16f, 0.54f), _stoneLight);

            if (_assets != null && _assets.StonesPrefab != null)
            {
                Vector3 stonePos = SampleGround(root.transform.TransformPoint(new Vector3(1.95f, 0f, 0.28f)));
                VillageBeautificationAssetConfig.SpawnFlatPropBySpan(
                    _assets.StonesPrefab, root.transform, "RuinStones3D", stonePos, yaw + 40f, targetSpanXZ: 1.55f, heightMultiplier: 0.95f, yOffset: -0.02f);
            }
            if (_assets != null && _assets.Fence01Prefab != null)
            {
                Vector3 fencePos = SampleGround(root.transform.TransformPoint(new Vector3(-2.65f, 0f, 0.05f)));
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.Fence01Prefab, root.transform, "RuinFence3D", fencePos, yaw + 6f, targetHeight: 1.05f, addBoxCollider: true, castShadows: false);
            }
        }

        private void SpawnDirectionalMilepost(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("ValleyMilepost");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            MakeSolid(root.transform, PrimitiveType.Cylinder, "Post", new Vector3(0f, 1.08f, 0f), new Vector3(0.14f, 1.08f, 0.14f), _woodDark);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "PostCap", new Vector3(0f, 2.20f, 0f), new Vector3(0.24f, 0.10f, 0.24f), _woodWarm);
            Transform armA = MakePartNoCol(root.transform, PrimitiveType.Cube, "ArmA", new Vector3(0.34f, 1.82f, 0f), new Vector3(0.88f, 0.20f, 0.06f), _woodWarm);
            armA.localRotation = Quaternion.Euler(0f, 14f, 0f);
            Transform armB = MakePartNoCol(root.transform, PrimitiveType.Cube, "ArmB", new Vector3(-0.30f, 1.50f, 0f), new Vector3(0.80f, 0.18f, 0.06f), _woodWarm);
            armB.localRotation = Quaternion.Euler(0f, -26f, 0f);

            // Warm hanging mini lantern from top bracket
            MakePartNoCol(root.transform, PrimitiveType.Cube, "LanternBracket", new Vector3(-0.22f, 2.04f, 0f), new Vector3(0.42f, 0.05f, 0.05f), _ironDark);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "MiniLantern", new Vector3(-0.38f, 1.86f, 0f), new Vector3(0.16f, 0.22f, 0.16f), _lanternGlow);

            if (_assets != null && _assets.StonesPrefab != null)
            {
                VillageBeautificationAssetConfig.SpawnFlatPropBySpan(
                    _assets.StonesPrefab, root.transform, "BaseStones3D", pos, yaw + 25f, targetSpanXZ: 1.05f, heightMultiplier: 0.85f, yOffset: -0.02f);
            }
            else
            {
                MakePartNoCol(root.transform, PrimitiveType.Sphere, "BaseStone", new Vector3(0.18f, 0.12f, 0.12f), new Vector3(0.45f, 0.25f, 0.38f), _stoneMoss);
            }
        }

        private void SpawnOldStoneFountain(Vector2 posXZ, float yaw)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject root = new GameObject("OldVillageStoneFountain");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            InteractiveGrassSystem.RegisterStaticGrassExclusion(pos, 2.85f);

            // Stone plaza base apron
            if (_assets != null && _assets.StonePathTilePrefab != null)
            {
                VillageBeautificationAssetConfig.SpawnFlatPropBySpan(
                    _assets.StonePathTilePrefab, root.transform, "FountainPlazaBase",
                    pos, yaw, targetSpanXZ: 3.85f, heightMultiplier: 0.40f, yOffset: 0.012f);
            }

            // Tiered village stone fountain architecture
            MakeSolid(root.transform, PrimitiveType.Cube, "PlinthBase", new Vector3(0f, 0.08f, -0.04f), new Vector3(2.38f, 0.16f, 1.82f), _stoneMoss);
            MakeSolid(root.transform, PrimitiveType.Cube, "BackWall", new Vector3(0f, 1.15f, -0.58f), new Vector3(1.96f, 2.08f, 0.44f), _stoneLight);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "SidePillarL", new Vector3(-0.98f, 1.16f, -0.56f), new Vector3(0.28f, 2.16f, 0.54f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "SidePillarR", new Vector3(0.98f, 1.16f, -0.56f), new Vector3(0.28f, 2.16f, 0.54f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "CapTop", new Vector3(0f, 2.26f, -0.56f), new Vector3(2.34f, 0.20f, 0.64f), _stoneMoss);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "Pediment", new Vector3(0f, 2.46f, -0.56f), new Vector3(1.36f, 0.24f, 0.48f), _stoneLight);

            // Basin walls + beveled rim coping
            MakeSolid(root.transform, PrimitiveType.Cube, "BasinFront", new Vector3(0f, 0.42f, 0.50f), new Vector3(1.92f, 0.68f, 0.22f), _stoneLight);
            MakeSolid(root.transform, PrimitiveType.Cube, "BasinLeft", new Vector3(-0.88f, 0.42f, -0.02f), new Vector3(0.22f, 0.68f, 1.24f), _stoneLight);
            MakeSolid(root.transform, PrimitiveType.Cube, "BasinRight", new Vector3(0.88f, 0.42f, -0.02f), new Vector3(0.22f, 0.68f, 1.24f), _stoneLight);
            MakePartNoCol(root.transform, PrimitiveType.Cube, "BasinRimFront", new Vector3(0f, 0.78f, 0.50f), new Vector3(2.04f, 0.08f, 0.28f), _stoneMoss);

            // Animated shimmering water surface + foam ring
            Transform waterSurf = MakePartNoCol(root.transform, PrimitiveType.Cube, "WaterSurface", new Vector3(0f, 0.57f, 0.04f), new Vector3(1.54f, 0.06f, 0.90f), _waterBlue);
            _fountainWaterSurfaces.Add(waterSurf);
            MakePartNoCol(root.transform, PrimitiveType.Cylinder, "SplashFoam", new Vector3(0f, 0.61f, -0.06f), new Vector3(0.28f, 0.02f, 0.28f), _waterFoam);

            // Iron spout & graceful water arc
            Transform spout = MakePartNoCol(root.transform, PrimitiveType.Cylinder, "Spout", new Vector3(0f, 1.22f, -0.26f), new Vector3(0.08f, 0.24f, 0.08f), _ironDark);
            spout.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MakePartNoCol(root.transform, PrimitiveType.Cylinder, "WaterStream", new Vector3(0f, 0.90f, -0.08f), new Vector3(0.045f, 0.32f, 0.045f), _waterBlue);

            // Subtle falling droplets particle effect (very low particle count: max 12)
            CreateFountainSplashParticles(root.transform, new Vector3(0f, 1.18f, -0.08f));

            // Framing 3D flower beds & firewood / milk pail beside fountain
            if (_assets != null && _assets.RaisedGardenBedPrefab != null)
            {
                Vector3 bedL = SampleGround(root.transform.TransformPoint(new Vector3(-1.75f, 0f, -0.35f)));
                Vector3 bedR = SampleGround(root.transform.TransformPoint(new Vector3(1.75f, 0f, -0.35f)));
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.RaisedGardenBedPrefab, root.transform, "FountainPlanterL", bedL, yaw + 15f, targetHeight: 0.68f, addBoxCollider: true, castShadows: false);
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.RaisedGardenBedPrefab, root.transform, "FountainPlanterR", bedR, yaw - 15f, targetHeight: 0.68f, addBoxCollider: true, castShadows: false);
            }
            if (_assets != null && _assets.MilkPailPrefab != null)
            {
                Vector3 pailPos = SampleGround(root.transform.TransformPoint(new Vector3(1.22f, 0f, 0.68f)));
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.MilkPailPrefab, root.transform, "FountainPail", pailPos, yaw + 30f, targetHeight: 0.42f, addBoxCollider: false, castShadows: false);
            }
        }

        private void CreateFountainSplashParticles(Transform parent, Vector3 localOrigin)
        {
            GameObject psGo = new GameObject("FountainWaterDrops");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = localOrigin;

            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.06f);
            main.startColor = new Color(0.76f, 0.93f, 1.0f, 0.78f);
            main.gravityModifier = 0.65f;
            main.maxParticles = 14;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 12f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.03f;
            shape.rotation = new Vector3(82f, 0f, 0f);

            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (pShader != null)
                {
                    Material pm = new Material(pShader);
                    pm.color = new Color(0.80f, 0.94f, 1.0f, 0.75f);
                    psr.sharedMaterial = pm;
                }
            }
        }

        private static Vector3 SampleGround(Vector3 worldPos) => SampleGround(worldPos.x, worldPos.z);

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
            PlayerActionAnimationController.PlayBenchSit(transform);

            PlayerEnergyManager energy = PlayerEnergyManager.EnsureInstance();
            if (energy == null) return;

            if (energy.CurrentEnergyInt >= energy.MaxEnergy)
            {
                return;
            }

            if (IsOnCooldown())
            {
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
            int gained = Mathf.RoundToInt(energy.CurrentEnergy - before);
            ToastNotificationUI.Show($"{_benchName} üzerinde soluklandın! +{gained} Enerji ({energy.CurrentEnergyInt}/{energy.MaxEnergy})", ToastType.Success);
        }
    }

    /// <summary>
    /// Allows players to clear decorative hay bales anywhere around the valley via [E] or [X] Remove Mode.
    /// </summary>
    public class ClearableHayBaleInteractable : MonoBehaviour, IInteractable
    {
        public string InteractionPrompt => "Saman Balyasını Kaldır";

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            ClearHayBale();
        }

        public void ClearHayBale()
        {
            FarmAudioAndVfxFeedback.PlayHarvestFeedback(transform.position + Vector3.up * 0.45f);
            ToastNotificationUI.Show("Saman balyası kaldırıldı.", ToastType.Info);
            InteractiveGrassSystem.NotifyObstaclesChanged();
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        public static void AttachTo(GameObject target)
        {
            if (target == null) return;
            if (target.GetComponent<Collider>() == null)
            {
                BoxCollider col = target.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.45f, 0f);
                col.size = new Vector3(1.1f, 0.9f, 1.1f);
            }
            if (target.GetComponent<ClearableHayBaleInteractable>() == null)
            {
                target.AddComponent<ClearableHayBaleInteractable>();
            }
        }
    }
}
