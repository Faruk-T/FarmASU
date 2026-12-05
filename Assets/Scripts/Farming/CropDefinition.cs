using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Static ScriptableObject defining a farmable crop's seed, harvest output, growth duration,
    /// tool requirement, and multi-stage 3D visual prefab.
    /// </summary>
    [CreateAssetMenu(fileName = "Crop_", menuName = "FarmASU/Farming/Crop Definition")]
    public class CropDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _cropId;
        [SerializeField] private string _displayName;

        [Header("Linked Inventory Items")]
        [Tooltip("Seed item consumed from inventory when planting.")]
        [SerializeField] private ItemDefinition _seedItem;

        [Tooltip("Crop item added to inventory upon harvest.")]
        [SerializeField] private ItemDefinition _harvestItem;

        [Header("Growth & Harvest Rules")]
        [Tooltip("Growth stages required while soil stays watered.")]
        [Range(1, 14)]
        [SerializeField] private int _growthDays = 3;

        [Tooltip("Game hours (while watered) per growth stage. Lower = faster harvest.")]
        [Range(1, 12)]
        [SerializeField] private int _gameHoursPerGrowthStage = 2;

        [Range(1, 10)]
        [SerializeField] private int _minYield = 2;

        [Range(1, 10)]
        [SerializeField] private int _maxYield = 3;

        [Tooltip("If true, requires holding the Sickle/Scythe ('scythe') to harvest.")]
        [SerializeField] private bool _requiresSickle = true;

        [Header("3D Multi-Stage Visual Prefab")]
        [Tooltip("Prefab containing a CropVisualizer with Stage 1..N child models.")]
        [SerializeField] private GameObject _visualPrefab;

        public string CropId => _cropId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _cropId : _displayName;
        public ItemDefinition SeedItem => _seedItem;
        public ItemDefinition HarvestItem => _harvestItem;
        public int GrowthDays => Mathf.Max(1, _growthDays);
        public int GameHoursPerGrowthStage => Mathf.Max(1, _gameHoursPerGrowthStage);
        public int MinYield => Mathf.Max(1, _minYield);
        public int MaxYield => Mathf.Max(_minYield, _maxYield);
        public bool RequiresSickle => _requiresSickle;
        public GameObject VisualPrefab => _visualPrefab;

        public void Initialize(
            string cropId,
            string displayName,
            ItemDefinition seedItem,
            ItemDefinition harvestItem,
            int growthDays,
            int minYield,
            int maxYield,
            bool requiresSickle,
            GameObject visualPrefab)
        {
            _cropId = cropId;
            _displayName = displayName;
            _seedItem = seedItem;
            _harvestItem = harvestItem;
            _growthDays = Mathf.Max(1, growthDays);
            _minYield = Mathf.Max(1, minYield);
            _maxYield = Mathf.Max(_minYield, maxYield);
            _requiresSickle = requiresSickle;
            _visualPrefab = visualPrefab;
        }
    }
}
