using FarmASU.Farming;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.UI
{
    /// <summary>
    /// Torn parchment 3D / HUD crop tooltip ("Buğday" | 💧 "Sulanmış" | "2/3 Gün").
    /// Automatically detects SoilPlotVisual / CropVisualizer under the camera center ray or mouse cursor.
    /// </summary>
    public class CropTooltipUI : MonoBehaviour
    {
        public static CropTooltipUI Instance { get; private set; }

        [Header("UI References")]
        [SerializeField] private CanvasGroup _canvasGroup;
        [SerializeField] private TextMeshProUGUI _cropNameText;
        [SerializeField] private TextMeshProUGUI _hydrationText;
        [SerializeField] private TextMeshProUGUI _growthText;
        [SerializeField] private Image _hydrationIcon;

        [Header("Billboard & Detection")]
        [SerializeField] private Vector3 _worldOffset = new Vector3(0f, 1.35f, 0f);
        [SerializeField] private float _fadeSpeed = 12f;
        [SerializeField] private float _visibleHoldDuration = 0.50f;
        [SerializeField] private float _slowFadeOutSpeed = 0.85f;
        [SerializeField] private float _maxDetectDistance = 12.0f;
        [SerializeField] private LayerMask _detectionMask = ~0;
        [SerializeField] private bool _autoDetect = true;

        private Camera _mainCamera;
        private bool _isVisible;
        private bool _manualPinActive;
        private Component _lastLookedPlot;
        private float _lookElapsedSeconds;

        private void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
            }
        }

        private void Start()
        {
            _mainCamera = Camera.main;
            if (_canvasGroup != null && !_manualPinActive)
            {
                _canvasGroup.alpha = 0f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void LateUpdate()
        {
            if (_mainCamera == null)
            {
                _mainCamera = Camera.main;
            }

            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            if (modalOpen)
            {
                _isVisible = false;
            }
            else if (_autoDetect && !_manualPinActive && _mainCamera != null)
            {
                DetectLookedAtOrHoveredPlot();
            }

            if ((_isVisible || _manualPinActive) && _mainCamera != null)
            {
                Vector3 dir = transform.position - _mainCamera.transform.position;
                if (dir.sqrMagnitude > 0.001f)
                {
                    transform.rotation = Quaternion.LookRotation(dir);
                }
            }

            if (_canvasGroup != null)
            {
                bool shouldStayOpaque = !modalOpen && (_manualPinActive || (_isVisible && _lookElapsedSeconds < _visibleHoldDuration));
                float targetAlpha = shouldStayOpaque ? 1f : 0f;
                float speed = targetAlpha > _canvasGroup.alpha ? _fadeSpeed : _slowFadeOutSpeed;
                _canvasGroup.alpha = Mathf.MoveTowards(_canvasGroup.alpha, targetAlpha, Time.unscaledDeltaTime * speed);
            }
        }

        /// <summary>
        /// Updates and displays the parchment crop tooltip card.
        /// </summary>
        public void ShowCropInfo(Vector3 plotWorldPosition, string cropName, bool isWatered, int currentDay, int totalDays, bool pinVisible = false)
        {
            transform.position = plotWorldPosition + _worldOffset;
            _manualPinActive = pinVisible;
            _isVisible = true;

            if (_cropNameText != null)
            {
                _cropNameText.text = string.IsNullOrEmpty(cropName) ? "Buğday" : cropName;
            }

            if (_hydrationText != null)
            {
                _hydrationText.text = isWatered ? "Sulanmış" : "Kuru";
                _hydrationText.color = isWatered ? UITheme.WaterBlue : UITheme.WarningRed;
            }

            if (_hydrationIcon != null)
            {
                _hydrationIcon.color = isWatered ? Color.white : new Color32(210, 120, 105, 255);
            }

            if (_growthText != null)
            {
                int safeTotal = Mathf.Max(1, totalDays);
                int clampedDay = Mathf.Clamp(currentDay, 0, safeTotal);
                if (clampedDay >= safeTotal)
                {
                    _growthText.text = $"{safeTotal}/{safeTotal} Gün (Hazır)";
                    _growthText.color = UITheme.ToastForestGreen;
                }
                else
                {
                    _growthText.text = $"{clampedDay}/{safeTotal} Gün";
                    _growthText.color = UITheme.TextOnParchment;
                }
            }
        }

        /// <summary>
        /// Displays real-time Hay Day crop growth countdown (mm:ss) and optional +50% watering boost status.
        /// </summary>
        public void ShowRealTimeCropInfo(
            Vector3 plotWorldPosition,
            string cropName,
            bool isWaterBoosted,
            bool isMature,
            string formattedRemainingTime,
            float progress01,
            bool pinVisible = false)
        {
            transform.position = plotWorldPosition + _worldOffset;
            _manualPinActive = pinVisible;
            _isVisible = true;

            if (_cropNameText != null)
            {
                _cropNameText.text = string.IsNullOrEmpty(cropName) ? "Buğday" : cropName;
            }

            if (_hydrationText != null)
            {
                _hydrationText.text = isWaterBoosted ? "Sulanmış" : "Kuru (Sula)";
                _hydrationText.color = isWaterBoosted ? UITheme.WaterBlue : UITheme.WarningRed;
            }

            if (_hydrationIcon != null)
            {
                _hydrationIcon.color = isWaterBoosted ? Color.white : new Color32(210, 120, 105, 255);
            }

            if (_growthText != null)
            {
                if (isMature)
                {
                    _growthText.text = "Hasada Hazır!";
                    _growthText.color = UITheme.ToastForestGreen;
                }
                else if (!isWaterBoosted)
                {
                    _growthText.text = "Büyüme için sula";
                    _growthText.color = UITheme.WarningRed;
                }
                else
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(progress01) * 100f);
                    _growthText.text = $"{formattedRemainingTime} ({pct}%)";
                    _growthText.color = UITheme.TextOnParchment;
                }
            }
        }

        public void Hide()
        {
            _manualPinActive = false;
            _isVisible = false;
        }

        private void DetectLookedAtOrHoveredPlot()
        {
            Ray ray;
            if (Cursor.lockState == CursorLockMode.None && Mouse.current != null)
            {
                ray = _mainCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
            }
            else
            {
                ray = new Ray(_mainCamera.transform.position, _mainCamera.transform.forward);
            }

            if (Physics.Raycast(ray, out RaycastHit hit, _maxDetectDistance, _detectionMask, QueryTriggerInteraction.Collide))
            {
                FarmSoilPlot farmPlot = hit.collider.GetComponentInParent<FarmSoilPlot>();
                if (farmPlot != null && farmPlot.HasPlantedCrop)
                {
                    TrackLookedPlot(farmPlot);
                    ShowRealTimeCropInfo(
                        farmPlot.transform.position,
                        farmPlot.CropDisplayName,
                        farmPlot.IsSpeedBoosted,
                        farmPlot.IsMature,
                        farmPlot.FormattedRemainingTime,
                        farmPlot.GrowthProgress01);
                    return;
                }

                DemoInteractablePlot demoPlot = hit.collider.GetComponentInParent<DemoInteractablePlot>();
                if (demoPlot != null && demoPlot.HasPlantedCrop)
                {
                    TrackLookedPlot(demoPlot);
                    ShowCropInfo(
                        demoPlot.transform.position,
                        demoPlot.CropDisplayName,
                        demoPlot.IsWatered,
                        demoPlot.GrowthDay,
                        demoPlot.MaxGrowthDays);
                    return;
                }

                SoilPlotVisual plot = hit.collider.GetComponentInParent<SoilPlotVisual>();
                CropVisualizer crop = hit.collider.GetComponentInParent<CropVisualizer>();
                if (crop == null && plot != null)
                {
                    crop = plot.GetComponentInChildren<CropVisualizer>();
                }

                if (plot != null || crop != null)
                {
                    TrackLookedPlot(plot != null ? (Component)plot : crop);
                    Vector3 anchorPos = plot != null ? plot.transform.position : crop.transform.position;
                    string cropName = crop != null ? CleanCropName(crop.gameObject.name) : "Sürülmüş Toprak";
                    bool watered = plot != null && plot.IsWatered;
                    int stage = crop != null ? crop.CurrentStage : 0;
                    int maxStage = crop != null ? Mathf.Max(1, crop.MaxStage) : 3;

                    ShowCropInfo(anchorPos, cropName, watered, stage, maxStage);
                    return;
                }
            }

            _lastLookedPlot = null;
            _lookElapsedSeconds = 0f;
            _isVisible = false;
        }

        private void TrackLookedPlot(Component plotTarget)
        {
            if (_lastLookedPlot != plotTarget)
            {
                _lastLookedPlot = plotTarget;
                _lookElapsedSeconds = 0f;
            }
            else
            {
                _lookElapsedSeconds += Time.unscaledDeltaTime;
            }
        }

        private static string CleanCropName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "Buğday";
            return rawName.Replace("(Clone)", "").Replace("_", " ").Trim();
        }
    }
}
