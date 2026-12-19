using System.Collections;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Player;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace FarmASU.Environment
{
    /// <summary>
    /// Master 3D Village Beautification Controller ("Yaşayan 3D Köy Atmosferi"):
    /// Enhances Valley of Legacy with genuine 3D models (Aletheia FarmPack, Bizulka props,
    /// custom iron lanterns & garden beds) while keeping the player's central farming and
    /// building yard 100% open and preserving smooth performance.
    /// </summary>
    public class VillageBeautificationController : MonoBehaviour
    {
        public static VillageBeautificationController Instance { get; private set; }

        private VillageBeautificationAssetConfig _assets;
        private Shader _litShader;
        private Material _woodDark;
        private Material _woodWarm;
        private Material _woodRoof;
        private Material _stoneBase;
        private Material _stoneMoss;
        private Material _ironDark;
        private Material _lanternGlassMat;
        private Material _windowGlowMat;
        private Material _waterPondMat;
        private Material _waterBedMat;
        private Material _lilypadMat;
        private Material _lotusPinkMat;
        private Material _reedMat;

        private readonly List<Light> _nightLights = new List<Light>();
        private readonly List<float> _nightLightBaseIntensities = new List<float>();
        private readonly List<Transform> _windmillSpinners = new List<Transform>();
        private readonly List<Vector3> _windmillSpinAxes = new List<Vector3>();
        private readonly List<Transform> _bobbingLilypads = new List<Transform>();
        private Transform _pondWaterSurface;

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

            BuildVillageSquareAndPaths();
            BuildBackgroundVillageAndWindmill();
            BuildVillagePondAndBridge();
            BuildMerchantAndPlazaMicroDetails();

            InteractiveGrassSystem.NotifyObstaclesChanged();
            UpdateEveningLighting(force: true);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            float dt = Time.deltaTime;
            float t = Time.time;

            // 1. Gently spin background 3D windmill blades
            for (int i = 0; i < _windmillSpinners.Count; i++)
            {
                if (_windmillSpinners[i] != null)
                {
                    _windmillSpinners[i].Rotate(_windmillSpinAxes[i], 22f * dt, Space.Self);
                }
            }

            // 2. Subtle pond ripple shimmer & floating lilypad bobbing
            if (_pondWaterSurface != null)
            {
                Vector3 lp = _pondWaterSurface.localPosition;
                lp.y = 0.045f + Mathf.Sin(t * 1.9f) * 0.012f;
                _pondWaterSurface.localPosition = lp;
            }
            for (int i = 0; i < _bobbingLilypads.Count; i++)
            {
                Transform pad = _bobbingLilypads[i];
                if (pad == null) continue;
                Vector3 lp = pad.localPosition;
                lp.y = 0.072f + Mathf.Sin(t * 2.1f + i * 1.35f) * 0.010f;
                pad.localPosition = lp;
            }

            // 3. Throttled smooth dusk-to-dawn lantern & window lighting update (zero GC)
            if (Time.unscaledTime >= _nextLightEvalTime)
            {
                _nextLightEvalTime = Time.unscaledTime + 0.30f;
                UpdateEveningLighting(force: false);
            }
        }

        private void InitMaterials()
        {
            _litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            _woodDark = MakeMat(new Color(0.28f, 0.17f, 0.09f, 1f), 0.16f);
            _woodWarm = MakeMat(new Color(0.55f, 0.36f, 0.18f, 1f), 0.18f);
            _woodRoof = MakeMat(new Color(0.42f, 0.21f, 0.12f, 1f), 0.14f);
            _stoneBase = MakeMat(new Color(0.58f, 0.56f, 0.52f, 1f), 0.14f);
            _stoneMoss = MakeMat(new Color(0.42f, 0.49f, 0.36f, 1f), 0.12f);
            _ironDark = MakeMat(new Color(0.16f, 0.17f, 0.19f, 1f), 0.52f);

            _lanternGlassMat = MakeMat(new Color(1.0f, 0.88f, 0.58f, 1f), 0.45f);
            _windowGlowMat = MakeMat(new Color(0.95f, 0.82f, 0.48f, 1f), 0.50f);

            _waterPondMat = MakeTransparentMat(new Color(0.17f, 0.54f, 0.68f, 0.78f), 0.92f);
            _waterBedMat = MakeMat(new Color(0.18f, 0.26f, 0.24f, 1f), 0.12f);
            _lilypadMat = MakeMat(new Color(0.24f, 0.52f, 0.22f, 1f), 0.22f);
            _lotusPinkMat = MakeMat(new Color(0.96f, 0.68f, 0.78f, 1f), 0.30f);
            _reedMat = MakeMat(new Color(0.32f, 0.48f, 0.20f, 1f), 0.15f);
        }

        // =========================================================================
        // PACKAGE 1: VILLAGE SQUARE, 3D STONE PATH NETWORK, ENTRANCE ARCH & LANTERNS
        // =========================================================================

        private void BuildVillageSquareAndPaths()
        {
            GameObject sectionRoot = new GameObject("VillageSquare_Paths_And_Arch");
            sectionRoot.transform.SetParent(transform, false);

            // Resolve live landmark positions so paths fit even if scene landmarks were moved
            Vector3 wellPos = ResolveWellPosition();
            Vector3 cottagePos = ResolveCottagePosition();
            Vector3 merchantPos = ResolveStationPosition(WorldStationKind.MerchantShop, new Vector3(6.8f, 0f, 3.6f));
            Vector3 orderPos = ResolveStationPosition(WorldStationKind.OrderBoard, new Vector3(3.4f, 0f, 1.8f));
            Vector3 siloPos = ResolveStationPosition(WorldStationKind.FarmSilo, new Vector3(-8.25f, 0f, 8.25f));
            Vector3 barnPos = ResolveStationPosition(WorldStationKind.FarmBarn, new Vector3(-13.5f, 0f, 1.5f));

            Vector3 archPos = new Vector3(-1.5f, 0f, -7.8f);
            Vector3 crossroads = new Vector3(-1.5f, 0f, -1.2f);
            Vector3 wellPlazaSouth = new Vector3(wellPos.x + 0.4f, 0f, wellPos.z - 2.2f);
            Vector3 cottageFront = new Vector3(cottagePos.x - 1.2f, 0f, cottagePos.z - 3.6f);

            // 1. Grand Rustic Entrance Arch ("VALLEY OF LEGACY") at South Farm Entrance
            BuildVillageEntranceArch(sectionRoot.transform, archPos, 0f);

            // 2. Central Courtyard Plaza Stone Ring around the Village Well
            BuildStonePlazaCluster(sectionRoot.transform, wellPos, radius: 2.35f, ringCount: 7);
            BuildStonePlazaCluster(sectionRoot.transform, crossroads, radius: 1.55f, ringCount: 5);

            // 3. Curved 3D Cobblestone Stepping Paths linking every starter landmark cleanly
            // South Arch -> Crossroads
            LayStonePathPolyline(sectionRoot.transform, new[]
            {
                archPos + new Vector3(0f, 0f, -1.8f),
                archPos + new Vector3(0f, 0f, 0.8f),
                new Vector3(-1.5f, 0f, -4.4f),
                crossroads
            }, stepMeters: 1.48f, tileSpan: 1.45f);

            // Crossroads -> Order Board -> Merchant Shop approach
            LayStonePathPolyline(sectionRoot.transform, new[]
            {
                crossroads,
                new Vector3(1.1f, 0f, -0.4f),
                new Vector3(orderPos.x - 0.6f, 0f, orderPos.z - 1.5f),
                new Vector3(merchantPos.x - 1.9f, 0f, merchantPos.z - 1.6f)
            }, stepMeters: 1.48f, tileSpan: 1.38f);

            // Crossroads -> East bypass around starter soil plots -> Well Plaza -> Cottage Door
            LayStonePathPolyline(sectionRoot.transform, new[]
            {
                new Vector3(1.5f, 0f, 0.5f),
                new Vector3(2.2f, 0f, 4.2f),
                new Vector3(1.4f, 0f, 8.2f),
                wellPlazaSouth,
                cottageFront
            }, stepMeters: 1.52f, tileSpan: 1.35f);

            // Crossroads -> West spur toward Barn & Silo (and lakeside approach)
            LayStonePathPolyline(sectionRoot.transform, new[]
            {
                crossroads,
                new Vector3(-5.2f, 0f, -0.6f),
                new Vector3(-8.4f, 0f, 1.2f),
                new Vector3(barnPos.x + 3.2f, 0f, barnPos.z)
            }, stepMeters: 1.52f, tileSpan: 1.38f);

            LayStonePathPolyline(sectionRoot.transform, new[]
            {
                new Vector3(-6.4f, 0f, 1.2f),
                new Vector3(-7.0f, 0f, 5.2f),
                new Vector3(siloPos.x + 2.2f, 0f, siloPos.z - 0.6f),
                wellPlazaSouth
            }, stepMeters: 1.56f, tileSpan: 1.32f);

            // Short scenic spur from South Entrance West toward Pond & Bridge area (-11.8, -5.8)
            LayStonePathPolyline(sectionRoot.transform, new[]
            {
                new Vector3(-3.0f, 0f, -5.4f),
                new Vector3(-5.8f, 0f, -5.6f),
                new Vector3(-8.2f, 0f, -5.8f)
            }, stepMeters: 1.48f, tileSpan: 1.32f);

            // 4. Warm 3D Wrought-Iron Street Lanterns at Key Junctions (auto-glow at dusk!)
            SpawnVillageStreetLantern(sectionRoot.transform, new Vector2(-3.8f, -7.2f), 12f, addPointLight: true);
            SpawnVillageStreetLantern(sectionRoot.transform, new Vector2(0.8f, -7.2f), -12f, addPointLight: false);
            SpawnVillageStreetLantern(sectionRoot.transform, new Vector2(0.4f, -2.0f), 145f, addPointLight: true);
            SpawnVillageStreetLantern(sectionRoot.transform, new Vector2(wellPos.x - 2.3f, wellPos.z - 1.2f), 40f, addPointLight: true);
            SpawnVillageStreetLantern(sectionRoot.transform, new Vector2(-6.2f, 2.4f), -70f, addPointLight: false);
            SpawnVillageStreetLantern(sectionRoot.transform, new Vector2(orderPos.x + 1.8f, orderPos.z - 2.0f), -135f, addPointLight: true);
        }

        private void BuildVillageEntranceArch(Transform parent, Vector3 worldPos, float yaw)
        {
            Vector3 grounded = SampleGround(worldPos.x, worldPos.z);
            GameObject arch = new GameObject("VillageEntranceArch_3D");
            arch.transform.SetParent(parent, false);
            arch.transform.position = grounded;
            arch.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            InteractiveGrassSystem.RegisterStaticGrassExclusion(grounded, 3.1f);

            // Twin beveled stone plinths
            MakeSolid(arch.transform, PrimitiveType.Cube, "PlinthL", new Vector3(-2.35f, 0.42f, 0f), new Vector3(0.86f, 0.84f, 0.86f), _stoneBase);
            MakeSolid(arch.transform, PrimitiveType.Cube, "PlinthR", new Vector3(2.35f, 0.42f, 0f), new Vector3(0.86f, 0.84f, 0.86f), _stoneBase);
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "PlinthCapL", new Vector3(-2.35f, 0.88f, 0f), new Vector3(0.98f, 0.14f, 0.98f), _stoneMoss);
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "PlinthCapR", new Vector3(2.35f, 0.88f, 0f), new Vector3(0.98f, 0.14f, 0.98f), _stoneMoss);

            // Heavy dark timber columns
            MakeSolid(arch.transform, PrimitiveType.Cube, "PostL", new Vector3(-2.35f, 2.55f, 0f), new Vector3(0.32f, 3.40f, 0.32f), _woodDark);
            MakeSolid(arch.transform, PrimitiveType.Cube, "PostR", new Vector3(2.35f, 2.55f, 0f), new Vector3(0.32f, 3.40f, 0.32f), _woodDark);

            // Angled knee braces
            Transform braceL = MakePartNoCol(arch.transform, PrimitiveType.Cube, "BraceL", new Vector3(-1.85f, 3.68f, 0f), new Vector3(0.18f, 1.15f, 0.18f), _woodWarm);
            braceL.localRotation = Quaternion.Euler(0f, 0f, -45f);
            Transform braceR = MakePartNoCol(arch.transform, PrimitiveType.Cube, "BraceR", new Vector3(1.85f, 3.68f, 0f), new Vector3(0.18f, 1.15f, 0.18f), _woodWarm);
            braceR.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // Crossbeam & pitched shingle gable roof
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "TopBeam", new Vector3(0f, 4.18f, 0f), new Vector3(5.60f, 0.30f, 0.38f), _woodDark);
            Transform roofF = MakePartNoCol(arch.transform, PrimitiveType.Cube, "RoofFront", new Vector3(0f, 4.56f, 0.40f), new Vector3(5.90f, 0.12f, 1.05f), _woodRoof);
            roofF.localRotation = Quaternion.Euler(26f, 0f, 0f);
            Transform roofB = MakePartNoCol(arch.transform, PrimitiveType.Cube, "RoofBack", new Vector3(0f, 4.56f, -0.40f), new Vector3(5.90f, 0.12f, 1.05f), _woodRoof);
            roofB.localRotation = Quaternion.Euler(-26f, 0f, 0f);
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "RoofRidge", new Vector3(0f, 4.82f, 0f), new Vector3(6.02f, 0.14f, 0.18f), _woodDark);

            // Carved hanging wooden sign plaque (double-sided 3D text)
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "SignBoard", new Vector3(0f, 3.58f, 0f), new Vector3(3.10f, 0.64f, 0.12f), _woodWarm);
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "SignTrimTop", new Vector3(0f, 3.92f, 0f), new Vector3(3.22f, 0.08f, 0.16f), _woodDark);
            MakePartNoCol(arch.transform, PrimitiveType.Cube, "SignTrimBot", new Vector3(0f, 3.24f, 0f), new Vector3(3.22f, 0.08f, 0.16f), _woodDark);
            CreateArchSignText(arch.transform, "VALLEY OF LEGACY", new Vector3(0f, 3.58f, -0.08f), Quaternion.identity);
            CreateArchSignText(arch.transform, "VALLEY OF LEGACY", new Vector3(0f, 3.58f, 0.08f), Quaternion.Euler(0f, 180f, 0f));

            // Twin hanging warm brass lanterns under the arch eaves
            CreateHangingArchLantern(arch.transform, new Vector3(-1.82f, 3.22f, 0f));
            CreateHangingArchLantern(arch.transform, new Vector3(1.82f, 3.22f, 0f));

            // Flanking 3D flower beds right outside the stone plinths
            if (_assets != null && _assets.RaisedGardenBedPrefab != null)
            {
                Vector3 bedL = SampleGround(arch.transform.TransformPoint(new Vector3(-3.35f, 0f, 0.25f)));
                Vector3 bedR = SampleGround(arch.transform.TransformPoint(new Vector3(3.35f, 0f, 0.25f)));
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.RaisedGardenBedPrefab, arch.transform, "ArchFlowersL", bedL, yaw + 8f, targetHeight: 0.66f, addBoxCollider: true, castShadows: false);
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.RaisedGardenBedPrefab, arch.transform, "ArchFlowersR", bedR, yaw - 8f, targetHeight: 0.66f, addBoxCollider: true, castShadows: false);
            }
        }

        private void CreateArchSignText(Transform parent, string label, Vector3 localPos, Quaternion localRot)
        {
            GameObject go = new GameObject("SignText");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;

            TextMeshPro tmp = go.AddComponent<TextMeshPro>();
            tmp.text = label;
            tmp.fontSize = 3.1f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(1.0f, 0.93f, 0.72f, 1f);
            tmp.outlineWidth = 0.22f;
            tmp.outlineColor = new Color(0.18f, 0.10f, 0.04f, 1f);
            tmp.rectTransform.sizeDelta = new Vector2(3.0f, 0.55f);
        }

        private void CreateHangingArchLantern(Transform parent, Vector3 localPos)
        {
            MakePartNoCol(parent, PrimitiveType.Cylinder, "Chain", localPos + new Vector3(0f, 0.42f, 0f), new Vector3(0.03f, 0.42f, 0.03f), _ironDark);
            MakePartNoCol(parent, PrimitiveType.Cube, "Cap", localPos + new Vector3(0f, 0.16f, 0f), new Vector3(0.28f, 0.06f, 0.28f), _ironDark);
            MakePartNoCol(parent, PrimitiveType.Cube, "Glass", localPos, new Vector3(0.20f, 0.28f, 0.20f), _lanternGlassMat);
            MakePartNoCol(parent, PrimitiveType.Cube, "Base", localPos + new Vector3(0f, -0.16f, 0f), new Vector3(0.24f, 0.06f, 0.24f), _ironDark);
        }

        private void BuildStonePlazaCluster(Transform parent, Vector3 centerXZ, float radius, int ringCount)
        {
            Vector3 center = SampleGround(centerXZ.x, centerXZ.z);
            InteractiveGrassSystem.RegisterStaticGrassExclusion(center, radius + 0.55f);

            // Center slab (skip if directly on top of a soil plot)
            if (!IsNearSoilPlot(center, 1.15f))
            {
                SpawnCobbleStoneTile(parent, center, 15f, spanXZ: 1.65f, variant: 0);
            }

            for (int i = 0; i < ringCount; i++)
            {
                float angle = (i / (float)ringCount) * Mathf.PI * 2f + 0.35f;
                Vector3 p = new Vector3(
                    center.x + Mathf.Cos(angle) * radius * 0.78f,
                    0f,
                    center.z + Mathf.Sin(angle) * radius * 0.78f);
                if (IsNearSoilPlot(p, 1.10f)) continue;

                Vector3 gp = SampleGround(p.x, p.z);
                float tileYaw = angle * Mathf.Rad2Deg + (i * 27f);
                SpawnCobbleStoneTile(parent, gp, tileYaw, spanXZ: 1.42f, variant: i);
            }
        }

        private void LayStonePathPolyline(Transform parent, Vector3[] points, float stepMeters, float tileSpan)
        {
            if (points == null || points.Length < 2) return;
            int idx = 0;

            for (int seg = 0; seg < points.Length - 1; seg++)
            {
                Vector3 a = points[seg];
                Vector3 b = points[seg + 1];
                Vector3 diff = new Vector3(b.x - a.x, 0f, b.z - a.z);
                float dist = diff.magnitude;
                if (dist < 0.2f) continue;

                int steps = Mathf.Max(1, Mathf.RoundToInt(dist / stepMeters));
                float segYaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg;

                for (int s = 0; s <= steps; s++)
                {
                    if (seg > 0 && s == 0) continue; // avoid double stone at vertex
                    float t = s / (float)steps;
                    Vector3 pos = Vector3.Lerp(a, b, t);

                    // Slight organic lateral meander so path looks handcrafted, never rigid grid
                    Vector3 perp = new Vector3(-diff.z, 0f, diff.x).normalized;
                    float jitter = Mathf.Sin(idx * 1.9f) * 0.16f;
                    pos += perp * jitter;

                    if (IsNearSoilPlot(pos, 1.25f))
                    {
                        idx++;
                        continue;
                    }

                    Vector3 grounded = SampleGround(pos.x, pos.z);
                    InteractiveGrassSystem.RegisterStaticGrassExclusion(grounded, tileSpan * 0.62f);

                    float yaw = segYaw + Mathf.Sin(idx * 2.3f) * 18f;
                    SpawnCobbleStoneTile(parent, grounded, yaw, tileSpan, variant: idx);
                    idx++;
                }
            }
        }

        private void SpawnCobbleStoneTile(Transform parent, Vector3 groundedPos, float yaw, float spanXZ, int variant)
        {
            GameObject prefab = null;
            if (_assets != null)
            {
                // Blend Aletheia 3D stepping paths (path_01/02/03) with flat stone_path_tile for rich texture variety
                prefab = (variant % 4 == 0 && _assets.StonePathTilePrefab != null)
                    ? _assets.StonePathTilePrefab
                    : _assets.GetPathVariant(variant);
            }

            if (prefab != null)
            {
                VillageBeautificationAssetConfig.SpawnFlatPropBySpan(
                    prefab, parent, $"VillagePathStone_{variant}",
                    groundedPos, yaw, targetSpanXZ: spanXZ, heightMultiplier: 0.42f, yOffset: 0.012f);
            }
            else
            {
                Transform t = MakePartNoCol(parent, PrimitiveType.Cylinder, $"FallbackStone_{variant}",
                    groundedPos + new Vector3(0f, 0.015f, 0f), new Vector3(spanXZ * 0.85f, 0.02f, spanXZ * 0.72f), _stoneBase);
                t.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        private void SpawnVillageStreetLantern(Transform parent, Vector2 posXZ, float yaw, bool addPointLight)
        {
            Vector3 pos = SampleGround(posXZ.x, posXZ.y);
            if (IsNearSoilPlot(pos, 1.25f)) return;

            GameObject lamp;
            if (_assets != null && _assets.LanternPostIronPrefab != null)
            {
                lamp = VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.LanternPostIronPrefab, parent, "VillageStreetLantern_3D",
                    pos, yaw, targetHeight: 2.85f, addBoxCollider: true, castShadows: true);
            }
            else
            {
                lamp = new GameObject("VillageStreetLantern_Fallback");
                lamp.transform.SetParent(parent, false);
                lamp.transform.position = pos;
                lamp.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                MakeSolid(lamp.transform, PrimitiveType.Cylinder, "Post", new Vector3(0f, 1.35f, 0f), new Vector3(0.11f, 1.35f, 0.11f), _ironDark);
            }

            // Emissive warm lantern core bulb inside the upper head (lights up smoothly at dusk!)
            MakePartNoCol(lamp.transform, PrimitiveType.Sphere, "EveningGlowBulb", new Vector3(0f, 2.48f, 0f), new Vector3(0.24f, 0.28f, 0.24f), _lanternGlassMat);

            if (addPointLight)
            {
                AddNightPointLight(lamp.transform, new Vector3(0f, 2.45f, 0f), range: 9.5f, baseIntensity: 2.4f);
            }
        }

        // =========================================================================
        // PACKAGE 3: SCENIC BACKGROUND 3D VILLAGE HAMLETS & SPINNING WINDMILLS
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
                // Center propeller mesh around hub pivot so blades spin with zero wobble
                Vector3 localOffset = hub.transform.InverseTransformPoint(bb.center);
                blades.transform.localPosition -= localOffset;

                // Ensure blades face forward along hub Z (rotate 90 deg if thin axis is X or Y)
                if (bb.size.x < bb.size.z && bb.size.x < bb.size.y)
                {
                    blades.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                }
                else if (bb.size.y < bb.size.z && bb.size.y < bb.size.x)
                {
                    blades.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                }

                // Scale blades gracefully if needed so span is ~68% of tower height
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
        // PACKAGE 4: VILLAGE POND, WALKABLE 3D WOODEN BRIDGE, LILYPADS & SWING
        // =========================================================================

        private void BuildVillagePondAndBridge()
        {
            Vector3 pondCenter = SampleGround(-11.8f, -5.8f);
            GameObject pondRoot = new GameObject("VillagePond_Bridge_And_Swing");
            pondRoot.transform.SetParent(transform, false);
            pondRoot.transform.position = pondCenter;

            // Keep the entire pond + shore apron free of tall grass blades
            InteractiveGrassSystem.RegisterStaticGrassExclusion(pondCenter, 3.65f);
            InteractiveGrassSystem.RegisterStaticGrassExclusion(pondCenter + new Vector3(-2.1f, 0f, 0f), 2.25f);
            InteractiveGrassSystem.RegisterStaticGrassExclusion(pondCenter + new Vector3(2.1f, 0f, 0f), 2.25f);

            // 1. Dark river-pebble pond bed + translucent shimmering water plane
            MakePartNoCol(pondRoot.transform, PrimitiveType.Cylinder, "PondBed",
                new Vector3(0f, 0.008f, 0f), new Vector3(6.4f, 0.02f, 4.4f), _waterBedMat);

            _pondWaterSurface = MakePartNoCol(pondRoot.transform, PrimitiveType.Cylinder, "PondWaterSurface",
                new Vector3(0f, 0.045f, 0f), new Vector3(6.1f, 0.025f, 4.1f), _waterPondMat);

            // 2. Organic mossy river boulder rim framing the pond oval
            const int rimCount = 16;
            for (int i = 0; i < rimCount; i++)
            {
                float ang = (i / (float)rimCount) * Mathf.PI * 2f;
                // Leave gentle bridge entry clearances on East (0 rad) and West (PI rad) ends
                float cos = Mathf.Cos(ang);
                float sin = Mathf.Sin(ang);
                if (Mathf.Abs(sin) < 0.28f) continue;

                float rx = 3.15f + Mathf.Sin(i * 2.7f) * 0.22f;
                float rz = 2.15f + Mathf.Cos(i * 3.1f) * 0.18f;
                Vector3 rockPos = new Vector3(cos * rx, 0.14f, sin * rz);
                float sx = 0.58f + (i % 3) * 0.18f;
                float sy = 0.28f + (i % 2) * 0.12f;
                float sz = 0.52f + ((i + 1) % 3) * 0.16f;
                Material rockMat = (i % 2 == 0) ? _stoneMoss : _stoneBase;
                Transform rock = MakePartNoCol(pondRoot.transform, PrimitiveType.Sphere, $"ShoreRock_{i}", rockPos, new Vector3(sx, sy, sz), rockMat);
                rock.localRotation = Quaternion.Euler(0f, i * 37f, 0f);
            }

            // 3. Real 3D Wooden Bridge spanning East <-> West across the pond (walkable!)
            if (_assets != null && _assets.Bridge01Prefab != null)
            {
                GameObject bridge = VillageBeautificationAssetConfig.SpawnFlatPropBySpan(
                    _assets.Bridge01Prefab, pondRoot.transform, "VillagePondBridge_3D",
                    pondCenter + new Vector3(0f, 0.04f, 0f), yawDegrees: 90f, targetSpanXZ: 5.2f, heightMultiplier: 0.92f, yOffset: -0.02f);
                if (bridge != null)
                {
                    // Re-enable shadows on the bridge for crisp 3D depth over water
                    Renderer[] brRends = bridge.GetComponentsInChildren<Renderer>(true);
                    for (int i = 0; i < brRends.Length; i++)
                    {
                        if (brRends[i] != null) brRends[i].shadowCastingMode = ShadowCastingMode.On;
                    }
                    // Smooth walkable deck box collider so player walks cleanly over the bridge
                    BoxCollider deck = bridge.AddComponent<BoxCollider>();
                    deck.center = new Vector3(0f, 0.14f, 0f);
                    deck.size = new Vector3(1.55f, 0.16f, 4.9f);
                }
            }
            else
            {
                MakeSolid(pondRoot.transform, PrimitiveType.Cube, "FallbackBridgeDeck",
                    new Vector3(0f, 0.18f, 0f), new Vector3(5.0f, 0.14f, 1.55f), _woodWarm);
            }

            // 4. Floating green lilypads & soft pink lotus blossoms (gently bobbing in Update)
            Vector2[] lilyCoords =
            {
                new Vector2(-1.45f,  1.05f),
                new Vector2( 1.35f,  1.18f),
                new Vector2(-1.62f, -1.02f),
                new Vector2( 1.52f, -1.10f),
                new Vector2( 0.28f,  1.42f)
            };
            for (int i = 0; i < lilyCoords.Length; i++)
            {
                GameObject padGo = new GameObject($"Lilypad_{i}");
                padGo.transform.SetParent(pondRoot.transform, false);
                padGo.transform.localPosition = new Vector3(lilyCoords[i].x, 0.072f, lilyCoords[i].y);
                float padScale = 0.36f + (i % 3) * 0.08f;
                MakePartNoCol(padGo.transform, PrimitiveType.Cylinder, "Leaf", Vector3.zero, new Vector3(padScale, 0.015f, padScale * 0.92f), _lilypadMat);

                if (i % 2 == 0)
                {
                    MakePartNoCol(padGo.transform, PrimitiveType.Sphere, "LotusFlower",
                        new Vector3(0.02f, 0.055f, 0f), new Vector3(0.14f, 0.09f, 0.14f), _lotusPinkMat);
                }
                _bobbingLilypads.Add(padGo.transform);
            }

            // 5. Lakeside cattail reed tufts along north & south banks
            Vector2[] reedSpots =
            {
                new Vector2(-2.55f,  1.35f),
                new Vector2( 2.35f,  1.45f),
                new Vector2(-2.45f, -1.48f),
                new Vector2( 2.48f, -1.32f)
            };
            for (int i = 0; i < reedSpots.Length; i++)
            {
                SpawnReedCluster(pondRoot.transform, new Vector3(reedSpots[i].x, 0f, reedSpots[i].y), i);
            }

            // 6. Cozy Lakeside 3D Wooden Swing & Rest Bench + Evening Lantern
            if (_assets != null && _assets.SwingPrefab != null)
            {
                Vector3 swingPos = SampleGround(pondCenter.x - 3.2f, pondCenter.z + 2.35f);
                InteractiveGrassSystem.RegisterStaticGrassExclusion(swingPos, 1.45f);
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.SwingPrefab, pondRoot.transform, "LakesideSwing_3D",
                    swingPos, yawDegrees: 145f, targetHeight: 2.35f, addBoxCollider: true, castShadows: true);
            }

            // Lakeside 3D Rest Bench facing the pond water ([E] to rest -> +25 Energy)
            Vector3 benchPos = SampleGround(pondCenter.x + 1.95f, pondCenter.z + 2.45f);
            InteractiveGrassSystem.RegisterStaticGrassExclusion(benchPos, 1.45f);
            GameObject benchRoot = new GameObject("LakesideRestBench_3D");
            benchRoot.transform.SetParent(pondRoot.transform, false);
            benchRoot.transform.position = benchPos;
            benchRoot.transform.rotation = Quaternion.Euler(0f, 198f, 0f);
            if (_assets != null && _assets.BenchPrefab != null)
            {
                VillageBeautificationAssetConfig.SpawnNormalizedByHeight(
                    _assets.BenchPrefab, benchRoot.transform, "BenchModel",
                    benchPos, 198f, targetHeight: 0.96f, addBoxCollider: true, castShadows: true);
            }
            else
            {
                MakeSolid(benchRoot.transform, PrimitiveType.Cube, "Seat", new Vector3(0f, 0.50f, 0f), new Vector3(1.75f, 0.12f, 0.50f), _woodWarm);
            }
            BoxCollider benchTrig = benchRoot.AddComponent<BoxCollider>();
            benchTrig.isTrigger = true;
            benchTrig.center = new Vector3(0f, 0.7f, 0.25f);
            benchTrig.size = new Vector3(2.3f, 1.6f, 1.8f);
            RestBenchInteractable benchInteract = benchRoot.AddComponent<RestBenchInteractable>();
            benchInteract.Configure("Gölet Kenarı Bankı");

            // Warm iron lantern illuminating the bridge & pond water at dusk!
            SpawnVillageStreetLantern(pondRoot.transform, new Vector2(pondCenter.x + 3.45f, pondCenter.z - 1.35f), -45f, addPointLight: true);
        }

        private void SpawnReedCluster(Transform parent, Vector3 localOrigin, int seed)
        {
            GameObject cluster = new GameObject($"PondReeds_{seed}");
            cluster.transform.SetParent(parent, false);
            cluster.transform.localPosition = localOrigin;

            for (int r = 0; r < 5; r++)
            {
                float angle = r * 1.25f + seed * 0.7f;
                float dist = 0.12f + (r % 2) * 0.14f;
                float height = 0.65f + (r % 3) * 0.22f;
                Transform stalk = MakePartNoCol(cluster.transform, PrimitiveType.Cylinder, $"Reed_{r}",
                    new Vector3(Mathf.Cos(angle) * dist, height * 0.5f, Mathf.Sin(angle) * dist),
                    new Vector3(0.035f, height * 0.5f, 0.035f), _reedMat);
                stalk.localRotation = Quaternion.Euler((r - 2) * 5f, 0f, (r % 2 == 0 ? 1 : -1) * 6f);
                if (r % 2 == 0)
                {
                    MakePartNoCol(stalk, PrimitiveType.Capsule, "CattailHead",
                        new Vector3(0f, 0.78f, 0f), new Vector3(1.9f, 0.22f, 1.9f), _woodDark);
                }
            }
        }

        // =========================================================================
        // PACKAGE 5: MERCHANT SHOP, WELL, ORDER BOARD & BARN/SILO 3D MICRO-DETAILS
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

                // Left flank of Merchant Shop: produce crates, burlap sacks & brass milk pails
                TrySpawnMicroProp(microRoot.transform, _assets.VegetableCratePrefab, "MerchantCrateA",
                    merchantTf.TransformPoint(new Vector3(-2.75f, 0f, 0.85f)), shopYaw + 14f, 0.62f, addCol: true);
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "MerchantSackA",
                    merchantTf.TransformPoint(new Vector3(-2.85f, 0f, 0.05f)), shopYaw - 18f, 0.78f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.SackPrefab, "MerchantSackB",
                    merchantTf.TransformPoint(new Vector3(-2.55f, 0f, -0.58f)), shopYaw + 26f, 0.72f, addCol: false);
                TrySpawnMicroProp(microRoot.transform, _assets.MilkPailPrefab, "MerchantMilkPail",
                    merchantTf.TransformPoint(new Vector3(-2.52f, 0f, 1.48f)), shopYaw + 35f, 0.44f, addCol: false);

                // Right flank of Merchant Shop: wooden wheelbarrow, flower bed & firewood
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

        // =========================================================================
        // DYNAMIC DUSK-TO-DAWN ATMOSPHERE & LIGHTING
        // =========================================================================

        private void AddNightPointLight(Transform parent, Vector3 localPos, float range, float baseIntensity)
        {
            GameObject lightGo = new GameObject("WarmEveningLight");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.localPosition = localPos;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.78f, 0.42f);
            l.range = range;
            l.intensity = 0f;
            l.shadows = LightShadows.None; // Zero shadow-map overhead for silky FPS
            l.enabled = false;
            _nightLights.Add(l);
            _nightLightBaseIntensities.Add(baseIntensity);
        }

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

            // Emissive glass on village street lanterns & entrance arch
            if (_lanternGlassMat != null && _lanternGlassMat.HasProperty("_EmissionColor"))
            {
                _lanternGlassMat.EnableKeyword("_EMISSION");
                float em = Mathf.Lerp(0.18f, 2.6f, nightFactor);
                _lanternGlassMat.SetColor("_EmissionColor", new Color(1.0f, 0.76f, 0.32f) * em);
            }

            // Emissive warm cottage windows on background 3D village houses
            if (_windowGlowMat != null && _windowGlowMat.HasProperty("_EmissionColor"))
            {
                _windowGlowMat.EnableKeyword("_EMISSION");
                float wem = Mathf.Lerp(0.05f, 2.2f, nightFactor);
                _windowGlowMat.SetColor("_EmissionColor", new Color(1.0f, 0.80f, 0.38f) * wem);
            }

            // Hero soft warm point lights (only enabled when dusk/night)
            bool lightsOn = nightFactor > 0.04f;
            for (int i = 0; i < _nightLights.Count; i++)
            {
                Light l = _nightLights[i];
                if (l == null) continue;
                l.enabled = lightsOn;
                if (lightsOn)
                {
                    l.intensity = _nightLightBaseIntensities[i] * nightFactor;
                }
            }
        }

        private static float ComputeNightGlowFactor(float hour)
        {
            // Fade in smoothly 17:30 -> 19:30, full glow overnight, fade out 05:30 -> 07:00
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

        private static Vector3 ResolveCottagePosition()
        {
            GameObject house = GameObject.Find("Witchs_house");
            return house != null ? house.transform.position : new Vector3(2.5f, 0f, 16.0f);
        }

        private static Vector3 ResolveStationPosition(WorldStationKind kind, Vector3 fallback)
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
                return st.transform.position;
            }
            return fallback;
        }

        private static bool IsNearSoilPlot(Vector3 worldPos, float minClearance)
        {
            // Protect the starter 2x3 soil plot footprint (x in [-3..0], z in [3..4.5])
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

        private Material MakeTransparentMat(Color color, float smoothness)
        {
            Material m = new Material(_litShader);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // URP Transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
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

        private static Transform MakePartNoCol(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat, bool castShadows = false)
        {
            Transform t = MakeSolid(parent, type, name, localPos, localScale, mat);
            Collider col = t.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = t.GetComponent<Renderer>();
            if (r != null && !castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            return t;
        }
    }
}
