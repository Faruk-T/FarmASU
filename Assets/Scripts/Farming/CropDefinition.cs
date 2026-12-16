using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Static ScriptableObject defining a farmable crop's seed, harvest output, growth duration,
    /// tool requirement, and multi-stage 3D visual prefab.
    /// </summary>
    [CreateAssetMenu(fileName = "Crop_", menuName = "Valley of Legacy/Farming/Crop Definition")]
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

        [Header("Growth & Harvest Rules (Hay Day Real-Time)")]
        [Tooltip("Real-time seconds required to reach full maturity while watered (e.g. 120 = 2 min).")]
        [Range(10f, 7200f)]
        [SerializeField] private float _growthDurationSeconds = 120f;

        [Tooltip("Growth speed multiplier when soil is watered.")]
        [Range(1.0f, 3.0f)]
        [SerializeField] private float _waterSpeedMultiplier = 1.5f;

        [Tooltip("Legacy day/stage count retained for backwards compatibility with existing assets.")]
        [Range(1, 14)]
        [SerializeField] private int _growthDays = 2;

        [Tooltip("Legacy game hours per growth stage (retained for compatibility).")]
        [Range(1, 12)]
        [SerializeField] private int _gameHoursPerGrowthStage = 2;

        [Tooltip("Minimum crop units yielded upon harvest.")]
        [Range(1, 10)]
        [SerializeField] private int _minYield = 1;

        [Tooltip("Maximum crop units yielded upon harvest.")]
        [Range(1, 10)]
        [SerializeField] private int _maxYield = 2;

        [Tooltip("Minimum seed units returned upon harvest (sustainable separate-seed loop).")]
        [Range(1, 10)]
        [SerializeField] private int _minSeedReturn = 1;

        [Tooltip("Maximum seed units returned upon harvest.")]
        [Range(1, 10)]
        [SerializeField] private int _maxSeedReturn = 2;

        [Tooltip("Farm level required to plant this crop.")]
        [Min(1)]
        [SerializeField] private int _unlockLevel = 1;

        [Tooltip("XP granted when harvesting this crop.")]
        [Min(0)]
        [SerializeField] private int _harvestXP = 2;

        [Tooltip("If true, requires holding the Sickle/Scythe ('scythe') to harvest.")]
        [SerializeField] private bool _requiresSickle = true;

        [Header("3D Multi-Stage Visual Prefab")]
        [Tooltip("Prefab containing a CropVisualizer with Stage 1..N child models.")]
        [SerializeField] private GameObject _visualPrefab;

        public string CropId => _cropId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _cropId : _displayName;
        public ItemDefinition SeedItem => _seedItem;
        public ItemDefinition HarvestItem => _harvestItem;
        public float GrowthDurationSeconds => Mathf.Max(5f, _growthDurationSeconds > 0f ? _growthDurationSeconds : _growthDays * 60f);
        public float WaterSpeedMultiplier => Mathf.Max(1.0f, _waterSpeedMultiplier);
        public int GrowthDays => Mathf.Max(1, _growthDays);
        public int GameHoursPerGrowthStage => Mathf.Max(1, _gameHoursPerGrowthStage);
        public int MinYield => Mathf.Max(1, _minYield);
        public int MaxYield => Mathf.Max(_minYield, _maxYield);
        public int MinSeedReturn => Mathf.Max(1, _minSeedReturn);
        public int MaxSeedReturn => Mathf.Max(_minSeedReturn, _maxSeedReturn);
        public int UnlockLevel => Mathf.Max(1, _unlockLevel);
        public int HarvestXP => Mathf.Max(0, _harvestXP);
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
            GameObject visualPrefab,
            float growthDurationSeconds = 0f,
            int minSeedReturn = 1,
            int maxSeedReturn = 2,
            int unlockLevel = 1,
            int harvestXP = 2,
            float waterSpeedMultiplier = 1.5f)
        {
            _cropId = cropId;
            _displayName = displayName;
            _seedItem = seedItem;
            _harvestItem = harvestItem;
            _growthDays = Mathf.Max(1, growthDays);
            _growthDurationSeconds = growthDurationSeconds > 0f ? growthDurationSeconds : Mathf.Max(60f, _growthDays * 60f);
            _waterSpeedMultiplier = Mathf.Max(1.0f, waterSpeedMultiplier);
            _minYield = Mathf.Max(1, minYield);
            _maxYield = Mathf.Max(_minYield, maxYield);
            _minSeedReturn = Mathf.Max(1, minSeedReturn);
            _maxSeedReturn = Mathf.Max(_minSeedReturn, maxSeedReturn);
            _unlockLevel = Mathf.Max(1, unlockLevel);
            _harvestXP = Mathf.Max(0, harvestXP);
            _requiresSickle = requiresSickle;
            _visualPrefab = visualPrefab;
        }
    }
}
