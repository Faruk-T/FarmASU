using UnityEngine;

namespace FarmASU.Inventory
{
    public enum ItemCategory
    {
        Tool,
        Seed,
        Crop,
        Resource,
        Feed,
        AnimalProduct,
        ProcessedGood,
        UpgradeMaterial
    }

    /// <summary>
    /// Static definition asset for items in FarmASU.
    /// ScriptableObject containing immutable design properties.
    /// Holds no runtime state.
    /// </summary>
    [CreateAssetMenu(fileName = "NewItemDefinition", menuName = "Valley of Legacy/Inventory/Item Definition")]
    public class ItemDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable, unique string identifier used in saves (e.g. 'stone', 'wood').")]
        [SerializeField] private string _id;

        [Tooltip("User-facing display name of the item.")]
        [SerializeField] private string _displayName;

        [Tooltip("Item classification shown in UI badges (Alet, Tohum, Mahsul, Malzeme).")]
        [SerializeField] private ItemCategory _category = ItemCategory.Resource;

        [Tooltip("Localized Turkish flavor/usage description shown in the Inventory detail card.")]
        [TextArea(2, 4)]
        [SerializeField] private string _description = string.Empty;

        [Header("Visuals")]
        [Tooltip("2D Icon shown in the Inventory / Hotbar UI.")]
        [SerializeField] private Sprite _icon;

        [Tooltip("3D Prefab model instantiated in the character's hand when selected.")]
        [SerializeField] private GameObject _heldPrefab;

        [Header("Inventory & Economy")]
        [Tooltip("Maximum quantity of this item that can stack in a single inventory slot.")]
        [Range(1, 999)]
        [SerializeField] private int _maxStack = 99;

        [Tooltip("Gold value per unit when sold (0 = unsellable / tool).")]
        [Min(0)]
        [SerializeField] private int _sellPrice = 0;

        [System.NonSerialized] private Sprite _runtimeFallbackIcon;

        public string Id => _id;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _id : _displayName;
        public ItemCategory Category => _category;
        public string Description => _description;
        public Sprite Icon
        {
            get
            {
                if (_icon != null) return _icon;
                if (_runtimeFallbackIcon == null)
                {
                    _runtimeFallbackIcon = ItemIconFallbackRegistry.Resolve(_id, _category);
                }
                return _runtimeFallbackIcon;
            }
        }
        public GameObject HeldPrefab => _heldPrefab;
        public int MaxStack => Mathf.Max(1, _maxStack);
        public int SellPrice => Mathf.Max(0, _sellPrice);

        public string CategoryDisplayName
        {
            get
            {
                switch (_category)
                {
                    case ItemCategory.Tool: return "Alet";
                    case ItemCategory.Seed: return "Tohum";
                    case ItemCategory.Crop: return "Mahsul";
                    case ItemCategory.Feed: return "Yem";
                    case ItemCategory.AnimalProduct: return "Hayvansal";
                    case ItemCategory.ProcessedGood: return "İşlenmiş";
                    case ItemCategory.UpgradeMaterial: return "Yükseltme";
                    default: return "Malzeme";
                }
            }
        }

        /// <summary>
        /// Editor helper or runtime initializer for unit tests and asset setup.
        /// </summary>
        public void Initialize(
            string id,
            string displayName,
            int maxStack,
            Sprite icon = null,
            GameObject heldPrefab = null,
            ItemCategory category = ItemCategory.Resource,
            string description = "",
            int sellPrice = 0)
        {
            _id = id;
            _displayName = displayName;
            _maxStack = Mathf.Max(1, maxStack);
            _icon = icon;
            _heldPrefab = heldPrefab;
            _category = category;
            _description = description ?? string.Empty;
            _sellPrice = Mathf.Max(0, sellPrice);
        }
    }
}
