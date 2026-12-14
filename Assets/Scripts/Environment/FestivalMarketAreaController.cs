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

        public string InteractionPrompt => $"{StallTitle} — İndirimli Alışveriş Yap";

        public void Configure(string stallTitle)
        {
            StallTitle = string.IsNullOrEmpty(stallTitle) ? "Festival Pazarı" : stallTitle;
        }

        public bool CanInteract(GameObject interactor)
        {
            return FestivalMarketAreaController.IsMarketOpen;
        }

        public void Interact(GameObject interactor)
        {
            if (!FestivalMarketAreaController.IsMarketOpen) return;
            FestivalMarketShopUI ui = FestivalMarketShopUI.EnsureCreated();
            if (ui != null && UIManager.Instance != null)
            {
                UIManager.Instance.OpenModal(ui);
            }
            else if (ui != null)
            {
                ui.Open();
            }
        }
    }

    /// <summary>
    /// Phase 2 Faraway Festival Bazaar ("Köy Dışı Festival Pazarı"):
    /// - Automatically spawns a cozy 3-stall rustic bazaar ~58m southwest of the starter village
    ///   whenever a Village Festival is active in VillageEventManager.
    /// - Designed as a fun Farm Truck destination (marked on [M] Valley Map with a golden star).
    /// - Packs up and disappears cleanly when the festival day ends.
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

        private GameObject _bazaarRoot;
        private Transform[] _vendorTransforms;
        private Light[] _lanternLights;
        private float _vendorAnimTime;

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

            // Gentle vendor idle sway & facing player
            _vendorAnimTime += Time.deltaTime;
            Transform playerTf = null;
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck && FarmTruckVehicleController.ActiveTruck != null)
                playerTf = FarmTruckVehicleController.ActiveTruck.transform;
            else
            {
                PlayerController pc = FindAnyObjectByType<PlayerController>();
                if (pc != null) playerTf = pc.transform;
            }

            if (_vendorTransforms != null)
            {
                for (int i = 0; i < _vendorTransforms.Length; i++)
                {
                    Transform v = _vendorTransforms[i];
                    if (v == null) continue;
                    Vector3 lp = v.localPosition;
                    v.localPosition = new Vector3(lp.x, Mathf.Sin(_vendorAnimTime * 2.4f + i * 1.3f) * 0.03f, lp.z);

                    if (playerTf != null)
                    {
                        Vector3 look = playerTf.position - v.position;
                        look.y = 0f;
                        if (look.sqrMagnitude > 0.2f && look.sqrMagnitude < 400f)
                        {
                            Quaternion target = Quaternion.LookRotation(look.normalized, Vector3.up);
                            v.rotation = Quaternion.Slerp(v.rotation, target, Time.deltaTime * 3.5f);
                        }
                    }
                }
            }

            // Warm lantern glow at dusk/night
            if (_lanternLights != null)
            {
                TimeManager tm = TimeManager.Instance;
                float hour = tm != null ? tm.Hour + tm.Minute / 60f : 12f;
                bool eveningOrNight = hour >= 17.5f || hour < 6.5f;
                float targetIntensity = eveningOrNight ? 3.2f : 0.4f;
                for (int i = 0; i < _lanternLights.Length; i++)
                {
                    if (_lanternLights[i] != null)
                    {
                        _lanternLights[i].intensity = Mathf.Lerp(_lanternLights[i].intensity, targetIntensity, Time.deltaTime * 2f);
                    }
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
        // 3D PROCEDURAL COZY FESTIVAL BAZAAR
        // =========================================================================

        private void BuildFestivalBazaar3D()
        {
            SoilPlotPlacer.SampleGroundPointAndNormal(MarketWorldXZ, out Vector3 groundedCenter, out _);

            _bazaarRoot = new GameObject("FestivalMarketBazaar_3D");
            _bazaarRoot.transform.SetParent(transform, false);
            _bazaarRoot.transform.position = groundedCenter;
            // Face northeast back toward the starter village (-3, +6)
            _bazaarRoot.transform.rotation = Quaternion.Euler(0f, 42f, 0f);

            Material darkWood = CreateLitMat(new Color32(88, 54, 28, 255));
            Material counterWood = CreateLitMat(new Color32(142, 96, 52, 255));
            Material crateWood = CreateLitMat(new Color32(174, 128, 72, 255));
            Material creamCanopy = CreateLitMat(new Color32(246, 236, 208, 255));
            Material redCanopy = CreateLitMat(new Color32(182, 46, 38, 255));
            Material greenCanopy = CreateLitMat(new Color32(46, 124, 64, 255));
            Material blueCanopy = CreateLitMat(new Color32(46, 98, 162, 255));
            Material goldAccent = CreateLitMat(new Color32(236, 186, 62, 255));

            _vendorTransforms = new Transform[3];
            _lanternLights = new Light[2];

            // 3 Semicircle Market Stalls
            BuildStall(_bazaarRoot.transform, "Stall_Seeds", new Vector3(-4.6f, 0f, 1.4f), 22f,
                "Tohum & Tarla Tezgahı", darkWood, counterWood, crateWood, redCanopy, creamCanopy,
                new Color32(174, 58, 46, 255), new Color32(226, 194, 118, 255), out _vendorTransforms[0]);

            BuildStall(_bazaarRoot.transform, "Stall_Center", new Vector3(0f, 0f, 2.8f), 0f,
                "Festival Ana Tezgahı", darkWood, counterWood, crateWood, greenCanopy, creamCanopy,
                new Color32(46, 118, 86, 255), new Color32(238, 208, 126, 255), out _vendorTransforms[1]);

            BuildStall(_bazaarRoot.transform, "Stall_Materials", new Vector3(4.6f, 0f, 1.4f), -22f,
                "Marangoz & Yem Tezgahı", darkWood, counterWood, crateWood, blueCanopy, creamCanopy,
                new Color32(62, 98, 152, 255), new Color32(214, 182, 108, 255), out _vendorTransforms[2]);

            // 2 Warm Festival Lantern Posts flanking the entrance
            _lanternLights[0] = BuildLanternPost(_bazaarRoot.transform, "Lantern_Left", new Vector3(-6.2f, 0f, -2.0f), darkWood, goldAccent);
            _lanternLights[1] = BuildLanternPost(_bazaarRoot.transform, "Lantern_Right", new Vector3(6.2f, 0f, -2.0f), darkWood, goldAccent);

            // Overhead Festive Pennant Banner Rope between the two lantern posts
            CreatePart(_bazaarRoot.transform, "BannerRope", PrimitiveType.Cube, new Vector3(0f, 3.65f, -2.0f), new Vector3(12.4f, 0.04f, 0.04f), darkWood);
            Material[] flagMats = { redCanopy, goldAccent, greenCanopy, blueCanopy, creamCanopy };
            for (int f = 0; f < 13; f++)
            {
                float fx = Mathf.Lerp(-5.6f, 5.6f, f / 12f);
                float sag = -Mathf.Sin((f / 12f) * Mathf.PI) * 0.35f;
                GameObject flag = CreatePart(_bazaarRoot.transform, $"Flag_{f}", PrimitiveType.Cube,
                    new Vector3(fx, 3.44f + sag, -2.0f), new Vector3(0.42f, 0.42f, 0.04f), flagMats[f % flagMats.Length]);
                flag.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            }
        }

        private void BuildStall(
            Transform parent,
            string name,
            Vector3 localPos,
            float localYaw,
            string stallLabel,
            Material darkWood,
            Material counterWood,
            Material crateWood,
            Material canopyColorA,
            Material canopyColorB,
            Color32 vendorTunic,
            Color32 vendorHat,
            out Transform vendorTransform)
        {
            GameObject stall = new GameObject(name);
            stall.transform.SetParent(parent, false);
            stall.transform.localPosition = localPos;
            stall.transform.localRotation = Quaternion.Euler(0f, localYaw, 0f);

            // Snap each stall individually onto terrain slope
            SoilPlotPlacer.SampleGroundPointAndNormal(stall.transform.position, out Vector3 grounded, out _);
            stall.transform.position = grounded;

            // Counter base & tabletop
            CreatePart(stall.transform, "CounterBase", PrimitiveType.Cube, new Vector3(0f, 0.50f, 0f), new Vector3(3.1f, 1.00f, 1.15f), counterWood, keepCollider: true);
            CreatePart(stall.transform, "CounterTop", PrimitiveType.Cube, new Vector3(0f, 1.04f, 0.05f), new Vector3(3.3f, 0.10f, 1.32f), darkWood);

            // 4 Timber posts
            CreatePart(stall.transform, "PostFL", PrimitiveType.Cube, new Vector3(-1.45f, 1.40f, -0.48f), new Vector3(0.14f, 2.80f, 0.14f), darkWood);
            CreatePart(stall.transform, "PostFR", PrimitiveType.Cube, new Vector3( 1.45f, 1.40f, -0.48f), new Vector3(0.14f, 2.80f, 0.14f), darkWood);
            CreatePart(stall.transform, "PostBL", PrimitiveType.Cube, new Vector3(-1.45f, 1.30f,  0.48f), new Vector3(0.14f, 2.60f, 0.14f), darkWood);
            CreatePart(stall.transform, "PostBR", PrimitiveType.Cube, new Vector3( 1.45f, 1.30f,  0.48f), new Vector3(0.14f, 2.60f, 0.14f), darkWood);

            // Striped pitched fabric awning (5 alternating stripes)
            for (int s = 0; s < 5; s++)
            {
                float sx = Mathf.Lerp(-1.32f, 1.32f, s / 4f);
                GameObject stripe = CreatePart(stall.transform, $"Canopy_{s}", PrimitiveType.Cube,
                    new Vector3(sx, 2.74f, 0f), new Vector3(0.66f, 0.09f, 1.75f), (s % 2 == 0) ? canopyColorA : canopyColorB);
                stripe.transform.localRotation = Quaternion.Euler(-11f, 0f, 0f);
            }

            // Decorative produce crates on the counter
            CreatePart(stall.transform, "CrateL", PrimitiveType.Cube, new Vector3(-0.85f, 1.24f, -0.05f), new Vector3(0.62f, 0.30f, 0.52f), crateWood);
            CreatePart(stall.transform, "CrateR", PrimitiveType.Cube, new Vector3( 0.85f, 1.24f, -0.05f), new Vector3(0.62f, 0.30f, 0.52f), crateWood);

            // Cozy merchant villager behind counter
            GameObject vendor = new GameObject("FestivalVendor");
            vendor.transform.SetParent(stall.transform, false);
            vendor.transform.localPosition = new Vector3(0f, 0f, 0.92f);
            Material tunicMat = CreateLitMat(vendorTunic);
            Material hatMat = CreateLitMat(vendorHat);
            Material skinMat = CreateLitMat(new Color32(236, 198, 162, 255));
            CreatePart(vendor.transform, "Body", PrimitiveType.Capsule, new Vector3(0f, 0.90f, 0f), new Vector3(0.56f, 0.62f, 0.44f), tunicMat);
            CreatePart(vendor.transform, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.66f, 0f), new Vector3(0.42f, 0.44f, 0.42f), skinMat);
            CreatePart(vendor.transform, "HatBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.88f, 0f), new Vector3(0.72f, 0.04f, 0.72f), hatMat);
            CreatePart(vendor.transform, "HatCrown", PrimitiveType.Cylinder, new Vector3(0f, 1.98f, 0f), new Vector3(0.42f, 0.11f, 0.42f), hatMat);
            vendorTransform = vendor.transform;

            // Generous [E] interaction trigger in front of the stall
            GameObject triggerGo = new GameObject("StallInteractTrigger");
            triggerGo.transform.SetParent(stall.transform, false);
            BoxCollider trig = triggerGo.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            trig.center = new Vector3(0f, 1.25f, -1.15f);
            trig.size = new Vector3(3.6f, 2.5f, 2.8f);

            FestivalMarketStallInteractable interact = triggerGo.AddComponent<FestivalMarketStallInteractable>();
            interact.Configure(stallLabel);
        }

        private Light BuildLanternPost(Transform parent, string name, Vector3 localPos, Material woodMat, Material glowMat)
        {
            GameObject post = new GameObject(name);
            post.transform.SetParent(parent, false);
            post.transform.localPosition = localPos;
            SoilPlotPlacer.SampleGroundPointAndNormal(post.transform.position, out Vector3 grounded, out _);
            post.transform.position = grounded;

            CreatePart(post.transform, "Pole", PrimitiveType.Cylinder, new Vector3(0f, 1.95f, 0f), new Vector3(0.18f, 1.95f, 0.18f), woodMat, keepCollider: true);
            CreatePart(post.transform, "LanternBulb", PrimitiveType.Sphere, new Vector3(0f, 3.85f, 0f), new Vector3(0.36f, 0.42f, 0.36f), glowMat);

            GameObject lightGo = new GameObject("WarmLight");
            lightGo.transform.SetParent(post.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 3.85f, 0f);
            Light lt = lightGo.AddComponent<Light>();
            lt.type = LightType.Point;
            lt.color = new Color(1.0f, 0.78f, 0.42f);
            lt.range = 14f;
            lt.intensity = 0.5f;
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
    }
}
