using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.Player
{
    /// <summary>
    /// Medium-Strategic Daily Energy (Stamina) & Food Consumption System:
    /// - Farming & clearing actions consume Energy (Till: 3, Water: 2, Harvest: 1, Chop Tree: 5, Mine Rock: 6).
    /// - Sleeping / starting a new day restores Energy to 100%.
    /// - Max Energy scales gently with Farm Level: 100 + (Level - 1) * 10 (up to 190).
    /// - Players can eat Bakery/Orchard/Dairy foods via [G] or clicking the Energy Bar HUD
    ///   (checks held item first, then Inventory, then Barn).
    /// </summary>
    public class PlayerEnergyManager : MonoBehaviour
    {
        public const int BaseMaxEnergy = 100;
        public const int EnergyPerLevel = 10;
        public const int MaxPossibleEnergy = 190;

        public const int CostTill = 3;
        public const int CostWater = 2;
        public const int CostHarvest = 1;
        public const int CostChopTree = 5;
        public const int CostMineRock = 6;
        public const float SprintDrainPerSecond = 3.2f;

        public static PlayerEnergyManager Instance { get; private set; }

        private struct EdibleFoodSpec
        {
            public readonly string ItemId;
            public readonly string DisplayName;
            public readonly int RestoreAmount;

            public EdibleFoodSpec(string itemId, string displayName, int restoreAmount)
            {
                ItemId = itemId;
                DisplayName = displayName;
                RestoreAmount = restoreAmount;
            }
        }

        // Ordered from modest snacks to gourmet bakery/dairy meals
        private static readonly EdibleFoodSpec[] EdibleFoods =
        {
            new EdibleFoodSpec("apple", "Elma", 12),
            new EdibleFoodSpec("cherry", "Kiraz", 15),
            new EdibleFoodSpec("strawberry", "Çilek", 15),
            new EdibleFoodSpec("bread", "Ekmek", 30),
            new EdibleFoodSpec("cornbread", "Mısır Ekmeği", 40),
            new EdibleFoodSpec("cookie", "Kurabiye", 45),
            new EdibleFoodSpec("cheese", "Peynir", 50),
            new EdibleFoodSpec("cherry_jam", "Kiraz Reçeli", 55),
            new EdibleFoodSpec("apple_pie", "Elmalı Turta", 65)
        };

        [SerializeField] private float _currentEnergy = BaseMaxEnergy;
        private bool _warnedLowEnergy;
        private int _lastKnownDay = -1;

        // HUD References (tucked neatly under ClockAndGoldHUD's XP bar)
        private GameObject _hudBarRoot;
        private RectTransform _fillRect;
        private Image _fillImage;
        private TextMeshProUGUI _labelText;
        private float _nextHudAttachAttempt;

        public int MaxEnergy
        {
            get
            {
                int lvl = FarmProgressionManager.Instance != null ? FarmProgressionManager.Instance.Level : 1;
                return Mathf.Clamp(BaseMaxEnergy + (lvl - 1) * EnergyPerLevel, BaseMaxEnergy, MaxPossibleEnergy);
            }
        }

        public float CurrentEnergy => Mathf.Clamp(_currentEnergy, 0f, MaxEnergy);
        public int CurrentEnergyInt => Mathf.RoundToInt(CurrentEnergy);
        public float EnergyNormalized => MaxEnergy > 0 ? Mathf.Clamp01(CurrentEnergy / MaxEnergy) : 1f;

        public event Action<float, int> OnEnergyChanged;

        public static PlayerEnergyManager EnsureInstance()
        {
            if (Instance != null) return Instance;

            PlayerEnergyManager existing = FindAnyObjectByType<PlayerEnergyManager>(FindObjectsInactive.Include);
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            GameObject go = new GameObject("[PlayerEnergyManager]");
            Instance = go.AddComponent<PlayerEnergyManager>();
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
            _currentEnergy = MaxEnergy;
        }

        private void OnEnable()
        {
            TimeManager tm = TimeManager.Instance != null ? TimeManager.Instance : FindAnyObjectByType<TimeManager>();
            if (tm != null)
            {
                _lastKnownDay = tm.Day;
            }

            FarmProgressionManager prog = FarmProgressionManager.Instance;
            if (prog != null)
            {
                prog.OnLevelUp -= HandleLevelUp;
                prog.OnLevelUp += HandleLevelUp;
            }
        }

        private void OnDisable()
        {
            FarmProgressionManager prog = FarmProgressionManager.Instance;
            if (prog != null) prog.OnLevelUp -= HandleLevelUp;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (_hudBarRoot == null && Time.unscaledTime >= _nextHudAttachAttempt)
            {
                _nextHudAttachAttempt = Time.unscaledTime + 0.5f;
                TryAttachHudBar();
            }

            TimeManager tm = TimeManager.Instance;
            if (tm != null && _lastKnownDay > 0 && tm.Day != _lastKnownDay)
            {
                _lastKnownDay = tm.Day;
                RestoreFullEnergy(silent: true);
            }
            else if (tm != null && _lastKnownDay <= 0)
            {
                _lastKnownDay = tm.Day;
            }

            // Quick-Eat hotkey: [G]
            if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame)
            {
                if (UIManager.Instance == null || !UIManager.Instance.IsAnyModalOpen)
                {
                    TryEatBestAvailableFood();
                }
            }
        }

        /// <summary>
        /// Continuously drains energy while sprinting (Left/Right Shift + moving).
        /// Returns false when energy is depleted so PlayerController smoothly drops back to walk speed.
        /// </summary>
        public bool TryDrainSprintEnergy(float deltaTime)
        {
            if (deltaTime <= 0f) return true;
            if (GameTestMode.UnlimitedResources) return true;
            if (_currentEnergy <= 0.05f)
            {
                if (!_warnedLowEnergy)
                {
                    _warnedLowEnergy = true;
                    ToastNotificationUI.Show("Enerjin tükendi! Koşmak için [G] ile yemek ye veya bankta dinlen.", ToastType.Warning);
                }
                return false;
            }

            float prev = _currentEnergy;
            _currentEnergy = Mathf.Max(0f, _currentEnergy - SprintDrainPerSecond * deltaTime);

            if (!_warnedLowEnergy && _currentEnergy <= 15f)
            {
                _warnedLowEnergy = true;
                ToastNotificationUI.Show("Enerjin azaldı! [G] ile yemek yiyebilir veya bankta dinlenebilirsin.", ToastType.Warning);
            }

            if (Mathf.Abs(_currentEnergy - prev) > 0.0001f)
            {
                RefreshHudVisuals();
                OnEnergyChanged?.Invoke(CurrentEnergy, MaxEnergy);
            }

            return _currentEnergy > 0.05f;
        }

        private void LateUpdate()
        {
            // Keep energy bar visually synced even if attached late
            if (_fillRect != null)
            {
                float ratio = EnergyNormalized;
                if (Mathf.Abs(_fillRect.anchorMax.x - ratio) > 0.001f)
                {
                    RefreshHudVisuals();
                }
            }
        }

        private void HandleLevelUp(int newLevel, int newMaxPlots)
        {
            // Leveling up refreshes energy to the new higher max
            RestoreFullEnergy(silent: true);
        }

        public bool HasEnoughEnergy(int cost)
        {
            if (cost <= 0 || GameTestMode.UnlimitedResources) return true;
            return CurrentEnergy >= cost;
        }

        public bool TryConsumeEnergy(int cost, string actionLabel = null)
        {
            if (cost <= 0 || GameTestMode.UnlimitedResources) return true;

            if (CurrentEnergy < cost)
            {
                string what = string.IsNullOrEmpty(actionLabel) ? "Bu işlem" : actionLabel;
                ToastNotificationUI.Show(
                    $"Enerjin yetersiz ({CurrentEnergyInt}/{MaxEnergy})! {what} için [G] ile yemek ye veya eve gidip uyu.",
                    ToastType.Warning);
                return false;
            }

            _currentEnergy = Mathf.Max(0f, CurrentEnergy - cost);
            NotifyChanged();

            if (!_warnedLowEnergy && EnergyNormalized <= 0.15f)
            {
                _warnedLowEnergy = true;
                ToastNotificationUI.Show(
                    "Enerjin çok azaldı! [G] ile fırın ürünü/meyve ye ya da dinlen.",
                    ToastType.Warning);
            }

            return true;
        }

        public void RestoreEnergy(float amount)
        {
            if (amount <= 0f) return;
            _currentEnergy = Mathf.Clamp(CurrentEnergy + amount, 0f, MaxEnergy);
            if (EnergyNormalized > 0.25f) _warnedLowEnergy = false;
            NotifyChanged();
        }

        public void RestoreFullEnergy(bool silent = false)
        {
            _currentEnergy = MaxEnergy;
            _warnedLowEnergy = false;
            NotifyChanged();
            if (!silent)
            {
                ToastNotificationUI.Show($"Dinlendin! Enerjin tamamen doldu ({MaxEnergy}/{MaxEnergy}).", ToastType.Success);
            }
        }

        public void SetEnergyFromSave(float savedEnergy)
        {
            _currentEnergy = Mathf.Clamp(savedEnergy, 0f, MaxEnergy);
            _warnedLowEnergy = EnergyNormalized <= 0.15f;
            NotifyChanged();
        }

        /// <summary>
        /// Consumes 1 edible item (checks currently held hotbar item first, then Inventory, then Barn)
        /// and restores Energy.
        /// </summary>
        public bool TryEatBestAvailableFood()
        {
            if (CurrentEnergyInt >= MaxEnergy)
            {
                ToastNotificationUI.Show($"Enerjin zaten dolu ({CurrentEnergyInt}/{MaxEnergy})!", ToastType.Info);
                return false;
            }

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            FarmStorageManager storage = FarmStorageManager.Instance;
            int missing = MaxEnergy - CurrentEnergyInt;

            // 1. Check currently held hotbar item first so player can choose a specific food
            HotbarController hotbar = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
            if (inv != null && hotbar != null)
            {
                int slotIdx = hotbar.SelectedSlotIndex;
                if (slotIdx >= 0 && slotIdx < inv.SlotCount)
                {
                    InventorySlot held = inv.GetSlot(slotIdx);
                    if (!held.IsEmpty && TryGetFoodSpec(held.ItemId, out EdibleFoodSpec heldSpec))
                    {
                        if (inv.RemoveItem(heldSpec.ItemId, 1))
                        {
                            ApplyFoodConsumed(heldSpec);
                            return true;
                        }
                    }
                }
            }

            // 2. Pick the most fitting food available across Inventory + Barn (avoid wasting Apple Pie for +8 energy if Apple/Bread exists)
            int bestIndex = -1;
            int bestWaste = int.MaxValue;
            int fallbackLargestIndex = -1;

            for (int i = 0; i < EdibleFoods.Length; i++)
            {
                EdibleFoodSpec spec = EdibleFoods[i];
                if (!HasFood(inv, storage, spec.ItemId)) continue;

                fallbackLargestIndex = i;
                if (spec.RestoreAmount >= missing)
                {
                    int waste = spec.RestoreAmount - missing;
                    if (waste < bestWaste)
                    {
                        bestWaste = waste;
                        bestIndex = i;
                    }
                }
            }

            int chosenIdx = bestIndex >= 0 ? bestIndex : fallbackLargestIndex;
            if (chosenIdx < 0)
            {
                ToastNotificationUI.Show(
                    "Yenecek yiyecek yok! Fırında Ekmek/Turta pişir veya Elma/Kiraz topla ya da eve gidip uyu.",
                    ToastType.Warning);
                return false;
            }

            EdibleFoodSpec chosen = EdibleFoods[chosenIdx];
            if (!ConsumeOneFood(inv, storage, chosen.ItemId))
            {
                return false;
            }

            ApplyFoodConsumed(chosen);
            return true;
        }

        private void ApplyFoodConsumed(EdibleFoodSpec spec)
        {
            float before = CurrentEnergy;
            RestoreEnergy(spec.RestoreAmount);
            int gained = Mathf.RoundToInt(CurrentEnergy - before);

            PlayerActionAnimationController.Play(PlayerActionKind.EatFood);
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null)
            {
                FarmAudioAndVfxFeedback.PlayHarvestFeedback(pc.transform.position + Vector3.up * 1.1f);
            }

            ToastNotificationUI.Show(
                $"{spec.DisplayName} yedin! +{gained} Enerji ({CurrentEnergyInt}/{MaxEnergy})",
                ToastType.Success);
        }

        private static bool TryGetFoodSpec(string itemId, out EdibleFoodSpec spec)
        {
            for (int i = 0; i < EdibleFoods.Length; i++)
            {
                if (string.Equals(EdibleFoods[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    spec = EdibleFoods[i];
                    return true;
                }
            }
            spec = default;
            return false;
        }

        private static bool HasFood(InventoryController inv, FarmStorageManager storage, string itemId)
        {
            if (inv != null && inv.CountItem(itemId) > 0) return true;
            if (storage != null)
            {
                if (storage.GetItemCount(FarmStorageKind.Barn, itemId) > 0) return true;
                if (storage.GetItemCount(FarmStorageKind.Silo, itemId) > 0) return true;
            }
            return false;
        }

        private static bool ConsumeOneFood(InventoryController inv, FarmStorageManager storage, string itemId)
        {
            if (inv != null && inv.CountItem(itemId) > 0 && inv.RemoveItem(itemId, 1)) return true;
            if (storage != null)
            {
                if (storage.TryWithdraw(FarmStorageKind.Barn, itemId, 1) > 0) return true;
                if (storage.TryWithdraw(FarmStorageKind.Silo, itemId, 1) > 0) return true;
            }
            return false;
        }

        private void NotifyChanged()
        {
            OnEnergyChanged?.Invoke(CurrentEnergy, MaxEnergy);
            RefreshHudVisuals();
        }

        private void TryAttachHudBar()
        {
            ClockAndGoldHUD hud = ClockAndGoldHUD.Instance != null ? ClockAndGoldHUD.Instance : FindAnyObjectByType<ClockAndGoldHUD>();
            if (hud == null) return;

            Transform xpBar = hud.transform.Find("FarmLevelXPBar");
            Transform parent = xpBar != null ? xpBar.parent : hud.transform;
            if (parent == null) return;

            GameObject barObj = new GameObject("PlayerEnergyBar", typeof(RectTransform), typeof(Image), typeof(Button));
            barObj.transform.SetParent(parent, false);
            _hudBarRoot = barObj;

            RectTransform barRect = barObj.GetComponent<RectTransform>();
            barRect.anchorMin = new Vector2(0f, 0f);
            barRect.anchorMax = new Vector2(1f, 0f);
            barRect.pivot = new Vector2(0.5f, 1f);
            barRect.anchoredPosition = new Vector2(0f, -50f);
            barRect.sizeDelta = new Vector2(0f, 24f);

            Image bg = barObj.GetComponent<Image>();
            bg.color = new Color32(42, 28, 18, 228);

            Outline outline = barObj.AddComponent<Outline>();
            outline.effectColor = new Color32(158, 114, 60, 235);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            Button btn = barObj.GetComponent<Button>();
            btn.targetGraphic = bg;
            btn.onClick.AddListener(() => TryEatBestAvailableFood());

            GameObject trackObj = new GameObject("EnergyTrack", typeof(RectTransform));
            trackObj.transform.SetParent(barObj.transform, false);
            RectTransform trackRect = trackObj.GetComponent<RectTransform>();
            trackRect.anchorMin = Vector2.zero;
            trackRect.anchorMax = Vector2.one;
            trackRect.offsetMin = new Vector2(3f, 3f);
            trackRect.offsetMax = new Vector2(-3f, -3f);

            GameObject fillObj = new GameObject("EnergyFill", typeof(RectTransform), typeof(Image));
            fillObj.transform.SetParent(trackObj.transform, false);
            _fillRect = fillObj.GetComponent<RectTransform>();
            _fillRect.anchorMin = new Vector2(0f, 0f);
            _fillRect.anchorMax = new Vector2(1f, 1f);
            _fillRect.offsetMin = Vector2.zero;
            _fillRect.offsetMax = Vector2.zero;
            _fillImage = fillObj.GetComponent<Image>();
            _fillImage.raycastTarget = false;

            GameObject txtObj = new GameObject("EnergyLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(barObj.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(6f, 0f);
            txtRect.offsetMax = new Vector2(-6f, 0f);

            _labelText = txtObj.GetComponent<TextMeshProUGUI>();
            _labelText.alignment = TextAlignmentOptions.Center;
            _labelText.fontSize = 12f;
            _labelText.fontStyle = FontStyles.Bold;
            _labelText.color = new Color32(255, 248, 228, 255);
            _labelText.raycastTarget = false;
            _labelText.outlineWidth = 0.22f;
            _labelText.outlineColor = new Color32(28, 16, 8, 255);

            RefreshHudVisuals();
        }

        private void RefreshHudVisuals()
        {
            float ratio = EnergyNormalized;

            if (_fillRect != null)
            {
                _fillRect.anchorMin = new Vector2(0f, 0f);
                _fillRect.anchorMax = new Vector2(ratio, 1f);
                _fillRect.offsetMin = Vector2.zero;
                _fillRect.offsetMax = Vector2.zero;
            }

            if (_fillImage != null)
            {
                if (ratio > 0.45f)
                {
                    _fillImage.color = new Color32(228, 166, 44, 240); // Warm golden-amber energy
                }
                else if (ratio > 0.20f)
                {
                    _fillImage.color = new Color32(230, 118, 36, 245); // Orange caution
                }
                else
                {
                    _fillImage.color = new Color32(204, 54, 42, 250);  // Low energy crimson
                }
            }

            if (_labelText != null)
            {
                _labelText.text = CurrentEnergyInt < MaxEnergy
                    ? $"Enerji {CurrentEnergyInt}/{MaxEnergy} · [G] Ye"
                    : $"Enerji {CurrentEnergyInt}/{MaxEnergy}";
            }
        }
    }
}
