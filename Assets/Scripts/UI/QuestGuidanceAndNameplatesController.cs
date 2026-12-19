using System.Collections.Generic;
using System.Globalization;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.Player;
using FarmASU.Production;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Lightweight world-space guidance & NPC identity controller:
    /// 1. Pulsing emerald-green ground zone showing where to place fences/buildings during build quests or Build Mode.
    /// 2. Floating golden 3D directional arrow hovering in front of the player pointing toward the active quest objective.
    /// 3. Crisp billboarded overhead nameplates above NPCs (Tüccar, Sipariş Panosu, visiting & strolling villagers).
    /// Scans for world NPCs/targets only periodically (never per-frame) to keep frame times smooth.
    /// </summary>
    public sealed class QuestGuidanceAndNameplatesController : MonoBehaviour
    {
        public static QuestGuidanceAndNameplatesController Instance { get; private set; }

        private const float NpcScanInterval = 1.0f;
        private const float TargetScanInterval = 1.0f;
        private const float NameplateFadeStartDist = 17f;
        private const float NameplateHideDist = 25f;
        private const float NameplateHintShowDist = 9.5f;
        private const float NameplateHintFadeDist = 13.5f;
        private const float NameplateWorldScale = 0.00255f;
        private const float ArrowHideDist = 2.4f;
        private const float ArrowPinToZoneDist = 11.5f;

        private static readonly CultureInfo TurkishCulture = new CultureInfo("tr-TR");

        private sealed class OverheadNameplate
        {
            public Transform Anchor;
            public GameObject Root;
            public CanvasGroup RootGroup;
            public RectTransform PlaqueRect;
            public TextMeshProUGUI Label;
            public CanvasGroup HintGroup;
            public TextMeshProUGUI HintActionLabel;
            public float HeightOffset;
            public string LastRawText;
            public string LastActionText;
            public bool ShowInteractHint;
        }

        private PlayerController _player;
        private Camera _mainCam;

        // 1. Directional golden 3D arrow in front of player
        private GameObject _arrowRoot;
        private Transform _arrowMeshTransform;
        private Material _arrowMat;
        private Mesh _arrowMesh;

        // 2. Pulsing green recommended placement zone
        private GameObject _zoneRoot;
        private LineRenderer _zoneBorder;
        private MeshRenderer _zoneFillRenderer;
        private Material _zoneBorderMat;
        private Material _zoneFillMat;
        private TextMeshPro _zoneLabel;
        private bool _zoneActive;
        private Vector3 _zoneCenter;
        private Vector2 _zoneHalfSize = new Vector2(3.5f, 3.5f);

        // 3. Cached quest objective
        private bool _hasObjective;
        private Vector3 _objectivePos;
        private float _nextTargetScanTime;

        // 4. Overhead NPC nameplates
        private readonly List<OverheadNameplate> _nameplates = new List<OverheadNameplate>(16);
        private readonly HashSet<Transform> _trackedAnchors = new HashSet<Transform>();
        private float _nextNpcScanTime;
        private TMP_FontAsset _sharedFont;
        private Shader _unlitTransparentShader;
        private Sprite _frameSprite;
        private Sprite _notchSprite;
        private Sprite _diamondSprite;
        private Sprite _keyCapSprite;
        private bool _nameplateSpritesLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            SceneManager.sceneLoaded -= HandleSceneLoaded;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            // Always listen for scene transitions because Play Mode starts in MainMenu before loading MainScene!
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            TryAttachToScene(SceneManager.GetActiveScene());
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            TryAttachToScene(scene);
        }

        private static void TryAttachToScene(Scene scene)
        {
            if (scene.name.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0) return;
            EnsureInstance();
        }

        public static QuestGuidanceAndNameplatesController EnsureInstance()
        {
            if (Instance != null) return Instance;
            QuestGuidanceAndNameplatesController existing = FindAnyObjectByType<QuestGuidanceAndNameplatesController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[QuestGuidanceAndNameplates]");
            Instance = go.AddComponent<QuestGuidanceAndNameplatesController>();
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

            // Sprites/Default is guaranteed always-included, unlit, and alpha-blended in URP without stripped variants.
            _unlitTransparentShader = Shader.Find("Sprites/Default")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color");

            BuildDirectionalArrow();
            BuildPlacementZone();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_arrowMat != null) Destroy(_arrowMat);
            if (_arrowMesh != null) Destroy(_arrowMesh);
            if (_zoneBorderMat != null) Destroy(_zoneBorderMat);
            if (_zoneFillMat != null) Destroy(_zoneFillMat);
            for (int i = 0; i < _nameplates.Count; i++)
            {
                if (_nameplates[i].Root != null) Destroy(_nameplates[i].Root);
            }
            _nameplates.Clear();
        }

        private void LateUpdate()
        {
            Scene active = SceneManager.GetActiveScene();
            if (active.name.IndexOf("MainMenu", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                SetArrowVisible(false);
                SetZoneVisible(false);
                return;
            }

            if (_player == null) _player = FindAnyObjectByType<PlayerController>();
            if (_mainCam == null) _mainCam = Camera.main;
            if (_player == null || _mainCam == null) return;

            float now = Time.unscaledTime;
            if (now >= _nextTargetScanTime)
            {
                _nextTargetScanTime = now + TargetScanInterval;
                RefreshQuestObjectiveAndZone();
            }

            if (now >= _nextNpcScanTime)
            {
                _nextNpcScanTime = now + NpcScanInterval;
                RefreshNpcNameplates();
            }

            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            bool isPlacing = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsPlacing;
            bool hideWorldGuides = modalOpen || _player.IsInVehicle || (_player.IsInputLocked && !isPlacing);

            UpdateDirectionalArrow(hideWorldGuides);
            UpdatePlacementZone(hideWorldGuides);
            UpdateNameplates(hideWorldGuides);
        }

        // ------------------------------------------------------------------
        // 1. Directional 3D Golden Arrow
        // ------------------------------------------------------------------
        private void BuildDirectionalArrow()
        {
            _arrowRoot = new GameObject("QuestDirectionArrow");
            _arrowRoot.transform.SetParent(transform, false);

            GameObject meshGo = new GameObject("ChevronMesh");
            meshGo.transform.SetParent(_arrowRoot.transform, false);
            _arrowMeshTransform = meshGo.transform;
            _arrowMeshTransform.localScale = Vector3.one * 1.35f;

            _arrowMesh = CreateChevronArrowMesh();
            MeshFilter mf = meshGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _arrowMesh;

            MeshRenderer mr = meshGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;

            Shader arrowShader = Shader.Find("Universal Render Pipeline/Unlit") ?? _unlitTransparentShader;
            _arrowMat = new Material(arrowShader);
            Color gold = new Color(1.0f, 0.84f, 0.14f, 1.0f);
            if (_arrowMat.HasProperty("_BaseColor")) _arrowMat.SetColor("_BaseColor", gold);
            if (_arrowMat.HasProperty("_Color")) _arrowMat.SetColor("_Color", gold);
            mr.sharedMaterial = _arrowMat;

            _arrowRoot.SetActive(false);
        }

        private static Mesh CreateChevronArrowMesh()
        {
            // Flat double-sided bold chevron/arrow pointing along +Z
            Mesh m = new Mesh { name = "QuestChevronArrow" };
            Vector3[] verts =
            {
                new Vector3( 0.00f,  0.04f,  0.34f), // 0 tip
                new Vector3( 0.24f,  0.04f, -0.06f), // 1 right wing
                new Vector3( 0.10f,  0.04f, -0.06f), // 2 right inner
                new Vector3( 0.10f,  0.04f, -0.28f), // 3 right tail
                new Vector3(-0.10f,  0.04f, -0.28f), // 4 left tail
                new Vector3(-0.10f,  0.04f, -0.06f), // 5 left inner
                new Vector3(-0.24f,  0.04f, -0.06f), // 6 left wing

                new Vector3( 0.00f, -0.04f,  0.34f), // 7 tip bottom
                new Vector3( 0.24f, -0.04f, -0.06f), // 8
                new Vector3( 0.10f, -0.04f, -0.06f), // 9
                new Vector3( 0.10f, -0.04f, -0.28f), // 10
                new Vector3(-0.10f, -0.04f, -0.28f), // 11
                new Vector3(-0.10f, -0.04f, -0.06f), // 12
                new Vector3(-0.24f, -0.04f, -0.06f)  // 13
            };
            int[] tris =
            {
                // Top face
                0, 1, 6,  2, 3, 4,  2, 4, 5,
                // Bottom face
                7, 13, 8,  9, 11, 10,  9, 12, 11,
                // Side rim
                0, 7, 8,  0, 8, 1,
                1, 8, 9,  1, 9, 2,
                2, 9, 10, 2, 10, 3,
                3, 10, 11, 3, 11, 4,
                4, 11, 12, 4, 12, 5,
                5, 12, 13, 5, 13, 6,
                6, 13, 7, 6, 7, 0
            };
            m.vertices = verts;
            m.triangles = tris;
            m.RecalculateNormals();
            return m;
        }

        private void UpdateDirectionalArrow(bool hide)
        {
            if (_arrowRoot == null) return;
            if (hide || !_hasObjective)
            {
                SetArrowVisible(false);
                return;
            }

            Vector3 pPos = _player.transform.position;
            Vector3 toTarget = _objectivePos - pPos;
            toTarget.y = 0f;
            float distSq = toTarget.sqrMagnitude;
            if (distSq <= ArrowHideDist * ArrowHideDist)
            {
                SetArrowVisible(false);
                return;
            }

            SetArrowVisible(true);
            float dist = Mathf.Sqrt(distSq);
            float bob = Mathf.Sin(Time.time * 3.8f) * 0.14f;

            // Once within ArrowPinToZoneDist of the target/zone, stop following the player
            // and instead hover calmly above the target area pointing straight down at it.
            if (dist <= ArrowPinToZoneDist)
            {
                SoilPlotPlacer.SampleGroundPointAndNormal(_objectivePos, out Vector3 groundedTarget, out _);
                float hoverY = (_zoneActive ? 2.85f : 2.35f) + bob;
                _arrowRoot.transform.position = new Vector3(_objectivePos.x, groundedTarget.y + hoverY, _objectivePos.z);
                float spinY = (Time.time * 55f) % 360f;
                _arrowRoot.transform.rotation = Quaternion.Euler(90f, spinY, 0f);
                return;
            }

            Vector3 dir = toTarget / dist;
            float forwardDist = 1.85f;
            Vector3 arrowPos = pPos + dir * forwardDist + Vector3.up * (1.18f + bob * 0.65f);

            _arrowRoot.transform.position = arrowPos;
            _arrowRoot.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        }

        private void SetArrowVisible(bool visible)
        {
            if (_arrowRoot != null && _arrowRoot.activeSelf != visible)
            {
                _arrowRoot.SetActive(visible);
            }
        }

        // ------------------------------------------------------------------
        // 2. Pulsing Green Placement Zone Guide
        // ------------------------------------------------------------------
        private void BuildPlacementZone()
        {
            _zoneRoot = new GameObject("QuestPlacementZoneGuide");
            _zoneRoot.transform.SetParent(transform, false);

            GameObject borderGo = new GameObject("GreenBorderLine");
            borderGo.transform.SetParent(_zoneRoot.transform, false);
            _zoneBorder = borderGo.AddComponent<LineRenderer>();
            _zoneBorder.loop = true;
            _zoneBorder.positionCount = 4;
            _zoneBorder.useWorldSpace = true;
            _zoneBorder.startWidth = 0.22f;
            _zoneBorder.endWidth = 0.22f;
            _zoneBorder.numCornerVertices = 4;
            _zoneBorder.shadowCastingMode = ShadowCastingMode.Off;
            _zoneBorder.receiveShadows = false;
            _zoneBorderMat = CreateTransparentUnlitMaterial(new Color(0.20f, 0.92f, 0.42f, 0.88f));
            _zoneBorder.sharedMaterial = _zoneBorderMat;
            _zoneBorder.startColor = new Color(0.20f, 0.95f, 0.42f, 0.90f);
            _zoneBorder.endColor = new Color(0.20f, 0.95f, 0.42f, 0.90f);

            GameObject fillGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fillGo.name = "GreenFillQuad";
            Destroy(fillGo.GetComponent<Collider>());
            fillGo.transform.SetParent(_zoneRoot.transform, false);
            fillGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            _zoneFillRenderer = fillGo.GetComponent<MeshRenderer>();
            _zoneFillRenderer.shadowCastingMode = ShadowCastingMode.Off;
            _zoneFillRenderer.receiveShadows = false;
            _zoneFillMat = CreateTransparentUnlitMaterial(new Color(0.18f, 0.88f, 0.38f, 0.14f));
            _zoneFillRenderer.sharedMaterial = _zoneFillMat;

            GameObject labelGo = new GameObject("ZoneLabel");
            labelGo.transform.SetParent(_zoneRoot.transform, false);
            _zoneLabel = labelGo.AddComponent<TextMeshPro>();
            _zoneLabel.alignment = TextAlignmentOptions.Center;
            _zoneLabel.fontSize = 4.2f;
            _zoneLabel.fontStyle = FontStyles.Bold;
            _zoneLabel.color = new Color(0.76f, 1.0f, 0.82f, 0.95f);
            _zoneLabel.outlineWidth = 0.24f;
            _zoneLabel.outlineColor = new Color32(10, 42, 18, 255);
            _zoneLabel.textWrappingMode = TextWrappingModes.NoWrap;

            _zoneRoot.SetActive(false);
        }

        private void UpdatePlacementZone(bool hide)
        {
            if (_zoneRoot == null) return;
            bool isPlacing = BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsPlacing;
            bool show = !hide && (_zoneActive || (isPlacing && _zoneActive));
            if (!show)
            {
                SetZoneVisible(false);
                return;
            }

            SetZoneVisible(true);
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.8f);
            float borderAlpha = Mathf.Lerp(0.58f, 0.96f, pulse);
            float fillAlpha = isPlacing ? Mathf.Lerp(0.18f, 0.30f, pulse) : Mathf.Lerp(0.09f, 0.18f, pulse);

            SetMaterialAlpha(_zoneBorderMat, borderAlpha);
            SetMaterialAlpha(_zoneFillMat, fillAlpha);
            if (_zoneBorder != null)
            {
                Color bc = new Color(0.20f, 0.95f, 0.42f, borderAlpha);
                _zoneBorder.startColor = bc;
                _zoneBorder.endColor = bc;
            }

            float groundY = SoilPlotPlacer.SampleGroundHeight(_zoneCenter).y;
            float y = groundY + 0.08f;
            float hx = _zoneHalfSize.x;
            float hz = _zoneHalfSize.y;

            _zoneBorder.SetPosition(0, new Vector3(_zoneCenter.x - hx, y, _zoneCenter.z - hz));
            _zoneBorder.SetPosition(1, new Vector3(_zoneCenter.x + hx, y, _zoneCenter.z - hz));
            _zoneBorder.SetPosition(2, new Vector3(_zoneCenter.x + hx, y, _zoneCenter.z + hz));
            _zoneBorder.SetPosition(3, new Vector3(_zoneCenter.x - hx, y, _zoneCenter.z + hz));

            _zoneFillRenderer.transform.position = new Vector3(_zoneCenter.x, groundY + 0.05f, _zoneCenter.z);
            _zoneFillRenderer.transform.localScale = new Vector3(hx * 2f, hz * 2f, 1f);

            if (_zoneLabel != null && _mainCam != null)
            {
                _zoneLabel.transform.position = new Vector3(_zoneCenter.x, groundY + 1.55f + pulse * 0.12f, _zoneCenter.z);
                Vector3 lookDir = _zoneLabel.transform.position - _mainCam.transform.position;
                if (lookDir.sqrMagnitude > 0.01f)
                {
                    _zoneLabel.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
                }
            }
        }

        private void SetZoneVisible(bool visible)
        {
            if (_zoneRoot != null && _zoneRoot.activeSelf != visible)
            {
                _zoneRoot.SetActive(visible);
            }
        }

        private void RefreshQuestObjectiveAndZone()
        {
            _hasObjective = false;
            _zoneActive = false;

            StarterQuestManager qm = StarterQuestManager.Instance;
            if (qm == null || !qm.TryGetActiveQuest(out StarterQuestInfo quest)) return;

            switch (quest.Step)
            {
                case StarterQuestStep.PlantFirstWheat:
                    _hasObjective = TryFindNearestPlot(p => !p.HasPlantedCrop, out _objectivePos)
                        || TryGetPlotClusterCenter(out _objectivePos, out _);
                    break;

                case StarterQuestStep.WaterFirstCrop:
                    _hasObjective = TryFindNearestPlot(p => p.HasPlantedCrop && !p.IsWatered, out _objectivePos)
                        || TryFindNearestPlot(p => !p.IsWatered, out _objectivePos);
                    break;

                case StarterQuestStep.HarvestFirstCrop:
                    _hasObjective = TryFindNearestPlot(p => p.IsMature, out _objectivePos)
                        || TryFindNearestPlot(p => p.HasPlantedCrop, out _objectivePos);
                    break;

                case StarterQuestStep.PlaceFencesOrGate:
                    if (TryGetPlotClusterCenter(out Vector3 plotCenter, out Vector2 plotHalf))
                    {
                        _zoneCenter = plotCenter;
                        _zoneHalfSize = new Vector2(Mathf.Clamp(plotHalf.x + 1.75f, 2.8f, 9f), Mathf.Clamp(plotHalf.y + 1.75f, 2.8f, 9f));
                    }
                    else
                    {
                        _zoneCenter = new Vector3(0f, 0f, 3f);
                        _zoneHalfSize = new Vector2(3.8f, 3.8f);
                    }
                    _zoneActive = true;
                    if (_zoneLabel != null) _zoneLabel.text = "ÖNERİLEN ÇİT ALANI\n(Tarlanın çevresine yerleştir)";
                    _hasObjective = true;
                    _objectivePos = _zoneCenter;
                    break;

                case StarterQuestStep.VisitMerchant:
                case StarterQuestStep.BuyFirstPickaxe:
                    _hasObjective = TryFindStation(WorldStationKind.MerchantShop, out _objectivePos);
                    break;

                case StarterQuestStep.CompleteFirstOrder:
                    _hasObjective = TryFindStation(WorldStationKind.OrderBoard, out _objectivePos);
                    break;

                case StarterQuestStep.UnlockFirstLand:
                    _hasObjective = TryFindNearestLockedLandBorder(out _objectivePos);
                    break;

                case StarterQuestStep.ChopTreesForBakery:
                    _hasObjective = TryFindNearestClearableNature(NatureNodeKind.Tree, out _objectivePos);
                    break;

                case StarterQuestStep.MineRocksForMill:
                    _hasObjective = TryFindNearestClearableNature(NatureNodeKind.Boulder, out _objectivePos);
                    break;

                case StarterQuestStep.BuildProductionMachine:
                    SetupPlannedBuildZone(new Vector3(8.2f, 0f, -5.2f), halfSize: 3.0f, label: "ÖNERİLEN FIRIN ALANI", preferExpansionParcel: false);
                    break;

                case StarterQuestStep.BuildFeedMill:
                    SetupPlannedBuildZone(new Vector3(-4.8f, 0f, -5.6f), halfSize: 3.0f, label: "ÖNERİLEN YEM DEĞİRMENİ ALANI", preferExpansionParcel: false);
                    break;

                case StarterQuestStep.BuildDairy:
                    SetupPlannedBuildZone(new Vector3(-14.2f, 0f, -5.4f), halfSize: 3.0f, label: "ÖNERİLEN MANDIRA ALANI", preferExpansionParcel: true);
                    break;

                case StarterQuestStep.BuildSugarMill:
                    SetupPlannedBuildZone(new Vector3(8.4f, 0f, 15.8f), halfSize: 3.0f, label: "ÖNERİLEN ŞEKER DEĞİRMENİ ALANI", preferExpansionParcel: true);
                    break;

                case StarterQuestStep.BakeFirstBread:
                    _hasObjective = TryFindMachine("bakery", out _objectivePos);
                    break;

                case StarterQuestStep.BuildChickenCoop:
                    SetupPlannedBuildZone(new Vector3(-14.0f, 0f, 16.8f), halfSize: 3.4f, label: "ÖNERİLEN KÜMES ALANI", preferExpansionParcel: false);
                    break;

                case StarterQuestStep.PlaceFirstChicken:
                    ChickenCoopController coop = FindAnyObjectByType<ChickenCoopController>();
                    if (coop != null)
                    {
                        _zoneCenter = coop.transform.position;
                        _zoneHalfSize = new Vector2(4.2f, 4.2f);
                        _zoneActive = true;
                        if (_zoneLabel != null) _zoneLabel.text = "TAVUĞU KÜMES YANINA KOY";
                        _hasObjective = true;
                        _objectivePos = _zoneCenter;
                    }
                    else
                    {
                        SetupPlannedBuildZone(new Vector3(-14.0f, 0f, 16.8f), halfSize: 3.4f, label: "ÖNERİLEN KÜMES ALANI", preferExpansionParcel: false);
                    }
                    break;

                case StarterQuestStep.CollectFirstEgg:
                    ChickenCoopController eggCoop = FindAnyObjectByType<ChickenCoopController>();
                    if (eggCoop != null) { _hasObjective = true; _objectivePos = eggCoop.transform.position; }
                    break;

                case StarterQuestStep.BuildAnimalBarn:
                    SetupPlannedBuildZone(new Vector3(-4.8f, 0f, 17.0f), halfSize: 4.0f, label: "ÖNERİLEN AHIR ALANI", preferExpansionParcel: true);
                    break;

                case StarterQuestStep.PlaceFirstCow:
                case StarterQuestStep.SprinklerOrMilk:
                    AnimalBarnController barn = FindAnyObjectByType<AnimalBarnController>();
                    if (barn != null)
                    {
                        _zoneCenter = barn.transform.position;
                        _zoneHalfSize = new Vector2(4.8f, 4.8f);
                        _zoneActive = true;
                        if (_zoneLabel != null) _zoneLabel.text = quest.Step == StarterQuestStep.PlaceFirstCow
                            ? "İNEĞİ AHIR YANINA KOY"
                            : "AHIR / SÜT SAĞIM ALANI";
                        _hasObjective = true;
                        _objectivePos = _zoneCenter;
                    }
                    else if (TryGetPlotClusterCenter(out Vector3 pc, out _))
                    {
                        _hasObjective = true;
                        _objectivePos = pc;
                    }
                    break;
            }
        }

        private void SetupPlannedBuildZone(Vector3 preferredWorldPos, float halfSize, string label, bool preferExpansionParcel = false)
        {
            Vector3 resolved = ResolveClearPlacementCenter(preferredWorldPos, halfSize, preferExpansionParcel);
            _zoneCenter = new Vector3(resolved.x, 0f, resolved.z);
            _zoneHalfSize = new Vector2(halfSize, halfSize);
            _zoneActive = true;
            if (_zoneLabel != null) _zoneLabel.text = label;
            _hasObjective = true;
            _objectivePos = _zoneCenter;
        }

        /// <summary>
        /// Verifies that a planned build zone has generous breathing room around every existing
        /// building, station, production machine, soil plot, and locked land border.
        /// For larger/later buildings, prefers open unlocked expansion parcels first so the farm stays spacious.
        /// </summary>
        private static Vector3 ResolveClearPlacementCenter(Vector3 preferred, float halfSize, bool preferExpansionParcel)
        {
            List<Vector3> obstacles = new List<Vector3>(32);
            List<float> radii = new List<float>(32);

            // 1. Fixed starter Cottage
            GameObject cottage = GameObject.Find("Witchs_house");
            if (cottage != null)
            {
                obstacles.Add(cottage.transform.position);
                radii.Add(5.0f);
            }

            // 2. World stations (Merchant Shop, Order Board, Silo, Barn, Water Well)
            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                WorldStationInteractable st = stations[i];
                if (st == null || !st.enabled) continue;
                if (string.Equals(st.gameObject.name, "Pointer", System.StringComparison.OrdinalIgnoreCase)) continue;
                float r = st.StationKind == WorldStationKind.FarmBarn ? 4.8f
                    : (st.StationKind == WorldStationKind.MerchantShop ? 4.2f
                    : (st.StationKind == WorldStationKind.FarmSilo ? 3.5f : 2.8f));
                obstacles.Add(st.transform.position);
                radii.Add(r);
            }

            // 3. Player-placed structures (Fences/paths/lanterns excluded; buildings/machines/coops/barns included)
            RemovableStructure[] placed = FindObjectsByType<RemovableStructure>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < placed.Length; i++)
            {
                RemovableStructure rs = placed[i];
                if (rs == null) continue;
                string sid = rs.StructureId ?? string.Empty;
                if (sid.Contains("fence") || sid.Contains("path") || sid.Contains("lantern") || sid.Contains("sprinkler")) continue;
                obstacles.Add(rs.transform.position);
                radii.Add(4.0f);
            }

            // 4. Production machines
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                if (machines[i] == null) continue;
                obstacles.Add(machines[i].transform.position);
                radii.Add(3.8f);
            }

            // 5. Active farm soil plots
            foreach (FarmSoilPlot plot in FarmSoilPlot.AllActivePlots)
            {
                if (plot == null) continue;
                obstacles.Add(plot.transform.position);
                radii.Add(2.2f);
            }

            // If this building prefers spacious unlocked expansion land, try unlocked expansion parcel centers first!
            if (preferExpansionParcel && LandExpansionManager.Instance != null)
            {
                LandExpansionZoneDef[] defs = LandExpansionManager.GetAllDefinitions();
                if (defs != null)
                {
                    for (int i = 0; i < defs.Length; i++)
                    {
                        LandExpansionZoneDef z = defs[i];
                        if (string.IsNullOrEmpty(z.ZoneId) || !LandExpansionManager.Instance.IsZoneUnlocked(z.ZoneId)) continue;
                        Vector3 parcelCenter = new Vector3(z.Center.x, 0f, z.Center.z);
                        if (IsCandidateZoneClear(parcelCenter, halfSize, obstacles, radii, extraBuffer: 2.5f))
                        {
                            return parcelCenter;
                        }
                    }
                }
            }

            if (IsCandidateZoneClear(preferred, halfSize, obstacles, radii, extraBuffer: 2.2f))
            {
                return preferred;
            }

            // Spiral outward in 2.6m steps with generous spacing first
            const float step = 2.6f;
            for (int ring = 1; ring <= 10; ring++)
            {
                int samples = ring * 8;
                for (int s = 0; s < samples; s++)
                {
                    float angle = (s / (float)samples) * Mathf.PI * 2f;
                    Vector3 candidate = new Vector3(
                        preferred.x + Mathf.Cos(angle) * (ring * step),
                        0f,
                        preferred.z + Mathf.Sin(angle) * (ring * step));

                    if (IsCandidateZoneClear(candidate, halfSize, obstacles, radii, extraBuffer: 2.0f))
                    {
                        return candidate;
                    }
                }
            }

            // Relaxed fallback if the entire unlocked yard is heavily built up
            for (int ring = 1; ring <= 8; ring++)
            {
                int samples = ring * 8;
                for (int s = 0; s < samples; s++)
                {
                    float angle = (s / (float)samples) * Mathf.PI * 2f;
                    Vector3 candidate = new Vector3(
                        preferred.x + Mathf.Cos(angle) * (ring * 2.2f),
                        0f,
                        preferred.z + Mathf.Sin(angle) * (ring * 2.2f));

                    if (IsCandidateZoneClear(candidate, halfSize, obstacles, radii, extraBuffer: 0.6f))
                    {
                        return candidate;
                    }
                }
            }

            return preferred;
        }

        private static bool IsCandidateZoneClear(Vector3 candidate, float halfSize, List<Vector3> obstacles, List<float> radii, float extraBuffer)
        {
            LandExpansionManager land = LandExpansionManager.Instance;
            if (land != null)
            {
                // Ensure center and all 4 zone corners sit inside unlocked land
                float margin = Mathf.Max(1.2f, halfSize - 0.4f);
                if (land.IsPositionInLockedZone(candidate, out _) ||
                    land.IsPositionInLockedZone(candidate + new Vector3(margin, 0f, margin), out _) ||
                    land.IsPositionInLockedZone(candidate + new Vector3(-margin, 0f, margin), out _) ||
                    land.IsPositionInLockedZone(candidate + new Vector3(margin, 0f, -margin), out _) ||
                    land.IsPositionInLockedZone(candidate + new Vector3(-margin, 0f, -margin), out _))
                {
                    return false;
                }
            }

            for (int i = 0; i < obstacles.Count; i++)
            {
                float minDist = halfSize + radii[i] + extraBuffer;
                float dx = candidate.x - obstacles[i].x;
                float dz = candidate.z - obstacles[i].z;
                if (dx * dx + dz * dz < minDist * minDist)
                {
                    return false;
                }
            }

            return true;
        }

        private bool TryFindNearestPlot(System.Predicate<FarmSoilPlot> match, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (_player == null) return false;
            Vector3 pPos = _player.transform.position;
            float bestSq = float.MaxValue;
            bool found = false;

            foreach (FarmSoilPlot plot in FarmSoilPlot.AllActivePlots)
            {
                if (plot == null || !match(plot)) continue;
                Vector3 d = plot.transform.position - pPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    pos = plot.transform.position;
                    found = true;
                }
            }
            return found;
        }

        private static bool TryGetPlotClusterCenter(out Vector3 center, out Vector2 halfSize)
        {
            center = Vector3.zero;
            halfSize = new Vector2(2f, 2f);
            float minX = float.MaxValue, maxX = float.MinValue;
            float minZ = float.MaxValue, maxZ = float.MinValue;
            int count = 0;

            foreach (FarmSoilPlot plot in FarmSoilPlot.AllActivePlots)
            {
                if (plot == null) continue;
                Vector3 p = plot.transform.position;
                if (p.x < minX) minX = p.x;
                if (p.x > maxX) maxX = p.x;
                if (p.z < minZ) minZ = p.z;
                if (p.z > maxZ) maxZ = p.z;
                count++;
            }

            if (count == 0) return false;
            center = new Vector3((minX + maxX) * 0.5f, 0f, (minZ + maxZ) * 0.5f);
            halfSize = new Vector2((maxX - minX) * 0.5f + 0.75f, (maxZ - minZ) * 0.5f + 0.75f);
            return true;
        }

        private static bool TryFindStation(WorldStationKind kind, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (kind == WorldStationKind.MerchantShop)
            {
                MerchantShopkeeperAnimator keeper = FindAnyObjectByType<MerchantShopkeeperAnimator>();
                if (keeper != null)
                {
                    pos = keeper.transform.position;
                    return true;
                }
            }

            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                if (stations[i] != null && stations[i].StationKind == kind)
                {
                    pos = stations[i].transform.position;
                    return true;
                }
            }
            return false;
        }

        private bool TryFindNearestLockedLandBorder(out Vector3 pos)
        {
            pos = Vector3.zero;
            if (_player == null) return false;
            Vector3 pPos = _player.transform.position;
            float bestSq = float.MaxValue;
            bool found = false;

            LandExpansionSignInteractable[] signs = FindObjectsByType<LandExpansionSignInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < signs.Length; i++)
            {
                if (signs[i] == null || !signs[i].CanInteract(_player.gameObject)) continue;
                Collider col = signs[i].GetComponent<Collider>();
                Vector3 pt = col != null ? col.ClosestPoint(pPos) : signs[i].transform.position;
                Vector3 d = pt - pPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    pos = pt;
                    found = true;
                }
            }
            return found;
        }

        private bool TryFindNearestClearableNature(NatureNodeKind kind, out Vector3 pos)
        {
            pos = Vector3.zero;
            if (_player == null) return false;
            Vector3 pPos = _player.transform.position;
            float bestSq = float.MaxValue;
            bool found = false;

            ClearableNatureNode[] nodes = FindObjectsByType<ClearableNatureNode>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < nodes.Length; i++)
            {
                ClearableNatureNode n = nodes[i];
                if (n == null || n.Kind != kind) continue;
                if (n.IsInsideLockedExpansion(out _)) continue;
                Vector3 d = n.transform.position - pPos;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq < bestSq)
                {
                    bestSq = sq;
                    pos = n.transform.position;
                    found = true;
                }
            }
            return found;
        }

        private static bool TryFindMachine(string machineId, out Vector3 pos)
        {
            pos = Vector3.zero;
            ProductionMachine[] machines = FindObjectsByType<ProductionMachine>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < machines.Length; i++)
            {
                if (machines[i] != null && string.Equals(machines[i].MachineId, machineId, System.StringComparison.OrdinalIgnoreCase))
                {
                    pos = machines[i].transform.position;
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------
        // 3. Overhead NPC Nameplates (1:1 Rustic Wood & Brass Plaque UI)
        // ------------------------------------------------------------------
        private void EnsureNameplateSpritesLoaded()
        {
            if (_nameplateSpritesLoaded) return;
            _nameplateSpritesLoaded = true;

            _frameSprite = LoadOrCreateSprite("UI/Nameplates/NpcNameplate_Frame", new Vector4(68f, 52f, 68f, 52f));
            _notchSprite = LoadOrCreateSprite("UI/Nameplates/NpcNameplate_Notch", Vector4.zero);
            _diamondSprite = LoadOrCreateSprite("UI/Nameplates/NpcNameplate_Diamond", Vector4.zero);
            _keyCapSprite = LoadOrCreateSprite("UI/Nameplates/NpcNameplate_KeyCap", new Vector4(14f, 14f, 14f, 14f));
        }

        private static Sprite LoadOrCreateSprite(string resourcePath, Vector4 border)
        {
            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                return Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0u,
                    SpriteMeshType.FullRect,
                    border);
            }

            return Resources.Load<Sprite>(resourcePath);
        }

        private static string FormatNameplateRichText(string rawText, string explicitRole = null)
        {
            string trimmed = string.IsNullOrWhiteSpace(rawText) ? "Köylü" : rawText.Trim();
            const string roleHex = "#E6C16E";
            const string nameHex = "#F7EBD0";

            if (!string.IsNullOrEmpty(explicitRole))
            {
                string roleUpper = explicitRole.Trim().ToUpper(TurkishCulture);
                return $"<color={roleHex}>{roleUpper}</color>  <color={roleHex}>▪</color>  <color={nameHex}>{trimmed}</color>";
            }

            int firstSpace = trimmed.IndexOf(' ');
            if (firstSpace > 0 && firstSpace < trimmed.Length - 1)
            {
                string firstWord = trimmed.Substring(0, firstSpace).Trim().ToUpper(TurkishCulture);
                string restName = trimmed.Substring(firstSpace + 1).Trim();
                return $"<color={roleHex}>{firstWord}</color>  <color={roleHex}>▪</color>  <color={nameHex}>{restName}</color>";
            }

            return $"<color={roleHex}>{trimmed.ToUpper(TurkishCulture)}</color>";
        }

        private void RefreshNpcNameplates()
        {
            // Clean destroyed anchors
            for (int i = _nameplates.Count - 1; i >= 0; i--)
            {
                if (_nameplates[i].Anchor == null || !_nameplates[i].Anchor.gameObject.activeInHierarchy)
                {
                    if (_nameplates[i].Root != null) Destroy(_nameplates[i].Root);
                    _trackedAnchors.Remove(_nameplates[i].Anchor);
                    _nameplates.RemoveAt(i);
                }
            }

            bool hasShopkeeper = false;
            MerchantShopkeeperAnimator[] keepers = FindObjectsByType<MerchantShopkeeperAnimator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < keepers.Length; i++)
            {
                if (keepers[i] == null) continue;
                hasShopkeeper = true;
                RegisterNameplate(keepers[i].transform, "Köy Satıcısı", "TÜCCAR", "Konuş", 0.42f);
            }

            WorldStationInteractable[] stations = FindObjectsByType<WorldStationInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stations.Length; i++)
            {
                WorldStationInteractable st = stations[i];
                if (st == null) continue;
                if (st.StationKind == WorldStationKind.MerchantShop && !hasShopkeeper)
                {
                    RegisterNameplate(st.transform, "Köy Satıcısı", "TÜCCAR", "Konuş", 0.48f);
                }
                else if (st.StationKind == WorldStationKind.OrderBoard)
                {
                    RegisterNameplate(st.transform, "Sipariş Panosu", null, "Bak", 0.42f);
                }
            }

            VillageVisitorNPC[] visitors = FindObjectsByType<VillageVisitorNPC>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < visitors.Length; i++)
            {
                if (visitors[i] == null) continue;
                string vName = string.IsNullOrEmpty(visitors[i].VillagerName) ? "Köylü" : visitors[i].VillagerName;
                RegisterNameplate(visitors[i].transform, vName, null, "Konuş", 0.40f);
            }

            StrollingVillagerChatInteractable[] strollers = FindObjectsByType<StrollingVillagerChatInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < strollers.Length; i++)
            {
                if (strollers[i] == null) continue;
                string sName = string.IsNullOrEmpty(strollers[i].VillagerName) ? "Köylü" : strollers[i].VillagerName;
                RegisterNameplate(strollers[i].transform, sName, null, "Konuş", 0.40f);
            }

            FestivalMarketStallInteractable[] stalls = FindObjectsByType<FestivalMarketStallInteractable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            for (int i = 0; i < stalls.Length; i++)
            {
                if (stalls[i] == null) continue;
                RegisterNameplate(stalls[i].transform, stalls[i].StallTitle, null, "Alışveriş", 1.55f);
            }
        }

        private void RegisterNameplate(Transform anchor, string rawText, string explicitRole, string actionText, float extraHeight)
        {
            if (anchor == null) return;

            string formatted = FormatNameplateRichText(rawText, explicitRole);

            if (!_trackedAnchors.Add(anchor))
            {
                // Update text if already registered (e.g. reused visitor)
                for (int i = 0; i < _nameplates.Count; i++)
                {
                    OverheadNameplate existing = _nameplates[i];
                    if (existing.Anchor == anchor)
                    {
                        if (existing.LastRawText != rawText)
                        {
                            existing.LastRawText = rawText;
                            existing.Label.text = formatted;
                            ResizeNameplatePlaque(existing);
                        }
                        if (existing.HintActionLabel != null && existing.LastActionText != actionText)
                        {
                            existing.LastActionText = actionText;
                            existing.HintActionLabel.text = actionText;
                        }
                        break;
                    }
                }
                return;
            }

            EnsureNameplateSpritesLoaded();
            if (_sharedFont == null) _sharedFont = TMP_Settings.defaultFontAsset;

            float topOffset = ComputeVisualHeight(anchor) + extraHeight;

            GameObject root = new GameObject($"Nameplate_{rawText}");
            root.transform.SetParent(transform, false);
            root.transform.localScale = Vector3.one * NameplateWorldScale;

            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 25;

            CanvasGroup rootGroup = root.AddComponent<CanvasGroup>();
            rootGroup.interactable = false;
            rootGroup.blocksRaycasts = false;

            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.sizeDelta = new Vector2(860f, 210f);
            rootRect.pivot = new Vector2(0.5f, 0.5f);

            // 1. Main Wooden & Brass Plaque Frame
            GameObject plaqueGo = new GameObject("Plaque", typeof(RectTransform), typeof(Image));
            plaqueGo.transform.SetParent(root.transform, false);
            RectTransform plaqueRect = plaqueGo.GetComponent<RectTransform>();
            plaqueRect.anchorMin = new Vector2(0.5f, 0.5f);
            plaqueRect.anchorMax = new Vector2(0.5f, 0.5f);
            plaqueRect.pivot = new Vector2(0.5f, 0.5f);
            plaqueRect.anchoredPosition = new Vector2(0f, 22f);
            plaqueRect.sizeDelta = new Vector2(560f, 118f);

            Image plaqueImg = plaqueGo.GetComponent<Image>();
            plaqueImg.raycastTarget = false;
            if (_frameSprite != null)
            {
                plaqueImg.sprite = _frameSprite;
                plaqueImg.type = Image.Type.Sliced;
                plaqueImg.pixelsPerUnitMultiplier = 1f;
                plaqueImg.color = Color.white;
            }
            else
            {
                plaqueImg.color = new Color(0.24f, 0.16f, 0.10f, 0.94f);
            }

            // 2. Bottom-Center Wooden Pointer Notch
            if (_notchSprite != null)
            {
                GameObject notchGo = new GameObject("Notch", typeof(RectTransform), typeof(Image));
                notchGo.transform.SetParent(plaqueGo.transform, false);
                RectTransform notchRect = notchGo.GetComponent<RectTransform>();
                notchRect.anchorMin = new Vector2(0.5f, 0f);
                notchRect.anchorMax = new Vector2(0.5f, 0f);
                notchRect.pivot = new Vector2(0.5f, 1f);
                notchRect.anchoredPosition = new Vector2(0f, 7f);
                notchRect.sizeDelta = new Vector2(58f, 25f);

                Image notchImg = notchGo.GetComponent<Image>();
                notchImg.sprite = _notchSprite;
                notchImg.raycastTarget = false;
                notchImg.color = Color.white;
            }

            // 3. Left Faceted Gold Diamond Emblem
            if (_diamondSprite != null)
            {
                GameObject diaGo = new GameObject("DiamondEmblem", typeof(RectTransform), typeof(Image));
                diaGo.transform.SetParent(plaqueGo.transform, false);
                RectTransform diaRect = diaGo.GetComponent<RectTransform>();
                diaRect.anchorMin = new Vector2(0f, 0.5f);
                diaRect.anchorMax = new Vector2(0f, 0.5f);
                diaRect.pivot = new Vector2(0.5f, 0.5f);
                diaRect.anchoredPosition = new Vector2(78f, 0f);
                diaRect.sizeDelta = new Vector2(56f, 56f);

                Image diaImg = diaGo.GetComponent<Image>();
                diaImg.sprite = _diamondSprite;
                diaImg.raycastTarget = false;
                diaImg.color = Color.white;
            }

            // 4. Role & Villager Name Rich Text
            GameObject txtGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(plaqueGo.transform, false);
            RectTransform txtRect = txtGo.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(118f, 12f);
            txtRect.offsetMax = new Vector2(-46f, -12f);

            TextMeshProUGUI tmp = txtGo.GetComponent<TextMeshProUGUI>();
            if (_sharedFont != null) tmp.font = _sharedFont;
            tmp.text = formatted;
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.fontSize = 42f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Color.white;
            tmp.richText = true;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;
            tmp.outlineWidth = 0.16f;
            tmp.outlineColor = new Color32(22, 12, 6, 235);

            // 5. Below-Notch "[E] Konuş" Prompt Row
            bool showHint = !string.IsNullOrEmpty(actionText);
            CanvasGroup hintGroup = null;
            TextMeshProUGUI actionLabel = null;
            if (showHint)
            {
                GameObject hintGo = new GameObject("InteractHint", typeof(RectTransform), typeof(CanvasGroup), typeof(HorizontalLayoutGroup));
                hintGo.transform.SetParent(root.transform, false);
                RectTransform hintRect = hintGo.GetComponent<RectTransform>();
                hintRect.anchorMin = new Vector2(0.5f, 0.5f);
                hintRect.anchorMax = new Vector2(0.5f, 0.5f);
                hintRect.pivot = new Vector2(0.5f, 0.5f);
                hintRect.anchoredPosition = new Vector2(0f, -72f);
                hintRect.sizeDelta = new Vector2(260f, 48f);

                hintGroup = hintGo.GetComponent<CanvasGroup>();
                hintGroup.interactable = false;
                hintGroup.blocksRaycasts = false;

                HorizontalLayoutGroup hlg = hintGo.GetComponent<HorizontalLayoutGroup>();
                hlg.childAlignment = TextAnchor.MiddleCenter;
                hlg.spacing = 14f;
                hlg.childControlWidth = false;
                hlg.childControlHeight = false;
                hlg.childForceExpandWidth = false;
                hlg.childForceExpandHeight = false;

                // [E] Cream KeyCap
                GameObject keyGo = new GameObject("KeyCap", typeof(RectTransform), typeof(Image));
                keyGo.transform.SetParent(hintGo.transform, false);
                RectTransform keyRect = keyGo.GetComponent<RectTransform>();
                keyRect.sizeDelta = new Vector2(44f, 44f);
                Image keyImg = keyGo.GetComponent<Image>();
                keyImg.raycastTarget = false;
                if (_keyCapSprite != null)
                {
                    keyImg.sprite = _keyCapSprite;
                    keyImg.type = Image.Type.Sliced;
                    keyImg.color = Color.white;
                }
                else
                {
                    keyImg.color = new Color32(219, 193, 161, 255);
                }

                GameObject keyTxtGo = new GameObject("KeyLetter", typeof(RectTransform), typeof(TextMeshProUGUI));
                keyTxtGo.transform.SetParent(keyGo.transform, false);
                RectTransform keyTxtRect = keyTxtGo.GetComponent<RectTransform>();
                keyTxtRect.anchorMin = Vector2.zero;
                keyTxtRect.anchorMax = Vector2.one;
                keyTxtRect.offsetMin = Vector2.zero;
                keyTxtRect.offsetMax = Vector2.zero;
                TextMeshProUGUI keyTmp = keyTxtGo.GetComponent<TextMeshProUGUI>();
                if (_sharedFont != null) keyTmp.font = _sharedFont;
                keyTmp.text = "E";
                keyTmp.alignment = TextAlignmentOptions.Center;
                keyTmp.fontSize = 30f;
                keyTmp.fontStyle = FontStyles.Bold;
                keyTmp.color = new Color32(42, 28, 16, 255);
                keyTmp.raycastTarget = false;

                // Action Text ("Konuş")
                GameObject actGo = new GameObject("ActionText", typeof(RectTransform), typeof(TextMeshProUGUI));
                actGo.transform.SetParent(hintGo.transform, false);
                RectTransform actRect = actGo.GetComponent<RectTransform>();
                actRect.sizeDelta = new Vector2(140f, 44f);
                actionLabel = actGo.GetComponent<TextMeshProUGUI>();
                if (_sharedFont != null) actionLabel.font = _sharedFont;
                actionLabel.text = actionText;
                actionLabel.alignment = TextAlignmentOptions.MidlineLeft;
                actionLabel.fontSize = 33f;
                actionLabel.fontStyle = FontStyles.Bold;
                actionLabel.color = new Color32(238, 224, 192, 255);
                actionLabel.textWrappingMode = TextWrappingModes.NoWrap;
                actionLabel.raycastTarget = false;
                actionLabel.outlineWidth = 0.18f;
                actionLabel.outlineColor = new Color32(22, 12, 6, 230);
                actRect.sizeDelta = new Vector2(Mathf.Max(90f, actionLabel.GetPreferredValues(actionText).x + 8f), 44f);
            }

            OverheadNameplate plate = new OverheadNameplate
            {
                Anchor = anchor,
                Root = root,
                RootGroup = rootGroup,
                PlaqueRect = plaqueRect,
                Label = tmp,
                HintGroup = hintGroup,
                HintActionLabel = actionLabel,
                HeightOffset = topOffset,
                LastRawText = rawText,
                LastActionText = actionText,
                ShowInteractHint = showHint
            };
            ResizeNameplatePlaque(plate);
            _nameplates.Add(plate);
        }

        private static void ResizeNameplatePlaque(OverheadNameplate plate)
        {
            if (plate == null || plate.PlaqueRect == null || plate.Label == null) return;
            plate.Label.ForceMeshUpdate();
            float textWidth = plate.Label.preferredWidth;
            // 118px left (brass corner + diamond + gap) + textWidth + 62px right (gap + brass corner)
            float totalWidth = Mathf.Clamp(textWidth + 180f, 360f, 920f);
            plate.PlaqueRect.sizeDelta = new Vector2(totalWidth, 118f);
        }

        private static float ComputeVisualHeight(Transform anchor)
        {
            Renderer[] rends = anchor.GetComponentsInChildren<Renderer>(false);
            float maxY = anchor.position.y + 1.85f;
            bool any = false;
            for (int i = 0; i < rends.Length; i++)
            {
                if (rends[i] == null || rends[i] is ParticleSystemRenderer) continue;
                float top = rends[i].bounds.max.y;
                if (!any || top > maxY)
                {
                    maxY = top;
                    any = true;
                }
            }
            return Mathf.Clamp(maxY - anchor.position.y, 1.55f, 3.4f);
        }

        private void UpdateNameplates(bool hide)
        {
            Vector3 camPos = _mainCam.transform.position;
            Quaternion camRot = _mainCam.transform.rotation;
            float hideSq = NameplateHideDist * NameplateHideDist;

            for (int i = 0; i < _nameplates.Count; i++)
            {
                OverheadNameplate p = _nameplates[i];
                if (p.Root == null) continue;
                if (hide || p.Anchor == null)
                {
                    if (p.Root.activeSelf) p.Root.SetActive(false);
                    continue;
                }

                Vector3 worldPos = p.Anchor.position + Vector3.up * p.HeightOffset;
                float distSq = (worldPos - camPos).sqrMagnitude;
                if (distSq > hideSq)
                {
                    if (p.Root.activeSelf) p.Root.SetActive(false);
                    continue;
                }

                if (!p.Root.activeSelf) p.Root.SetActive(true);
                p.Root.transform.position = worldPos;
                p.Root.transform.rotation = camRot;

                float dist = Mathf.Sqrt(distSq);
                float alpha = dist <= NameplateFadeStartDist
                    ? 1f
                    : 1f - Mathf.Clamp01((dist - NameplateFadeStartDist) / (NameplateHideDist - NameplateFadeStartDist));

                if (p.RootGroup != null)
                {
                    p.RootGroup.alpha = alpha;
                }

                if (p.ShowInteractHint && p.HintGroup != null)
                {
                    float hintAlpha = dist <= NameplateHintShowDist
                        ? 1f
                        : 1f - Mathf.Clamp01((dist - NameplateHintShowDist) / (NameplateHintFadeDist - NameplateHintShowDist));
                    p.HintGroup.alpha = hintAlpha;
                }
            }
        }

        // ------------------------------------------------------------------
        // Material helpers
        // ------------------------------------------------------------------
        private Material CreateTransparentUnlitMaterial(Color color)
        {
            Material mat = new Material(_unlitTransparentShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Surface"))
            {
                mat.SetFloat("_Surface", 1f); // Transparent
                mat.SetFloat("_Blend", 0f);   // Alpha
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            return mat;
        }

        private static void SetMaterialAlpha(Material mat, float alpha)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor"))
            {
                Color c = mat.GetColor("_BaseColor");
                c.a = alpha;
                mat.SetColor("_BaseColor", c);
            }
            if (mat.HasProperty("_Color"))
            {
                Color c = mat.GetColor("_Color");
                c.a = alpha;
                mat.SetColor("_Color", c);
            }
        }
    }
}
