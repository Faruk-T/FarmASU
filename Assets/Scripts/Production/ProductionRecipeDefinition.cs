using System;
using FarmASU.Core;
using FarmASU.Inventory;
using UnityEngine;

namespace FarmASU.Production
{
    [Serializable]
    public struct RecipeIngredient
    {
        public string ItemId;
        public string DisplayName;
        public int Quantity;

        public RecipeIngredient(string itemId, string displayName, int quantity)
        {
            ItemId = itemId;
            DisplayName = displayName;
            Quantity = Mathf.Max(1, quantity);
        }
    }

    /// <summary>
    /// Static ScriptableObject defining a Hay Day production machine recipe
    /// (used by Feed Mill in Phase 3, and Bakery / Dairy / Sugar Mill in Phase 4).
    /// </summary>
    [CreateAssetMenu(fileName = "Recipe_", menuName = "Valley of Legacy/Production/Recipe Definition")]
    public class ProductionRecipeDefinition : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string _recipeId;
        [SerializeField] private string _displayName;
        [SerializeField] private int _unlockLevel = 1;

        [Header("Inputs & Output")]
        [SerializeField] private RecipeIngredient[] _ingredients = Array.Empty<RecipeIngredient>();
        [SerializeField] private ItemDefinition _outputItem;
        [Min(1)]
        [SerializeField] private int _outputQuantity = 1;

        [Header("Real-Time Duration & XP")]
        [Range(5f, 7200f)]
        [SerializeField] private float _durationSeconds = 90f;
        [Min(0)]
        [SerializeField] private int _completionXP = 3;

        public string RecipeId => _recipeId;
        public string DisplayName => string.IsNullOrEmpty(_displayName) ? _recipeId : _displayName;
        public int UnlockLevel => Mathf.Max(1, _unlockLevel);
        public int EffectiveUnlockLevel => FarmStoryProgression.GetRecipeUnlockLevel(_recipeId, _unlockLevel);
        public RecipeIngredient[] Ingredients => _ingredients ?? Array.Empty<RecipeIngredient>();
        public ItemDefinition OutputItem => _outputItem;
        public int OutputQuantity => Mathf.Max(1, _outputQuantity);
        public float DurationSeconds => Mathf.Max(5f, _durationSeconds);
        public int CompletionXP => Mathf.Max(0, _completionXP);

        public void Initialize(
            string recipeId,
            string displayName,
            RecipeIngredient[] ingredients,
            ItemDefinition outputItem,
            int outputQuantity,
            float durationSeconds,
            int unlockLevel = 1,
            int completionXP = 3)
        {
            _recipeId = recipeId;
            _displayName = displayName;
            _ingredients = ingredients ?? Array.Empty<RecipeIngredient>();
            _outputItem = outputItem;
            _outputQuantity = Mathf.Max(1, outputQuantity);
            _durationSeconds = Mathf.Max(5f, durationSeconds);
            _unlockLevel = Mathf.Max(1, unlockLevel);
            _completionXP = Mathf.Max(0, completionXP);
        }
    }
}
