using FarmASU.Core;
using FarmASU.Inventory;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmASU.UI
{
    /// <summary>
    /// Interactive 3D soil/crop plot for testing and demonstrating all Valley of Legacy HUD & Inventory interactions:
    /// [E] Toprağı Sür -> [E] Buğday Ek -> [E] Toprağı Sula -> [E] Büyüt (2/3 -> 3/3 Gün) -> [E] Hasat Et (+2 Buğday).
    /// Also implements IInteractable so PlayerInteractionDetector works with it in 3D gameplay scenes.
    /// </summary>
    public class DemoInteractablePlot : MonoBehaviour, IInteractable
    {
        public enum PlotStage
        {
            Untilled,
            TilledDry,
            Planted,
            ReadyToHarvest
        }

        [Header("Data References")]
        [SerializeField] private InventoryController _inventory;
        [SerializeField] private ItemDefinition _harvestCropItem;
        [SerializeField] private int _harvestAmount = 2;

        [Header("Visual Meshes (Optional)")]
        [SerializeField] private Renderer _soilRenderer;
        [SerializeField] private GameObject _sproutVisual;
        [SerializeField] private GameObject _growingVisual;
        [SerializeField] private GameObject _matureVisual;

        [Header("Initial Preview State")]
        [SerializeField] private PlotStage _stage = PlotStage.Planted;
        [SerializeField] private bool _isWatered = true;
        [SerializeField] private int _growthDay = 2;
        [SerializeField] private int _maxGrowthDays = 3;
        [SerializeField] private string _cropDisplayName = "Buğday";
        [SerializeField] private bool _driveHUDPromptInSandbox = true;

        private static readonly Color UntilledColor = new Color32(124, 96, 62, 255);
        private static readonly Color TilledDryColor = new Color32(102, 71, 43, 255);
        private static readonly Color WateredSoilColor = new Color32(62, 41, 24, 255);

        public bool HasPlantedCrop => _stage == PlotStage.Planted || _stage == PlotStage.ReadyToHarvest;
        public bool IsWatered => _isWatered;
        public int GrowthDay => _growthDay;
        public int MaxGrowthDays => _maxGrowthDays;
        public string CropDisplayName => _cropDisplayName;

        public string InteractionPrompt
        {
            get
            {
                switch (_stage)
                {
                    case PlotStage.Untilled:
                        return "Toprağı Sür";
                    case PlotStage.TilledDry:
                        return "Tohum Ek";
                    case PlotStage.Planted:
                        return !_isWatered ? " Ekinleri Sula" : "Günü İlerlet";
                    case PlotStage.ReadyToHarvest:
                        return "Hasat Et";
                    default:
                        return "Toprağı Sür";
                }
            }
        }

        private void Start()
        {
            if (_inventory == null)
            {
                _inventory = FindAnyObjectByType<InventoryController>();
            }

            RefreshVisuals();

            if (_driveHUDPromptInSandbox && InteractionPromptUI.Instance != null)
            {
                InteractionPromptUI.Instance.SetOverridePrompt(InteractionPrompt, () => Interact(gameObject));
            }
        }

        private void Update()
        {
            if (!_driveHUDPromptInSandbox) return;
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tKey.wasPressedThisFrame)
            {
                Sprite wheatSprite = _harvestCropItem != null ? _harvestCropItem.Icon : null;
                ToastNotificationUI.Show("+2 Buğday", ToastType.Success, wheatSprite);
                ToastNotificationUI.Show("Envanter Dolu!", ToastType.Warning);
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            switch (_stage)
            {
                case PlotStage.Untilled:
                    _stage = PlotStage.TilledDry;
                    _isWatered = false;
                    ToastNotificationUI.Show("Toprak Sürüldü", ToastType.Info);
                    break;

                case PlotStage.TilledDry:
                    _stage = PlotStage.Planted;
                    _isWatered = false;
                    _growthDay = 1;
                    ToastNotificationUI.Show($"{_cropDisplayName} Tohumu Ekildi", ToastType.Success);
                    break;

                case PlotStage.Planted:
                    if (!_isWatered)
                    {
                        _isWatered = true;
                        ToastNotificationUI.Show("Parsel Sulandı", ToastType.Water);
                    }
                    else
                    {
                        _growthDay = Mathf.Min(_maxGrowthDays, _growthDay + 1);
                        if (ClockAndGoldHUD.Instance != null)
                        {
                            ClockAndGoldHUD.Instance.SetClockPreview(_growthDay, 6, 0);
                        }

                        if (_growthDay >= _maxGrowthDays)
                        {
                            _stage = PlotStage.ReadyToHarvest;
                            ToastNotificationUI.Show($"{_cropDisplayName} Hasada Hazır!", ToastType.Success);
                        }
                        else
                        {
                            _isWatered = false;
                            ToastNotificationUI.Show($"Yeni Gün ({_growthDay}/{_maxGrowthDays})", ToastType.Info);
                        }
                    }
                    break;

                case PlotStage.ReadyToHarvest:
                    if (_inventory != null && _harvestCropItem != null)
                    {
                        int unadded = _inventory.TryAddItem(_harvestCropItem, _harvestAmount);
                        if (unadded == _harvestAmount)
                        {
                            // Inventory full - ToastNotificationUI already shows "Envanter Dolu!" via event
                            return;
                        }
                    }
                    else
                    {
                        ToastNotificationUI.Show($"+{_harvestAmount} {_cropDisplayName}", ToastType.Success);
                    }

                    _stage = PlotStage.Untilled;
                    _isWatered = false;
                    _growthDay = 0;
                    break;
            }

            RefreshVisuals();

            if (_driveHUDPromptInSandbox && InteractionPromptUI.Instance != null)
            {
                InteractionPromptUI.Instance.SetOverridePrompt(InteractionPrompt, () => Interact(gameObject));
            }
        }

        private void OnMouseDown()
        {
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen) return;
            Interact(gameObject);
        }

        private void RefreshVisuals()
        {
            if (_soilRenderer != null && _soilRenderer.sharedMaterial != null)
            {
                Color c = _stage == PlotStage.Untilled
                    ? UntilledColor
                    : (_isWatered ? WateredSoilColor : TilledDryColor);

                MaterialPropertyBlock mpb = new MaterialPropertyBlock();
                _soilRenderer.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_Color", c);
                _soilRenderer.SetPropertyBlock(mpb);
            }

            bool showSprout = _stage == PlotStage.Planted && _growthDay <= 1;
            bool showGrowing = _stage == PlotStage.Planted && _growthDay >= 2;
            bool showMature = _stage == PlotStage.ReadyToHarvest;

            if (_sproutVisual != null) _sproutVisual.SetActive(showSprout);
            if (_growingVisual != null) _growingVisual.SetActive(showGrowing);
            if (_matureVisual != null) _matureVisual.SetActive(showMature);
        }
    }
}
