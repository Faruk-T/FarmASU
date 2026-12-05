using System;
using System.Collections.Generic;
using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.Production;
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
            public bool AlignToSlope;
            public GameObject StructurePrefab;
            [NonSerialized] public bool IsUserAddedModel;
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
        private readonly List<CatalogSlotRefs> _catalogSlots = new List<CatalogSlotRefs>();
        private BuildCategory _activeCategory = BuildCategory.Structures; // YAPILAR default
        private BuildItemDef _selectedBuildItem;
        private GameObject _ghostPreview;
        private Renderer _ghostRenderer;
        private float _placementRotationY;
        private bool _isInitialized;
        private bool _isBuildModeOpen;
        private HotbarController _hotbarRef;

        private GameObject _catalogOverlayRoot;
        private TextMeshProUGUI _catalogTitleText;
        private RectTransform _catalogGridParent;
        private Button _tabCatalogBadgeButton;
        private GameObject _runtimeTemplatesRoot;

        private class CatalogSlotRefs
        {
            public GameObject Root;
            public Button Button;
            public Image Background;
            public Image Icon;
            public TextMeshProUGUI NameText;
            public TextMeshProUGUI CostText;
            public Outline SelectionOutline;
        }

        public bool IsOpen => _isBuildModeOpen || (_menuRoot != null && _menuRoot.activeSelf);
        public bool IsPlacing => _selectedBuildItem != null;
        public bool IsCatalogOpen => _catalogOverlayRoot != null && _catalogOverlayRoot.activeSelf;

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
            EnsureWorldMerchantShopSpawned();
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
            if (_runtimeTemplatesRoot != null)
            {
                Destroy(_runtimeTemplatesRoot);
            }
        }

        private void Update()
        {
            if (!IsOpen) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame)
            {
                ToggleCategoryCatalog();
                return;
            }

            if (IsCatalogOpen) return;

            if (_selectedBuildItem == null) return;

            UpdateGhostPlacementPosition();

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

            LoadExternalBuildModelsFromResources();
            EnsureCatalogBadgeOnBottomBar();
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
            CloseCategoryCatalog();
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

            if (IsCatalogOpen)
            {
                CloseCategoryCatalog();
                return true;
            }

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
                // First add items backed by real 3D models (or core soil plot), then remaining items
                for (int i = 0; i < _catalog.Length; i++)
                {
                    BuildItemDef it = _catalog[i];
                    if (it != null && it.Category == _activeCategory && (it.StructurePrefab != null || it.Id == "soil_plot"))
                    {
                        _filteredItems.Add(it);
                    }
                }
                for (int i = 0; i < _catalog.Length; i++)
                {
                    BuildItemDef it = _catalog[i];
                    if (it != null && it.Category == _activeCategory && it.StructurePrefab == null && it.Id != "soil_plot")
                    {
                        _filteredItems.Add(it);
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

            if (IsCatalogOpen)
            {
                RefreshCatalogGrid();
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

            SelectBuildItem(clicked);
        }

        private void SelectBuildItem(BuildItemDef item)
        {
            if (item == null) return;

            if (!CanAfford(item))
            {
                ToastNotificationUI.Show("Yetersiz malzeme veya envanterde eşya yok!", ToastType.Warning);
                return;
            }

            _selectedBuildItem = item;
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

            CreateGhostPreview(item);
            CloseCategoryCatalog();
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

            if (def.StructurePrefab != null)
            {
                _ghostPreview = Instantiate(def.StructurePrefab);
                _ghostPreview.name = $"BuildGhost_{def.Id}";
                _ghostPreview.SetActive(true);

                Collider[] cols = _ghostPreview.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < cols.Length; i++)
                {
                    if (cols[i] != null) Destroy(cols[i]);
                }

                Color tint = CanAfford(def) ? new Color(0.72f, 1.0f, 0.76f, 1.0f) : new Color(1.0f, 0.45f, 0.42f, 1.0f);
                Renderer[] renderers = _ghostPreview.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    Renderer r = renderers[i];
                    if (r == null) continue;
                    Material[] srcMats = r.sharedMaterials;
                    Material[] instMats = new Material[srcMats.Length];
                    for (int m = 0; m < srcMats.Length; m++)
                    {
                        if (srcMats[m] == null) continue;
                        Material gm = new Material(srcMats[m]);
                        Color baseCol = gm.HasProperty("_BaseColor") ? gm.GetColor("_BaseColor") : gm.color;
                        Color tinted = new Color(baseCol.r * tint.r, baseCol.g * tint.g, baseCol.b * tint.b, 1f);
                        gm.color = tinted;
                        if (gm.HasProperty("_BaseColor")) gm.SetColor("_BaseColor", tinted);
                        instMats[m] = gm;
                    }
                    r.sharedMaterials = instMats;
                }
                return;
            }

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
            float snap = (_selectedBuildItem.Id == "soil_plot") ? 1.50f : 0.25f;
            float gx = Mathf.Round(hitPt.x / snap) * snap;
            float gz = Mathf.Round(hitPt.z / snap) * snap;

            SoilPlotPlacer.SampleGroundPointAndNormal(new Vector3(gx, hitPt.y, gz), out Vector3 groundPos, out Vector3 groundNormal);

            bool alignToSlope = _selectedBuildItem.AlignToSlope || _selectedBuildItem.Id == "soil_plot" || _selectedBuildItem.Id == "stone_path";
            Quaternion targetRot = alignToSlope
                ? SoilPlotPlacer.AlignRotationToSurface(groundNormal, _placementRotationY)
                : Quaternion.Euler(0f, _placementRotationY, 0f);

            Vector3 upAxis = alignToSlope ? groundNormal : Vector3.up;
            if (_selectedBuildItem.StructurePrefab != null)
            {
                _ghostPreview.transform.position = groundPos;
            }
            else
            {
                _ghostPreview.transform.position = groundPos + upAxis * (_selectedBuildItem.WorldSize.y * 0.5f);
            }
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

            bool alignToSlope = _selectedBuildItem.AlignToSlope || _selectedBuildItem.Id == "soil_plot" || _selectedBuildItem.Id == "stone_path";

            // Prevent building a solid structure directly on top of the player (trapping them inside!)
            if (!alignToSlope && _selectedBuildItem.Id != "soil_plot")
            {
                PlayerController player = FindAnyObjectByType<PlayerController>();
                if (player != null)
                {
                    float minClearance = Mathf.Max(1.1f, Mathf.Max(_selectedBuildItem.WorldSize.x, _selectedBuildItem.WorldSize.z) * 0.52f);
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

            Quaternion spawnRot = alignToSlope
                ? SoilPlotPlacer.AlignRotationToSurface(groundNormal, _placementRotationY)
                : Quaternion.Euler(0f, _placementRotationY, 0f);

            if (_selectedBuildItem.StructurePrefab != null)
            {
                GameObject placedPrefab = Instantiate(_selectedBuildItem.StructurePrefab, spawnPos, spawnRot);
                placedPrefab.name = $"Built_{_selectedBuildItem.DisplayName}";
                placedPrefab.SetActive(true);
                GroundStructureBottomAndEnsureCollider(placedPrefab, spawnPos, alignToSlope);
                AttachStructureInteractionIfApplicable(placedPrefab, _selectedBuildItem.Id);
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

            float seatY = targetGroundPos.y;
            float minGroundY = targetGroundPos.y;
            float maxGroundY = targetGroundPos.y;

            if (!isFlatGroundTile)
            {
                // Sample a 5x5 grid across the footprint so neither corners nor interior mounds poke through the floor
                for (int gx = 0; gx <= 4; gx++)
                {
                    float px = Mathf.Lerp(worldBounds.min.x, worldBounds.max.x, gx * 0.25f);
                    for (int gz = 0; gz <= 4; gz++)
                    {
                        float pz = Mathf.Lerp(worldBounds.min.z, worldBounds.max.z, gz * 0.25f);
                        float h = SoilPlotPlacer.SampleGroundHeight(new Vector3(px, 0f, pz)).y;
                        if (h < minGroundY) minGroundY = h;
                        if (h > maxGroundY) maxGroundY = h;
                    }
                }
                // Seat floor cleanly ABOVE the highest terrain point so grass never pokes inside and walls never sink
                seatY = maxGroundY + 0.03f;
            }

            float liftY = seatY - worldBounds.min.y;
            instance.transform.position += new Vector3(0f, liftY, 0f);

            // Compute unrotated local bounds for accurate BoxCollider AND optional hillside stone foundation skirt
            if (!isFlatGroundTile)
            {
                Quaternion savedRot = instance.transform.rotation;
                instance.transform.rotation = Quaternion.identity;

                Bounds unrotatedBounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++) unrotatedBounds.Encapsulate(renderers[i].bounds);

                Vector3 lossy = instance.transform.lossyScale;
                float sx = Mathf.Max(0.001f, Mathf.Abs(lossy.x));
                float sy = Mathf.Max(0.001f, Mathf.Abs(lossy.y));
                float sz = Mathf.Max(0.001f, Mathf.Abs(lossy.z));
                Vector3 localCenter = instance.transform.InverseTransformPoint(unrotatedBounds.center);
                Vector3 localSize = new Vector3(unrotatedBounds.size.x / sx, unrotatedBounds.size.y / sy, unrotatedBounds.size.z / sz);

                if (instance.GetComponentInChildren<Collider>() == null)
                {
                    BoxCollider bc = instance.AddComponent<BoxCollider>();
                    bc.center = localCenter;
                    bc.size = localSize;
                }

                // Add a leveled stone foundation plinth underneath on sloped ground so downhill side never floats
                float slopeGap = seatY - minGroundY;
                if (slopeGap > 0.04f && unrotatedBounds.size.x > 0.7f && unrotatedBounds.size.z > 0.7f)
                {
                    float plinthHeight = slopeGap + 0.45f;
                    GameObject plinth = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    plinth.name = "StoneFoundationPlinth";
                    Collider pCol = plinth.GetComponent<Collider>();
                    if (pCol != null) Destroy(pCol);

                    plinth.transform.SetParent(instance.transform, false);
                    float localBottomY = localCenter.y - (localSize.y * 0.5f);
                    float localPlinthH = plinthHeight / sy;
                    plinth.transform.localPosition = new Vector3(localCenter.x, localBottomY - (localPlinthH * 0.5f) + 0.01f, localCenter.z);
                    plinth.transform.localRotation = Quaternion.identity;
                    plinth.transform.localScale = new Vector3(localSize.x * 0.92f, localPlinthH, localSize.z * 0.92f);

                    Renderer pr = plinth.GetComponent<Renderer>();
                    if (pr != null)
                    {
                        Material baseMat = renderers[0].sharedMaterial;
                        if (baseMat != null)
                        {
                            pr.sharedMaterial = baseMat;
                        }
                    }
                }

                instance.transform.rotation = savedRot;
            }
        }

        private void HandleGoldChanged(int _)
        {
            if (IsOpen) RefreshCards();
        }

        #region 20-Slot Category Catalog ([Tab])

        public void ToggleCategoryCatalog()
        {
            if (IsCatalogOpen) CloseCategoryCatalog();
            else OpenCategoryCatalog();
        }

        public void OpenCategoryCatalog()
        {
            EnsureCatalogOverlayCreated();
            if (_catalogOverlayRoot == null) return;

            RefreshCards();
            _catalogOverlayRoot.SetActive(true);
            _catalogOverlayRoot.transform.SetAsLastSibling();
            RefreshCatalogGrid();
        }

        public void CloseCategoryCatalog()
        {
            if (_catalogOverlayRoot != null)
            {
                _catalogOverlayRoot.SetActive(false);
            }
        }

        private void EnsureCatalogBadgeOnBottomBar()
        {
            if (_tabCatalogBadgeButton != null || _menuRoot == null) return;

            GameObject badgeObj = new GameObject("TabCatalogBadge", typeof(RectTransform), typeof(Image), typeof(Button));
            badgeObj.transform.SetParent(_menuRoot.transform, false);

            RectTransform rt = badgeObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-24f, 34f);
            rt.sizeDelta = new Vector2(198f, 34f);

            Image bg = badgeObj.GetComponent<Image>();
            bg.color = new Color32(72, 46, 26, 240);
            Outline outline = badgeObj.AddComponent<Outline>();
            outline.effectColor = new Color32(218, 174, 72, 230);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.transform.SetParent(badgeObj.transform, false);
            RectTransform lrt = labelGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(6f, 2f);
            lrt.offsetMax = new Vector2(-6f, -2f);

            TextMeshProUGUI txt = labelGo.GetComponent<TextMeshProUGUI>();
            txt.text = "[Tab] Tüm Seçenekler (20)";
            txt.fontSize = 14.5f;
            txt.fontStyle = FontStyles.Bold;
            txt.color = new Color32(255, 240, 200, 255);
            txt.alignment = TextAlignmentOptions.Center;
            txt.textWrappingMode = TextWrappingModes.NoWrap;
            txt.raycastTarget = false;

            _tabCatalogBadgeButton = badgeObj.GetComponent<Button>();
            _tabCatalogBadgeButton.targetGraphic = bg;
            _tabCatalogBadgeButton.onClick.AddListener(ToggleCategoryCatalog);
        }

        private void EnsureCatalogOverlayCreated()
        {
            if (_catalogOverlayRoot != null) return;

            Image woodFrameSrc = _menuRoot != null ? _menuRoot.GetComponent<Image>() : null;
            Image cardBgSrc = (_cardSlots != null && _cardSlots.Length > 0 && _cardSlots[0] != null) ? _cardSlots[0].CardBackground : null;
            Transform parchmentChild = _menuRoot != null ? _menuRoot.transform.Find("BuildParchmentSheet") : null;
            Image parchmentSrc = parchmentChild != null ? parchmentChild.GetComponent<Image>() : null;

            _catalogOverlayRoot = new GameObject("CategoryCatalogOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
            _catalogOverlayRoot.transform.SetParent(transform, false);
            RectTransform overlayRt = _catalogOverlayRoot.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;

            Image dimImg = _catalogOverlayRoot.GetComponent<Image>();
            dimImg.color = new Color32(14, 10, 6, 175);
            Button dimBtn = _catalogOverlayRoot.GetComponent<Button>();
            dimBtn.transition = Selectable.Transition.None;
            dimBtn.onClick.AddListener(CloseCategoryCatalog);

            // Center Wood Frame
            GameObject window = new GameObject("CatalogWindow", typeof(RectTransform), typeof(Image));
            window.transform.SetParent(_catalogOverlayRoot.transform, false);
            RectTransform winRt = window.GetComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.anchoredPosition = new Vector2(0f, 36f);
            winRt.sizeDelta = new Vector2(1140f, 670f);

            Image winImg = window.GetComponent<Image>();
            if (woodFrameSrc != null && woodFrameSrc.sprite != null)
            {
                winImg.sprite = woodFrameSrc.sprite;
                winImg.type = woodFrameSrc.type;
                winImg.color = Color.white;
            }
            else
            {
                winImg.color = new Color32(82, 53, 30, 255);
            }

            // Inner Parchment Sheet
            GameObject sheet = new GameObject("CatalogParchment", typeof(RectTransform), typeof(Image));
            sheet.transform.SetParent(window.transform, false);
            RectTransform sheetRt = sheet.GetComponent<RectTransform>();
            sheetRt.anchorMin = Vector2.zero;
            sheetRt.anchorMax = Vector2.one;
            sheetRt.offsetMin = new Vector2(24f, 22f);
            sheetRt.offsetMax = new Vector2(-24f, -66f);

            Image sheetImg = sheet.GetComponent<Image>();
            if (parchmentSrc != null && parchmentSrc.sprite != null)
            {
                sheetImg.sprite = parchmentSrc.sprite;
                sheetImg.type = parchmentSrc.type;
                sheetImg.color = Color.white;
            }
            else
            {
                sheetImg.color = new Color32(236, 221, 190, 255);
            }

            // Title text
            GameObject titleGo = new GameObject("CatalogTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(window.transform, false);
            RectTransform titleRt = titleGo.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0.5f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -14f);
            titleRt.sizeDelta = new Vector2(-140f, 44f);

            _catalogTitleText = titleGo.GetComponent<TextMeshProUGUI>();
            _catalogTitleText.text = "KATEGORİ SEÇENEKLERİ (20 SLOT)";
            _catalogTitleText.fontSize = 26f;
            _catalogTitleText.fontStyle = FontStyles.Bold;
            _catalogTitleText.color = new Color32(255, 244, 214, 255);
            _catalogTitleText.alignment = TextAlignmentOptions.Center;
            _catalogTitleText.raycastTarget = false;

            // Close [X] button
            GameObject closeGo = new GameObject("Btn_CloseCatalog", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(window.transform, false);
            RectTransform closeRt = closeGo.GetComponent<RectTransform>();
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-14f, -12f);
            closeRt.sizeDelta = new Vector2(40f, 40f);
            Image closeImg = closeGo.GetComponent<Image>();
            closeImg.color = new Color32(178, 52, 42, 255);
            Button closeBtn = closeGo.GetComponent<Button>();
            closeBtn.targetGraphic = closeImg;
            closeBtn.onClick.AddListener(CloseCategoryCatalog);

            GameObject closeTxtGo = new GameObject("X", typeof(RectTransform), typeof(TextMeshProUGUI));
            closeTxtGo.transform.SetParent(closeGo.transform, false);
            RectTransform xrt = closeTxtGo.GetComponent<RectTransform>();
            xrt.anchorMin = Vector2.zero;
            xrt.anchorMax = Vector2.one;
            xrt.offsetMin = Vector2.zero;
            xrt.offsetMax = Vector2.zero;
            TextMeshProUGUI xTmp = closeTxtGo.GetComponent<TextMeshProUGUI>();
            xTmp.text = "X";
            xTmp.fontSize = 22f;
            xTmp.fontStyle = FontStyles.Bold;
            xTmp.color = Color.white;
            xTmp.alignment = TextAlignmentOptions.Center;
            xTmp.raycastTarget = false;

            // ScrollRect + 5-column Grid (supports 20+ slots cleanly)
            GameObject scrollGo = new GameObject("CatalogScroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(sheet.transform, false);
            RectTransform scrollRt = scrollGo.GetComponent<RectTransform>();
            scrollRt.anchorMin = Vector2.zero;
            scrollRt.anchorMax = Vector2.one;
            scrollRt.offsetMin = new Vector2(16f, 14f);
            scrollRt.offsetMax = new Vector2(-16f, -14f);

            GameObject contentGo = new GameObject("Content", typeof(RectTransform), typeof(GridLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            _catalogGridParent = contentGo.GetComponent<RectTransform>();
            _catalogGridParent.anchorMin = new Vector2(0f, 1f);
            _catalogGridParent.anchorMax = new Vector2(1f, 1f);
            _catalogGridParent.pivot = new Vector2(0.5f, 1f);
            _catalogGridParent.anchoredPosition = Vector2.zero;
            _catalogGridParent.sizeDelta = new Vector2(0f, 0f);

            GridLayoutGroup grid = contentGo.GetComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(196f, 126f);
            grid.spacing = new Vector2(16f, 14f);
            grid.padding = new RectOffset(8, 8, 8, 8);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 5;
            grid.childAlignment = TextAnchor.UpperCenter;

            ContentSizeFitter fitter = contentGo.GetComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            ScrollRect sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = _catalogGridParent;
            sr.viewport = scrollRt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            // Pre-build 20 slot cards (auto-grows if category has >20)
            EnsureCatalogSlotCount(20, cardBgSrc);
            _catalogOverlayRoot.SetActive(false);
        }

        private void EnsureCatalogSlotCount(int targetCount, Image cardBgSrc)
        {
            if (_catalogGridParent == null) return;

            while (_catalogSlots.Count < targetCount)
            {
                GameObject slotGo = new GameObject($"CatalogSlot_{_catalogSlots.Count + 1}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotGo.transform.SetParent(_catalogGridParent, false);

                Image bg = slotGo.GetComponent<Image>();
                if (cardBgSrc != null && cardBgSrc.sprite != null)
                {
                    bg.sprite = cardBgSrc.sprite;
                    bg.type = cardBgSrc.type;
                }
                bg.color = Color.white;

                Outline selOutline = slotGo.AddComponent<Outline>();
                selOutline.effectColor = new Color32(236, 184, 54, 255);
                selOutline.effectDistance = new Vector2(3f, -3f);
                selOutline.enabled = false;

                // Icon
                GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconGo.transform.SetParent(slotGo.transform, false);
                RectTransform iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 1f);
                iconRt.anchorMax = new Vector2(0.5f, 1f);
                iconRt.pivot = new Vector2(0.5f, 1f);
                iconRt.anchoredPosition = new Vector2(0f, -10f);
                iconRt.sizeDelta = new Vector2(54f, 54f);
                Image iconImg = iconGo.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                // Name
                GameObject nameGo = new GameObject("Name", typeof(RectTransform), typeof(TextMeshProUGUI));
                nameGo.transform.SetParent(slotGo.transform, false);
                RectTransform nameRt = nameGo.GetComponent<RectTransform>();
                nameRt.anchorMin = new Vector2(0f, 0f);
                nameRt.anchorMax = new Vector2(1f, 0f);
                nameRt.pivot = new Vector2(0.5f, 0f);
                nameRt.anchoredPosition = new Vector2(0f, 28f);
                nameRt.sizeDelta = new Vector2(-14f, 30f);
                TextMeshProUGUI nameTmp = nameGo.GetComponent<TextMeshProUGUI>();
                nameTmp.fontSize = 15.5f;
                nameTmp.fontStyle = FontStyles.Bold;
                nameTmp.color = UITheme.TextOnDark;
                nameTmp.alignment = TextAlignmentOptions.Center;
                nameTmp.enableAutoSizing = true;
                nameTmp.fontSizeMin = 11f;
                nameTmp.fontSizeMax = 15.5f;
                nameTmp.textWrappingMode = TextWrappingModes.NoWrap;
                nameTmp.overflowMode = TextOverflowModes.Ellipsis;
                nameTmp.raycastTarget = false;

                // Cost summary
                GameObject costGo = new GameObject("Cost", typeof(RectTransform), typeof(TextMeshProUGUI));
                costGo.transform.SetParent(slotGo.transform, false);
                RectTransform costRt = costGo.GetComponent<RectTransform>();
                costRt.anchorMin = new Vector2(0f, 0f);
                costRt.anchorMax = new Vector2(1f, 0f);
                costRt.pivot = new Vector2(0.5f, 0f);
                costRt.anchoredPosition = new Vector2(0f, 6f);
                costRt.sizeDelta = new Vector2(-12f, 22f);
                TextMeshProUGUI costTmp = costGo.GetComponent<TextMeshProUGUI>();
                costTmp.fontSize = 12.5f;
                costTmp.fontStyle = FontStyles.Bold;
                costTmp.color = new Color32(236, 220, 178, 255);
                costTmp.alignment = TextAlignmentOptions.Center;
                costTmp.enableAutoSizing = true;
                costTmp.fontSizeMin = 9.5f;
                costTmp.fontSizeMax = 12.5f;
                costTmp.textWrappingMode = TextWrappingModes.NoWrap;
                costTmp.overflowMode = TextOverflowModes.Ellipsis;
                costTmp.raycastTarget = false;

                _catalogSlots.Add(new CatalogSlotRefs
                {
                    Root = slotGo,
                    Button = slotGo.GetComponent<Button>(),
                    Background = bg,
                    Icon = iconImg,
                    NameText = nameTmp,
                    CostText = costTmp,
                    SelectionOutline = selOutline
                });
            }
        }

        private void RefreshCatalogGrid()
        {
            if (_catalogOverlayRoot == null) return;

            if (_catalogTitleText != null)
            {
                _catalogTitleText.text = $"{GetCategoryDisplayName(_activeCategory)} — Model Kataloğu (20 Slot)   [Tab / Esc: Kapat]";
            }

            List<BuildItemDef> catalogModels = new List<BuildItemDef>();
            for (int i = 0; i < _filteredItems.Count; i++)
            {
                if (_filteredItems[i] != null && _filteredItems[i].IsUserAddedModel && _filteredItems[i].StructurePrefab != null)
                {
                    catalogModels.Add(_filteredItems[i]);
                }
            }

            Image cardBgSrc = (_cardSlots != null && _cardSlots.Length > 0 && _cardSlots[0] != null) ? _cardSlots[0].CardBackground : null;
            EnsureCatalogSlotCount(Mathf.Max(20, catalogModels.Count), cardBgSrc);

            for (int i = 0; i < _catalogSlots.Count; i++)
            {
                CatalogSlotRefs slot = _catalogSlots[i];
                slot.Root.SetActive(true);
                slot.Button.onClick.RemoveAllListeners();

                if (i >= catalogModels.Count)
                {
                    if (slot.Icon != null)
                    {
                        slot.Icon.enabled = false;
                        slot.Icon.sprite = null;
                    }
                    if (slot.NameText != null) slot.NameText.text = string.Empty;
                    if (slot.CostText != null) slot.CostText.text = string.Empty;
                    if (slot.Background != null) slot.Background.color = new Color32(196, 178, 152, 165);
                    if (slot.SelectionOutline != null) slot.SelectionOutline.enabled = false;
                    if (slot.Button != null) slot.Button.interactable = false;
                    continue;
                }

                BuildItemDef def = catalogModels[i];
                if (slot.Button != null) slot.Button.interactable = true;

                if (slot.Icon != null)
                {
                    slot.Icon.enabled = def.Icon != null;
                    slot.Icon.sprite = def.Icon;
                }

                if (slot.NameText != null)
                {
                    slot.NameText.text = def.DisplayName;
                }

                bool affordable = CanAfford(def);
                bool selected = (_selectedBuildItem == def);

                if (slot.CostText != null)
                {
                    slot.CostText.text = BuildCompactCostLabel(def);
                    slot.CostText.color = affordable ? new Color32(236, 224, 184, 255) : new Color32(255, 130, 115, 255);
                }

                if (slot.Background != null)
                {
                    if (selected) slot.Background.color = new Color32(255, 232, 168, 255);
                    else if (!affordable) slot.Background.color = new Color32(205, 185, 165, 220);
                    else slot.Background.color = Color.white;
                }

                if (slot.SelectionOutline != null)
                {
                    slot.SelectionOutline.enabled = selected;
                }

                BuildItemDef captured = def;
                slot.Button.onClick.AddListener(() =>
                {
                    SelectBuildItem(captured);
                    ToastNotificationUI.Show($"{captured.DisplayName} elde — yerleştirmek için sol tıkla!", ToastType.Info, captured.Icon);
                });
            }
        }

        private static string GetCategoryDisplayName(BuildCategory cat)
        {
            switch (cat)
            {
                case BuildCategory.Fences: return "ÇİTLER";
                case BuildCategory.Farming: return "TARLA";
                case BuildCategory.Structures: return "YAPILAR";
                case BuildCategory.Decor: return "DEKOR";
                case BuildCategory.Animals: return "HAYVANLAR";
                default: return "İNŞA";
            }
        }

        private static string BuildCompactCostLabel(BuildItemDef def)
        {
            List<string> parts = new List<string>(4);
            if (def.WoodCost > 0) parts.Add($"{def.WoodCost} Odun");
            if (def.StoneCost > 0) parts.Add($"{def.StoneCost} Taş");
            if (def.WheatCost > 0) parts.Add($"{def.WheatCost} Buğday");
            if (def.GoldCost > 0) parts.Add($"{def.GoldCost}g");
            return parts.Count > 0 ? string.Join(" • ", parts) : "Ücretsiz";
        }

        [Serializable]
        private class ExternalBuildManifest
        {
            public ExternalBuildModelEntry[] items;
        }

        [Serializable]
        private class ExternalBuildModelEntry
        {
            public string id;
            public string replaceId;
            public string displayName;
            public int category;
            public int woodCost;
            public int stoneCost;
            public int wheatCost;
            public int goldCost;
            public bool alignToSlope;
            public bool hiddenFromCatalog;
            public float[] worldSize;
            public string modelResourcePath;
            public string iconResourcePath;
            public ExternalMaterialEntry[] materials;
        }

        [Serializable]
        private class ExternalMaterialEntry
        {
            public string matName;
            public string texFile;
            public string texResourcePath;
            public float[] color;
            public float metallic;
            public float smoothness;
        }

        private void LoadExternalBuildModelsFromResources()
        {
            TextAsset manifestAsset = Resources.Load<TextAsset>("BuildModels/manifest");
            if (manifestAsset == null || string.IsNullOrWhiteSpace(manifestAsset.text)) return;

            ExternalBuildManifest manifest = JsonUtility.FromJson<ExternalBuildManifest>(manifestAsset.text);
            if (manifest == null || manifest.items == null || manifest.items.Length == 0) return;

            if (_runtimeTemplatesRoot == null)
            {
                _runtimeTemplatesRoot = new GameObject("BuildRuntimeModelTemplates");
                _runtimeTemplatesRoot.SetActive(false);
            }

            // Obtain pipeline-compatible default Lit material once via temporary primitive
            GameObject tempCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Material baseLitMat = tempCube.GetComponent<Renderer>().sharedMaterial;
            Destroy(tempCube);

            List<BuildItemDef> catalogList = _catalog != null ? new List<BuildItemDef>(_catalog) : new List<BuildItemDef>();
            GameObject barnExteriorTemplate = null;
            GameObject barnInteriorTemplate = null;
            BuildItemDef barnItemDef = null;

            for (int i = 0; i < manifest.items.Length; i++)
            {
                ExternalBuildModelEntry entry = manifest.items[i];
                if (entry == null || string.IsNullOrEmpty(entry.modelResourcePath)) continue;

                GameObject rawModel = Resources.Load<GameObject>(entry.modelResourcePath);
                if (rawModel == null) continue;

                GameObject template = Instantiate(rawModel, _runtimeTemplatesRoot.transform);
                template.name = $"Template_{entry.id}";
                template.transform.localPosition = Vector3.zero;
                template.transform.localRotation = Quaternion.identity;
                template.transform.localScale = Vector3.one;

                // Build URP Lit materials for all submeshes
                if (entry.materials != null && entry.materials.Length > 0 && baseLitMat != null)
                {
                    Material[] builtMats = new Material[entry.materials.Length];
                    for (int m = 0; m < entry.materials.Length; m++)
                    {
                        ExternalMaterialEntry ms = entry.materials[m];
                        Material mat = new Material(baseLitMat);
                        mat.name = ms.matName;

                        Color col = (ms.color != null && ms.color.Length >= 4)
                            ? new Color(ms.color[0], ms.color[1], ms.color[2], ms.color[3])
                            : Color.white;
                        mat.color = col;
                        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);

                        if (!string.IsNullOrEmpty(ms.texResourcePath))
                        {
                            Texture2D tex = Resources.Load<Texture2D>(ms.texResourcePath);
                            if (tex != null)
                            {
                                tex.wrapMode = TextureWrapMode.Repeat;
                                mat.mainTexture = tex;
                                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                            }
                        }

                        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", ms.metallic);
                        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", ms.smoothness);
                        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
                        builtMats[m] = mat;
                    }

                    Renderer[] renderers = template.GetComponentsInChildren<Renderer>(true);
                    for (int rIdx = 0; rIdx < renderers.Length; rIdx++)
                    {
                        Renderer r = renderers[rIdx];
                        Material[] cur = r.sharedMaterials;
                        Material[] next = new Material[cur.Length];
                        for (int s = 0; s < cur.Length; s++)
                        {
                            Material matched = null;
                            string slotName = cur[s] != null ? cur[s].name : string.Empty;
                            for (int b = 0; b < builtMats.Length; b++)
                            {
                                if (builtMats[b] != null && slotName.StartsWith(builtMats[b].name))
                                {
                                    matched = builtMats[b];
                                    break;
                                }
                            }
                            next[s] = matched != null ? matched : builtMats[Mathf.Min(s, builtMats.Length - 1)];
                        }
                        r.sharedMaterials = next;
                    }
                }

                // Resolve 2D icon Sprite (works whether imported as Sprite or Texture2D)
                Sprite iconSprite = null;
                if (!string.IsNullOrEmpty(entry.iconResourcePath))
                {
                    iconSprite = Resources.Load<Sprite>(entry.iconResourcePath);
                    if (iconSprite == null)
                    {
                        Texture2D iconTex = Resources.Load<Texture2D>(entry.iconResourcePath);
                        if (iconTex != null)
                        {
                            iconSprite = Sprite.Create(
                                iconTex,
                                new Rect(0f, 0f, iconTex.width, iconTex.height),
                                new Vector2(0.5f, 0.5f),
                                100f);
                        }
                    }
                }

                if (entry.id == "barn_custom_interior")
                {
                    barnInteriorTemplate = template;
                    continue;
                }

                if (entry.hiddenFromCatalog) continue;

                Vector3 wSize = (entry.worldSize != null && entry.worldSize.Length >= 3)
                    ? new Vector3(entry.worldSize[0], entry.worldSize[1], entry.worldSize[2])
                    : new Vector3(1.5f, 1.5f, 1.5f);

                BuildItemDef targetDef = null;
                for (int c = 0; c < catalogList.Count; c++)
                {
                    BuildItemDef existing = catalogList[c];
                    if (existing == null) continue;
                    if (existing.Id == entry.id || (!string.IsNullOrEmpty(entry.replaceId) && existing.Id == entry.replaceId))
                    {
                        targetDef = existing;
                        break;
                    }
                }

                if (targetDef == null)
                {
                    targetDef = new BuildItemDef();
                    catalogList.Add(targetDef);
                }

                targetDef.Id = entry.id;
                targetDef.DisplayName = entry.displayName;
                targetDef.Category = (BuildCategory)entry.category;
                if (iconSprite != null) targetDef.Icon = iconSprite;
                targetDef.WoodCost = entry.woodCost;
                targetDef.StoneCost = entry.stoneCost;
                targetDef.WheatCost = entry.wheatCost;
                targetDef.GoldCost = entry.goldCost;
                targetDef.AlignToSlope = entry.alignToSlope;
                targetDef.WorldSize = wSize;
                targetDef.StructurePrefab = template;
                targetDef.IsUserAddedModel = true;

                if (entry.id == "barn_custom")
                {
                    barnExteriorTemplate = template;
                    barnItemDef = targetDef;
                }
            }

            if (barnItemDef != null && barnExteriorTemplate != null && barnInteriorTemplate != null)
            {
                GameObject combinedBarn = new GameObject("Template_barn_custom_combined");
                combinedBarn.transform.SetParent(_runtimeTemplatesRoot.transform, false);

                barnExteriorTemplate.name = "Exterior";
                barnExteriorTemplate.transform.SetParent(combinedBarn.transform, false);
                barnExteriorTemplate.transform.localPosition = Vector3.zero;
                barnExteriorTemplate.SetActive(true);

                barnInteriorTemplate.name = "Interior";
                barnInteriorTemplate.transform.SetParent(combinedBarn.transform, false);
                barnInteriorTemplate.transform.localPosition = new Vector3(0f, 0f, -0.10f);
                barnInteriorTemplate.SetActive(false);

                // U-shaped solid colliders so when interior is opened, player can walk inside!
                AddBoxCol(combinedBarn, "FloorCol", new Vector3(0f, 0.14f, 0f), new Vector3(4.96f, 0.28f, 5.10f), isTrigger: false);
                AddBoxCol(combinedBarn, "BackWallCol", new Vector3(0f, 2.4f, -2.48f), new Vector3(4.96f, 4.8f, 0.24f), isTrigger: false);
                AddBoxCol(combinedBarn, "LeftWallCol", new Vector3(-2.36f, 2.4f, 0f), new Vector3(0.24f, 4.8f, 5.10f), isTrigger: false);
                AddBoxCol(combinedBarn, "RightWallCol", new Vector3(2.36f, 2.4f, 0f), new Vector3(0.24f, 4.8f, 5.10f), isTrigger: false);

                barnItemDef.StructurePrefab = combinedBarn;
            }

            // Phase 4: Register Hay Day Production Buildings (Fırın, Mandıra, Şeker Değirmeni) in Build Menu
            EnsureProductionBuildEntry(catalogList, ProductionMachineCatalog.BakeryId, "Fırın", 120, new Vector3(3.4f, 2.8f, 3.0f), new Color32(198, 122, 68, 255));
            EnsureProductionBuildEntry(catalogList, ProductionMachineCatalog.DairyId, "Mandıra", 180, new Vector3(3.6f, 2.8f, 3.2f), new Color32(108, 152, 196, 255));
            EnsureProductionBuildEntry(catalogList, ProductionMachineCatalog.SugarMillId, "Şeker Değirmeni", 220, new Vector3(3.4f, 2.7f, 3.0f), new Color32(204, 156, 68, 255));

            _catalog = catalogList.ToArray();
        }

        private void EnsureProductionBuildEntry(List<BuildItemDef> catalogList, string machineId, string displayName, int goldCost, Vector3 size, Color color)
        {
            for (int i = 0; i < catalogList.Count; i++)
            {
                if (catalogList[i] != null && catalogList[i].Id == machineId) return;
            }

            GameObject template = ProductionMachineCatalog.BuildStylizedMachineModel(machineId, $"Template_{machineId}");
            template.transform.SetParent(_runtimeTemplatesRoot.transform, false);
            template.SetActive(false);

            catalogList.Add(new BuildItemDef
            {
                Id = machineId,
                DisplayName = displayName,
                Category = BuildCategory.Structures,
                GoldCost = goldCost,
                WorldSize = size,
                StructureColor = color,
                StructurePrefab = template
            });
        }

        private static BoxCollider AddBoxCol(GameObject parent, string childName, Vector3 center, Vector3 size, bool isTrigger)
        {
            GameObject go = new GameObject(childName);
            go.transform.SetParent(parent.transform, false);
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = center;
            bc.size = size;
            bc.isTrigger = isTrigger;
            return bc;
        }

        private static void AttachStructureInteractionIfApplicable(GameObject instance, string itemId)
        {
            if (instance == null || string.IsNullOrEmpty(itemId)) return;

            if (itemId == "merchant_shop")
            {
                BoxCollider triggerCol = instance.AddComponent<BoxCollider>();
                triggerCol.isTrigger = true;
                triggerCol.center = new Vector3(0f, 1.8f, 0.45f);
                triggerCol.size = new Vector3(6.2f, 3.6f, 5.6f);

                WorldStationInteractable station = instance.GetComponent<WorldStationInteractable>();
                if (station == null) station = instance.AddComponent<WorldStationInteractable>();
                station.Configure(WorldStationKind.MerchantShop);
            }
            else if (itemId == "watering_trough")
            {
                BoxCollider triggerCol = instance.AddComponent<BoxCollider>();
                triggerCol.isTrigger = true;
                triggerCol.center = new Vector3(0f, 0.7f, 0f);
                triggerCol.size = new Vector3(2.4f, 1.6f, 1.6f);

                WorldStationInteractable station = instance.GetComponent<WorldStationInteractable>();
                if (station == null) station = instance.AddComponent<WorldStationInteractable>();
                station.Configure(WorldStationKind.WaterWell);
            }
            else if (itemId == "barn_custom")
            {
                Transform extTr = instance.transform.Find("Exterior");
                Transform intTr = instance.transform.Find("Interior");
                if (extTr != null && intTr != null)
                {
                    BoxCollider frontDoorBlocker = AddBoxCol(instance, "FrontDoorCol", new Vector3(0f, 2.4f, 2.52f), new Vector3(4.96f, 4.8f, 0.24f), isTrigger: false);
                    AddBoxCol(instance, "BarnInteractTrigger", new Vector3(0f, 1.5f, 2.65f), new Vector3(4.6f, 3.0f, 3.4f), isTrigger: true);

                    BarnInteractable barn = instance.GetComponent<BarnInteractable>();
                    if (barn == null) barn = instance.AddComponent<BarnInteractable>();
                    barn.Initialize(extTr.gameObject, intTr.gameObject, frontDoorBlocker);
                }
            }
            else if (itemId == "silo")
            {
                AddBoxCol(instance, "SiloInteractTrigger", new Vector3(0f, 2.0f, 0f), new Vector3(4.2f, 4.0f, 4.2f), isTrigger: true);
                WorldStationInteractable station = instance.GetComponent<WorldStationInteractable>();
                if (station == null) station = instance.AddComponent<WorldStationInteractable>();
                station.Configure(WorldStationKind.FarmSilo);
            }
            else if (itemId == ProductionMachineCatalog.BakeryId ||
                     itemId == ProductionMachineCatalog.DairyId ||
                     itemId == ProductionMachineCatalog.SugarMillId)
            {
                ProductionMachine machine = instance.GetComponent<ProductionMachine>();
                if (machine == null) machine = instance.AddComponent<ProductionMachine>();
                ProductionMachineCatalog.ConfigureMachine(machine, itemId);
            }
        }

        private void EnsureWorldMerchantShopSpawned()
        {
            // Only spawn the world shop landmark inside gameplay scenes (where PlayerController exists)
            if (FindAnyObjectByType<PlayerController>() == null) return;
            if (GameObject.Find("Merchant_Shop_3D") != null) return;
            if (_catalog == null) return;

            BuildItemDef shopDef = null;
            for (int i = 0; i < _catalog.Length; i++)
            {
                if (_catalog[i] != null && _catalog[i].Id == "merchant_shop" && _catalog[i].StructurePrefab != null)
                {
                    shopDef = _catalog[i];
                    break;
                }
            }
            if (shopDef == null) return;

            // Hide legacy small placeholder cart if present so the new 3D Merchant Shop replaces it cleanly
            GameObject oldCart = GameObject.Find("Merchant_Cart_Shop");
            if (oldCart != null)
            {
                oldCart.SetActive(false);
            }

            Vector3 shopWorldPos = new Vector3(6.8f, 0f, 3.6f);
            SoilPlotPlacer.SampleGroundPointAndNormal(shopWorldPos, out Vector3 groundPos, out _);
            Quaternion shopRot = Quaternion.Euler(0f, -120f, 0f); // Front awning (+Z) faces directly toward player spawn (0, 0, 0)

            GameObject shopInstance = Instantiate(shopDef.StructurePrefab, groundPos, shopRot);
            shopInstance.name = "Merchant_Shop_3D";
            shopInstance.SetActive(true);
            GroundStructureBottomAndEnsureCollider(shopInstance, groundPos, isFlatGroundTile: false);
            AttachStructureInteractionIfApplicable(shopInstance, "merchant_shop");
        }

        #endregion
    }
}
