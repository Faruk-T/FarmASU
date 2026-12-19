using System.Collections;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmASU.Environment
{
    /// <summary>
    /// Living 3D Village Atmosphere Controller:
    /// - Background 3D valley neighbor hamlets & spinning windmills outside the purchasable parcel grid
    /// - 3D micro-details around Merchant Shop, Well, Order Board, Silo & Barn
    /// - Smooth dusk-to-dawn warm emissive window lighting on background cottages
    /// </summary>
    public class VillageBeautificationController : MonoBehaviour
    {
        public static VillageBeautificationController Instance { get; private set; }

        private VillageBeautificationAssetConfig _assets;
        private Shader _litShader;
        private Material _windowGlowMat;

        private readonly List<Transform> _windmillSpinners = new List<Transform>();
        private readonly List<Vector3> _windmillSpinAxes = new List<Vector3>();

        private bool _builtAll;
        private float _nextLightEvalTime;
        private float _currentNightFactor = -1f;

        private static bool s_sceneHookRegistered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            if (!s_sceneHookRegistered)
            {
                s_sceneHookRegistered = true;
                SceneManager.sceneLoaded += HandleSceneLoaded;
            }
            TryAutoAttachForActiveGameplayScene();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAutoAttachForActiveGameplayScene();
        }

        private static void TryAutoAttachForActiveGameplayScene()
        {
            if (FindAnyObjectByType<PlayerController>() == null) return;
            EnsureInstance();
        }

        public static VillageBeautificationController EnsureInstance()
        {
            if (Instance != null) return Instance;

            VillageBeautificationController existing = FindAnyObjectByType<VillageBeautificationController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[VillageBeautificationController]");
            Instance = go.AddComponent<VillageBeautificationController>();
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
            StartCoroutine(BuildAfterBootstrapSettled());
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private IEnumerator BuildAfterBootstrapSettled()
        {
            // Wait briefly so starter structures, Merchant Shop, Order Board, and Soil Plots are positioned
            yield return new WaitForSeconds(0.18f);
            if (_builtAll) yield break;
            _builtAll = true;

            BuildBackgroundVillageAndWindmill();
            BuildMerchantAndPlazaMicroDetails();

            InteractiveGrassSystem.NotifyObstaclesChanged();
            UpdateEveningLighting(force: true);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Time.deltaTime;

            // 1. Gently spin background 3D windmill blades
            for (int i = 0; i < _windmillSpinners.Count; i++)
            {
                if (_windmillSpinners[i] != null)
                {
                    _windmillSpinners[i].Rotate(_windmillSpinAxes[i], 22f * dt, Space.Self);
                }
            }

            // 2. Throttled smooth dusk-to-dawn window lighting update (zero GC)
            if (Time.unscaledTime >= _nextLightEvalTime)
            {
                _nextLightEvalTime = Time.unscaledTime + 0.30f;
                UpdateEveningLighting(force: false);
            }
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _windowGlowMat = MakeMat(new Color(0.95f, 0.82f, 0.48f, 1f), 0.50f);
        }

        // =========================================================================
        // SCENIC BACKGROUND 3D VILLAGE HAMLETS & SPINNING WINDMILLS
        // =========================================================================

        private void BuildBackgroundVillageAndWindmill()
        {
            if (_assets == null) return;

            GameObject bgRoot = new GameObject("BackgroundVillage_3D_Hamlets");
            bgRoot.transform.SetParent(transform, false);

            // All positions sit just outside the 96-parcel purchasable grid (X in [-78..+72], Z in [-69..+81])
            // so the horizon is framed like a true living valley village without blocking any farm parcel!

            // 1. North-East Windmill Hill (hero spinning windmill + cozy hillside cottages & barn)
            SpawnSpinningWindmill(bgRoot.transform, new Vector2(54f, 86f), yaw: -145f, towerHeight: 14.5f);
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(36f, 87f), yaw: -165f, variant: 0, targetHeight: 7.4f, withSmoke: true);
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(68f, 84f), yaw: -130f, variant: 1, targetHeight: 7.0f, withSmoke: false);
            SpawnBackgroundBarn(bgRoot.transform, new Vector2(44f, 92f), yaw: -158f, variant: 0, targetHeight: 8.2f);
            SpawnBackgroundFarmCluster(bgRoot.transform, new Vector2(59f, 81f), yaw: -145f);

            // 2. North-West Valley Hamlet (neighbor cottages, barn & second ridge windmill)
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(-42f, 87f), yaw: 162f, variant: 2, targetHeight: 7.6f, withSmoke: true);
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(-58f, 85f), yaw: 145f, variant: 0, targetHeight: 6.9f, withSmoke: false);
            SpawnBackgroundBarn(bgRoot.transform, new Vector2(-28f, 89f), yaw: 175f, variant: 1, targetHeight: 8.0f);
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(-84f, 58f), yaw: 112f, variant: 1, targetHeight: 7.3f, withSmoke: true);
            SpawnSpinningWindmill(bgRoot.transform, new Vector2(-85f, 38f), yaw: 96f, towerHeight: 13.5f);
            SpawnBackgroundFarmCluster(bgRoot.transform, new Vector2(-79f, 48f), yaw: 105f);

            // 3. East Ridge Overlook (visible right behind the starter cottage & orchard)
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(80f, 24f), yaw: -88f, variant: 1, targetHeight: 7.4f, withSmoke: true);
            SpawnBackgroundHouse(bgRoot.transform, new Vector2(82f, 6f), yaw: -102f, variant: 2, targetHeight: 7.1f, withSmoke: false);
            SpawnBackgroundBarn(bgRoot.transform, new Vector2(84f, -10f), yaw: -78f, variant: 0, targetHeight: 8.1f);
            SpawnBackgroundFarmCluster(bgRoot.transform, new Vector2(77f, 15f), yaw: -92f);
        }

        private void SpawnBackgroundHouse(Transform parent, Vector2 posXZ, float yaw, int variant, float targetHeight, bool withSmoke)
        {
            GameObject prefab = _assets.GetHouseVariant(variant);
            if (prefab == null) return;

            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject house = VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                prefab, parent, $"ValleyNeighborHouse_{variant}",
                pos, yaw, targetHeight: targetHeight, addBoxCollider: false, castShadows: true, ySink: 0.35f);
            if (house == null) return;

            // Warm evening window glow panels mounted gently on front facade (zero point lights = zero FPS cost!)
            MakePartNoCol(house.transform, PrimitiveType.Cube, "WarmWindowL", new Vector3(-1.35f, targetHeight * 0.30f, 2.25f), new Vector3(0.85f, 0.95f, 0.12f), _windowGlowMat);
            MakePartNoCol(house.transform, PrimitiveType.Cube, "WarmWindowR", new Vector3(1.35f, targetHeight * 0.30f, 2.25f), new Vector3(0.85f, 0.95f, 0.12f), _windowGlowMat);

            if (withSmoke)
            {
                CreateDistantChimneySmoke(house.transform, new Vector3(1.1f, targetHeight * 0.96f, -0.4f));
            }
        }

        private void SpawnBackgroundBarn(Transform parent, Vector2 posXZ, float yaw, int variant, float targetHeight)
        {
            GameObject prefab = (variant % 2 == 0) ? _assets.Barn01Prefab : _assets.Barn02Prefab;
            if (prefab == null) prefab = _assets.Barn01Prefab ?? _assets.Barn02Prefab;
            if (prefab == null) return;

            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                prefab, parent, $"ValleyNeighborBarn_{variant}",
                pos, yaw, targetHeight: targetHeight, addBoxCollider: false, castShadows: true, ySink: 0.35f);
        }

        private void SpawnBackgroundFarmCluster(Transform parent, Vector2 posXZ, float yaw)
        {
            Vector3 center = SampleGround(posXZ.x, posXZ.y);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);

            if (_assets.Fence01Prefab != null)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vector3 fp = SampleGround(center + rot * new Vector3(i * 2.5f, 0f, 0f));
                    VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                        _assets.Fence01Prefab, parent, $"BgFence_{i}", fp, yaw, targetHeight: 1.15f, addBoxCollider: false, castShadows: false, ySink: 0.12f);
                }
            }

            if (_assets.Straw01Prefab != null)
            {
                Vector3 sp = SampleGround(center + rot * new Vector3(2.4f, 0f, 2.2f));
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.Straw01Prefab, parent, "BgStraw", sp, yaw + 25f, targetHeight: 1.05f, addBoxCollider: false, castShadows: false, ySink: 0.10f);
            }

            if (_assets.CartPrefab != null)
            {
                Vector3 cp = SampleGround(center + rot * new Vector3(-2.6f, 0f, 1.9f));
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.CartPrefab, parent, "BgCart", cp, yaw - 30f, targetHeight: 1.35f, addBoxCollider: false, castShadows: false, ySink: 0.10f);
            }
        }

        private void SpawnSpinningWindmill(Transform parent, Vector2 posXZ, float yaw, float towerHeight)
        {
            if (_assets.WindmillTowerPrefab == null) return;

            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            GameObject mill = VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                _assets.WindmillTowerPrefab, parent, "ValleyHeroWindmill_3D",
                pos, yaw, targetHeight: towerHeight, addBoxCollider: false, castShadows: true, ySink: 0.45f);
            if (mill == null) return;

            // Warm lantern window near mill base
            MakePartNoCol(mill.transform, PrimitiveType.Cube, "MillWarmWindow", new Vector3(0f, towerHeight * 0.24f, 2.15f), new Vector3(0.95f, 1.15f, 0.14f), _windowGlowMat);

            if (_assets.WindmillPropellerPrefab == null) return;

            // Measure normalized tower bounds unrotated to mount propeller hub cleanly on upper front face
            Quaternion savedRot = mill.transform.rotation;
            mill.transform.rotation = Quaternion.identity;
            Renderer[] towerRends = mill.GetComponentsInChildren<Renderer>(true);
            Bounds towerBounds = VillageBeautificationAssetConfig.CalculateCombinedBounds(towerRends);
            Transform modelChild = mill.transform.Find("Model");
            float uniformScale = modelChild != null ? modelChild.localScale.x : 1f;

            // Create clean centered pivot hub for rotating blades
            GameObject hub = new GameObject("WindmillBladeHub");
            hub.transform.SetParent(mill.transform, false);
            hub.transform.localPosition = new Vector3(
                0f,
                towerHeight * 0.72f,
                Mathf.Max(1.6f, towerBounds.extents.z * 0.88f));
            hub.transform.localRotation = Quaternion.identity;

            GameObject blades = Instantiate(_assets.WindmillPropellerPrefab, hub.transform);
            blades.name = "Propeller3D";
            blades.transform.localPosition = Vector3.zero;
            blades.transform.localRotation = Quaternion.identity;
            blades.transform.localScale = Vector3.one * uniformScale;

            Collider[] bladeCols = blades.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < bladeCols.Length; i++)
            {
                if (bladeCols[i] != null) Destroy(bladeCols[i]);
            }

            Renderer[] bladeRends = blades.GetComponentsInChildren<Renderer>(true);
            Vector3 spinAxis = Vector3.forward;
            if (bladeRends != null && bladeRends.Length > 0)
            {
                Bounds bb = VillageBeautificationAssetConfig.CalculateCombinedBounds(bladeRends);
                Vector3 localOffset = hub.transform.InverseTransformPoint(bb.center);
                blades.transform.localPosition -= localOffset;

                if (bb.size.x < bb.size.z && bb.size.x < bb.size.y)
                {
                    blades.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                }
                else if (bb.size.y < bb.size.z && bb.size.y < bb.size.x)
                {
                    blades.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

                float maxBladeSpan = Mathf.Max(bb.size.x, Mathf.Max(bb.size.y, bb.size.z));
                float desiredSpan = towerHeight * 0.72f;
                if (maxBladeSpan > 0.01f && (maxBladeSpan < desiredSpan * 0.65f || maxBladeSpan > desiredSpan * 1.45f))
                {
                    float adjust = desiredSpan / maxBladeSpan;
                    blades.transform.localScale *= adjust;
                    Bounds remeasured = VillageBeautificationAssetConfig.CalculateCombinedBounds(bladeRends);
                    blades.transform.localPosition -= hub.transform.InverseTransformPoint(remeasured.center);
                }
            }

            mill.transform.rotation = savedRot;
            _windmillSpinners.Add(hub.transform);
            _windmillSpinAxes.Add(spinAxis);
        }

        private void CreateDistantChimneySmoke(Transform parent, Vector3 localOrigin)
        {
            GameObject psGo = new GameObject("HearthChimneySmoke");
            psGo.transform.SetParent(parent, false);
            psGo.transform.localPosition = localOrigin;

            ParticleSystem ps = psGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = new Color(0.94f, 0.95f, 0.97f, 0.28f);
            main.gravityModifier = -0.02f;
            main.maxParticles = 8;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 1.6f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.18f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            AnimationCurve curve = new AnimationCurve();
            curve.AddKey(0f, 0.55f);
            curve.AddKey(1f, 2.2f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
                Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
                if (pShader != null)
                {
                    Material pm = new Material(pShader);
                    pm.color = new Color(0.95f, 0.96f, 0.98f, 0.30f);
                    psr.sharedMaterial = pm;
                }
            }
        }

        // =========================================================================
        // MERCHANT SHOP, WELL, ORDER BOARD & BARN/SILO 3D MICRO-DETAILS
        // =========================================================================

        private void BuildMerchantAndPlazaMicroDetails()
        {
            if (_assets == null) return;

            GameObject microRoot = new GameObject("Village_3D_MicroDetails");
            microRoot.transform.SetParent(transform, false);

            // 1. Merchant Shop Side-Wall Produce, Crates, Sacks, Milk Pails & Wheelbarrow
            Transform merchantTf = ResolveStationTransform(WorldStationKind.MerchantShop);
            if (merchantTf != null)
            {
                float shopYaw = merchantTf.eulerAngles.y;

                TrySpawnMicroProp(microRoot.transform, _assets.VegetableCratePrefab, "MerchantCrateA",
                    merchantTf.TransformPoint(new Vector3(-2.75f, 0f, 0.85f)), shopYaw + 14f, 0.62f, addCol: true);
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "MerchantSackA",
                    merchantTf.TransformPoint(new Vector3(-2.85f, 0f, 0.05f)), shopYaw - 18f, 0.78f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "MerchantSackB",
                    merchantTf.TransformPoint(new Vector3(-2.55f, 0f, -0.58f)), shopYaw + 26f, 0.72f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.MilkPailPrefab, "MerchantMilkPail",
                    merchantTf.TransformPoint(new Vector3(-2.52f, 0f, 1.48f)), shopYaw + 35f, 0.44f, addCol: false);

                TrySpawnMicroProp(microRoot.transform, _assets.WheelbarrowPrefab, "MerchantWheelbarrow",
                    merchantTf.TransformPoint(new Vector3(2.85f, 0f, 0.65f)), shopYaw - 42f, 0.86f, addCol: true);
                TrySpawnMicroProp(microRoot.transform, _assets.RaisedGardenBedPrefab, "MerchantFlowerBed",
                    merchantTf.TransformPoint(new Vector3(2.75f, 0f, -0.85f)), shopYaw + 8f, 0.65f, addCol: true);
                TrySpawnMicroProp(microRoot.transform, _assets.FirewoodPrefab, "MerchantFirewood",
                    merchantTf.TransformPoint(new Vector3(-1.35f, 0f, -2.25f)), shopYaw + 10f, 0.68f, addCol: false);
            }

            // 2. Village Well Surroundings (milk pail, rustic garden ornament & flower planter)
            Vector3 wellPos = ResolveWellPosition();
            TrySpawnMicroProp(microRoot.transform, _assets.MilkPailPrefab, "WellWaterPail",
                wellPos + new Vector3(1.18f, 0f, -0.78f), 28f, 0.44f, addCol: false);
            TrySpawnMicroProp(microRoot.transform, _assets.GardenOrnamentPrefab, "WellGardenOrnament",
                wellPos + new Vector3(-1.45f, 0f, 0.85f), -35f, 0.78f, addCol: false);
            TrySpawnMicroProp(microRoot.transform, _assets.RaisedGardenBedPrefab, "WellFlowerBed",
                wellPos + new Vector3(-1.65f, 0f, -1.35f), 22f, 0.64f, addCol: true);

            // 3. Order Board Side Props (sack & produce crate)
            Transform boardTf = ResolveStationTransform(WorldStationKind.OrderBoard);
            if (boardTf != null)
            {
                float bYaw = boardTf.eulerAngles.y;
                TrySpawnMicroProp(microRoot.transform, _assets.VegetableCratePrefab, "OrderBoardCrate",
                    boardTf.TransformPoint(new Vector3(1.32f, 0f, -0.10f)), bYaw + 18f, 0.58f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "OrderBoardSack",
                    boardTf.TransformPoint(new Vector3(-1.28f, 0f, -0.15f)), bYaw - 22f, 0.74f, addCol: false);
            }

            // 4. Silo & Barn Cozy Farmyard Edges (hay bales, parked wooden cart, firewood & friendly scarecrow)
            Vector3 siloPos = ResolveStationPosition(WorldStationKind.FarmSilo, new Vector3(-8.25f, 0f, 8.25f));
            TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "SiloGrainSackA",
                siloPos + new Vector3(-2.35f, 0f, -1.15f), 32f, 0.80f, addCol: false);
            TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "SiloGrainSackB",
                siloPos + new Vector3(-2.65f, 0f, -0.45f), -18f, 0.72f, addCol: false);
            TrySpawnMicroProp(microRoot.transform, _assets.CartPrefab, "SiloHarvestCart",
                siloPos + new Vector3(-3.35f, 0f, 1.35f), 68f, 1.25f, addCol: true);

            Vector3 barnPos = ResolveStationPosition(WorldStationKind.FarmBarn, new Vector3(-13.5f, 0f, 1.5f));
            TrySpawnMicroProp(microRoot.transform, _assets.Straw01Prefab, "BarnStrawA",
                barnPos + new Vector3(2.85f, 0f, 3.65f), 22f, 0.92f, addCol: true);
            TrySpawnMicroProp(microRoot.transform, _assets.Straw02Prefab, "BarnStrawB",
                barnPos + new Vector3(3.65f, 0f, 2.95f), -30f, 0.84f, addCol: false);
            TrySpawnMicroProp(microRoot.transform, _assets.FirewoodPrefab, "BarnFirewood",
                barnPos + new Vector3(-2.55f, 0f, 3.40f), 15f, 0.72f, addCol: false);

            // Friendly rustic Scarecrow watching over the starter farm edge (outside soil plot grid!)
            TrySpawnMicroProp(microRoot.transform, _assets.ScarecrowPrefab, "StarterFarmScarecrow",
                new Vector3(-4.85f, 0f, 4.95f), 115f, 1.92f, addCol: true);
        }

        private void TrySpawnMicroProp(
            Transform parent,
            GameObject prefab,
            string propName,
            Vector3 worldPos,
            float yaw,
            float targetHeight,
            bool addCol)
        {
            if (prefab == null) return;
            if (IsNearSoilPlot(worldPos, 1.35f)) return;

            Vector3 grounded = SampleGround(worldPos.x, worldPos.z);
            VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                prefab, parent, propName, grounded, yaw,
                targetHeight: targetHeight,
                addBoxCollider: addCol,
                castShadows: false,
                ySink: 0.02f);
        }

        // =========================================================================
        // DYNAMIC DUSK-TO-DAWN WINDOW LIGHTING
        // =========================================================================

        private void UpdateEveningLighting(bool force)
        {
            TimeManager tm = TimeManager.Instance;
            float hour = tm != null ? (tm.Hour + tm.Minute / 60f) : 10f;
            float nightFactor = ComputeNightGlowFactor(hour);

            if (!force && Mathf.Abs(nightFactor - _currentNightFactor) < 0.015f)
            {
                return;
            }
            _currentNightFactor = nightFactor;

            if (_windowGlowMat != null && _windowGlowMat.HasProperty("_EmissionColor"))
            {
                _windowGlowMat.EnableKeyword("_EMISSION");
                float wem = Mathf.Lerp(0.05f, 2.2f, nightFactor);
                _windowGlowMat.SetColor("_EmissionColor", new Color(1.0f, 0.80f, 0.38f) * wem);
            }
        }

        private static float ComputeNightGlowFactor(float hour)
        {
            if (hour >= 19.5f || hour <= 5.5f) return 1.0f;
            if (hour >= 17.5f && hour < 19.5f) return Mathf.SmoothStep(0f, 1f, (hour - 17.5f) / 2.0f);
            if (hour > 5.5f && hour <= 7.0f) return Mathf.SmoothStep(1f, 0f, (hour - 5.5f) / 1.5f);
            return 0f;
        }

        // =========================================================================
        // LANDMARK RESOLUTION & GEOMETRY HELPERS
        // =========================================================================

        private static Vector3 ResolveWellPosition()
        {
            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null && stations[i].StationKind == WorldStationKind.WaterWell)
                {
                    return stations[i].transform.position;
                }
            }
            GameObject well = GameObject.Find("well");
            return well != null ? well.transform.position : new Vector3(-2.5f, 0f, 11.5f);
        }

        private static Vector3 ResolveStationPosition(WorldStationKind kind, Vector3 fallback)
        {
            Transform t = ResolveStationTransform(kind);
            return t != null ? t.position : fallback;
        }

        private static Transform ResolveStationTransform(WorldStationKind kind)
        {
            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                WorldStationInteractable st = stations[i];
                if (st == null || st.StationKind != kind) continue;
                if (kind == WorldStationKind.MerchantShop && string.Equals(st.gameObject.name, "Pointer", System.StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                return st.transform;
            }
            return null;
        }

        private static bool IsNearSoilPlot(Vector3 worldPos, float minClearance)
        {
            if (worldPos.x >= -3.85f && worldPos.x <= 0.85f && worldPos.z >= 2.05f && worldPos.z <= 5.45f)
            {
                return true;
            }

            float minSq = minClearance * minClearance;
            FarmSoilPlot[] plots = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < plots.Length; i++)
            {
                if (plots[i] == null) continue;
                Vector3 pp = plots[i].transform.position;
                float dx = pp.x - worldPos.x;
                float dz = pp.z - worldPos.z;
                if ((dx * dx + dz * dz) < minSq) return true;
            }
            return false;
        }

        private static Vector3 SampleGround(Vector3 worldPos) => SampleGround(worldPos.x, worldPos.z);

        private static Vector3 SampleGround(float x, float z)
        {
            Vector3 probe = new Vector3(x, 40f, z);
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

        private static Transform MakePartNoCol(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                if (mat != null) r.sharedMaterial = mat;
                if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return go.transform;
        }
    }
}
