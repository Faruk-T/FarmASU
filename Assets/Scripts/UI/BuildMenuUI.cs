using System;
using System.Collections.Generic;
using FarmASU.Inventory;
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
            public Vector3 WorldSize = new Vector3(2.2f, 1.8f, 2.2f);
            public Color StructureColor = new Color32(168, 92, 62, 255);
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
        private HotbarController _hotbarRef;

        public bool IsOpen => _menuRoot != null && _menuRoot.activeSelf;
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

                SetCostBadge(card.WoodCostGroup, card.WoodCostText, def.WoodCost, "x{0}", HasResource("wood", def.WoodCost));
                SetCostBadge(card.StoneCostGroup, card.StoneCostText, def.StoneCost, "x{0}", HasResource("stone", def.StoneCost));
                SetCostBadge(card.WheatCostGroup, card.WheatCostText, def.WheatCost, "x{0}", HasResource("wheat", def.WheatCost));
                SetCostBadge(card.GoldCostGroup, card.GoldCostText, def.GoldCost, "{0}g", HasGold(def.GoldCost));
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

            _selectedBuildItem = clicked;
            _placementRotationY = 0f;

            if (_placementHintBarRoot != null)
            {
                _placementHintBarRoot.SetActive(true);
            }

            CreateGhostPreview(clicked);
            RefreshCards();
        }

        public void CancelPlacement()
        {
            _selectedBuildItem = null;
            if (_placementHintBarRoot != null)
            {
                _placementHintBarRoot.SetActive(false);
            }

            DestroyGhostPreview();
            RefreshCards();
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
            if (_ghostPreview == null) return;
            Camera cam = Camera.main;
            if (cam == null) return;

            Vector3 targetPos = new Vector3(0f, _selectedBuildItem.WorldSize.y * 0.5f, 1.5f);
            Mouse mouse = Mouse.current;
            Ray ray = mouse != null
                ? cam.ScreenPointToRay(mouse.position.ReadValue())
                : new Ray(cam.transform.position, cam.transform.forward);

            Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
            if (groundPlane.Raycast(ray, out float enter) && enter > 0f && enter < 40f)
            {
                Vector3 hitPt = ray.GetPoint(enter);
                targetPos = new Vector3(Mathf.Round(hitPt.x), _selectedBuildItem.WorldSize.y * 0.5f, Mathf.Round(hitPt.z));
            }

            _ghostPreview.transform.position = targetPos;
            _ghostPreview.transform.rotation = Quaternion.Euler(0f, _placementRotationY, 0f);
        }

        private void TryPlaceSelectedStructure()
        {
            if (_selectedBuildItem == null) return;

            if (!CanAfford(_selectedBuildItem))
            {
                ToastNotificationUI.Show("Yetersiz malzeme veya altın!", ToastType.Warning);
                return;
            }

            // Deduct resources & gold
            if (_inventory != null)
            {
                if (_selectedBuildItem.WoodCost > 0) _inventory.RemoveItem("wood", _selectedBuildItem.WoodCost);
                if (_selectedBuildItem.StoneCost > 0) _inventory.RemoveItem("stone", _selectedBuildItem.StoneCost);
                if (_selectedBuildItem.WheatCost > 0) _inventory.RemoveItem("wheat", _selectedBuildItem.WheatCost);
            }

            if (_selectedBuildItem.GoldCost > 0 && ClockAndGoldHUD.Instance != null)
            {
                ClockAndGoldHUD.Instance.AddGold(-_selectedBuildItem.GoldCost);
            }

            // Spawn placed structure in scene
            GameObject placed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placed.name = $"Built_{_selectedBuildItem.DisplayName}";
            placed.transform.position = _ghostPreview != null ? _ghostPreview.transform.position : Vector3.up;
            placed.transform.rotation = Quaternion.Euler(0f, _placementRotationY, 0f);
            placed.transform.localScale = _selectedBuildItem.WorldSize;

            Renderer r = placed.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null)
            {
                Material mat = new Material(r.sharedMaterial) { color = _selectedBuildItem.StructureColor };
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", _selectedBuildItem.StructureColor);
                r.sharedMaterial = mat;
            }

            ToastNotificationUI.Show($"{_selectedBuildItem.DisplayName} inşa edildi!", ToastType.Success, _selectedBuildItem.Icon);
            RefreshCards();
        }

        private bool CanAfford(BuildItemDef def)
        {
            if (def == null) return false;
            return HasResource("wood", def.WoodCost) &&
                   HasResource("stone", def.StoneCost) &&
                   HasResource("wheat", def.WheatCost) &&
                   HasGold(def.GoldCost);
        }

        private bool HasResource(string id, int amount)
        {
            if (amount <= 0) return true;
            return _inventory != null && _inventory.CountItem(id) >= amount;
        }

        private static bool HasGold(int amount)
        {
            if (amount <= 0) return true;
            return ClockAndGoldHUD.Instance != null && ClockAndGoldHUD.Instance.CurrentGold >= amount;
        }

        private void HandleGoldChanged(int _)
        {
            if (IsOpen) RefreshCards();
        }
    }
}
