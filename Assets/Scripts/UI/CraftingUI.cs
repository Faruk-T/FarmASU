using System;
using FarmASU.Core;
using FarmASU.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Cozy Rustic Farm Crafting Modal ("ÜRETİM") implementing IModalUI.
    /// Left scrollable recipe list with live green/red craftability badges;
    /// Right detail card with output preview, required materials (owned count in green/red),
    /// batch selector (+ / 1 / 5 / Max), and functional "Üret" button synced with InventoryController.
    /// </summary>
    public class CraftingUI : MonoBehaviour, IModalUI
    {
        public static CraftingUI Instance { get; private set; }

        [Serializable]
        public class IngredientRequirement
        {
            public ItemDefinition Item;
            public int Quantity = 1;
        }

        [Serializable]
        public class CraftingRecipe
        {
            public string RecipeName;
            public ItemDefinition OutputItem;
            public int OutputQuantity = 1;
            public IngredientRequirement[] Ingredients;
        }

        [Serializable]
        public class RecipeRowRefs
        {
            public Button RowButton;
            public Image RowBackground;
            public Image ItemIcon;
            public TextMeshProUGUI RecipeNameText;
            public Image StatusBadge;
        }

        [Serializable]
        public class IngredientRowRefs
        {
            public GameObject Root;
            public Image Icon;
            public TextMeshProUGUI NameAndRequiredText;
            public TextMeshProUGUI OwnedCountText;
        }

        [Header("Core References")]
        [SerializeField] private GameObject _windowRoot;
        [SerializeField] private InventoryController _inventory;
        [SerializeField] private Button _closeButton;

        [Header("Badges")]
        [SerializeField] private Sprite _craftableBadgeSprite;
        [SerializeField] private Sprite _uncraftableBadgeSprite;

        [Header("Recipes & Left List")]
        [SerializeField] private CraftingRecipe[] _recipes;
        [SerializeField] private RecipeRowRefs[] _recipeRows;

        [Header("Right Detail Card")]
        [SerializeField] private Image _outputIcon;
        [SerializeField] private TextMeshProUGUI _outputTitleText;
        [SerializeField] private IngredientRowRefs[] _ingredientRows;

        [Header("Quantity & Craft Controls")]
        [SerializeField] private Button _incrementButton;
        [SerializeField] private Button _qty1Button;
        [SerializeField] private Button _qty5Button;
        [SerializeField] private Button _qtyMaxButton;
        [SerializeField] private TextMeshProUGUI _qty1Text;
        [SerializeField] private TextMeshProUGUI _qty5Text;
        [SerializeField] private Button _craftButton;
        [SerializeField] private Image _craftButtonBg;

        private int _selectedRecipeIndex = 0;
        private int _batchCount = 1;
        private bool _isInitialized;

        public string WindowId => "Crafting";
        public bool IsOpen => _windowRoot != null ? _windowRoot.activeSelf : gameObject.activeSelf;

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
            RefreshAll();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= RefreshAll;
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

            if (_inventory != null)
            {
                _inventory.OnInventoryUpdated -= RefreshAll;
                _inventory.OnInventoryUpdated += RefreshAll;
            }

            if (_closeButton != null)
            {
                _closeButton.onClick.RemoveAllListeners();
                _closeButton.onClick.AddListener(RequestClose);
            }

            if (_recipeRows != null)
            {
                for (int i = 0; i < _recipeRows.Length; i++)
                {
                    int idx = i;
                    RecipeRowRefs row = _recipeRows[i];
                    if (row != null && row.RowButton != null)
                    {
                        row.RowButton.onClick.RemoveAllListeners();
                        row.RowButton.onClick.AddListener(() => SelectRecipe(idx));
                    }
                }
            }

            WireButton(_incrementButton, () => SetBatchCount(_batchCount + 1));
            WireButton(_qty1Button, () => SetBatchCount(1));
            WireButton(_qty5Button, () => SetBatchCount(5));
            WireButton(_qtyMaxButton, SetMaxBatchCount);
            WireButton(_craftButton, CraftSelectedRecipe);
        }

        public void Open()
        {
            InitializeIfNeeded();

            if (_windowRoot != null) _windowRoot.SetActive(true);
            else gameObject.SetActive(true);

            transform.SetAsLastSibling();
            _batchCount = 1;
            RefreshAll();
        }

        public void Close()
        {
            if (_windowRoot != null) _windowRoot.SetActive(false);
            else gameObject.SetActive(false);
        }

        public void RequestClose()
        {
            if (UIManager.Instance != null)
            {
                UIManager.Instance.CloseModal(this);
            }
            else
            {
                Close();
            }
        }

        public void SelectRecipe(int index)
        {
            if (_recipes == null || index < 0 || index >= _recipes.Length) return;
            _selectedRecipeIndex = index;
            _batchCount = 1;
            RefreshAll();
        }

        private void SetBatchCount(int count)
        {
            _batchCount = Mathf.Clamp(count, 1, 99);
            RefreshDetailCard();
        }

        private void SetMaxBatchCount()
        {
            if (_recipes == null || _selectedRecipeIndex < 0 || _selectedRecipeIndex >= _recipes.Length) return;
            int max = GetMaxCraftableBatches(_recipes[_selectedRecipeIndex]);
            _batchCount = Mathf.Max(1, max);
            RefreshDetailCard();
        }

        public void RefreshAll()
        {
            RefreshRecipeList();
            RefreshDetailCard();
        }

        private void RefreshRecipeList()
        {
            if (_recipes == null || _recipeRows == null) return;

            for (int i = 0; i < _recipeRows.Length; i++)
            {
                RecipeRowRefs row = _recipeRows[i];
                if (row == null) continue;

                if (i >= _recipes.Length || _recipes[i] == null)
                {
                    if (row.RowButton != null) row.RowButton.gameObject.SetActive(false);
                    continue;
                }

                CraftingRecipe recipe = _recipes[i];
                if (row.RowButton != null) row.RowButton.gameObject.SetActive(true);

                if (row.RecipeNameText != null)
                {
                    row.RecipeNameText.text = !string.IsNullOrEmpty(recipe.RecipeName)
                        ? recipe.RecipeName
                        : (recipe.OutputItem != null ? recipe.OutputItem.DisplayName : "Tarif");
                }

                if (row.ItemIcon != null)
                {
                    Sprite icon = recipe.OutputItem != null ? recipe.OutputItem.Icon : null;
                    row.ItemIcon.enabled = icon != null;
                    row.ItemIcon.sprite = icon;
                }

                bool canCraftOne = CanCraft(recipe, 1);
                if (row.StatusBadge != null)
                {
                    row.StatusBadge.sprite = canCraftOne ? _craftableBadgeSprite : _uncraftableBadgeSprite;
                    row.StatusBadge.color = Color.white;
                }

                if (row.RowBackground != null)
                {
                    bool selected = (i == _selectedRecipeIndex);
                    row.RowBackground.color = selected
                        ? new Color32(255, 240, 200, 255)
                        : Color.white;
                }
            }
        }

        private void RefreshDetailCard()
        {
            if (_recipes == null || _recipes.Length == 0) return;

            _selectedRecipeIndex = Mathf.Clamp(_selectedRecipeIndex, 0, _recipes.Length - 1);
            CraftingRecipe recipe = _recipes[_selectedRecipeIndex];
            if (recipe == null) return;

            if (_outputIcon != null)
            {
                Sprite outSprite = recipe.OutputItem != null ? recipe.OutputItem.Icon : null;
                _outputIcon.enabled = outSprite != null;
                _outputIcon.sprite = outSprite;
            }

            if (_outputTitleText != null)
            {
                string titleName = !string.IsNullOrEmpty(recipe.RecipeName)
                    ? recipe.RecipeName
                    : (recipe.OutputItem != null ? recipe.OutputItem.DisplayName : "Eşya");
                int totalOut = Mathf.Max(1, recipe.OutputQuantity) * _batchCount;
                _outputTitleText.text = $"{titleName} x{totalOut}";
            }

            if (_ingredientRows != null)
            {
                int ingCount = recipe.Ingredients != null ? recipe.Ingredients.Length : 0;
                for (int i = 0; i < _ingredientRows.Length; i++)
                {
                    IngredientRowRefs row = _ingredientRows[i];
                    if (row == null || row.Root == null) continue;

                    if (i >= ingCount || recipe.Ingredients[i] == null || recipe.Ingredients[i].Item == null)
                    {
                        row.Root.SetActive(false);
                        continue;
                    }

                    row.Root.SetActive(true);
                    IngredientRequirement req = recipe.Ingredients[i];
                    int requiredTotal = Mathf.Max(1, req.Quantity) * _batchCount;
                    int owned = _inventory != null ? _inventory.CountItem(req.Item.Id) : 0;
                    bool enough = GameTestMode.UnlimitedResources || owned >= requiredTotal;

                    if (row.Icon != null)
                    {
                        row.Icon.enabled = req.Item.Icon != null;
                        row.Icon.sprite = req.Item.Icon;
                    }

                    if (row.NameAndRequiredText != null)
                    {
                        row.NameAndRequiredText.text = $"{req.Item.DisplayName} x{requiredTotal}";
                    }

                    if (row.OwnedCountText != null)
                    {
                        row.OwnedCountText.text = GameTestMode.UnlimitedResources ? "Sınırsız" : owned.ToString();
                        row.OwnedCountText.color = enough ? UITheme.LeafGreen : UITheme.WarningRed;
                    }
                }
            }

            if (_qty1Text != null)
            {
                _qty1Text.text = _batchCount.ToString();
            }

            if (_qty5Text != null)
            {
                int maxBatches = Mathf.Max(1, GetMaxCraftableBatches(recipe));
                _qty5Text.text = Mathf.Max(5, maxBatches).ToString();
            }

            bool canCraftBatch = CanCraft(recipe, _batchCount);
            if (_craftButton != null)
            {
                _craftButton.interactable = canCraftBatch;
            }

            if (_craftButtonBg != null)
            {
                _craftButtonBg.color = canCraftBatch ? Color.white : new Color32(165, 145, 125, 190);
            }
        }

        private bool CanCraft(CraftingRecipe recipe, int batches)
        {
            if (recipe == null || recipe.OutputItem == null || _inventory == null || batches <= 0)
            {
                return false;
            }

            if (GameTestMode.UnlimitedResources || recipe.Ingredients == null || recipe.Ingredients.Length == 0)
            {
                return true;
            }

            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                IngredientRequirement req = recipe.Ingredients[i];
                if (req == null || req.Item == null) continue;
                int needed = Mathf.Max(1, req.Quantity) * batches;
                if (_inventory.CountItem(req.Item.Id) < needed)
                {
                    return false;
                }
            }

            return true;
        }

        private int GetMaxCraftableBatches(CraftingRecipe recipe)
        {
            if (GameTestMode.UnlimitedResources)
            {
                return 99;
            }

            if (recipe == null || _inventory == null || recipe.Ingredients == null || recipe.Ingredients.Length == 0)
            {
                return 1;
            }

            int maxBatches = 99;
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                IngredientRequirement req = recipe.Ingredients[i];
                if (req == null || req.Item == null) continue;
                int perBatch = Mathf.Max(1, req.Quantity);
                int owned = _inventory.CountItem(req.Item.Id);
                maxBatches = Mathf.Min(maxBatches, owned / perBatch);
            }

            return Mathf.Max(0, maxBatches);
        }

        private void CraftSelectedRecipe()
        {
            if (_recipes == null || _selectedRecipeIndex < 0 || _selectedRecipeIndex >= _recipes.Length) return;
            CraftingRecipe recipe = _recipes[_selectedRecipeIndex];

            if (!CanCraft(recipe, _batchCount) || _inventory == null)
            {
                ToastNotificationUI.Show("Yetersiz Malzeme!", ToastType.Warning);
                return;
            }

            // Consume ingredients (skipped in unlimited test mode)
            if (!GameTestMode.UnlimitedResources && recipe.Ingredients != null)
            {
                for (int i = 0; i < recipe.Ingredients.Length; i++)
                {
                    IngredientRequirement req = recipe.Ingredients[i];
                    if (req == null || req.Item == null) continue;
                    _inventory.RemoveItem(req.Item.Id, Mathf.Max(1, req.Quantity) * _batchCount);
                }
            }

            // Grant crafted output and refund ingredients proportionally if inventory overflowed partially or completely
            int perBatchOut = Mathf.Max(1, recipe.OutputQuantity);
            int totalOut = perBatchOut * _batchCount;
            int unadded = _inventory.TryAddItem(recipe.OutputItem, totalOut);

            if (unadded > 0)
            {
                int batchesToRefund = Mathf.CeilToInt(unadded / (float)perBatchOut);
                if (!GameTestMode.UnlimitedResources && recipe.Ingredients != null && batchesToRefund > 0)
                {
                    for (int i = 0; i < recipe.Ingredients.Length; i++)
                    {
                        IngredientRequirement req = recipe.Ingredients[i];
                        if (req == null || req.Item == null) continue;
                        _inventory.TryAddItem(req.Item, Mathf.Max(1, req.Quantity) * batchesToRefund);
                    }
                }
                if (unadded == totalOut)
                {
                    ToastNotificationUI.Show("Çanta dolu! Üretim için yer aç.", ToastType.Warning);
                    return;
                }
            }

            _batchCount = 1;
            RefreshAll();
        }

        private static void WireButton(Button btn, UnityEngine.Events.UnityAction action)
        {
            if (btn == null) return;
            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(action);
        }
    }
}
