using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Player;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Compact bottom-docked Build Mode Menu ("BuildMenuUI") with 5 category tabs
    /// (ÇİTLER, TARLA, YAPILAR, DEKOR, HAYVANLAR), 4 cost-checked build cards,
    /// top floating "Yerleştirme Modu Etkin" hint bar, and live 3D ghost placement ([R] 90° rotate, Left-Click place).
    /// </summary>
    public class BuildMenuUI : MonoBehaviour, IModalUI
    {
        public static BuildMenuUI Instance { get; private set; }

        public string WindowId => "BuildMenu";

        public enum BuildCategory
        {
            Fences = 0,
            Farming = 1,
            Structures = 2,
            Decor = 3,
            Animals = 4
        }

        [Serializable]
        public class BuildItemDef
        {
            public string Id;
            public string DisplayName;
            public BuildCategory Category;
            public Sprite Icon;
            public int WoodCost;
            public int StoneCost;
            public int WheatCost;
            public int GoldCost;
            /// <summary>Item id from inventory required per placement (e.g. soil_untilled). Never skipped in test mode.</summary>
            public string InventoryItemId;
            public int InventoryItemCost;
            public Vector3 WorldSize = new Vector3(2.2f, 1.8f, 2.2f);
            public Color StructureColor = new Color32(168, 92, 62, 255);
            public GameObject StructurePrefab;
        }

        [Serializable]
        public class BuildCardRefs
        {
            public Button CardButton;
            public Image CardBackground;
            public TextMeshProUGUI TitleText;
            public Image IconImage;

            public GameObject WoodCostGroup;
            public TextMeshProUGUI WoodCostText;
            public GameObject StoneCostGroup;
            public TextMeshProUGUI StoneCostText;
            public GameObject WheatCostGroup;
            public TextMeshProUGUI WheatCostText;
            public GameObject GoldCostGroup;
            public TextMeshProUGUI GoldCostText;
        }

        [Header("Core References")]
        [SerializeField] private GameObject _menuRoot;
        [SerializeField] private GameObject _placementHintBarRoot;
        [SerializeField] private InventoryController _inventory;

        [Header("Category Tabs")]
        [SerializeField] private Sprite _activeTabSprite;
        [SerializeField] private Sprite _inactiveTabSprite;
        [SerializeField] private Button[] _tabButtons;
        [SerializeField] private Image[] _tabImages;
        [SerializeField] private RectTransform[] _tabRects;

        [Header("4 Visible Build Cards")]
        [SerializeField] private BuildCardRefs[] _cardSlots;

        [Header("Catalog")]
        [SerializeField] private BuildItemDef[] _catalog;

        private readonly List<BuildItemDef> _filteredItems = new List<BuildItemDef>();
        private BuildCategory _activeCategory = BuildCategory.Structures; // YAPILAR default
        private BuildItemDef _selectedBuildItem;
        private GameObject _ghostPreview;
        private Renderer _ghostRenderer;
        private float _placementRotationY;
        private bool _isInitialized;
        private bool _isBuildModeOpen;
        private HotbarController _hotbarRef;

        public bool IsOpen => _isBuildModeOpen || (_menuRoot != null && _menuRoot.activeSelf);
        public bool IsPlacing => _selectedBuildItem != null;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }

            InitializeIfNeeded();
        }

        private void Start()
        {
            InitializeIfNeeded();
            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated += RefreshCards;
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.OnGoldChanged += HandleGoldChanged;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= RefreshCards;
            }

            if (ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.OnGoldChanged -= HandleGoldChanged;
            }

            DestroyGhostPreview();
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (_selectedBuildItem == null) return;

            UpdateGhostPlacementPosition();

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
            {
                _placementRotationY = (_placementRotationY + 90f) % 360f;
                if (_ghostPreview != null)
                {
                    _ghostPreview.transform.rotation = Quaternion.Euler(0f, _placementRotationY, 0f);
                }
            }

            Mouse mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame)
                {
                    CancelPlacement();
                    return;
                }

                if (mouse.leftButton.wasPressedThisFrame)
                {
                    if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
                    {
                        return;
                    }
                    TryPlaceSelectedStructure();
                }
            }
        }

        private void InitializeIfNeeded()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            if (_inventory == null)
            {
                _inventory = FindAnyObjectByType<InventoryController>();
            }

            _hotbarRef = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);

            if (_tabButtons != null)
            {
                for (int i = 0; i < _tabButtons.Length; i++)
                {
                    int catIdx = i;
                    if (_tabButtons[i] != null)
                    {
                        _tabButtons[i].onClick.RemoveAllListeners();
                        _tabButtons[i].onClick.AddListener(() => SelectCategory((BuildCategory)catIdx));
                    }
                }
            }

            if (_cardSlots != null)
            {
                for (int i = 0; i < _cardSlots.Length; i++)
                {
                    int slotIdx = i;
                    if (_cardSlots[i] != null && _cardSlots[i].CardButton != null)
                    {
                        _cardSlots[i].CardButton.onClick.RemoveAllListeners();
                        _cardSlots[i].CardButton.onClick.AddListener(() => SelectBuildCard(slotIdx));
                    }
                }
            }
        }

        public void Open()
        {
            InitializeIfNeeded();

            _isBuildModeOpen = true;
            if (_menuRoot != null) _menuRoot.SetActive(true);
            if (_placementHintBarRoot != null) _placementHintBarRoot.SetActive(_selectedBuildItem != null);

            if (_hotbarRef != null)
            {
                _hotbarRef.gameObject.SetActive(false);
            }

            SelectCategory(_activeCategory);
        }

        public void Close()
        {
            _isBuildModeOpen = false;
            CancelPlacement();
            if (_menuRoot != null) _menuRoot.SetActive(false);
            if (_placementHintBarRoot != null) _placementHintBarRoot.SetActive(false);

            if (_hotbarRef != null)
            {
                _hotbarRef.gameObject.SetActive(true);
            }
        }

        public void Toggle()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.ToggleModal(this);
            }
            else
            {
                if (IsOpen) Close();
                else Open();
            }
        }

        /// <summary>
        /// Handles [Esc]: cancels active placement first; if not placing, closes Build Menu.
        /// Returns true if consumed.
        /// </summary>
        public bool HandleEscape()
        {
            if (!IsOpen) return false;

            if (_selectedBuildItem != null)
            {
                CancelPlacement();
                return true;
            }

            Close();
            return true;
        }

        public void SelectCategory(BuildCategory category)
        {
            _activeCategory = category;

            if (_tabImages != null)
            {
                for (int i = 0; i < _tabImages.Length; i++)
                {
                    bool active = (i == (int)category);
                    if (_tabImages[i] != null)
                    {
                        _tabImages[i].sprite = active ? _activeTabSprite : _inactiveTabSprite;
                        _tabImages[i].color = Color.white;
                    }

                    if (_tabRects != null && i < _tabRects.Length && _tabRects[i] != null)
                    {
                        _tabRects[i].sizeDelta = new Vector2(_tabRects[i].sizeDelta.x, active ? 52f : 44f);
                    }
                }
            }

            RefreshCards();
        }

        private void RefreshCards()
        {
            _filteredItems.Clear();
            if (_catalog != null)
            {
                for (int i = 0; i < _catalog.Length; i++)
                {
                    if (_catalog[i] != null && _catalog[i].Category == _activeCategory)
                    {
                        _filteredItems.Add(_catalog[i]);
                    }
                }
            }

            if (_cardSlots == null) return;

            for (int i = 0; i < _cardSlots.Length; i++)
            {
                BuildCardRefs card = _cardSlots[i];
                if (card == null || card.CardButton == null) continue;

                if (i >= _filteredItems.Count)
                {
                    card.CardButton.gameObject.SetActive(false);
                    continue;
                }

                BuildItemDef def = _filteredItems[i];
                card.CardButton.gameObject.SetActive(true);

                if (card.TitleText != null) card.TitleText.text = def.DisplayName;
                if (card.IconImage != null)
                {
                    card.IconImage.enabled = def.Icon != null;
                    card.IconImage.sprite = def.Icon;
                }

                bool affordable = CanAfford(def);
                bool selected = (_selectedBuildItem == def);

                if (card.CardBackground != null)
                {
                    if (selected) card.CardBackground.color = new Color32(255, 232, 168, 255);
                    else if (!affordable) card.CardBackground.color = new Color32(215, 195, 175, 210);
                    else card.CardBackground.color = Color.white;
                }

                int invCost = string.IsNullOrEmpty(def.InventoryItemId) ? 0 : def.InventoryItemCost;
                if (invCost > 0)
                {
                    SetCostBadge(card.WoodCostGroup, card.WoodCostText, invCost, "x{0}", HasInventoryItem(def.InventoryItemId, invCost));
                    SetCostBadge(card.StoneCostGroup, card.StoneCostText, def.StoneCost, "x{0}", HasResource("stone", def.StoneCost));
                    SetCostBadge(card.WheatCostGroup, card.WheatCostText, def.WheatCost, "x{0}", HasResource("wheat", def.WheatCost));
                    SetCostBadge(card.GoldCostGroup, card.GoldCostText, def.GoldCost, "{0}g", HasGold(def.GoldCost));
                }
                else
                {
                    SetCostBadge(card.WoodCostGroup, card.WoodCostText, def.WoodCost, "x{0}", HasResource("wood", def.WoodCost));
                    SetCostBadge(card.StoneCostGroup, card.StoneCostText, def.StoneCost, "x{0}", HasResource("stone", def.StoneCost));
                    SetCostBadge(card.WheatCostGroup, card.WheatCostText, def.WheatCost, "x{0}", HasResource("wheat", def.WheatCost));
                    SetCostBadge(card.GoldCostGroup, card.GoldCostText, def.GoldCost, "{0}g", HasGold(def.GoldCost));
                }
            }
        }

        private static void SetCostBadge(GameObject group, TextMeshProUGUI txt, int cost, string format, bool enough)
        {
            if (group != null) group.SetActive(cost > 0);
            if (txt != null && cost > 0)
            {
                txt.text = string.Format(format, cost);
                txt.color = enough ? UITheme.TextOnDark : new Color32(255, 130, 115, 255);
            }
        }

        private void SelectBuildCard(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _filteredItems.Count) return;

            BuildItemDef clicked = _filteredItems[slotIndex];
            if (_selectedBuildItem == clicked)
            {
                CancelPlacement();
                return;
            }

            if (!CanAfford(clicked))
            {
                ToastNotificationUI.Show("Yetersiz malzeme veya envanterde eşya yok!", ToastType.Warning);
                return;
            }

            _selectedBuildItem = clicked;
            _placementRotationY = 0f;

            // Hide bottom card bar during placement so player can walk & look around freely
            if (_menuRoot != null)
            {
                _menuRoot.SetActive(false);
            }

            if (_placementHintBarRoot != null)
            {
                _placementHintBarRoot.SetActive(true);
            }

            CreateGhostPreview(clicked);
            RefreshCards();
            UIManager.Instance?.RefreshInputLockState();
        }

        public void CancelPlacement()
        {
            _selectedBuildItem = null;
            if (_placementHintBarRoot != null)
            {
                _placementHintBarRoot.SetActive(false);
            }

            if (_isBuildModeOpen && _menuRoot != null)
            {
                _menuRoot.SetActive(true);
            }

            DestroyGhostPreview();
            RefreshCards();
            UIManager.Instance?.RefreshInputLockState();
        }

        private void CreateGhostPreview(BuildItemDef def)
        {
            DestroyGhostPreview();

            _ghostPreview = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _ghostPreview.name = $"BuildGhost_{def.Id}";
            _ghostPreview.transform.localScale = def.WorldSize;
            Collider col = _ghostPreview.GetComponent<Collider>();
            if (col != null) Destroy(col);

            _ghostRenderer = _ghostPreview.GetComponent<Renderer>();
            if (_ghostRenderer != null)
            {
                Color c = CanAfford(def) ? new Color(0.35f, 0.85f, 0.4f, 0.55f) : new Color(0.85f, 0.3f, 0.25f, 0.55f);
                Material mat = new Material(_ghostRenderer.sharedMaterial) { color = c };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", c);
                _ghostRenderer.sharedMaterial = mat;
            }
        }

        private void DestroyGhostPreview()
        {
            if (_ghostPreview != null)
            {
                Destroy(_ghostPreview);
                _ghostPreview = null;
                _ghostRenderer = null;
            }
        }

        private void UpdateGhostPlacementPosition()
        {
            if (_ghostPreview == null || _selectedBuildItem == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Mouse mouse = Mouse.current;
            Ray ray = (Cursor.lockState == CursorLockMode.Locked || mouse == null)
                ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : cam.ScreenPointToRay(mouse.position.ReadValue());

            Vector3 hitPt = RaycastTerrainSurface(ray);
            float gx = Mathf.Round(hitPt.x / 1.50f) * 1.50f;
            float gz = Mathf.Round(hitPt.z / 1.50f) * 1.50f;

            SoilPlotPlacer.SampleGroundPointAndNormal(new Vector3(gx, hitPt.y, gz), out Vector3 groundPos, out Vector3 groundNormal);

            bool alignToSlope = (_selectedBuildItem.Id == "soil_plot" || _selectedBuildItem.Id == "stone_path");
            Quaternion targetRot = alignToSlope
                ? SoilPlotPlacer.AlignRotationToSurface(groundNormal, _placementRotationY)
                : Quaternion.Euler(0f, _placementRotationY, 0f);

            Vector3 upAxis = alignToSlope ? groundNormal : Vector3.up;
            _ghostPreview.transform.position = groundPos + upAxis * (_selectedBuildItem.WorldSize.y * 0.5f);
            _ghostPreview.transform.rotation = targetRot;

            bool placementOk = CanAfford(_selectedBuildItem) && !IsSelectedPlacementBlocked(groundPos);
            if (_ghostRenderer != null && _ghostRenderer.sharedMaterial != null)
            {
                Color c = placementOk ? new Color(0.35f, 0.85f, 0.4f, 0.55f) : new Color(0.85f, 0.3f, 0.25f, 0.55f);
                _ghostRenderer.sharedMaterial.color = c;
                if (_ghostRenderer.sharedMaterial.HasProperty("_BaseColor"))
                {
                    _ghostRenderer.sharedMaterial.SetColor("_BaseColor", c);
                }
            }
        }

        private bool IsSelectedPlacementBlocked(Vector3 groundedGridPos)
        {
            if (_selectedBuildItem == null) return true;

            if (_selectedBuildItem.Id == "soil_plot" || _selectedBuildItem.Id == "stone_path")
            {
                return SoilPlotPlacer.IsPlacementBlocked(groundedGridPos);
            }

            return false;
        }

        private static Vector3 SnapToFarmGrid(Vector3 worldPos)
        {
            float step = FarmSoilPlot.PlotGridStep;
            float gx = Mathf.Round(worldPos.x / step) * step;
            float gz = Mathf.Round(worldPos.z / step) * step;
            SoilPlotPlacer.SampleGroundPointAndNormal(new Vector3(gx, worldPos.y, gz), out Vector3 snapped, out _);
            return snapped;
        }

        private static Vector3 RaycastTerrainSurface(Ray ray)
        {
            Terrain terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindAnyObjectByType<Terrain>();
            if (terrain != null)
            {
                TerrainCollider tc = terrain.GetComponent<TerrainCollider>();
                if (tc != null && tc.Raycast(ray, out RaycastHit tHit, 80f))
                {
                    return tHit.point;
                }
            }

            if (Physics.Raycast(ray, out RaycastHit hitInfo, 80f))
            {
                return hitInfo.point;
            }

            Plane fallbackPlane = new Plane(Vector3.up, Vector3.zero);
            if (fallbackPlane.Raycast(ray, out float enter) && enter > 0f && enter < 80f)
            {
                return ray.GetPoint(enter);
            }

            return Vector3.zero;
        }

        private void TryPlaceSelectedStructure()
        {
            if (_selectedBuildItem == null) return;

            if (_selectedBuildItem.Id == "soil_plot")
            {
                FarmProgressionManager prog = FarmProgressionManager.EnsureInstance();
                if (prog != null && !prog.CanPlaceSoilPlot(FarmSoilPlot.ActivePlotCount))
                {
                    ToastNotificationUI.Show(
                        $"Tarla limitine ulaştın ({FarmSoilPlot.ActivePlotCount}/{prog.MaxSoilPlots})! Seviye atlayarak yeni parseller aç.",
                        ToastType.Warning);
                    return;
                }
            }

            if (!CanAfford(_selectedBuildItem))
            {
                ToastNotificationUI.Show("Yetersiz malzeme veya envanterde eşya yok!", ToastType.Warning);
                return;
            }

            Vector3 rawPos = _ghostPreview != null ? _ghostPreview.transform.position : Vector3.zero;
            SoilPlotPlacer.SampleGroundPointAndNormal(rawPos, out Vector3 spawnPos, out Vector3 groundNormal);
            spawnPos = SnapToFarmGrid(spawnPos);

            if (_selectedBuildItem.Id == "soil_plot")
            {
                if (SoilPlotPlacer.IsPlacementBlocked(spawnPos))
                {
                    ToastNotificationUI.Show("Bu noktada zaten toprak var!", ToastType.Warning);
                    return;
                }

                if (SoilPlotPlacer.Instance == null || SoilPlotPlacer.Instance.SoilPlotPrefab == null)
                {
                    ToastNotificationUI.Show("Toprak prefabı bulunamadı!", ToastType.Warning);
                    return;
                }

                if (!SoilPlotPlacer.Instance.TryConsumeDrySoilAndSpawn(spawnPos, Quaternion.Euler(0f, _placementRotationY, 0f)))
                {
                    ToastNotificationUI.Show("Envanterde yerleştirilecek toprak yok!", ToastType.Warning);
                    return;
                }

                ToastNotificationUI.Show($"{_selectedBuildItem.DisplayName} yerleştirildi!", ToastType.Success, _selectedBuildItem.Icon);
                RefreshCards();
                return;
            }

            // Prevent building a solid structure directly on top of the player (trapping them inside!)
            if (_selectedBuildItem.Id != "soil_plot" && _selectedBuildItem.Id != "stone_path")
            {
                PlayerController player = FindAnyObjectByType<PlayerController>();
                if (player != null)
                {
                    float minClearance = Mathf.Max(1.3f, Mathf.Max(_selectedBuildItem.WorldSize.x, _selectedBuildItem.WorldSize.z) * 0.55f);
                    Vector2 pXZ = new Vector2(player.transform.position.x, player.transform.position.z);
                    Vector2 sXZ = new Vector2(spawnPos.x, spawnPos.z);
                    if (Vector2.Distance(pXZ, sXZ) < minClearance)
                    {
                        ToastNotificationUI.Show("Karakterin tam üzerine inşa edilemez, biraz uzağa yerleştir!", ToastType.Warning);
                        return;
                    }
                }
            }

            if (!ConsumeBuildMaterialCosts(_selectedBuildItem))
            {
                ToastNotificationUI.Show("Malzeme düşülemedi — işlem iptal.", ToastType.Warning);
                return;
            }

            bool alignToSlope = (_selectedBuildItem.Id == "soil_plot" || _selectedBuildItem.Id == "stone_path");
            Quaternion spawnRot = alignToSlope
                ? SoilPlotPlacer.AlignRotationToSurface(groundNormal, _placementRotationY)
                : Quaternion.Euler(0f, _placementRotationY, 0f);

            if (_selectedBuildItem.StructurePrefab != null)
            {
                GameObject placedPrefab = Instantiate(_selectedBuildItem.StructurePrefab, spawnPos, spawnRot);
                placedPrefab.name = $"Built_{_selectedBuildItem.DisplayName}";
                GroundStructureBottomAndEnsureCollider(placedPrefab, spawnPos, alignToSlope);
            }
            else
            {
                GameObject placed = GameObject.CreatePrimitive(PrimitiveType.Cube);
                placed.name = $"Built_{_selectedBuildItem.DisplayName}";
                placed.transform.position = spawnPos + Vector3.up * (_selectedBuildItem.WorldSize.y * 0.5f);
                placed.transform.rotation = spawnRot;
                placed.transform.localScale = _selectedBuildItem.WorldSize;

                Renderer r = placed.GetComponent<Renderer>();
                if (r != null && r.sharedMaterial != null)
                {
                    Material mat = new Material(r.sharedMaterial) { color = _selectedBuildItem.StructureColor };
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", _selectedBuildItem.StructureColor);
                    r.sharedMaterial = mat;
                }
            }

            ToastNotificationUI.Show($"{_selectedBuildItem.DisplayName} inşa edildi!", ToastType.Success, _selectedBuildItem.Icon);
            RefreshCards();
        }

        private bool CanAfford(BuildItemDef def)
        {
            if (def == null) return false;
            return HasInventoryItem(def.InventoryItemId, def.InventoryItemCost) &&
                   HasResource("wood", def.WoodCost) &&
                   HasResource("stone", def.StoneCost) &&
                   HasResource("wheat", def.WheatCost) &&
                   HasGold(def.GoldCost);
        }

        private bool HasInventoryItem(string itemId, int amount)
        {
            if (string.IsNullOrEmpty(itemId) || amount <= 0) return true;
            return _inventory != null && _inventory.CountItem(itemId) >= amount;
        }

        private bool HasResource(string id, int amount)
        {
            if (GameTestMode.FreeBuildAndCraftMaterials || amount <= 0) return true;
            return _inventory != null && _inventory.CountItem(id) >= amount;
        }

        private static bool HasGold(int amount)
        {
            if (GameTestMode.FreeBuildAndCraftMaterials || amount <= 0) return true;
            return ClockAndGoldHUD.Instance != null && ClockAndGoldHUD.Instance.CurrentGold >= amount;
        }

        private bool ConsumeBuildMaterialCosts(BuildItemDef def)
        {
            if (def == null) return false;

            if (!string.IsNullOrEmpty(def.InventoryItemId) && def.InventoryItemCost > 0)
            {
                if (_inventory == null || !_inventory.RemoveItem(def.InventoryItemId, def.InventoryItemCost))
                {
                    return false;
                }
            }

            if (GameTestMode.FreeBuildAndCraftMaterials)
            {
                return true;
            }

            if (_inventory != null)
            {
                if (def.WoodCost > 0 && !_inventory.RemoveItem("wood", def.WoodCost)) return false;
                if (def.StoneCost > 0 && !_inventory.RemoveItem("stone", def.StoneCost)) return false;
                if (def.WheatCost > 0 && !_inventory.RemoveItem("wheat", def.WheatCost)) return false;
            }

            if (def.GoldCost > 0)
            {
                if (ClockAndGoldHUD.Instance == null || ClockAndGoldHUD.Instance.CurrentGold < def.GoldCost)
                {
                    return false;
                }

                ClockAndGoldHUD.Instance.AddGold(-def.GoldCost);
            }

            return true;
        }

        private static void GroundStructureBottomAndEnsureCollider(GameObject instance, Vector3 targetGroundPos, bool isFlatGroundTile)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return;

            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                worldBounds.Encapsulate(renderers[i].bounds);
            }

            // Sample lowest ground height under the 4 footprint corners so buildings never float on hillsides
            float seatY = targetGroundPos.y;
            if (!isFlatGroundTile)
            {
                Vector3 ext = worldBounds.extents;
                float h1 = SoilPlotPlacer.SampleGroundHeight(new Vector3(worldBounds.center.x - ext.x, 0f, worldBounds.center.z - ext.z)).y;
                float h2 = SoilPlotPlacer.SampleGroundHeight(new Vector3(worldBounds.center.x + ext.x, 0f, worldBounds.center.z - ext.z)).y;
                float h3 = SoilPlotPlacer.SampleGroundHeight(new Vector3(worldBounds.center.x - ext.x, 0f, worldBounds.center.z + ext.z)).y;
                float h4 = SoilPlotPlacer.SampleGroundHeight(new Vector3(worldBounds.center.x + ext.x, 0f, worldBounds.center.z + ext.z)).y;
                seatY = Mathf.Min(seatY, Mathf.Min(Mathf.Min(h1, h2), Mathf.Min(h3, h4)));
            }

            // Lift/lower instance so the exact bottom of its 3D mesh (bounds.min.y) sits right on seatY!
            float liftY = (seatY - 0.02f) - worldBounds.min.y;
            instance.transform.position += new Vector3(0f, liftY, 0f);

            // Add solid physics collider if prefab lacks one (so player never walks inside walls/roofs)
            if (!isFlatGroundTile && instance.GetComponentInChildren<Collider>() == null)
            {
                Bounds updatedBounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) updatedBounds.Encapsulate(renderers[i].bounds);

                BoxCollider bc = instance.AddComponent<BoxCollider>();
                bc.center = instance.transform.InverseTransformPoint(updatedBounds.center);
                Vector3 lossy = instance.transform.lossyScale;
                bc.size = new Vector3(
                    updatedBounds.size.x / Mathf.Max(0.001f, Mathf.Abs(lossy.x)),
                    updatedBounds.size.y / Mathf.Max(0.001f, Mathf.Abs(lossy.y)),
                    updatedBounds.size.z / Mathf.Max(0.001f, Mathf.Abs(lossy.z)));
            }
        }

        private void HandleGoldChanged(int _)
        {
            if (IsOpen) RefreshCards();
        }
    }
}
