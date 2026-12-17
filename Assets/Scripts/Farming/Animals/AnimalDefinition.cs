using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Static ScriptableObject defining a farm animal species (Chicken, Cow, Sheep),
    /// its required feed, produced animal good, real-time production duration, and XP.
    /// </summary>
    [CreateAssetMenu(fileName = "Animal_", menuName = "Valley of Legacy/Farming/Animal Definition")]
    public class AnimalDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _animalId = "chicken";
        [SerializeField] private string _displayName = "Tavuk";
        [SerializeField] private string _penDisplayName = "Tavuk Kümesi";
        [SerializeField] private int _unlockLevel = 1;

        [Header("Feed & Output")]
        [SerializeField] private ItemDefinition _feedItem;
        [SerializeField] private ItemDefinition _productItem;
        [Min(1)]
        [SerializeField] private int _productYieldPerAnimal = 1;

        [Header("Production Timing & Capacity")]
        [Range(10f, 7200f)]
        [SerializeField] private float _productionDurationSeconds = 180f;
        [Min(0)]
        [SerializeField] private int _collectXP = 2;
        [Range(1, 10)]
        [SerializeField] private int _maxAnimalsInPen = 6;

        public string AnimalId => _animalId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _animalId : _displayName;
        public string PenDisplayName => string.IsNullOrEmpty(_penDisplayName) ? DisplayName : _penDisplayName;
        public int UnlockLevel => Mathf.Max(1, _unlockLevel);
        public ItemDefinition FeedItem => _feedItem;
        public ItemDefinition ProductItem => _productItem;
        public int ProductYieldPerAnimal => Mathf.Max(1, _productYieldPerAnimal);
        public float ProductionDurationSeconds => Mathf.Max(10f, _productionDurationSeconds);
        public int CollectXP => Mathf.Max(0, _collectXP);
        public int MaxAnimalsInPen => Mathf.Max(1, _maxAnimalsInPen);

        public void Initialize(
            string animalId,
            string displayName,
            string penDisplayName,
            ItemDefinition feedItem,
            ItemDefinition productItem,
            float productionDurationSeconds,
            int collectXP,
            int maxAnimalsInPen,
            int unlockLevel = 1,
            int productYieldPerAnimal = 1)
        {
            _animalId = animalId;
            _displayName = displayName;
            _penDisplayName = penDisplayName;
            _feedItem = feedItem;
            _productItem = productItem;
            _productionDurationSeconds = Mathf.Max(10f, productionDurationSeconds);
            _collectXP = Mathf.Max(0, collectXP);
            _maxAnimalsInPen = Mathf.Max(1, maxAnimalsInPen);
            _unlockLevel = Mathf.Max(1, unlockLevel);
            _productYieldPerAnimal = Mathf.Max(1, productYieldPerAnimal);
        }
    }
}
