using System;
using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    public enum SoilPlotState
    {
        Untilled = 0,
        TilledDry = 1,
        TilledWet = 2
    }

    /// <summary>
    /// Interactive 3-state soil plot connecting:
    /// 1) Untilled Dry Soil prefab -> [Hoe] -> Tilled Dry Soil prefab
    /// 2) Tilled Dry Soil prefab   -> [Watering Can (Matara)] -> Tilled Wet Soil prefab
    /// 3) Tilled Soil (Dry or Wet) -> [Seed Bag] -> Planted Crop (Stage 1..N)
    /// 4) TimeManager.OnDayChanged -> Watered crops advance 1 day & soil dries back to TilledDry
    /// 5) Mature Crop              -> [Sickle / Hand] -> Harvest into InventoryController
    /// </summary>
    public class FarmSoilPlot : MonoBehaviour, IInteractable
    {
        public const string HoeItemId = "hoe";
        public const string WateringCanItemId = "watering_can";
        public const string SickleItemId = "scythe";

        [Header("3 Soil State Visual Models (SoilPack)")]
        [SerializeField] private GameObject _untilledModel;
        [SerializeField] private GameObject _tilledDryModel;
        [SerializeField] private GameObject _tilledWetModel;
        [SerializeField] private Transform _cropAnchor;

        [Header("Catalog Reference")]
        [SerializeField] private CropDatabase _cropDatabase;

        [Header("Runtime State")]
        [SerializeField] private SoilPlotState _state = SoilPlotState.Untilled;
        [SerializeField] private CropDefinition _plantedCrop;
        [SerializeField] private int _growthDay;

        private CropVisualizer _activeCropVisualizer;
        private HotbarController _hotbar;
        private InventoryController _inventory;
        private WateringCanState _wateringCan;
        private PlayerController _playerController;

        public SoilPlotState State => _state;
        public bool IsWatered => _state == SoilPlotState.TilledWet;
        public bool HasPlantedCrop => _plantedCrop != null;
        public bool IsMature => _plantedCrop != null && _growthDay >= _plantedCrop.GrowthDays;
        public bool IsActivelyGrowing => _plantedCrop != null && !IsMature;
        public int GrowthDay => _growthDay;
        public int MaxGrowthDays => _plantedCrop != null ? _plantedCrop.GrowthDays : 0;
        public string CropDisplayName => _plantedCrop != null ? _plantedCrop.DisplayName : GetSoilStateTitle();

        public string InteractionPrompt => BuildContextualPrompt();

        private void Awake()
        {
            ApplySoilVisualState();
        }

        private void OnEnable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
                TimeManager.Instance.OnDayChanged += HandleDayChanged;
            }
        }

        private void Start()
        {
            ResolvePlayerReferences();
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
                TimeManager.Instance.OnDayChanged += HandleDayChanged;
            }
            ApplySoilVisualState();
        }

        private void OnDisable()
        {
            if (TimeManager.Instance != null)
            {
                TimeManager.Instance.OnDayChanged -= HandleDayChanged;
            }
        }

        public void ConfigurePrefabReferences(
            GameObject untilledModel,
            GameObject tilledDryModel,
            GameObject tilledWetModel,
            Transform cropAnchor,
            CropDatabase cropDatabase)
        {
            _untilledModel = untilledModel;
            _tilledDryModel = tilledDryModel;
            _tilledWetModel = tilledWetModel;
            _cropAnchor = cropAnchor;
            _cropDatabase = cropDatabase;
            _state = SoilPlotState.Untilled;
            ApplySoilVisualState();
        }

        public bool CanInteract(GameObject interactor)
        {
            return true;
        }

        public void Interact(GameObject interactor)
        {
            ResolvePlayerReferences();
            ItemDefinition heldItem = GetCurrentlyHeldItem();
            string heldId = heldItem != null ? heldItem.Id : string.Empty;

            // 1. Untilled Dry Soil -> Must be hoed first!
            if (_state == SoilPlotState.Untilled)
            {
                if (string.Equals(heldId, HoeItemId, StringComparison.OrdinalIgnoreCase))
                {
                    _state = SoilPlotState.TilledDry;
                    ApplySoilVisualState();
                    TriggerPlayerActionAnim();
                    ToastNotificationUI.Show("Toprak çapalandı! Şimdi sulayabilir veya tohum ekebilirsin.", ToastType.Success);
                }
                else
                {
                    ToastNotificationUI.Show("Toprağı çapalamak için eline Çapa almalısın! (Tüccar'dan satın al)", ToastType.Warning);
                }
                return;
            }

            // 2. Mature crop -> Harvest!
            if (_plantedCrop != null && IsMature)
            {
                if (_plantedCrop.RequiresSickle && !string.Equals(heldId, SickleItemId, StringComparison.OrdinalIgnoreCase))
                {
                    ToastNotificationUI.Show($"{_plantedCrop.DisplayName} biçmek için eline Orak/Tırpan almalısın!", ToastType.Warning);
                    return;
                }

                HarvestCrop();
                return;
            }

            // 3. Watering action (works on TilledDry whether empty or planted!)
            if (string.Equals(heldId, WateringCanItemId, StringComparison.OrdinalIgnoreCase))
            {
                if (_state == SoilPlotState.TilledWet)
                {
                    ToastNotificationUI.Show("Bu toprak zaten sulanmış!", ToastType.Info);
                    return;
                }

                if (_wateringCan != null && !_wateringCan.TryConsumeWater(1))
                {
                    ToastNotificationUI.Show("Sulama Matarası boş! Evin önündeki Su Kuyusu'ndan doldur.", ToastType.Warning);
                    return;
                }

                _state = SoilPlotState.TilledWet;
                ApplySoilVisualState();
                TriggerPlayerActionAnim();

                string remTxt = _wateringCan != null ? $" (Matara: {_wateringCan.CurrentWater}/{_wateringCan.MaxWater})" : "";
                ToastNotificationUI.Show($"Toprak sulandı!{remTxt}", ToastType.Info);
                return;
            }

            // 4. Planting seed action (works on TilledDry or TilledWet if no crop planted yet)
            if (_plantedCrop == null)
            {
                CropDefinition seedCrop = _cropDatabase != null ? _cropDatabase.FindBySeedId(heldId) : null;
                if (seedCrop != null)
                {
                    if (!GameTestMode.UnlimitedResources && (_inventory == null || !_inventory.RemoveItem(heldId, 1)))
                    {
                        ToastNotificationUI.Show("Envanterde yeterli tohum yok!", ToastType.Warning);
                        return;
                    }

                    PlantCrop(seedCrop);
                    TriggerPlayerActionAnim();

                    if (_state == SoilPlotState.TilledDry)
                    {
                        ToastNotificationUI.Show($"{seedCrop.DisplayName} ekildi! Büyümesi için Matara ile sula.", ToastType.Success, seedCrop.SeedItem.Icon);
                    }
                    else
                    {
                        ToastNotificationUI.Show($"{seedCrop.DisplayName} sulu toprağa ekildi! Gece büyüyecek.", ToastType.Success, seedCrop.SeedItem.Icon);
                    }
                    return;
                }

                if (_state == SoilPlotState.TilledDry)
                {
                    ToastNotificationUI.Show("Şimdi Matara ile sulayabilir veya eline Tohum alıp ekebilirsin!", ToastType.Info);
                }
                else
                {
                    ToastNotificationUI.Show("Toprak sulu ve hazır! Ekmek için Hotbar'dan bir Tohum seç.", ToastType.Info);
                }
                return;
            }

            // 5. Planted & growing crop clicked without watering can
            if (_state == SoilPlotState.TilledDry)
            {
                ToastNotificationUI.Show($"{_plantedCrop.DisplayName} kuru! Büyümesi için eline Sulama Matarası al.", ToastType.Warning);
            }
            else
            {
                ToastNotificationUI.Show($"{_plantedCrop.DisplayName} sulandı ({_growthDay}/{_plantedCrop.GrowthDays} Gün). Büyümesi için uyu veya yeni günü bekle.", ToastType.Info);
            }
        }

        private void PlantCrop(CropDefinition crop)
        {
            _plantedCrop = crop;
            _growthDay = 0;

            ClearCropVisual();

            if (crop.VisualPrefab != null)
            {
                Transform parent = _cropAnchor != null ? _cropAnchor : transform;
                GameObject instance = Instantiate(crop.VisualPrefab, parent);
                instance.name = crop.DisplayName;
                instance.transform.localPosition = Vector3.zero;
                instance.transform.localRotation = Quaternion.identity;

                _activeCropVisualizer = instance.GetComponent<CropVisualizer>();
                UpdateCropStageVisual();
            }
        }

        private void HarvestCrop()
        {
            if (_plantedCrop == null) return;

            CropDefinition harvested = _plantedCrop;
            int yieldCount = UnityEngine.Random.Range(harvested.MinYield, harvested.MaxYield + 1);

            if (_inventory != null && harvested.HarvestItem != null)
            {
                int unadded = _inventory.TryAddItem(harvested.HarvestItem, yieldCount);
                if (unadded == yieldCount)
                {
                    ToastNotificationUI.Show("Çanta dolu! Önce yer açmalısın.", ToastType.Warning);
                    return;
                }

                int added = yieldCount - unadded;
                ToastNotificationUI.Show($"+{added} {harvested.HarvestItem.DisplayName}", ToastType.Success, harvested.HarvestItem.Icon);
            }

            ClearCropVisual();
            _plantedCrop = null;
            _growthDay = 0;
            _state = SoilPlotState.TilledDry;
            ApplySoilVisualState();
            TriggerPlayerActionAnim();
        }

        private void HandleDayChanged(int newDay)
        {
            // Watered crops advance 1 growth day overnight!
            if (_plantedCrop != null && !IsMature && _state == SoilPlotState.TilledWet)
            {
                _growthDay = Mathf.Min(_plantedCrop.GrowthDays, _growthDay + 1);
                UpdateCropStageVisual();
            }

            // Morning evaporation: watered tilled soil returns to TilledDry (unless crop just matured, still TilledDry)
            if (_state == SoilPlotState.TilledWet)
            {
                _state = SoilPlotState.TilledDry;
                ApplySoilVisualState();
            }
        }

        private void UpdateCropStageVisual()
        {
            if (_activeCropVisualizer == null || _plantedCrop == null) return;

            int maxVisStage = Mathf.Max(1, _activeCropVisualizer.MaxStage);
            float progress = Mathf.Clamp01((float)_growthDay / Mathf.Max(1, _plantedCrop.GrowthDays));
            int visualStage = Mathf.Clamp(1 + Mathf.FloorToInt(progress * (maxVisStage - 1)), 1, maxVisStage);
            if (IsMature) visualStage = maxVisStage;

            _activeCropVisualizer.SetStage(visualStage);
        }

        private void ApplySoilVisualState()
        {
            if (_untilledModel != null) _untilledModel.SetActive(_state == SoilPlotState.Untilled);
            if (_tilledDryModel != null) _tilledDryModel.SetActive(_state == SoilPlotState.TilledDry);
            if (_tilledWetModel != null) _tilledWetModel.SetActive(_state == SoilPlotState.TilledWet);
        }

        private void ClearCropVisual()
        {
            if (_activeCropVisualizer != null)
            {
                Destroy(_activeCropVisualizer.gameObject);
                _activeCropVisualizer = null;
            }
        }

        private string BuildContextualPrompt()
        {
            ResolvePlayerReferences();
            ItemDefinition held = GetCurrentlyHeldItem();
            string heldId = held != null ? held.Id : string.Empty;

            if (_state == SoilPlotState.Untilled)
            {
                return string.Equals(heldId, HoeItemId, StringComparison.OrdinalIgnoreCase)
                    ? "Toprağı Çapala"
                    : "Çapala (Çapa Gerekli)";
            }

            if (_plantedCrop != null && IsMature)
            {
                if (_plantedCrop.RequiresSickle && !string.Equals(heldId, SickleItemId, StringComparison.OrdinalIgnoreCase))
                {
                    return $"{_plantedCrop.DisplayName} (Orak Gerekli)";
                }
                return $"Hasat Et: {_plantedCrop.DisplayName}";
            }

            if (string.Equals(heldId, WateringCanItemId, StringComparison.OrdinalIgnoreCase) && _state == SoilPlotState.TilledDry)
            {
                string waterInfo = _wateringCan != null ? $" ({_wateringCan.CurrentWater}/{_wateringCan.MaxWater})" : "";
                return $"Toprağı Sula{waterInfo}";
            }

            if (_plantedCrop == null)
            {
                CropDefinition seedCrop = _cropDatabase != null ? _cropDatabase.FindBySeedId(heldId) : null;
                if (seedCrop != null)
                {
                    return $"{seedCrop.DisplayName} Ek";
                }

                return _state == SoilPlotState.TilledDry
                    ? "Matara ile Sula / Tohum Ek"
                    : "Tohum Ek (Sulanmış)";
            }

            return _state == SoilPlotState.TilledDry
                ? $"{_plantedCrop.DisplayName} Sula (Kuru)"
                : $"{_plantedCrop.DisplayName} ({_growthDay}/{_plantedCrop.GrowthDays} Gün)";
        }

        public string GetSoilStateTitle()
        {
            switch (_state)
            {
                case SoilPlotState.Untilled: return "Kuru Ham Toprak";
                case SoilPlotState.TilledDry: return "Çapalanmış Toprak";
                case SoilPlotState.TilledWet: return "Sulanmış Toprak";
                default: return "Toprak";
            }
        }

        private ItemDefinition GetCurrentlyHeldItem()
        {
            if (_hotbar == null) return null;
            var (slot, def) = _hotbar.GetSelectedItem();
            return slot.IsEmpty ? null : def;
        }

        private void ResolvePlayerReferences()
        {
            if (_hotbar == null) _hotbar = FindAnyObjectByType<HotbarController>(FindObjectsInactive.Include);
            if (_inventory == null) _inventory = FindAnyObjectByType<InventoryController>();
            if (_wateringCan == null) _wateringCan = FindAnyObjectByType<WateringCanState>();
            if (_playerController == null) _playerController = FindAnyObjectByType<PlayerController>();
        }

        private void TriggerPlayerActionAnim()
        {
            if (_playerController != null)
            {
                _playerController.PlayPickUpAnimation();
            }
        }
    }
}
