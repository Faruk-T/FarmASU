using System.Collections;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarmASU.Environment
{
    /// <summary>
    /// Places handcrafted 3D micro-details around key starter farmstead landmarks
    /// (Merchant Shop, Village Well, Order Board, Silo & Barn) without encroaching on soil plots.
    /// </summary>
    public class VillageBeautificationController : MonoBehaviour
    {
        public static VillageBeautificationController Instance { get; private set; }

        private VillageBeautificationAssetConfig _assets;
        private bool _builtAll;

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

            BuildMerchantAndPlazaMicroDetails();
            InteractiveGrassSystem.NotifyObstaclesChanged();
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

            // 4. Silo & Barn Cozy Farmyard Edges (positioned safely OUTSIDE actual building bounds!)
            Transform siloTf = ResolveStationTransform(WorldStationKind.FarmSilo);
            if (siloTf != null && VillageBeautificationAssetConfig.TryGetObjectWorldBounds(siloTf.gameObject, out Bounds siloB))
            {
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "SiloGrainSackA",
                    new Vector3(siloB.min.x - 1.25f, 0f, siloB.center.z - 0.65f), 32f, 0.80f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "SiloGrainSackB",
                    new Vector3(siloB.min.x - 1.55f, 0f, siloB.center.z + 0.15f), -18f, 0.72f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.CartPrefab, "SiloHarvestCart",
                    new Vector3(siloB.min.x - 2.35f, 0f, siloB.max.z + 0.95f), 68f, 1.25f, addCol: true);
            }

            Transform barnTf = ResolveStationTransform(WorldStationKind.FarmBarn);
            if (barnTf != null && VillageBeautificationAssetConfig.TryGetObjectWorldBounds(barnTf.gameObject, out Bounds barnB))
            {
                // Place hay bales & firewood strictly outside the Barn's real exterior walls (never inside!)
                GameObject hayA = TrySpawnMicroProp(microRoot.transform, _assets.Straw01Prefab, "BarnStrawA",
                    new Vector3(barnB.max.x + 1.45f, 0f, barnB.max.z + 1.15f), 22f, 0.92f, addCol: true);
                ClearableHayBaleInteractable.AttachTo(hayA);

                GameObject hayB = TrySpawnMicroProp(microRoot.transform, _assets.Straw02Prefab, "BarnStrawB",
                    new Vector3(barnB.max.x + 2.35f, 0f, barnB.max.z + 0.45f), -30f, 0.84f, addCol: true);
                ClearableHayBaleInteractable.AttachTo(hayB);

                TrySpawnMicroProp(microRoot.transform, _assets.FirewoodPrefab, "BarnFirewood",
                    new Vector3(barnB.center.x - 1.2f, 0f, barnB.max.z + 1.35f), 15f, 0.72f, addCol: false);
            }

            // Friendly rustic Scarecrow watching over the starter farm edge (outside soil plot grid & buildings!)
            TrySpawnMicroProp(microRoot.transform, _assets.ScarecrowPrefab, "StarterFarmScarecrow",
                new Vector3(-4.85f, 0f, 4.95f), 115f, 1.92f, addCol: true);
        }

        private GameObject TrySpawnMicroProp(
            Transform parent,
            GameObject prefab,
            string propName,
            Vector3 worldPos,
            float yaw,
            float targetHeight,
            bool addCol)
        {
            if (prefab == null) return null;
            if (IsNearSoilPlot(worldPos, 1.35f)) return null;
            if (VillageBeautificationAssetConfig.IsPointInsideAnyBuilding(worldPos, padding: 0.95f)) return null;

            Vector3 grounded = SampleGround(worldPos.x, worldPos.z);
            return VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                prefab, parent, propName, grounded, yaw,
                targetHeight: targetHeight,
                addBoxCollider: addCol,
                castShadows: false,
                ySink: 0.02f);
        }

        // =========================================================================
        // LANDMARK RESOLUTION & GROUND SAMPLING HELPERS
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

        private static Vector3 SampleGround(float x, float z)
        {
            Vector3 probe = new Vector3(x, 40f, z);
            SoilPlotPlacer.SampleGroundPointAndNormal(probe, out Vector3 grounded, out _);
            return grounded;
        }
    }
}
