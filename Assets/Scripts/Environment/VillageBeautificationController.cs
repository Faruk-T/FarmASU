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
