using System.Collections.Generic;
using FarmASU.Environment;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Manages a living honeybee colony on every placed Beehive ("Arı Kovanı"):
    /// - Resolves all exact Blender-exported entrance holes (3 bottom flight-board lanes + front lower/upper oval holes + left/right side oval holes)
    ///   and resting perches on the galvanized roof & flight board.
    /// - Discovers nearby crops/fruit blossoms and spawns delicate ground wildflowers around the hive so bees always have
    ///   real colorful petals to hover over, land on, and sip nectar from.
    /// - Spawns a colony of 8 articulated 3D honeybees with staggered behaviors (crawling into/out of holes, resting/fanning on board,
    ///   foraging ground flowers, playful hovering) so the hive is immediately alive and endlessly inspectable up close!
    /// </summary>
    public class BeehiveColonyController : MonoBehaviour
    {
        public sealed class HiveEntryPath
        {
            public string Name;
            public Transform Ledge;
            public Transform Mouth;
            public Transform Inside;
            public bool IsBottomSlot;
            public BeeAgentAI ReservedBy;

            public bool IsValid => Ledge != null && Mouth != null && Inside != null;
            public Vector3 LedgePos => Ledge.position;
            public Vector3 MouthPos => IsBottomSlot ? Mouth.position - Vector3.up * 0.006f : Mouth.position;
            public Vector3 InsidePos => IsBottomSlot ? Inside.position - Vector3.up * 0.006f : Inside.position;
            public Vector3 OutwardDir
            {
                get
                {
                    Vector3 d = LedgePos - InsidePos;
                    d.y = 0f;
                    return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
                }
            }
        }

        [Header("Colony Settings")]
        [SerializeField] private int _beeCount = 8;
        [SerializeField] private int _wildflowerCount = 10;

        private readonly List<HiveEntryPath> _entries = new List<HiveEntryPath>();
        private readonly List<Transform> _restPerches = new List<Transform>();
        private readonly List<Vector3> _flowerPerches = new List<Vector3>();
        private readonly List<BeeAgentAI> _bees = new List<BeeAgentAI>();
        private readonly List<GameObject> _spawnedWildflowers = new List<GameObject>();
        private GameObject _colonyRoot;
        private GameObject _flowersRoot;
        private bool _initialized;
        private int _colonyId;
        private static int s_nextColonyId;

        public IReadOnlyList<HiveEntryPath> Entries => _entries;
        public IReadOnlyList<Transform> RestPerches => _restPerches;

        private void Start()
        {
            if (!Application.isPlaying) return;
            InitializeColony();
        }

        private void OnDestroy()
        {
            if (_colonyRoot != null)
            {
                if (Application.isPlaying) Destroy(_colonyRoot);
                else DestroyImmediate(_colonyRoot);
            }
            if (_flowersRoot != null)
            {
                if (Application.isPlaying) Destroy(_flowersRoot);
                else DestroyImmediate(_flowersRoot);
            }
        }

        public void InitializeColony()
        {
            if (_initialized) return;
            _initialized = true;
            _colonyId = ++s_nextColonyId;

            ResolveHiveAnchors();
            SpawnSurroundingWildflowers();
            SpawnBees();
        }

        private void ResolveHiveAnchors()
        {
            _entries.Clear();
            _restPerches.Clear();

            AddEntry("Bottom_L", "Entry_Bottom_Ledge_L", "Entry_Bottom_Mouth_L", "Entry_Bottom_Inside_L", isBottomSlot: true);
            AddEntry("Bottom_C", "Entry_Bottom_Ledge_C", "Entry_Bottom_Mouth_C", "Entry_Bottom_Inside_C", isBottomSlot: true);
            AddEntry("Bottom_R", "Entry_Bottom_Ledge_R", "Entry_Bottom_Mouth_R", "Entry_Bottom_Inside_R", isBottomSlot: true);
            AddEntry("FrontLow", "Entry_FrontLow_Ledge", "Entry_FrontLow_Mouth", "Entry_FrontLow_Inside", isBottomSlot: false);
            AddEntry("FrontHigh", "Entry_FrontHigh_Ledge", "Entry_FrontHigh_Mouth", "Entry_FrontHigh_Inside", isBottomSlot: false);
            AddEntry("SideLeft", "Entry_SideLeft_Ledge", "Entry_SideLeft_Mouth", "Entry_SideLeft_Inside", isBottomSlot: false);
            AddEntry("SideRight", "Entry_SideRight_Ledge", "Entry_SideRight_Mouth", "Entry_SideRight_Inside", isBottomSlot: false);

            string[] restNames = { "Roof_Rest_1", "Roof_Rest_2", "Roof_Rest_3", "Roof_Rest_4", "Board_Rest_1", "Board_Rest_2" };
            for (int i = 0; i < restNames.Length; i++)
            {
                Transform t = FindDeepChild(transform, restNames[i]);
                if (t != null) _restPerches.Add(t);
            }
        }

        private void AddEntry(string name, string ledgeName, string mouthName, string insideName, bool isBottomSlot)
        {
            Transform ledge = FindDeepChild(transform, ledgeName);
            Transform mouth = FindDeepChild(transform, mouthName);
            Transform inside = FindDeepChild(transform, insideName);
            if (ledge != null && mouth != null && inside != null)
            {
                _entries.Add(new HiveEntryPath
                {
                    Name = name,
                    Ledge = ledge,
                    Mouth = mouth,
                    Inside = inside,
                    IsBottomSlot = isBottomSlot
                });
            }
        }

        public HiveEntryPath TryReserveEntry(BeeAgentAI bee, bool preferFront = true)
        {
            if (_entries.Count == 0) return null;

            List<HiveEntryPath> candidates = new List<HiveEntryPath>();
            for (int i = 0; i < _entries.Count; i++)
            {
                HiveEntryPath e = _entries[i];
                if (e.ReservedBy == null || e.ReservedBy == bee)
                {
                    candidates.Add(e);
                }
            }

            if (candidates.Count == 0)
            {
                // All lanes temporarily busy -> share any lane cleanly
                return _entries[Random.Range(0, _entries.Count)];
            }

            // Slightly favor the visible front bottom flight board & front oval holes so players inspecting the hive
            // constantly witness detailed crawling in and out!
            HiveEntryPath chosen = null;
            if (preferFront && Random.value < 0.72f)
            {
                List<HiveEntryPath> frontOnly = new List<HiveEntryPath>();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (!candidates[i].Name.StartsWith("Side")) frontOnly.Add(candidates[i]);
                }
                if (frontOnly.Count > 0)
                {
                    chosen = frontOnly[Random.Range(0, frontOnly.Count)];
                }
            }

            if (chosen == null) chosen = candidates[Random.Range(0, candidates.Count)];
            chosen.ReservedBy = bee;
            return chosen;
        }

        public void ReleaseEntry(HiveEntryPath entry, BeeAgentAI bee)
        {
            if (entry != null && entry.ReservedBy == bee)
            {
                entry.ReservedBy = null;
            }
        }

        public Vector3 PickFlowerLandingPoint()
        {
            // Also check dynamically for nearby planted crops / fruit trees!
            if (Random.value < 0.25f)
            {
                FarmSoilPlot[] plots = FindObjectsByType<FarmSoilPlot>(FindObjectsInactive.Exclude);
                List<Vector3> cropSpots = new List<Vector3>();
                for (int i = 0; i < plots.Length; i++)
                {
                    FarmSoilPlot plot = plots[i];
                    if (plot == null || !plot.HasPlantedCrop) continue;
                    float dSq = (plot.transform.position - transform.position).sqrMagnitude;
                    if (dSq < 110f)
                    {
                        cropSpots.Add(plot.transform.position + new Vector3(Random.Range(-0.22f, 0.22f), 0.34f, Random.Range(-0.22f, 0.22f)));
                    }
                }
                if (cropSpots.Count > 0)
                {
                    return cropSpots[Random.Range(0, cropSpots.Count)];
                }
            }

            if (_flowerPerches.Count > 0)
            {
                return _flowerPerches[Random.Range(0, _flowerPerches.Count)];
            }

            float ang = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(2.2f, 5.2f);
            Vector3 p = transform.position + new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
            float y = SoilPlotPlacer.SampleGroundHeight(p).y;
            return new Vector3(p.x, y + 0.16f, p.z);
        }

        public bool TryPickRestPerch(out Vector3 pos, out Vector3 forwardDir)
        {
            if (_restPerches.Count > 0)
            {
                Transform t = _restPerches[Random.Range(0, _restPerches.Count)];
                pos = t.position + new Vector3(Random.Range(-0.04f, 0.04f), 0f, Random.Range(-0.04f, 0.04f));
                float yaw = Random.Range(0f, 360f);
                forwardDir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                return true;
            }
            pos = transform.position + Vector3.up * 1.12f;
            forwardDir = transform.forward;
            return false;
        }

        public Vector3 GetHoverHubWorldPos()
        {
            if (_entries.Count > 0)
            {
                return _entries[0].LedgePos + _entries[0].OutwardDir * 0.55f + Vector3.up * 0.32f;
            }
            return transform.position + transform.forward * 0.9f + Vector3.up * 0.65f;
        }

        private void SpawnSurroundingWildflowers()
        {
            _flowerPerches.Clear();
            _spawnedWildflowers.Clear();

            _flowersRoot = new GameObject($"BeehiveWildflowers_{_colonyId}");
            Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material stemMat = MakeFlowerMat(lit, new Color32(62, 128, 48, 255), 0.18f);
            Material centerMat = MakeFlowerMat(lit, new Color32(246, 194, 42, 255), 0.25f);
            Material[] petalMats =
            {
                MakeFlowerMat(lit, new Color32(252, 248, 236, 255), 0.22f), // Daisy white
                MakeFlowerMat(lit, new Color32(252, 214, 62, 255), 0.24f),  // Buttercup yellow
                MakeFlowerMat(lit, new Color32(210, 152, 236, 255), 0.24f), // Lavender clover
                MakeFlowerMat(lit, new Color32(246, 154, 178, 255), 0.24f)  // Wild rose pink
            };

            int count = Mathf.Clamp(_wildflowerCount, 4, 16);
            for (int i = 0; i < count; i++)
            {
                // Favor front & side meadow arc around the hive
                float baseAng = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                float dist = Random.Range(2.1f, 6.2f);
                Vector3 candidate = transform.position + new Vector3(Mathf.Cos(baseAng) * dist, 0f, Mathf.Sin(baseAng) * dist);
                float groundY = SoilPlotPlacer.SampleGroundHeight(candidate).y;
                Vector3 flowerBase = new Vector3(candidate.x, groundY, candidate.z);

                // Build a delicate 3-blossom wildflower cluster with zero colliders
                GameObject tuft = new GameObject($"Wildflower_{i}");
                tuft.transform.SetParent(_flowersRoot.transform, false);
                tuft.transform.position = flowerBase;
                Material pMat = petalMats[i % petalMats.Length];

                int blossoms = 2 + (i % 2);
                Vector3 mainTop = flowerBase + Vector3.up * 0.18f;
                for (int b = 0; b < blossoms; b++)
                {
                    float ox = b == 0 ? 0f : Random.Range(-0.14f, 0.14f);
                    float oz = b == 0 ? 0f : Random.Range(-0.14f, 0.14f);
                    float stemH = Random.Range(0.14f, 0.24f);

                    GameObject stem = CreateNoColliderPrim(PrimitiveType.Cylinder, tuft.transform,
                        new Vector3(ox, stemH * 0.5f, oz), new Vector3(0.014f, stemH * 0.5f, 0.014f), stemMat);
                    stem.transform.localRotation = Quaternion.Euler(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));

                    Vector3 headLocal = new Vector3(ox, stemH, oz);
                    CreateNoColliderPrim(PrimitiveType.Sphere, tuft.transform, headLocal, new Vector3(0.042f, 0.022f, 0.042f), centerMat);

                    // 5 soft petals around center
                    for (int p = 0; p < 5; p++)
                    {
                        float pAng = p * (Mathf.PI * 2f / 5f);
                        Vector3 pOff = headLocal + new Vector3(Mathf.Cos(pAng) * 0.036f, -0.004f, Mathf.Sin(pAng) * 0.036f);
                        GameObject petal = CreateNoColliderPrim(PrimitiveType.Sphere, tuft.transform, pOff, new Vector3(0.038f, 0.012f, 0.026f), pMat);
                        petal.transform.localRotation = Quaternion.Euler(0f, -pAng * Mathf.Rad2Deg, 0f);
                    }

                    if (b == 0)
                    {
                        mainTop = flowerBase + headLocal + Vector3.up * 0.014f;
                    }
                }

                _flowerPerches.Add(mainTop);
                _spawnedWildflowers.Add(tuft);
            }
        }

        private void SpawnBees()
        {
            BeehiveAssetConfig cfg = Resources.Load<BeehiveAssetConfig>("Environment/BeehiveAssetConfig");
            if (cfg == null || cfg.BeePrefab == null)
            {
                Debug.LogWarning("[BeehiveColonyController] BeePrefab not found in BeehiveAssetConfig.");
                return;
            }

            _colonyRoot = new GameObject($"BeeColony_{_colonyId}");
            Vector3 hub = GetHoverHubWorldPos();

            int count = Mathf.Clamp(_beeCount, 3, 14);
            for (int i = 0; i < count; i++)
            {
                Vector3 spawnPos = hub + new Vector3(Random.Range(-0.55f, 0.55f), Random.Range(-0.12f, 0.35f), Random.Range(-0.45f, 0.45f));
                GameObject beeGo = Instantiate(cfg.BeePrefab, spawnPos, Quaternion.identity, _colonyRoot.transform);
                beeGo.name = $"Honeybee_{i + 1}";

                BeeAgentAI ai = beeGo.GetComponent<BeeAgentAI>();
                if (ai == null) ai = beeGo.AddComponent<BeeAgentAI>();
                ai.Initialize(this, i);
                _bees.Add(ai);
            }
        }

        private static GameObject CreateNoColliderPrim(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            Renderer r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        private static Material MakeFlowerMat(Shader shader, Color32 col, float smoothness)
        {
            Material m = new Material(shader) { enableInstancing = true };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", col);
            else m.color = col;
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            return m;
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindDeepChild(c, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
