using System.Collections;
using System.Collections.Generic;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Production;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarmASU.Environment
{
    /// <summary>
    /// Phase 7 Cozy Living Valley Perimeter Nature & Ambient Life:
    /// - Frames the outer valley (radius 25m..54m) with stylized low-poly pines, oak trees, mossy boulders,
    ///   and wildflower clusters while keeping the entire central 50m x 50m farmyard 100% open for building!
    /// - Adds gentle floating daytime meadow pollen motes and nighttime golden fireflies around the player.
    /// </summary>
    public class LivingWorldNatureSpawner : MonoBehaviour
    {
        public static LivingWorldNatureSpawner Instance { get; private set; }

        private ParticleSystem _dayMotes;
        private ParticleSystem _nightFireflies;
        private bool _spawnedPerimeter;
        private bool _spawnedStaticScenery;
        private GameObject _spawnedRuinedCar;
        private Material _trunkMat;
        private Material _pineDark;
        private Material _pineMid;
        private Material _oakGreen;
        private Material _oakWarm;
        private Material _rockMat;
        private Material _flowerGold;
        private Material _flowerCream;
        private Material _flowerLav;
        private const string TreeConfigResourcePath = "Environment/ValleyTreeAssetConfig";

        private GameObject[] _valleyTreePrefabs;
        private GameObject[] _heroTreePrefabs;
        private GameObject[] _slopeTreePrefabs;
        private GameObject[] _customBlenderTreePrefabs;
        private bool _treePrefabsLoaded;
        private readonly Dictionary<GameObject, (float height, float minY)> _prefabBoundsCache =
            new Dictionary<GameObject, (float height, float minY)>();

        private readonly HashSet<string> _clearedNodeIds = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, GameObject> _spawnedClearableNodes = new Dictionary<string, GameObject>(System.StringComparer.OrdinalIgnoreCase);

        public static LivingWorldNatureSpawner EnsureInstance()
        {
            if (Instance != null) return Instance;

            LivingWorldNatureSpawner existing = FindAnyObjectByType<LivingWorldNatureSpawner>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[LivingWorldNature]");
            Instance = go.AddComponent<LivingWorldNatureSpawner>();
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
            EnsureSurroundingValleyMountains();

            if (!_spawnedPerimeter)
            {
                _spawnedPerimeter = true;
                SpawnPerimeterNatureRing();
                StartCoroutine(EnsureNoStructureOverlapDeferred());
            }

            // Always ensure ambient meadow pollen motes, night fireflies & interactive grass exist even when
            // LoadGame() or SetupFreshDay1Farm() rebuilt the perimeter before Start() ran!
            if (_dayMotes == null)
            {
                CreateAmbientLifeParticles();
            }
            InteractiveGrassSystem.EnsureInstance();
        }

        private IEnumerator EnsureNoStructureOverlapDeferred()
        {
            yield return null;
            ClearOverlappingNatureForAllStructures();
        }

        /// <summary>
        /// Sculptures 360-degree scenic valley mountains around the outer terrain rim
        /// while keeping the entire 4-ring expandable valley plateau (158m x 158m around village center (-3, +6))
        /// 100% flat (Y = 0) using a smooth rounded-square SDF so all 96 expansion squares sit dead-flat.
        /// Runs automatically if the outer rim is flat OR if Ring 4 corners are not yet flattened.
        /// </summary>
        public static bool EnsureSurroundingValleyMountains(Terrain targetTerrain = null, TerrainData targetData = null, bool forceRebuild = false)
        {
            Terrain terrain = targetTerrain != null ? targetTerrain : Terrain.activeTerrain;
            if (terrain == null)
            {
                Terrain[] terrains = Terrain.activeTerrains;
                if (terrains != null && terrains.Length > 0) terrain = terrains[0];
            }

            TerrainData td = targetData != null ? targetData : (terrain != null ? terrain.terrainData : null);
            if (td == null) return false;

            int res = td.heightmapResolution;
            if (res < 33) return false;

            Vector3 size = td.size;
            Vector3 terrainPos = terrain != null ? terrain.transform.position : new Vector3(-size.x * 0.5f, 0f, -size.z * 0.5f + 15f);

            const float centerX = LandExpansionManager.VillageCenterX; // -3f
            const float centerZ = LandExpansionManager.VillageCenterZ; // +6f
            const float flatHalfExtent = LandExpansionManager.OuterHalfExtent + 4.0f; // 79m -> covers all 96 tiles!
            const float foothillsSpan = 105f;
            const float mountainPeakSpan = 340f;

            // Skip if mountains already exist on outer corners AND Ring 4 corners are already flat
            if (!forceRebuild)
            {
                int probe = Mathf.Clamp(res / 10, 2, res - 3);
                float sampleCorner = Mathf.Max(
                    td.GetHeight(probe, probe),
                    td.GetHeight(res - 1 - probe, res - 1 - probe));

                float r4CornerA = SampleHeightAtWorld(td, terrainPos, size, res, centerX + 74f, centerZ + 74f);
                float r4CornerB = SampleHeightAtWorld(td, terrainPos, size, res, centerX - 74f, centerZ - 74f);
                float r4EdgeE   = SampleHeightAtWorld(td, terrainPos, size, res, centerX + 74f, centerZ);
                if (sampleCorner > 6f && r4CornerA <= 0.35f && r4CornerB <= 0.35f && r4EdgeE <= 0.35f)
                {
                    return false;
                }
            }

            // Ensure vertical range supports dramatic alpine mountains
            if (size.y < 82f)
            {
                size.y = 82f;
                td.size = size;
            }

            float[,] heights = new float[res, res];

            for (int z = 0; z < res; z++)
            {
                float nz = (float)z / (res - 1);
                float worldZ = terrainPos.z + nz * size.z;
                float oz = Mathf.Max(0f, Mathf.Abs(worldZ - centerZ) - flatHalfExtent);

                for (int x = 0; x < res; x++)
                {
                    float nx = (float)x / (res - 1);
                    float worldX = terrainPos.x + nx * size.x;
                    float ox = Mathf.Max(0f, Mathf.Abs(worldX - centerX) - flatHalfExtent);

                    // Rounded-square SDF distance outside the flat 4-ring valley floor
                    float edgeDist = Mathf.Sqrt(ox * ox + oz * oz);
                    if (edgeDist <= 0.001f)
                    {
                        heights[z, x] = 0f;
                        continue;
                    }

                    // Smooth S-curve transition from flat 4-ring farm -> rolling green foothills -> tall alpine mountains
                    float footT = Mathf.Clamp01(edgeDist / foothillsSpan);
                    float footSmooth = footT * footT * (3f - 2f * footT);

                    float mtnT = Mathf.Clamp01((edgeDist - foothillsSpan * 0.55f) / (mountainPeakSpan - foothillsSpan * 0.55f));
                    float mtnSmooth = mtnT * mtnT * (3f - 2f * mtnT);

                    // Layered ridged Perlin noise for crisp alpine mountain silhouettes
                    float n1 = Mathf.PerlinNoise(nx * 5.2f + 11.3f, nz * 5.2f + 7.1f);
                    float n2 = Mathf.PerlinNoise(nx * 11.8f + 3.7f, nz * 11.8f + 19.4f);
                    float n3 = Mathf.PerlinNoise(nx * 23.5f + 5.1f, nz * 23.5f + 2.9f);

                    float ridge1 = 1f - Mathf.Abs(2f * n1 - 1f);
                    float ridge2 = 1f - Mathf.Abs(2f * n2 - 1f);
                    float ridgeBlend = ridge1 * 0.65f + ridge2 * 0.25f + n3 * 0.10f;

                    float foothillsHeight = footSmooth * (0.07f + 0.15f * n1);
                    float mountainHeight = mtnSmooth * (0.30f + 0.66f * (ridgeBlend * ridgeBlend));

                    heights[z, x] = Mathf.Clamp01(foothillsHeight + mountainHeight);
                }
            }

            td.SetHeights(0, 0, heights);
            if (terrain != null)
            {
                Vector3 tp = terrain.transform.position;
                terrain.transform.position = new Vector3(tp.x, 0f, tp.z);
                terrain.Flush();
            }
            return true;
        }

        private static float SampleHeightAtWorld(TerrainData td, Vector3 terrainPos, Vector3 size, int res, float worldX, float worldZ)
        {
            int hx = Mathf.Clamp(Mathf.RoundToInt(((worldX - terrainPos.x) / Mathf.Max(1f, size.x)) * (res - 1)), 0, res - 1);
            int hz = Mathf.Clamp(Mathf.RoundToInt(((worldZ - terrainPos.z) / Mathf.Max(1f, size.z)) * (res - 1)), 0, res - 1);
            return td.GetHeight(hx, hz);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 camPos = cam.transform.position;
            bool isNight = DayNightAtmosphereController.Instance != null && DayNightAtmosphereController.Instance.IsNightOrDusk;
            bool isRaining = WeatherManager.Instance != null && WeatherManager.Instance.IsRaining;

            if (_dayMotes != null)
            {
                _dayMotes.transform.position = new Vector3(camPos.x, 1.4f, camPos.z);
                bool showDay = !isNight && !isRaining;
                if (showDay && !_dayMotes.isPlaying) _dayMotes.Play();
                else if (!showDay && _dayMotes.isPlaying) _dayMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }

            if (_nightFireflies != null)
            {
                _nightFireflies.transform.position = new Vector3(camPos.x, 1.2f, camPos.z);
                bool showNight = isNight && !isRaining;
                if (showNight && !_nightFireflies.isPlaying) _nightFireflies.Play();
                else if (!showNight && _nightFireflies.isPlaying) _nightFireflies.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        public void MarkNodeCleared(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return;
            _clearedNodeIds.Add(nodeId);
            _spawnedClearableNodes.Remove(nodeId);
        }

        public bool IsNodeCleared(string nodeId)
        {
            return !string.IsNullOrEmpty(nodeId) && _clearedNodeIds.Contains(nodeId);
        }

        public string[] ExportClearedNatureIds()
        {
            string[] arr = new string[_clearedNodeIds.Count];
            _clearedNodeIds.CopyTo(arr);
            return arr;
        }

        public void ResetClearedNodesForNewGame()
        {
            _clearedNodeIds.Clear();
            RebuildPerimeterNatureRing();
        }

        public void LoadClearedNatureIds(string[] clearedIds)
        {
            _clearedNodeIds.Clear();
            if (clearedIds != null)
            {
                for (int i = 0; i < clearedIds.Length; i++)
                {
                    if (!string.IsNullOrEmpty(clearedIds[i]))
                    {
                        _clearedNodeIds.Add(clearedIds[i]);
                    }
                }
            }
            RebuildPerimeterNatureRing();
        }

        private void RebuildPerimeterNatureRing()
        {
            foreach (KeyValuePair<string, GameObject> kvp in _spawnedClearableNodes)
            {
                if (kvp.Value != null)
                {
                    if (Application.isPlaying) Destroy(kvp.Value);
                    else DestroyImmediate(kvp.Value);
                }
            }
            _spawnedClearableNodes.Clear();
            _spawnedPerimeter = true;
            SpawnPerimeterNatureRing();
        }

        private void EnsureSharedMaterials()
        {
            if (_trunkMat == null) _trunkMat = MakeMat(new Color32(104, 68, 40, 255));
            if (_pineDark == null) _pineDark = MakeMat(new Color32(42, 92, 48, 255));
            if (_pineMid == null) _pineMid = MakeMat(new Color32(58, 118, 58, 255));
            if (_oakGreen == null) _oakGreen = MakeMat(new Color32(80, 140, 60, 255));
            if (_oakWarm == null) _oakWarm = MakeMat(new Color32(104, 150, 58, 255));
            if (_rockMat == null) _rockMat = MakeMat(new Color32(126, 128, 122, 255));
            if (_flowerGold == null) _flowerGold = MakeMat(new Color32(248, 210, 62, 255));
            if (_flowerCream == null) _flowerCream = MakeMat(new Color32(250, 244, 224, 255));
            if (_flowerLav == null) _flowerLav = MakeMat(new Color32(186, 146, 232, 255));
        }

        private void EnsureTreePrefabsLoaded()
        {
            if (_treePrefabsLoaded) return;
            _treePrefabsLoaded = true;

            ValleyTreeAssetConfig cfg = Resources.Load<ValleyTreeAssetConfig>(TreeConfigResourcePath);
            if (cfg != null)
            {
                _valleyTreePrefabs = FilterRealisticOnlyPrefabs(cfg.ThickValleyTreePrefabs);
                _heroTreePrefabs = FilterRealisticOnlyPrefabs(cfg.HeroTreePrefabs);
                _slopeTreePrefabs = FilterRealisticOnlyPrefabs(cfg.SlopeTreePrefabs);
                _customBlenderTreePrefabs = System.Array.Empty<GameObject>();
            }

#if UNITY_EDITOR
            if (_valleyTreePrefabs == null || _valleyTreePrefabs.Length == 0)
            {
                _valleyTreePrefabs = LoadEditorPrefabs(new[]
                {
                    "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 6.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 7.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 8.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 6.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 7.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 8.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 7.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 8.prefab"
                });
            }
            if (_heroTreePrefabs == null || _heroTreePrefabs.Length == 0)
            {
                _heroTreePrefabs = LoadEditorPrefabs(new[]
                {
                    "Assets/Realistic Tree/Prefabs/URP/Ash/The Great Ash Tree.prefab"
                });
            }
            if (_slopeTreePrefabs == null || _slopeTreePrefabs.Length == 0)
            {
                _slopeTreePrefabs = LoadEditorPrefabs(new[]
                {
                    "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 6.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 7.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Chestnut/Chestnut 8.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 6.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 7.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/Ash 8.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Ash/The Great Ash Tree.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 7.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 8.prefab",
                    "Assets/Realistic Tree/Prefabs/URP/Spruce/Spruce 9.prefab"
                });
            }
#endif
        }

        private static GameObject[] FilterRealisticOnlyPrefabs(GameObject[] input)
        {
            if (input == null || input.Length == 0) return System.Array.Empty<GameObject>();
            List<GameObject> list = new List<GameObject>(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                GameObject p = input[i];
                if (p == null) continue;
                string n = p.name;
                // Exclude droopy Weeping Willow & stylized Blender trees so only Chestnut, Ash & Spruce spawn
                if (n.IndexOf("Willow", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("akasya", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("mese", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                    n.IndexOf("ladin", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    continue;
                }
                list.Add(p);
            }
            return list.ToArray();
        }

        private static GameObject[] FilterValidPrefabs(GameObject[] input)
        {
            if (input == null || input.Length == 0) return System.Array.Empty<GameObject>();
            List<GameObject> valid = new List<GameObject>(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                if (input[i] != null) valid.Add(input[i]);
            }
            return valid.ToArray();
        }

#if UNITY_EDITOR
        private static GameObject[] LoadEditorPrefabs(string[] paths)
        {
            List<GameObject> list = new List<GameObject>(paths.Length);
            for (int i = 0; i < paths.Length; i++)
            {
                GameObject p = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
                if (p != null) list.Add(p);
            }
            return list.ToArray();
        }
#endif

        private void SpawnPerimeterNatureRing()
        {
            EnsureSharedMaterials();
            EnsureTreePrefabsLoaded();
            bool hasCustomTrees = _customBlenderTreePrefabs != null && _customBlenderTreePrefabs.Length > 0;
            bool useRealisticTrees = hasCustomTrees || (_valleyTreePrefabs != null && _valleyTreePrefabs.Length > 0);
            System.Random rng = new System.Random(202608);

            // 0. Spawn the distant abandoned pickup truck inside locked expansion parcel tile_4_3 BEFORE gathering footprints
            EnsureRuinedCarSpawned();

            // 1. Thick-trunk Choppable Wild Trees + Breakable Mossy Boulders inside EVERY expansion square!
            LandExpansionZoneDef[] zones = LandExpansionManager.GetAllDefinitions();
            List<Vector3> tilePlaced = new List<Vector3>(8);
            List<Bounds> structureFootprints = new List<Bounds>(32);
            GatherStructureFootprints(structureFootprints);
            int fallingLeafBudget = 1; // Minimal subtle falling leaves on only 1 closest hero tree

            for (int zIdx = 0; zIdx < zones.Length; zIdx++)
            {
                LandExpansionZoneDef zone = zones[zIdx];
                tilePlaced.Clear();

                Vector3 signPos = zone.SignWorldPosition;
                float halfInner = useRealisticTrees ? (zone.SizeXZ.x * 0.5f - 2.35f) : (zone.SizeXZ.x * 0.5f - 1.55f);
                float minTreeSpacing = useRealisticTrees ? 5.2f : 3.25f;
                float minSignClearance = useRealisticTrees ? 3.5f : 2.75f;

                // Realistic broad-canopy Chestnut/Ash trees are much wider & lusher -> 2 per square fills the valley richly at high FPS!
                int treesInTile = useRealisticTrees
                    ? ((zone.Ring >= 3 && zIdx % 3 == 0) ? 3 : 2)
                    : (zone.Ring == 1 ? 3 : ((zIdx % 3 == 0) ? 4 : 3));

                for (int t = 0; t < treesInTile; t++)
                {
                    float ox = NextRange(rng, -halfInner, halfInner);
                    float oz = NextRange(rng, -halfInner, halfInner);
                    float scale = NextRange(rng, 0.84f, 1.38f);
                    float yaw = NextRange(rng, 0f, 360f);
                    bool isPine = ((zIdx + t) % 2 == 0);
                    Material foliage = isPine
                        ? (((zIdx + t) % 4 == 0) ? _pineDark : _pineMid)
                        : (((zIdx + t) % 3 == 0) ? _oakWarm : _oakGreen);

                    bool useCustomTree = false;
                    bool useHeroGreatAsh = false;
                    GameObject prefab = null;
                    float targetHeight = 7.5f;
                    if (useRealisticTrees)
                    {
                        useCustomTree = hasCustomTrees &&
                                        (_valleyTreePrefabs == null || _valleyTreePrefabs.Length == 0 || rng.NextDouble() < 0.65);
                        useHeroGreatAsh = !useCustomTree && zone.Ring >= 3 && t == 0 && (zIdx % 9 == 0) &&
                                          _heroTreePrefabs != null && _heroTreePrefabs.Length > 0;
                        prefab = useCustomTree
                            ? _customBlenderTreePrefabs[rng.Next(_customBlenderTreePrefabs.Length)]
                            : (useHeroGreatAsh
                                ? _heroTreePrefabs[rng.Next(_heroTreePrefabs.Length)]
                                : _valleyTreePrefabs[rng.Next(_valleyTreePrefabs.Length)]);
                        targetHeight = useCustomTree
                            ? GetNaturalCustomTreeHeight(prefab.name, rng, isSlope: false)
                            : (useHeroGreatAsh
                                ? NextRange(rng, 10.2f, 12.6f)
                                : NextRange(rng, 6.8f, 9.6f));
                    }

                    float buildingClearance = prefab != null ? GetTreeBuildingClearanceRadius(prefab.name) : 3.8f;

                    Vector3 candidate = new Vector3(zone.Center.x + ox, 0f, zone.Center.z + oz);
                    bool foundValidSpot = false;

                    // Nudge away from signpost, other trees in the tile, AND every building footprint + canopy clearance
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        if (!IsTooCloseXZ(candidate, signPos, minSignClearance) &&
                            !IsTooCloseToAnyXZ(candidate, tilePlaced, minTreeSpacing) &&
                            !IsOverlappingAnyStructure(candidate, buildingClearance, structureFootprints))
                        {
                            foundValidSpot = true;
                            break;
                        }
                        candidate = new Vector3(
                            zone.Center.x + NextRange(rng, -halfInner, halfInner),
                            0f,
                            zone.Center.z + NextRange(rng, -halfInner, halfInner));
                    }

                    string nodeId = $"tile_tree_{zone.ZoneId}_{t}";
                    if (!foundValidSpot || _clearedNodeIds.Contains(nodeId)) continue;

                    tilePlaced.Add(candidate);
                    SoilPlotPlacer.SampleGroundPointAndNormal(candidate, out Vector3 groundPos, out _);
                    GameObject treeObj;

                    if (useRealisticTrees && prefab != null)
                    {
                        bool keepFallingLeaves = !useCustomTree && zone.Ring == 1 && t == 0 && fallingLeafBudget > 0;
                        if (keepFallingLeaves) fallingLeafBudget--;
                        bool castShadows = zone.Ring <= 2;

                        treeObj = SpawnRealisticTree(
                            transform,
                            prefab,
                            groundPos,
                            yaw,
                            targetHeight,
                            addTrunkCollider: true,
                            keepFallingLeaves: keepFallingLeaves,
                            castShadows: castShadows,
                            rootSink: useCustomTree ? 0.14f : 0.16f);
                    }
                    else
                    {
                        treeObj = SpawnStylizedTree(groundPos, scale, isPine, _trunkMat, foliage);
                    }

                    ClearableNatureNode clearable = treeObj.AddComponent<ClearableNatureNode>();
                    float treeSize01 = useRealisticTrees
                        ? Mathf.InverseLerp(6.2f, 10.4f, targetHeight)
                        : Mathf.InverseLerp(0.84f, 1.38f, scale);
                    int treeDropCount = ClearableNatureNode.ComputeRewardTierFromNormalizedSize(treeSize01);
                    clearable.Configure(nodeId, NatureNodeKind.Tree, treeDropCount);
                    _spawnedClearableNodes[nodeId] = treeObj;
                }

                // 1 breakable mossy boulder per tile (~75% density so squares feel rich & varied)
                if ((zIdx % 4) != 3)
                {
                    float sx = NextRange(rng, 0.90f, 1.95f);
                    float sy = NextRange(rng, 0.55f, 1.08f);
                    float sz = NextRange(rng, 0.90f, 1.80f);
                    float rx = NextRange(rng, -8f, 8f);
                    float ry = NextRange(rng, 0f, 360f);
                    float rz = NextRange(rng, -8f, 8f);

                    Vector3 rockPos = new Vector3(
                        zone.Center.x + NextRange(rng, -halfInner, halfInner),
                        0f,
                        zone.Center.z + NextRange(rng, -halfInner, halfInner));

                    bool validRockSpot = false;
                    for (int attempt = 0; attempt < 10; attempt++)
                    {
                        if (!IsTooCloseXZ(rockPos, signPos, 2.5f) &&
                            !IsTooCloseToAnyXZ(rockPos, tilePlaced, 2.4f) &&
                            !IsOverlappingAnyStructure(rockPos, 2.8f, structureFootprints))
                        {
                            validRockSpot = true;
                            break;
                        }
                        rockPos = new Vector3(
                            zone.Center.x + NextRange(rng, -halfInner, halfInner),
                            0f,
                            zone.Center.z + NextRange(rng, -halfInner, halfInner));
                    }

                    string rockId = $"tile_rock_{zone.ZoneId}";
                    if (validRockSpot && !_clearedNodeIds.Contains(rockId))
                    {
                        SoilPlotPlacer.SampleGroundPointAndNormal(rockPos, out Vector3 groundPos, out _);
                        GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        rock.name = $"ValleyBoulder_{zone.ZoneId}";
                        rock.transform.SetParent(transform, false);
                        rock.transform.position = groundPos + Vector3.up * (sy * 0.30f);
                        rock.transform.rotation = Quaternion.Euler(rx, ry, rz);
                        rock.transform.localScale = new Vector3(sx, sy, sz);
                        Renderer rr = rock.GetComponent<Renderer>();
                        if (rr != null) rr.sharedMaterial = _rockMat;

                        ClearableNatureNode clearable = rock.AddComponent<ClearableNatureNode>();
                        float rockMetric = ((sx + sz) * 0.5f) * 0.70f + sy * 0.30f;
                        float rockSize01 = Mathf.InverseLerp(0.85f, 1.56f, rockMetric);
                        int rockDropCount = ClearableNatureNode.ComputeRewardTierFromNormalizedSize(rockSize01);
                        clearable.Configure(rockId, NatureNodeKind.Boulder, rockDropCount);
                        _spawnedClearableNodes[rockId] = rock;
                    }
                }
            }

            // 2. Static Scenic Foothill & Mountain-Slope Forest + Wildflowers (spawned once, zero colliders for fast FPS!)
            if (!_spawnedStaticScenery)
            {
                _spawnedStaticScenery = true;
                SpawnOuterSlopeForest(rng);
                SpawnMeadowWildflowers(rng);
            }
        }

        private void SpawnOuterSlopeForest(System.Random rng)
        {
            GameObject slopeRoot = new GameObject("[ValleySlopeForest]");
            slopeRoot.transform.SetParent(transform, false);

            const float cx = LandExpansionManager.VillageCenterX;
            const float cz = LandExpansionManager.VillageCenterZ;
            const float minHalf = LandExpansionManager.OuterHalfExtent + 7.5f; // Starts right behind Ring 4!

            bool hasCustomSlope = _customBlenderTreePrefabs != null && _customBlenderTreePrefabs.Length > 0;
            bool useRealistic = hasCustomSlope || (_slopeTreePrefabs != null && _slopeTreePrefabs.Length > 0);
            int slopeTreeCount = useRealistic ? 160 : 240;

            for (int i = 0; i < slopeTreeCount; i++)
            {
                float angle = ((float)i / slopeTreeCount) * Mathf.PI * 2f + NextRange(rng, -0.06f, 0.06f);
                float dist = NextRange(rng, minHalf + 4f, 225f);
                float wx = cx + Mathf.Cos(angle) * dist;
                float wz = cz + Mathf.Sin(angle) * dist;

                // Keep completely outside the 96-tile flat expansion farm
                if (Mathf.Abs(wx - cx) < minHalf && Mathf.Abs(wz - cz) < minHalf)
                {
                    if (Mathf.Abs(wx - cx) >= Mathf.Abs(wz - cz))
                        wx = cx + Mathf.Sign(wx - cx) * (minHalf + NextRange(rng, 3f, 26f));
                    else
                        wz = cz + Mathf.Sign(wz - cz) * (minHalf + NextRange(rng, 3f, 26f));
                }

                Vector3 probe = new Vector3(wx, 0f, wz);
                SoilPlotPlacer.SampleGroundPointAndNormal(probe, out Vector3 groundPos, out _);

                if (useRealistic)
                {
                    bool pickCustom = hasCustomSlope &&
                                      (_slopeTreePrefabs == null || _slopeTreePrefabs.Length == 0 || rng.NextDouble() < 0.65);
                    GameObject prefab = pickCustom
                        ? _customBlenderTreePrefabs[rng.Next(_customBlenderTreePrefabs.Length)]
                        : _slopeTreePrefabs[rng.Next(_slopeTreePrefabs.Length)];
                    float yaw = NextRange(rng, 0f, 360f);
                    float targetHeight = pickCustom
                        ? GetNaturalCustomTreeHeight(prefab.name, rng, isSlope: true)
                        : NextRange(rng, 9.5f, 15.5f);
                    SpawnRealisticTree(
                        slopeRoot.transform,
                        prefab,
                        groundPos,
                        yaw,
                        targetHeight,
                        addTrunkCollider: false,
                        keepFallingLeaves: false,
                        castShadows: false,
                        rootSink: 0.45f);
                }
                else
                {
                    Vector3 treePos = groundPos - Vector3.up * 0.30f;
                    float scale = NextRange(rng, 1.15f, 2.25f);
                    bool isPine = (i % 3 != 0);
                    Material foliage = isPine
                        ? ((i % 2 == 0) ? _pineDark : _pineMid)
                        : ((i % 4 == 0) ? _oakWarm : _oakGreen);

                    SpawnLightweightSlopeTree(slopeRoot.transform, treePos, scale, isPine, _trunkMat, foliage);
                }
            }
        }

        /// <summary>
        /// Removes any spawned wild trees or boulders whose trunk or wide canopy overlaps
        /// any existing building/structure in the scene (starter farmstead, saved buildings, or newly built structures).
        /// </summary>
        public void ClearOverlappingNatureForAllStructures()
        {
            List<Bounds> footprints = new List<Bounds>(32);
            GatherStructureFootprints(footprints);
            if (footprints.Count == 0) return;

            ClearNodesAgainstFootprints(footprints);
        }

        /// <summary>
        /// Removes any spawned wild trees or boulders overlapping a specific newly placed structure.
        /// </summary>
        public void ClearOverlappingNatureNearObject(GameObject structureObj)
        {
            if (structureObj == null) return;
            if (!TryComputeStructureBounds(structureObj, out Bounds b)) return;
            if (b.size.x < 1.2f && b.size.z < 1.2f) return;

            List<Bounds> single = new List<Bounds>(1) { b };
            ClearNodesAgainstFootprints(single);
        }

        private void ClearNodesAgainstFootprints(List<Bounds> footprints)
        {
            if (_spawnedClearableNodes.Count > 0)
            {
                List<string> toRemove = new List<string>();
                foreach (KeyValuePair<string, GameObject> kvp in _spawnedClearableNodes)
                {
                    GameObject go = kvp.Value;
                    if (go == null)
                    {
                        toRemove.Add(kvp.Key);
                        continue;
                    }

                    bool isBoulder = kvp.Key.IndexOf("rock", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    float clearance = isBoulder ? 2.8f : GetTreeBuildingClearanceRadius(go.name);
                    if (IsOverlappingAnyStructure(go.transform.position, clearance, footprints))
                    {
                        if (Application.isPlaying) Destroy(go);
                        else DestroyImmediate(go);
                        toRemove.Add(kvp.Key);
                    }
                }

                for (int i = 0; i < toRemove.Count; i++)
                {
                    _spawnedClearableNodes.Remove(toRemove[i]);
                }
            }

            // Also guard outer slope forest trees near edge structures
            Transform slopeRoot = transform.Find("[ValleySlopeForest]");
            if (slopeRoot != null)
            {
                for (int i = slopeRoot.childCount - 1; i >= 0; i--)
                {
                    Transform child = slopeRoot.GetChild(i);
                    if (child == null) continue;
                    float clearance = GetTreeBuildingClearanceRadius(child.name);
                    if (IsOverlappingAnyStructure(child.position, clearance, footprints))
                    {
                        if (Application.isPlaying) Destroy(child.gameObject);
                        else DestroyImmediate(child.gameObject);
                    }
                }
            }
        }

        private static float GetTreeBuildingClearanceRadius(string nameOrPrefab)
        {
            if (string.IsNullOrEmpty(nameOrPrefab)) return 4.6f;
            if (nameOrPrefab.IndexOf("akasya", System.StringComparison.OrdinalIgnoreCase) >= 0) return 7.4f;
            if (nameOrPrefab.IndexOf("Great Ash", System.StringComparison.OrdinalIgnoreCase) >= 0) return 6.6f;
            if (nameOrPrefab.IndexOf("mese", System.StringComparison.OrdinalIgnoreCase) >= 0) return 5.0f;
            if (nameOrPrefab.IndexOf("ladin", System.StringComparison.OrdinalIgnoreCase) >= 0) return 4.2f;
            return 5.2f;
        }

        private static void GatherStructureFootprints(List<Bounds> outFootprints)
        {
            outFootprints.Clear();
            HashSet<Transform> visited = new HashSet<Transform>();

            void TryAddRoot(Transform rootTf)
            {
                if (rootTf == null || !rootTf.gameObject.activeInHierarchy) return;
                if (!visited.Add(rootTf)) return;
                if (rootTf.GetComponent<ClearableNatureNode>() != null) return;
                if (TryComputeStructureBounds(rootTf.gameObject, out Bounds b))
                {
                    if (b.size.x >= 1.2f || b.size.z >= 1.2f)
                    {
                        outFootprints.Add(b);
                    }
                }
            }

            // 1. All player-built & save-restored buildings (ignore animals, fences, flat paths, soil plots)
            RemovableStructure[] removables = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < removables.Length; i++)
            {
                RemovableStructure rs = removables[i];
                if (rs == null) continue;
                string id = rs.StructureId;
                if (string.IsNullOrEmpty(id)) continue;
                if (id == "farm_cow" || id == "farm_chicken" || id == "farm_sheep" || id == "farm_rooster" || id == "soil_plot" ||
                    id == "stone_path_tile" || id == "stone_path" ||
                    id == "fence_post_single" || id == "corner_post" ||
                    id == "fence_gate_wood" || id == "fence_gate")
                {
                    continue;
                }
                TryAddRoot(rs.transform);
            }

            // 2. All production buildings (Fırın, Mandıra, Şeker Değirmeni, Yem Değirmeni)
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                if (machines[i] != null) TryAddRoot(FindBuildingRoot(machines[i].transform));
            }

            // 3. Animal Barns, Chicken Coops & World Stations (Ambar, Tüccar, Sipariş Panosu, Silo)
            AnimalBarnController[] barns = FindObjectsByType<AnimalBarnController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < barns.Length; i++)
            {
                if (barns[i] != null) TryAddRoot(FindBuildingRoot(barns[i].transform));
            }

            ChickenCoopController[] coops = FindObjectsByType<ChickenCoopController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < coops.Length; i++)
            {
                if (coops[i] != null) TryAddRoot(FindBuildingRoot(coops[i].transform));
            }

            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null) TryAddRoot(FindBuildingRoot(stations[i].transform));
            }

            // 3b. Distant Abandoned / Repaired Pickup Truck (keep trees & boulders cleanly away from the car)
            RuinedCarInteractable[] cars = FindObjectsByType<RuinedCarInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < cars.Length; i++)
            {
                if (cars[i] != null) TryAddRoot(cars[i].transform);
            }
            FarmTruckVehicleController[] trucks = FindObjectsByType<FarmTruckVehicleController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < trucks.Length; i++)
            {
                if (trucks[i] != null) TryAddRoot(trucks[i].transform);
            }

            // 4. Starter [Farmstead] structures (house, barn, etc.)
            GameObject farmstead = GameObject.Find("[Farmstead]");
            if (farmstead != null)
            {
                for (int i = 0; i < farmstead.transform.childCount; i++)
                {
                    Transform child = farmstead.transform.GetChild(i);
                    if (child == null || !child.gameObject.activeInHierarchy) continue;
                    string n = child.name;
                    if (n.IndexOf("Light", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Ground", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Path", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }
                    TryAddRoot(child);
                }
            }
        }

        private static Transform FindBuildingRoot(Transform t)
        {
            if (t == null) return null;
            RemovableStructure rs = t.GetComponentInParent<RemovableStructure>();
            if (rs != null) return rs.transform;

            Transform cur = t;
            while (cur.parent != null && cur.parent.name != "[Farmstead]" && cur.parent.name != "[World]")
            {
                cur = cur.parent;
            }
            return cur;
        }

        private static bool TryComputeStructureBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            bool hasAny = false;
            MeshRenderer[] renderers = go.GetComponentsInChildren<MeshRenderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer r = renderers[i];
                if (r == null || !r.enabled) continue;
                if (r.GetComponentInParent<ClearableNatureNode>() != null) continue;
                if (!hasAny) { bounds = r.bounds; hasAny = true; }
                else bounds.Encapsulate(r.bounds);
            }
            return hasAny;
        }

        private static bool IsOverlappingAnyStructure(Vector3 posXZ, float treeRadius, List<Bounds> footprints)
        {
            if (footprints == null || footprints.Count == 0) return false;
            for (int i = 0; i < footprints.Count; i++)
            {
                Bounds b = footprints[i];
                if (posXZ.x >= b.min.x - treeRadius && posXZ.x <= b.max.x + treeRadius &&
                    posXZ.z >= b.min.z - treeRadius && posXZ.z <= b.max.z + treeRadius)
                {
                    return true;
                }
            }
            return false;
        }

        public void EnsureRuinedCarSpawned()
        {
            if (FarmTruckVehicleController.ActiveTruck != null) return;
            if (_spawnedRuinedCar != null) return;
            if (RuinedCarInteractable.ActiveInstance != null)
            {
                _spawnedRuinedCar = RuinedCarInteractable.ActiveInstance.gameObject;
                return;
            }

            if (!LandExpansionManager.TryGetDefinition(RuinedCarInteractable.TargetZoneId, out LandExpansionZoneDef zone))
            {
                return;
            }

            GameObject carPrefab = null;
            RuinedCarAssetConfig cfg = Resources.Load<RuinedCarAssetConfig>("Environment/RuinedCarAssetConfig");
            if (cfg != null && cfg.CarPrefab != null)
            {
                carPrefab = cfg.CarPrefab;
            }
#if UNITY_EDITOR
            if (carPrefab == null)
            {
                carPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Environment/harabe_araba.prefab");
            }
#endif
            if (carPrefab == null) return;

            // Place cleanly inside tile_4_3 (~64m away from main farmstead), clear of the inner-edge signpost
            Vector3 probe = zone.Center + new Vector3(1.1f, 0f, 0.8f);
            SoilPlotPlacer.SampleGroundPointAndNormal(probe, out Vector3 groundPos, out _);

            GameObject carObj = Instantiate(carPrefab, groundPos, Quaternion.Euler(0f, 215f, 0f), transform);
            carObj.name = "Harabe_Ciftlik_Kamyoneti";
            RuinedCarInteractable interactable = carObj.GetComponent<RuinedCarInteractable>();
            if (interactable == null) interactable = carObj.AddComponent<RuinedCarInteractable>();
            interactable.Configure(RuinedCarInteractable.TargetZoneId, RuinedCarInteractable.DefaultRepairGoldCost);
            _spawnedRuinedCar = carObj;
        }

        private static float GetNaturalCustomTreeHeight(string prefabName, System.Random rng, bool isSlope)
        {
            if (prefabName.IndexOf("akasya", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return isSlope ? NextRange(rng, 7.8f, 10.6f) : NextRange(rng, 5.8f, 7.6f);
            }
            if (prefabName.IndexOf("ladin", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return isSlope ? NextRange(rng, 10.8f, 15.4f) : NextRange(rng, 8.6f, 12.2f);
            }
            // Mese (Oak)
            return isSlope ? NextRange(rng, 8.2f, 11.8f) : NextRange(rng, 6.4f, 8.8f);
        }

        private GameObject SpawnRealisticTree(
            Transform parent,
            GameObject prefab,
            Vector3 groundPos,
            float yaw,
            float targetHeight,
            bool addTrunkCollider,
            bool keepFallingLeaves,
            bool castShadows,
            float rootSink)
        {
            GameObject root = new GameObject($"Wild_{prefab.name}");
            root.transform.SetParent(parent, false);
            root.transform.position = groundPos;
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            GameObject instance = Instantiate(prefab, root.transform, false);
            instance.name = "Model";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            // Strip heavy falling-leaf ParticleSystems on distant/non-hero trees so FPS stays buttery smooth
            if (!keepFallingLeaves)
            {
                ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < systems.Length; i++)
                {
                    if (systems[i] == null) continue;
                    ParticleSystemRenderer psr = systems[i].GetComponent<ParticleSystemRenderer>();
                    if (Application.isPlaying)
                    {
                        Destroy(systems[i]);
                        if (psr != null) Destroy(psr);
                    }
                    else
                    {
                        DestroyImmediate(systems[i]);
                        if (psr != null) DestroyImmediate(psr);
                    }
                }
            }

            // Compute & cache natural unscaled height/minY once per prefab so every tree scales proportionally
            if (!_prefabBoundsCache.TryGetValue(prefab, out (float height, float minY) metrics))
            {
                metrics = MeasureLocalMeshBounds(instance);
                _prefabBoundsCache[prefab] = metrics;
            }

            float uniformScale = targetHeight / Mathf.Max(0.5f, metrics.height);
            uniformScale = Mathf.Clamp(uniformScale, 0.15f, 3.5f);
            instance.transform.localScale = Vector3.one * uniformScale;
            instance.transform.localPosition = new Vector3(0f, -(metrics.minY * uniformScale) - rootSink, 0f);

            if (!castShadows)
            {
                MeshRenderer[] mrs = instance.GetComponentsInChildren<MeshRenderer>(true);
                for (int i = 0; i < mrs.Length; i++)
                {
                    if (mrs[i] != null) mrs[i].shadowCastingMode = ShadowCastingMode.Off;
                }
            }

            if (addTrunkCollider)
            {
                // Solid trunk capsule collider: blocks walking through thick trunks & gives crisp crosshair Axe targeting!
                CapsuleCollider trunkCol = root.AddComponent<CapsuleCollider>();
                trunkCol.direction = 1; // Y-axis
                trunkCol.radius = targetHeight >= 10f ? 0.88f : 0.60f;
                trunkCol.height = 3.4f;
                trunkCol.center = new Vector3(0f, 1.7f, 0f);
            }

            return root;
        }

        private static (float height, float minY) MeasureLocalMeshBounds(GameObject instance)
        {
            MeshFilter[] filters = instance.GetComponentsInChildren<MeshFilter>(true);
            bool hasAny = false;
            float minY = 0f;
            float maxY = 8f;

            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds mb = mf.sharedMesh.bounds;
                Vector3 localMin = instance.transform.InverseTransformPoint(mf.transform.TransformPoint(mb.min));
                Vector3 localMax = instance.transform.InverseTransformPoint(mf.transform.TransformPoint(mb.max));
                float lo = Mathf.Min(localMin.y, localMax.y);
                float hi = Mathf.Max(localMin.y, localMax.y);
                if (!hasAny)
                {
                    minY = lo;
                    maxY = hi;
                    hasAny = true;
                }
                else
                {
                    if (lo < minY) minY = lo;
                    if (hi > maxY) maxY = hi;
                }
            }

            float h = hasAny ? Mathf.Max(0.5f, maxY - minY) : 8.0f;
            return (h, hasAny ? minY : 0f);
        }

        private void SpawnLightweightSlopeTree(Transform parent, Vector3 pos, float scale, bool isPine, Material trunkMat, Material leafMat)
        {
            GameObject root = new GameObject(isPine ? "SlopePine" : "SlopeOak");
            root.transform.SetParent(parent, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;

            CreateNoColPrimitive(root.transform, PrimitiveType.Cylinder, "Trunk", new Vector3(0f, 1.35f, 0f), new Vector3(0.48f, 1.45f, 0.48f), trunkMat);
            if (isPine)
            {
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier1", new Vector3(0f, 2.95f, 0f), new Vector3(2.65f, 1.75f, 2.65f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier2", new Vector3(0f, 4.35f, 0f), new Vector3(1.65f, 1.45f, 1.65f), leafMat);
            }
            else
            {
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Crown", new Vector3(0f, 3.35f, 0f), new Vector3(3.05f, 2.35f, 3.05f), leafMat);
            }
        }

        private void SpawnMeadowWildflowers(System.Random rng)
        {
            for (int i = 0; i < 140; i++)
            {
                float angle = NextRange(rng, 0f, Mathf.PI * 2f);
                float radius = NextRange(rng, 16.5f, 74.0f);
                Vector3 rawPos = new Vector3(
                    LandExpansionManager.VillageCenterX + Mathf.Cos(angle) * radius,
                    0f,
                    LandExpansionManager.VillageCenterZ + Mathf.Sin(angle) * radius);
                SoilPlotPlacer.SampleGroundPointAndNormal(rawPos, out Vector3 groundPos, out _);

                Material blossom = (i % 3 == 0) ? _flowerGold : (i % 3 == 1 ? _flowerCream : _flowerLav);
                SpawnFlowerCluster(groundPos, blossom, _oakGreen, rng);
            }
        }

        private static bool IsTooCloseXZ(Vector3 a, Vector3 b, float minDist)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return (dx * dx + dz * dz) < (minDist * minDist);
        }

        private static bool IsTooCloseToAnyXZ(Vector3 candidate, List<Vector3> existing, float minDist)
        {
            float sq = minDist * minDist;
            for (int i = 0; i < existing.Count; i++)
            {
                float dx = candidate.x - existing[i].x;
                float dz = candidate.z - existing[i].z;
                if (dx * dx + dz * dz < sq) return true;
            }
            return false;
        }

        private GameObject SpawnStylizedTree(Vector3 pos, float scale, bool isPine, Material trunkMat, Material leafMat)
        {
            GameObject root = new GameObject(isPine ? "ValleyPineTree" : "ValleyOakTree");
            root.transform.SetParent(transform, false);
            root.transform.position = pos;
            root.transform.localScale = Vector3.one * scale;

            // Trunk (keeps collider so player can look directly at trunk with crosshair & doesn't walk through)
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(root.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            trunk.transform.localScale = new Vector3(0.46f, 1.35f, 0.46f);
            trunk.GetComponent<Renderer>().sharedMaterial = trunkMat;

            if (isPine)
            {
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier1", new Vector3(0f, 2.75f, 0f), new Vector3(2.55f, 1.55f, 2.55f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier2", new Vector3(0f, 3.85f, 0f), new Vector3(1.90f, 1.40f, 1.90f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "Tier3", new Vector3(0f, 4.75f, 0f), new Vector3(1.15f, 1.15f, 1.15f), leafMat);
            }
            else
            {
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "CrownMain", new Vector3(0f, 3.35f, 0f), new Vector3(2.85f, 2.25f, 2.85f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "CrownSideA", new Vector3(0.95f, 2.95f, 0.45f), new Vector3(1.75f, 1.55f, 1.75f), leafMat);
                CreateNoColPrimitive(root.transform, PrimitiveType.Sphere, "CrownSideB", new Vector3(-0.85f, 3.10f, -0.55f), new Vector3(1.65f, 1.50f, 1.65f), leafMat);
            }

            return root;
        }

        private void SpawnFlowerCluster(Vector3 pos, Material petalMat, Material stemMat, System.Random rng)
        {
            GameObject cluster = new GameObject("WildflowerCluster");
            cluster.transform.SetParent(transform, false);
            cluster.transform.position = pos;

            for (int f = 0; f < 3; f++)
            {
                Vector3 off = new Vector3(NextRange(rng, -0.45f, 0.45f), 0f, NextRange(rng, -0.45f, 0.45f));
                CreateNoColPrimitive(cluster.transform, PrimitiveType.Cube, $"Stem_{f}", off + new Vector3(0f, 0.11f, 0f), new Vector3(0.04f, 0.22f, 0.04f), stemMat);
                CreateNoColPrimitive(cluster.transform, PrimitiveType.Sphere, $"Petal_{f}", off + new Vector3(0f, 0.24f, 0f), new Vector3(0.16f, 0.10f, 0.16f), petalMat);
            }
        }

        private void CreateAmbientLifeParticles()
        {
            if (!Application.isPlaying) return;

            Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                       ?? Shader.Find("Particles/Standard Unlit")
                       ?? Shader.Find("Sprites/Default");
            Material mat = new Material(s);

            // Tiny pinpoint drifting meadow motes (very sparse)
            _dayMotes = CreateAmbientSystem("MeadowDayMotes", new Color(1.0f, 0.96f, 0.72f, 0.45f), 0.018f, 0.8f, mat);
            // Tiny pinpoint warm nighttime fireflies (sparse & delicate)
            _nightFireflies = CreateAmbientSystem("NightFireflies", new Color(1.0f, 0.88f, 0.34f, 0.78f), 0.024f, 1.5f, mat);
        }

        private ParticleSystem CreateAmbientSystem(string goName, Color color, float size, float rate, Material mat)
        {
            GameObject go = new GameObject(goName);
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.28f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.35f);
            main.startColor = color;
            main.maxParticles = 10;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            ParticleSystem.EmissionModule em = ps.emission;
            em.rateOverTime = rate;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(22f, 2.2f, 22f);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;

            ParticleSystemRenderer rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null) rend.sharedMaterial = mat;

            return ps;
        }

        private static void CreateNoColPrimitive(Transform parent, PrimitiveType type, string name, Vector3 pos, Vector3 scale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            Renderer r = go.GetComponent<Renderer>();
            if (r != null && mat != null) r.sharedMaterial = mat;
        }

        private static Material MakeMat(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material mat = new Material(shader);
            mat.enableInstancing = true;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            else mat.color = color;
            return mat;
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
