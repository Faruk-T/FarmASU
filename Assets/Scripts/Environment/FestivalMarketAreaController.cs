using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Economy;
using FarmASU.Farming;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Environment
{
    /// <summary>
    /// Interactable trigger placed on each Festival Market stall.
    /// Pressing [E] opens the discounted FestivalMarketShopUI.
    /// </summary>
    public class FestivalMarketStallInteractable : MonoBehaviour, IInteractable
    {
        public string StallTitle { get; private set; } = "Festival Pazarı";
        public int StallIndex { get; private set; }

        public string InteractionPrompt => $"{StallTitle} — %45'e Varan İndirim!";

        public void Configure(string stallTitle, int stallIndex = 0)
        {
            StallTitle = string.IsNullOrEmpty(stallTitle) ? "Festival Pazarı" : stallTitle;
            StallIndex = Mathf.Clamp(stallIndex, 0, 2);
        }

        public bool CanInteract(GameObject interactor)
        {
            return FestivalMarketAreaController.IsMarketOpen;
        }

        public void Interact(GameObject interactor)
        {
            if (!FestivalMarketAreaController.IsMarketOpen) return;
            FestivalMarketShopUI ui = FestivalMarketShopUI.EnsureCreated();
            if (ui == null) return;
            ui.SetActiveStall(StallIndex, StallTitle);
            if (UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(ui);
            }
            else
            {
                ui.Open();
            }
        }
    }

    /// <summary>
    /// Phase 2 Faraway Festival Bazaar ("Köy Dışı Festival Pazarı"):
    /// - Spawns a lively, warmly illuminated 3-stall rustic Turkish festival square ~58m southwest
    ///   of the starter village whenever a Village Festival is active.
    /// - Features: Grand timber entrance archway with glowing lanterns & fire braziers, crisscrossing
    ///   emissive fairy light garlands & swaying colorful bunting flags, woven red/gold plaza carpets,
    ///   abundant 3D produce displays (apples, pumpkins, bread, cheese, honey jars, planks, sacks),
    ///   a flickering central stone firepit with rising sparks, 3 stall vendors, and 4 strolling festival shoppers!
    /// </summary>
    public class FestivalMarketAreaController : MonoBehaviour
    {
        public static FestivalMarketAreaController Instance { get; private set; }

        // Faraway southwest valley clearing (~58m from village center (-3, +6)) — great Farm Truck drive!
        public static readonly Vector3 MarketWorldXZ = new Vector3(-42f, 0f, -38f);

        public static bool IsMarketOpen =>
            Instance != null && Instance._bazaarRoot != null && Instance._bazaarRoot.activeSelf;

        public static Vector3 MarketWorldPosition =>
            Instance != null && Instance._bazaarRoot != null
                ? Instance._bazaarRoot.transform.position
                : MarketWorldXZ;

        private struct StrollingShopper
        {
            public Transform Root;
            public Vector3 CenterLocal;
            public float Radius;
            public float Speed;
            public float Phase;
            public float BobSpeed;
        }

        private GameObject _bazaarRoot;
        private readonly List<Transform> _vendorTransforms = new List<Transform>();
        private readonly List<StrollingShopper> _shoppers = new List<StrollingShopper>();
        private readonly List<Light> _steadyLights = new List<Light>();
        private readonly List<Light> _flickerFireLights = new List<Light>();
        private readonly List<Transform> _swayingFlags = new List<Transform>();
        private Transform _cachedPlayerTransform;
        private float _animTime;

        public static FestivalMarketAreaController EnsureInstance()
        {
            if (Instance != null) return Instance;

            FestivalMarketAreaController existing = FindAnyObjectByType<FestivalMarketAreaController>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[FestivalMarketAreaController]");
            Instance = go.AddComponent<FestivalMarketAreaController>();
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
        }

        private void Start()
        {
            VillageEventManager ev = VillageEventManager.EnsureInstance();
            if (ev != null)
            {
                ev.OnActiveFestivalChanged -= HandleFestivalChanged;
                ev.OnActiveFestivalChanged += HandleFestivalChanged;
                HandleFestivalChanged(ev.ActiveFestival);
            }
        }

        private void OnDestroy()
        {
            if (VillageEventManager.Instance != null)
            {
                VillageEventManager.Instance.OnActiveFestivalChanged -= HandleFestivalChanged;
            }
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsMarketOpen) return;

            _animTime += Time.deltaTime;

            Transform playerTf = null;
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
            {
                playerTf = FarmTruckVehicleController.ActiveTruck.transform;
            }
            else
            {
                if (_cachedPlayerTransform == null)
                {
                    PlayerController pc = FindAnyObjectByType<PlayerController>();
                    if (pc != null) _cachedPlayerTransform = pc.transform;
                }
                playerTf = _cachedPlayerTransform;
            }

            // 1. Lively stall vendors waving/bobbing and facing player
            for (int i = 0; i < _vendorTransforms.Count; i++)
            {
                Transform v = _vendorTransforms[i];
                if (v == null) continue;
                Vector3 lp = v.localPosition;
                v.localPosition = new Vector3(lp.x, Mathf.Abs(Mathf.Sin(_animTime * 2.8f + i * 1.4f)) * 0.055f, lp.z);

                if (playerTf != null)
                {
                    Vector3 look = playerTf.position - v.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.2f && look.sqrMagnitude < 480f)
                    {
                        Quaternion target = Quaternion.LookRotation(look.normalized, Vector3.up);
                        v.rotation = Quaternion.Slerp(v.rotation, target, Time.deltaTime * 3.8f);
                    }
                }
            }

            // 2. Bustling festival shoppers strolling happily around the firepit & stalls
            for (int i = 0; i < _shoppers.Count; i++)
            {
                StrollingShopper s = _shoppers[i];
                if (s.Root == null) continue;

                float angle = _animTime * s.Speed + s.Phase;
                float nextAngle = angle + 0.15f;
                Vector3 curLocal = s.CenterLocal + new Vector3(Mathf.Cos(angle) * s.Radius, 0f, Mathf.Sin(angle) * s.Radius);
                Vector3 nextLocal = s.CenterLocal + new Vector3(Mathf.Cos(nextAngle) * s.Radius, 0f, Mathf.Sin(nextAngle) * s.Radius);

                Vector3 worldPos = _bazaarRoot.transform.TransformPoint(curLocal);
                SoilPlotPlacer.SampleGroundPointAndNormal(worldPos, out Vector3 grounded, out _);
                float bounce = Mathf.Abs(Mathf.Sin(_animTime * s.BobSpeed + s.Phase)) * 0.07f;
                s.Root.position = grounded + Vector3.up * bounce;

                Vector3 worldNext = _bazaarRoot.transform.TransformPoint(nextLocal);
                Vector3 dir = worldNext - worldPos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 0.001f)
                {
                    s.Root.rotation = Quaternion.Slerp(s.Root.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), Time.deltaTime * 5f);
                }
            }

            // 3. Gently swaying festival bunting flags
            for (int i = 0; i < _swayingFlags.Count; i++)
            {
                Transform fl = _swayingFlags[i];
                if (fl == null) continue;
                float sway = Mathf.Sin(_animTime * 3.2f + i * 0.65f) * 14f;
                fl.localRotation = Quaternion.Euler(sway, 0f, 45f);
            }

            // 4. Warm steady bazaar lights (brighter at dusk/night, still warmly glowing during day)
            TimeManager tm = TimeManager.Instance;
            float hour = tm != null ? tm.Hour + tm.Minute / 60f : 12f;
            bool duskOrNight = hour >= 16.5f || hour < 7.0f;
            float steadyTarget = duskOrNight ? 5.2f : 1.85f;
            for (int i = 0; i < _steadyLights.Count; i++)
            {
                if (_steadyLights[i] != null)
                {
                    _steadyLights[i].intensity = Mathf.Lerp(_steadyLights[i].intensity, steadyTarget, Time.deltaTime * 2.5f);
                }
            }

            // 5. Animated flickering campfire & entrance brazier firelights
            float fireBase = duskOrNight ? 6.5f : 3.2f;
            for (int i = 0; i < _flickerFireLights.Count; i++)
            {
                if (_flickerFireLights[i] != null)
                {
                    float flicker = Mathf.Sin(_animTime * 11.5f + i * 2.1f) * 0.65f + Mathf.Cos(_animTime * 18.3f + i) * 0.35f;
                    _flickerFireLights[i].intensity = Mathf.Max(1.0f, fireBase + flicker);
                }
            }
        }

        private void HandleFestivalChanged(VillageFestivalKind kind)
        {
            if (kind == VillageFestivalKind.None)
            {
                if (_bazaarRoot != null) _bazaarRoot.SetActive(false);
                return;
            }

            if (_bazaarRoot == null)
            {
                BuildFestivalBazaar3D();
            }

            _bazaarRoot.SetActive(true);
            FestivalMarketShopUI.EnsureCreated()?.ResetStockForNewFestival(kind);
        }

        // =========================================================================
        // RICH 3D LIVELY & ILLUMINATED FESTIVAL BAZAAR
        // =========================================================================

        private void BuildFestivalBazaar3D()
        {
            SoilPlotPlacer.SampleGroundPointAndNormal(MarketWorldXZ, out Vector3 groundedCenter, out _);

            _bazaarRoot = new GameObject("FestivalMarketBazaar_3D");
            _bazaarRoot.transform.SetParent(transform, false);
            _bazaarRoot.transform.position = groundedCenter;
            _bazaarRoot.transform.rotation = Quaternion.Euler(0f, 42f, 0f);

            _vendorTransforms.Clear();
            _shoppers.Clear();
            _steadyLights.Clear();
            _flickerFireLights.Clear();
            _swayingFlags.Clear();

            // Shared Rich Materials (URP Lit + Vibrant Emissive Festival Glows)
            Material darkWood = CreateLitMat(new Color32(82, 48, 24, 255));
            Material warmWood = CreateLitMat(new Color32(146, 98, 52, 255));
            Material crateWood = CreateLitMat(new Color32(184, 136, 76, 255));
            Material stoneMat = CreateLitMat(new Color32(126, 122, 114, 255));
            Material ironMat = CreateLitMat(new Color32(46, 46, 52, 255));
            Material creamFabric = CreateLitMat(new Color32(252, 240, 212, 255));
            Material crimsonFabric = CreateLitMat(new Color32(198, 42, 36, 255));
            Material emeraldFabric = CreateLitMat(new Color32(38, 138, 68, 255));
            Material royalBlueFabric = CreateLitMat(new Color32(42, 102, 184, 255));
            Material goldFabric = CreateLitMat(new Color32(244, 188, 46, 255));
            Material carpetRed = CreateLitMat(new Color32(158, 34, 34, 255));
            Material carpetGold = CreateLitMat(new Color32(222, 174, 62, 255));

            // Glowing Emissive Materials (always luminous day & night!)
            Material glowWarmGold = CreateEmissiveMat(new Color(1.0f, 0.88f, 0.45f), new Color(2.8f, 2.0f, 0.65f));
            Material glowCoralRed = CreateEmissiveMat(new Color(1.0f, 0.42f, 0.25f), new Color(2.6f, 0.95f, 0.35f));
            Material glowTurquoise = CreateEmissiveMat(new Color(0.35f, 0.92f, 0.98f), new Color(0.6f, 2.2f, 2.4f));
            Material glowFireCore = CreateEmissiveMat(new Color(1.0f, 0.62f, 0.14f), new Color(3.6f, 1.8f, 0.25f));
            Material[] bulbGlowMats = { glowWarmGold, glowCoralRed, glowWarmGold, glowTurquoise };
            Material[] flagMats = { crimsonFabric, goldFabric, emeraldFabric, royalBlueFabric, creamFabric };

            // 1. Cozy Woven Bazaar Plaza Rugs & Wooden Deck Strips
            BuildBazaarPlazaRugs(_bazaarRoot.transform, carpetRed, carpetGold, warmWood);

            // 2. Grand Festival Entrance Archway with Sign, Hanging Lanterns & Flaming Braziers
            BuildEntranceArchway(_bazaarRoot.transform, darkWood, warmWood, ironMat, crimsonFabric, goldFabric, glowWarmGold, glowFireCore);

            // 3. 3 Richly Decorated Market Stalls with Abundant 3D Goods & Under-Canopy Lights
            BuildStall(_bazaarRoot.transform, "Stall_Seeds", new Vector3(-5.2f, 0f, 2.2f), 26f,
                "Tohum & Meyve Tezgahı", 0, darkWood, warmWood, crateWood, crimsonFabric, creamFabric, glowWarmGold,
                new Color32(184, 52, 42, 255), new Color32(238, 202, 114, 255));

            BuildStall(_bazaarRoot.transform, "Stall_Center", new Vector3(0f, 0f, 4.0f), 0f,
                "Fırın, Bal & Peynir Tezgahı", 1, darkWood, warmWood, crateWood, emeraldFabric, creamFabric, glowWarmGold,
                new Color32(38, 128, 86, 255), new Color32(248, 212, 122, 255));

            BuildStall(_bazaarRoot.transform, "Stall_Materials", new Vector3(5.2f, 0f, 2.2f), -26f,
                "Marangoz & Yem Tezgahı", 2, darkWood, warmWood, crateWood, royalBlueFabric, creamFabric, glowWarmGold,
                new Color32(54, 98, 168, 255), new Color32(226, 190, 108, 255));

            // 4. 4 Tall Glowing Lantern Posts Forming a Bright Lit Perimeter
            Vector3 postFL = new Vector3(-7.4f, 0f, -3.2f);
            Vector3 postFR = new Vector3( 7.4f, 0f, -3.2f);
            Vector3 postBL = new Vector3(-7.8f, 0f,  4.4f);
            Vector3 postBR = new Vector3( 7.8f, 0f,  4.4f);
            BuildLanternPost(_bazaarRoot.transform, "Lantern_FL", postFL, darkWood, ironMat, glowWarmGold);
            BuildLanternPost(_bazaarRoot.transform, "Lantern_FR", postFR, darkWood, ironMat, glowWarmGold);
            BuildLanternPost(_bazaarRoot.transform, "Lantern_BL", postBL, darkWood, ironMat, glowCoralRed);
            BuildLanternPost(_bazaarRoot.transform, "Lantern_BR", postBR, darkWood, ironMat, glowCoralRed);

            // 5. Crisscrossing Overhead Fairy Light Garlands + Swaying Colorful Bunting Flags!
            BuildStringLightsAndFlags(_bazaarRoot.transform, postFL + Vector3.up * 4.1f, postFR + Vector3.up * 4.1f, 15, darkWood, bulbGlowMats, flagMats);
            BuildStringLightsAndFlags(_bazaarRoot.transform, postFL + Vector3.up * 4.1f, postBL + Vector3.up * 4.1f, 10, darkWood, bulbGlowMats, flagMats);
            BuildStringLightsAndFlags(_bazaarRoot.transform, postFR + Vector3.up * 4.1f, postBR + Vector3.up * 4.1f, 10, darkWood, bulbGlowMats, flagMats);
            BuildStringLightsAndFlags(_bazaarRoot.transform, postBL + Vector3.up * 4.1f, postBR + Vector3.up * 4.1f, 14, darkWood, bulbGlowMats, flagMats);
            // Diagonal crisscrossing fairy-light canopy right over the festival square!
            BuildStringLightsAndFlags(_bazaarRoot.transform, postFL + Vector3.up * 4.2f, postBR + Vector3.up * 4.2f, 16, darkWood, bulbGlowMats, flagMats);
            BuildStringLightsAndFlags(_bazaarRoot.transform, postFR + Vector3.up * 4.2f, postBL + Vector3.up * 4.2f, 16, darkWood, bulbGlowMats, flagMats);

            // 6. Central Cozy Stone Festival Firepit with Flickering Firelight & Rising Sparks
            BuildCentralFirepit(_bazaarRoot.transform, new Vector3(0f, 0f, -0.4f), stoneMat, darkWood, glowFireCore);

            // 7. Decorative Hay Bales, Barrels & Flower Planters around the Square
            BuildSideDecorProps(_bazaarRoot.transform, warmWood, crateWood, goldFabric, crimsonFabric, emeraldFabric);

            // 8. 4 Lively Strolling Festival Shoppers walking between the firepit & stalls
            SpawnStrollingShoppers(_bazaarRoot.transform);

            // 9. Floating Golden Festival Fireflies / Warm Ambient Sparkles visible from afar!
            BuildBazaarAmbientSparkles(_bazaarRoot.transform);
        }

        private void BuildBazaarPlazaRugs(Transform parent, Material carpetRed, Material carpetGold, Material woodDeck)
        {
            // Grounded warm festival runner leading from entrance archway to the central firepit
            GameObject runner = new GameObject("FestivalRunnerRug");
            runner.transform.SetParent(parent, false);
            runner.transform.localPosition = new Vector3(0f, 0f, -1.5f);
            SoilPlotPlacer.SampleGroundPointAndNormal(runner.transform.position, out Vector3 gPos, out Vector3 gNorm);
            runner.transform.position = gPos + Vector3.up * 0.03f;
            runner.transform.up = gNorm;

            CreatePart(runner.transform, "RugBorder", PrimitiveType.Cube, Vector3.zero, new Vector3(3.4f, 0.04f, 7.2f), carpetGold);
            CreatePart(runner.transform, "RugInner", PrimitiveType.Cube, new Vector3(0f, 0.015f, 0f), new Vector3(2.9f, 0.04f, 6.6f), carpetRed);

            // Cozy woven plaza circle around firepit
            CreatePart(runner.transform, "CenterRingOuter", PrimitiveType.Cylinder, new Vector3(0f, 0.005f, 1.1f), new Vector3(6.8f, 0.02f, 6.8f), woodDeck);
            CreatePart(runner.transform, "CenterRingInner", PrimitiveType.Cylinder, new Vector3(0f, 0.015f, 1.1f), new Vector3(5.9f, 0.02f, 5.9f), carpetRed);
        }

        private void BuildEntranceArchway(
            Transform parent,
            Material darkWood,
            Material warmWood,
            Material ironMat,
            Material crimson,
            Material gold,
            Material glowGold,
            Material glowFire)
        {
            GameObject arch = new GameObject("FestivalEntranceArchway");
            arch.transform.SetParent(parent, false);
            arch.transform.localPosition = new Vector3(0f, 0f, -4.8f);
            SoilPlotPlacer.SampleGroundPointAndNormal(arch.transform.position, out Vector3 grounded, out _);
            arch.transform.position = grounded;

            // Tall carved twin pillars
            CreatePart(arch.transform, "ArchPillarL", PrimitiveType.Cylinder, new Vector3(-3.2f, 2.3f, 0f), new Vector3(0.32f, 2.3f, 0.32f), darkWood, keepCollider: true);
            CreatePart(arch.transform, "ArchPillarR", PrimitiveType.Cylinder, new Vector3( 3.2f, 2.3f, 0f), new Vector3(0.32f, 2.3f, 0.32f), darkWood, keepCollider: true);

            // Overhead beam & pitched decorative festival roof crest
            CreatePart(arch.transform, "CrossBeam", PrimitiveType.Cube, new Vector3(0f, 4.4f, 0f), new Vector3(7.4f, 0.36f, 0.36f), darkWood);
            CreatePart(arch.transform, "SignBacking", PrimitiveType.Cube, new Vector3(0f, 4.95f, 0f), new Vector3(5.6f, 0.92f, 0.20f), crimson);
            CreatePart(arch.transform, "SignTrim", PrimitiveType.Cube, new Vector3(0f, 4.95f, 0f), new Vector3(5.85f, 1.06f, 0.14f), gold);

            // Glowing overhead lanterns suspended under the archway beam
            for (int i = -2; i <= 2; i++)
            {
                float lx = i * 1.15f;
                CreatePart(arch.transform, $"ArchChain_{i}", PrimitiveType.Cylinder, new Vector3(lx, 4.05f, 0f), new Vector3(0.03f, 0.22f, 0.03f), ironMat);
                CreatePart(arch.transform, $"ArchLantern_{i}", PrimitiveType.Sphere, new Vector3(lx, 3.74f, 0f), new Vector3(0.32f, 0.40f, 0.32f), glowGold);
            }

            // Warm spotlight-feel Point Light in the center of the archway
            _steadyLights.Add(CreatePointLight(arch.transform, new Vector3(0f, 3.7f, 0f), new Color(1.0f, 0.80f, 0.40f), 16f, 2.2f));

            // Twin Flaming Braziers flanking the entrance!
            BuildBrazier(arch.transform, "BrazierL", new Vector3(-4.1f, 0f, -0.3f), ironMat, glowFire);
            BuildBrazier(arch.transform, "BrazierR", new Vector3( 4.1f, 0f, -0.3f), ironMat, glowFire);
        }

        private void BuildBrazier(Transform parent, string name, Vector3 localPos, Material ironMat, Material glowFire)
        {
            GameObject b = new GameObject(name);
            b.transform.SetParent(parent, false);
            b.transform.localPosition = localPos;
            SoilPlotPlacer.SampleGroundPointAndNormal(b.transform.position, out Vector3 grounded, out _);
            b.transform.position = grounded;

            CreatePart(b.transform, "Stand", PrimitiveType.Cylinder, new Vector3(0f, 0.58f, 0f), new Vector3(0.24f, 0.58f, 0.24f), ironMat, keepCollider: true);
            CreatePart(b.transform, "Bowl", PrimitiveType.Cylinder, new Vector3(0f, 1.18f, 0f), new Vector3(0.68f, 0.18f, 0.68f), ironMat);
            CreatePart(b.transform, "FlameCore", PrimitiveType.Sphere, new Vector3(0f, 1.44f, 0f), new Vector3(0.42f, 0.52f, 0.42f), glowFire);
            _flickerFireLights.Add(CreatePointLight(b.transform, new Vector3(0f, 1.75f, 0f), new Color(1.0f, 0.56f, 0.18f), 13f, 3.5f));
            SpawnRisingEmbers(b.transform, new Vector3(0f, 1.45f, 0f), 0.18f, 1.2f);
        }

        private void BuildCentralFirepit(Transform parent, Vector3 localPos, Material stoneMat, Material woodMat, Material glowFire)
        {
            GameObject fp = new GameObject("FestivalCentralFirepit");
            fp.transform.SetParent(parent, false);
            fp.transform.localPosition = localPos;
            SoilPlotPlacer.SampleGroundPointAndNormal(fp.transform.position, out Vector3 grounded, out _);
            fp.transform.position = grounded;

            // Stone ring (10 stones)
            for (int i = 0; i < 10; i++)
            {
                float a = (i / 10f) * Mathf.PI * 2f;
                CreatePart(fp.transform, $"Stone_{i}", PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(a) * 0.95f, 0.20f, Mathf.Sin(a) * 0.95f),
                    new Vector3(0.46f, 0.34f, 0.46f), stoneMat);
            }

            // Crossed firewood logs + bright glowing fire core
            GameObject log1 = CreatePart(fp.transform, "Log1", PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0f), new Vector3(0.18f, 0.65f, 0.18f), woodMat);
            log1.transform.localRotation = Quaternion.Euler(78f, 25f, 0f);
            GameObject log2 = CreatePart(fp.transform, "Log2", PrimitiveType.Cylinder, new Vector3(0f, 0.24f, 0f), new Vector3(0.18f, 0.65f, 0.18f), woodMat);
            log2.transform.localRotation = Quaternion.Euler(78f, 115f, 0f);

            CreatePart(fp.transform, "FireCoreMain", PrimitiveType.Sphere, new Vector3(0f, 0.52f, 0f), new Vector3(0.66f, 0.78f, 0.66f), glowFire);
            CreatePart(fp.transform, "FireCoreTip", PrimitiveType.Sphere, new Vector3(0.08f, 0.92f, -0.05f), new Vector3(0.36f, 0.48f, 0.36f), glowFire);

            _flickerFireLights.Add(CreatePointLight(fp.transform, new Vector3(0f, 1.35f, 0f), new Color(1.0f, 0.62f, 0.22f), 20f, 4.5f));
            SpawnRisingEmbers(fp.transform, new Vector3(0f, 0.65f, 0f), 0.30f, 2.0f);
        }

        private void BuildStall(
            Transform parent,
            string name,
            Vector3 localPos,
            float localYaw,
            string stallLabel,
            int themeIndex,
            Material darkWood,
            Material counterWood,
            Material crateWood,
            Material canopyColorA,
            Material canopyColorB,
            Material glowGold,
            Color32 vendorTunic,
            Color32 vendorHat)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = localPos;
            stall.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            SoilPlotPlacer.SampleGroundPointAndNormal(stall.transform.position, out Vector3 grounded, out _);
            stall.transform.position = grounded;

            // Counter base, tabletop & front decorative valance skirt
            CreatePart(stall.transform, "CounterBase", PrimitiveType.Cube, new Vector3(0f, 0.52f, 0f), new Vector3(3.6f, 1.04f, 1.25f), counterWood, keepCollider: true);
            CreatePart(stall.transform, "CounterTop", PrimitiveType.Cube, new Vector3(0f, 1.08f, 0.06f), new Vector3(3.85f, 0.11f, 1.45f), darkWood);
            CreatePart(stall.transform, "FrontApron", PrimitiveType.Cube, new Vector3(0f, 0.62f, -0.64f), new Vector3(3.55f, 0.62f, 0.04f), canopyColorA);

            // 4 Timber posts
            CreatePart(stall.transform, "PostFL", PrimitiveType.Cube, new Vector3(-1.72f, 1.48f, -0.54f), new Vector3(0.16f, 2.96f, 0.16f), darkWood);
            CreatePart(stall.transform, "PostFR", PrimitiveType.Cube, new Vector3( 1.72f, 1.48f, -0.54f), new Vector3(0.16f, 2.96f, 0.16f), darkWood);
            CreatePart(stall.transform, "PostBL", PrimitiveType.Cube, new Vector3(-1.72f, 1.36f,  0.54f), new Vector3(0.16f, 2.72f, 0.16f), darkWood);
            CreatePart(stall.transform, "PostBR", PrimitiveType.Cube, new Vector3( 1.72f, 1.36f,  0.54f), new Vector3(0.16f, 2.72f, 0.16f), darkWood);

            // Striped pitched fabric awning (7 crisp alternating stripes)
            for (int s = 0; s < 7; s++)
            {
                float sx = Mathf.Lerp(-1.68f, 1.68f, s / 6f);
                GameObject stripe = CreatePart(stall.transform, $"Canopy_{s}", PrimitiveType.Cube,
                    new Vector3(sx, 2.90f, 0f), new Vector3(0.58f, 0.10f, 2.05f), (s % 2 == 0) ? canopyColorA : canopyColorB);
                stripe.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
            }

            // Warm glowing bulb strip hanging right under the front edge of the awning!
            for (int b = -2; b <= 2; b++)
            {
                CreatePart(stall.transform, $"StallBulb_{b}", PrimitiveType.Sphere,
                    new Vector3(b * 0.72f, 2.58f, -0.78f), new Vector3(0.16f, 0.18f, 0.16f), glowGold);
            }
            _steadyLights.Add(CreatePointLight(stall.transform, new Vector3(0f, 2.38f, -0.65f), new Color(1.0f, 0.84f, 0.48f), 11f, 2.0f));

            // Abundant colorful 3D produce & merchandise on every stall counter!
            PopulateStallGoods(stall.transform, themeIndex, crateWood, darkWood, glowGold);

            // Cozy merchant villager behind counter
            Transform vendorTf = BuildFestivalVillager(stall.transform, "FestivalVendor", new Vector3(0f, 0f, 1.0f), vendorTunic, vendorHat);
            _vendorTransforms.Add(vendorTf);

            // Generous [E] interaction trigger in front of the stall
            GameObject triggerGo = new GameObject("StallInteractTrigger");
            triggerGo.transform.SetParent(stall.transform, false);
            BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 1.25f, -1.25f);
            trig.size = new Vector3(4.2f, 2.6f, 3.0f);

            FestivalMarketStallInteractable interact = triggerGo.AddComponent<FestivalMarketStallInteractable>();
            interact.Configure(stallLabel, themeIndex);
        }

        private void PopulateStallGoods(Transform stall, int themeIndex, Material crateWood, Material darkWood, Material glowGold)
        {
            Material appleRed = CreateLitMat(new Color32(214, 42, 36, 255));
            Material pumpkinOrange = CreateLitMat(new Color32(236, 128, 32, 255));
            Material wheatGold = CreateLitMat(new Color32(238, 198, 72, 255));
            Material breadWarm = CreateLitMat(new Color32(204, 146, 68, 255));
            Material burlapMat = CreateLitMat(new Color32(198, 174, 128, 255));
            Material ironMat = CreateLitMat(new Color32(78, 84, 92, 255));

            // Left & right display crates
            CreatePart(stall, "CrateL", PrimitiveType.Cube, new Vector3(-1.12f, 1.26f, -0.05f), new Vector3(0.78f, 0.28f, 0.62f), crateWood);
            CreatePart(stall, "CrateR", PrimitiveType.Cube, new Vector3( 1.12f, 1.26f, -0.05f), new Vector3(0.78f, 0.28f, 0.62f), crateWood);

            if (themeIndex == 0) // Seeds & Fruits
            {
                for (int i = 0; i < 6; i++)
                {
                    CreatePart(stall, $"Apple_{i}", PrimitiveType.Sphere,
                        new Vector3(-1.32f + (i % 3) * 0.20f, 1.44f, -0.15f + (i / 3) * 0.20f),
                        new Vector3(0.18f, 0.17f, 0.18f), appleRed);
                }
                CreatePart(stall, "Pumpkin1", PrimitiveType.Sphere, new Vector3(0.95f, 1.48f, -0.08f), new Vector3(0.36f, 0.30f, 0.36f), pumpkinOrange);
                CreatePart(stall, "Pumpkin2", PrimitiveType.Sphere, new Vector3(1.30f, 1.46f, -0.02f), new Vector3(0.30f, 0.26f, 0.30f), pumpkinOrange);
                CreatePart(stall, "SeedSack", PrimitiveType.Capsule, new Vector3(0f, 1.38f, 0.04f), new Vector3(0.46f, 0.34f, 0.42f), burlapMat);
            }
            else if (themeIndex == 1) // Center Bakery / Honey / Cheese
            {
                CreatePart(stall, "Bread1", PrimitiveType.Capsule, new Vector3(-1.15f, 1.46f, -0.04f), new Vector3(0.24f, 0.32f, 0.24f), breadWarm).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                CreatePart(stall, "Bread2", PrimitiveType.Capsule, new Vector3(-0.98f, 1.46f, 0.10f), new Vector3(0.24f, 0.32f, 0.24f), breadWarm).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                CreatePart(stall, "CheeseWheel", PrimitiveType.Cylinder, new Vector3(0f, 1.24f, -0.04f), new Vector3(0.54f, 0.14f, 0.54f), wheatGold);
                // Glowing golden honey jars!
                CreatePart(stall, "HoneyJar1", PrimitiveType.Cylinder, new Vector3(0.96f, 1.48f, -0.08f), new Vector3(0.20f, 0.18f, 0.20f), glowGold);
                CreatePart(stall, "HoneyJar2", PrimitiveType.Cylinder, new Vector3(1.24f, 1.48f, -0.04f), new Vector3(0.20f, 0.18f, 0.20f), glowGold);
            }
            else // Planks, Bolts & Feed Sacks
            {
                for (int p = 0; p < 3; p++)
                {
                    CreatePart(stall, $"PlankStack_{p}", PrimitiveType.Cube,
                        new Vector3(-1.05f, 1.42f + p * 0.09f, -0.04f), new Vector3(0.86f, 0.07f, 0.24f), darkWood);
                }
                CreatePart(stall, "BoltBox", PrimitiveType.Cube, new Vector3(0f, 1.28f, -0.05f), new Vector3(0.46f, 0.28f, 0.38f), ironMat);
                CreatePart(stall, "FeedSack1", PrimitiveType.Capsule, new Vector3(1.02f, 1.48f, -0.04f), new Vector3(0.40f, 0.30f, 0.36f), burlapMat);
                CreatePart(stall, "FeedSack2", PrimitiveType.Capsule, new Vector3(1.32f, 1.46f, 0.02f), new Vector3(0.36f, 0.28f, 0.34f), wheatGold);
            }
        }

        private void BuildLanternPost(Transform parent, string name, Vector3 localPos, Material woodMat, Material ironMat, Material glowMat)
        {
            GameObject post = new GameObject(name);
            post.transform.SetParent(parent, false);
            post.transform.localPosition = localPos;
            SoilPlotPlacer.SampleGroundPointAndNormal(post.transform.position, out Vector3 grounded, out _);
            post.transform.position = grounded;

            CreatePart(post.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 2.15f, 0f), new Vector3(0.20f, 2.15f, 0.20f), woodMat, keepCollider: true);
            CreatePart(post.transform, "CrossArm", PrimitiveType.Cube, new Vector3(0f, 4.18f, 0f), new Vector3(0.88f, 0.12f, 0.12f), ironMat);
            CreatePart(post.transform, "LanternMain", PrimitiveType.Sphere, new Vector3(0f, 3.88f, 0f), new Vector3(0.42f, 0.50f, 0.42f), glowMat);
            _steadyLights.Add(CreatePointLight(post.transform, new Vector3(0f, 3.88f, 0f), new Color(1.0f, 0.78f, 0.38f), 16f, 2.2f));
        }

        private void BuildStringLightsAndFlags(
            Transform parent,
            Vector3 localStart,
            Vector3 localEnd,
            int count,
            Material ropeMat,
            Material[] bulbGlowMats,
            Material[] flagMats)
        {
            Vector3 delta = localEnd - localStart;
            float len = delta.magnitude;
            if (len < 0.5f) return;

            GameObject rope = CreatePart(parent, "FestRope", PrimitiveType.Cube, (localStart + localEnd) * 0.5f, new Vector3(0.035f, 0.035f, len), ropeMat);
            rope.transform.localRotation = Quaternion.LookRotation(delta.normalized, Vector3.up);

            for (int i = 1; i < count; i++)
            {
                float t = i / (float)count;
                Vector3 pos = Vector3.Lerp(localStart, localEnd, t);
                float sag = -Mathf.Sin(t * Mathf.PI) * Mathf.Min(0.65f, len * 0.045f);
                pos.y += sag;

                // Alternating bright emissive fairy bulb + swaying colorful pennant flag!
                CreatePart(parent, $"Bulb_{i}", PrimitiveType.Sphere, pos + Vector3.down * 0.12f, new Vector3(0.17f, 0.20f, 0.17f), bulbGlowMats[i % bulbGlowMats.Length]);

                GameObject flag = CreatePart(parent, $"Flag_{i}", PrimitiveType.Cube, pos + Vector3.down * 0.34f, new Vector3(0.36f, 0.36f, 0.035f), flagMats[i % flagMats.Length]);
                flag.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _swayingFlags.Add(flag.transform);
            }
        }

        private void BuildSideDecorProps(Transform parent, Material woodMat, Material crateMat, Material hayMat, Material flowerRed, Material leafGreen)
        {
            // Stacked hay bales & wooden barrels on both sides of the plaza
            Vector3[] hayCoords = { new Vector3(-6.4f, 0f, -0.8f), new Vector3(-6.1f, 0f, -1.7f), new Vector3(6.4f, 0f, -0.9f) };
            for (int i = 0; i < hayCoords.Length; i++)
            {
                GameObject h = new GameObject($"HayBale_{i}");
                h.transform.SetParent(parent, false);
                h.transform.localPosition = hayCoords[i];
                SoilPlotPlacer.SampleGroundPointAndNormal(h.transform.position, out Vector3 g, out _);
                h.transform.position = g;
                CreatePart(h.transform, "Bale", PrimitiveType.Cube, new Vector3(0f, 0.42f, 0f), new Vector3(1.25f, 0.84f, 0.90f), hayMat, keepCollider: true);
            }

            // Wooden barrels & festive flower pots
            Vector3[] barrelCoords = { new Vector3(-3.6f, 0f, 3.8f), new Vector3(3.6f, 0f, 3.8f), new Vector3(6.1f, 0f, -1.8f) };
            for (int i = 0; i < barrelCoords.Length; i++)
            {
                GameObject b = new GameObject($"Barrel_{i}");
                b.transform.SetParent(parent, false);
                b.transform.localPosition = barrelCoords[i];
                SoilPlotPlacer.SampleGroundPointAndNormal(b.transform.position, out Vector3 g, out _);
                b.transform.position = g;
                CreatePart(b.transform, "BarrelMesh", PrimitiveType.Cylinder, new Vector3(0f, 0.52f, 0f), new Vector3(0.68f, 0.52f, 0.68f), woodMat, keepCollider: true);
                CreatePart(b.transform, "BushTop", PrimitiveType.Sphere, new Vector3(0f, 1.12f, 0f), new Vector3(0.54f, 0.36f, 0.54f), leafGreen);
                CreatePart(b.transform, "FlowerBloom", PrimitiveType.Sphere, new Vector3(0.10f, 1.26f, 0.05f), new Vector3(0.22f, 0.22f, 0.22f), flowerRed);
            }
        }

        private void SpawnStrollingShoppers(Transform parent)
        {
            (Color32 tunic, Color32 hat, Vector3 center, float radius, float speed, float phase)[] defs =
            {
                (new Color32(212, 134, 46, 255), new Color32(118, 72, 38, 255), new Vector3(0f, 0f, -0.4f), 2.8f,  0.34f, 0.0f),
                (new Color32(138, 66, 148, 255), new Color32(238, 206, 138, 255), new Vector3(0f, 0f, -0.4f), 3.3f, -0.28f, 2.2f),
                (new Color32(46, 144, 152, 255), new Color32(218, 184, 102, 255), new Vector3(-2.6f, 0f, 1.2f), 1.7f,  0.42f, 1.1f),
                (new Color32(182, 68, 74, 255), new Color32(242, 214, 134, 255), new Vector3( 2.6f, 0f, 1.2f), 1.8f, -0.38f, 4.1f)
            };

            for (int i = 0; i < defs.Length; i++)
            {
                Transform tf = BuildFestivalVillager(parent, $"FestivalShopper_{i}", defs[i].center, defs[i].tunic, defs[i].hat);
                _shoppers.Add(new StrollingShopper
                {
                    Root = tf,
                    CenterLocal = defs[i].center,
                    Radius = defs[i].radius,
                    Speed = defs[i].speed,
                    Phase = defs[i].phase,
                    BobSpeed = 7.0f + i * 0.6f
                });
            }
        }

        private Transform BuildFestivalVillager(Transform parent, string name, Vector3 localPos, Color32 tunicColor, Color32 hatColor)
        {
            GameObject v = new GameObject(name);
            v.transform.SetParent(parent, false);
            v.transform.localPosition = localPos;
            Material tunicMat = CreateLitMat(tunicColor);
            Material hatMat = CreateLitMat(hatColor);
            Material skinMat = CreateLitMat(new Color32(236, 198, 162, 255));
            CreatePart(v.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.90f, 0f), new Vector3(0.56f, 0.62f, 0.44f), tunicMat);
            CreatePart(v.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.66f, 0f), new Vector3(0.42f, 0.44f, 0.42f), skinMat);
            CreatePart(v.transform, "HatBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.88f, 0f), new Vector3(0.72f, 0.04f, 0.72f), hatMat);
            CreatePart(v.transform, "HatCrown", PrimitiveType.Cylinder, new Vector3(0f, 1.98f, 0f), new Vector3(0.42f, 0.11f, 0.42f), hatMat);
            return v.transform;
        }

        private void SpawnRisingEmbers(Transform parent, Vector3 localPos, float radius, float rate)
        {
            GameObject go = new GameObject("WarmEmbers");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 8;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.045f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.78f, 0.22f, 0.82f), new Color(1.0f, 0.36f, 0.08f, 0.74f));
            main.gravityModifier = -0.22f;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = Mathf.Clamp(rate, 0.8f, 2.2f);

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = radius;

            ApplyParticleUnlitMat(go, new Color(1.0f, 0.72f, 0.22f, 1f));
        }

        private void BuildBazaarAmbientSparkles(Transform parent)
        {
            GameObject go = new GameObject("FestivalFireflies");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 2.2f, 0f);

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.maxParticles = 8;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.020f, 0.035f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.0f, 0.90f, 0.42f, 0.72f), new Color(1.0f, 0.66f, 0.28f, 0.64f));
            main.gravityModifier = -0.04f;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = 1.2f;

            ParticleSystem.ShapeModule sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(16f, 3.8f, 13f);

            ApplyParticleUnlitMat(go, new Color(1.0f, 0.88f, 0.45f, 1f));
        }

        private static void ApplyParticleUnlitMat(GameObject psGo, Color color)
        {
            ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (psr != null && shader != null)
            {
                Material m = new Material(shader);
                m.color = color;
                psr.sharedMaterial = m;
            }
        }

        private static Light CreatePointLight(Transform parent, Vector3 localPos, Color color, float range, float intensity)
        {
            GameObject lGo = new GameObject("BazaarLight");
            lGo.transform.SetParent(parent, false);
            lGo.transform.localPosition = localPos;
            Light lt = lGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = color;
            lt.range = range;
            lt.intensity = intensity;
            return lt;
        }

        private static GameObject CreatePart(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            if (!keepCollider)
            {
                Collider col = go.GetComponent<Collider>();
                if (col != null) Destroy(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
            return go;
        }

        private static Material CreateLitMat(Color color)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(sh);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            return mat;
        }

        private static Material CreateEmissiveMat(Color baseColor, Color emissionHdrColor)
        {
            Material mat = CreateLitMat(baseColor);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor"))
            {
                mat.SetColor("_EmissionColor", emissionHdrColor);
            }
            return mat;
        }
    }
}
