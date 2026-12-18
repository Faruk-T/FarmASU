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
        [SerializeField] private float _fadeSpeed = 14f;
        [SerializeField] private float _leaveGraceDuration = 0.18f;
        [SerializeField] private float _slowFadeOutSpeed = 6.5f;
        [SerializeField] private float _maxDetectDistance = 14.0f;
        [SerializeField] private LayerMask _detectionMask = ~0;
        [SerializeField] private bool _autoDetect = true;

        private readonly RaycastHit[] _rayHits = new RaycastHit[16];
        private Camera _mainCamera;
        private bool _isVisible;
        private bool _manualPinActive;
        private Component _lastLookedPlot;
        private float _lastHitUnscaledTime = -10f;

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
                // Stay fully visible for the entire time the cursor/crosshair hovers over the crop!
                bool withinGrace = _lastLookedPlot != null && (Time.unscaledTime - _lastHitUnscaledTime) <= _leaveGraceDuration;
                bool shouldStayOpaque = !modalOpen && (_manualPinActive || _isVisible || withinGrace);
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
                    _growthText.text = $"{formattedRemainingTime} kaldı ({pct}%)";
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

            int hitCount = Physics.RaycastNonAlloc(ray, _rayHits, _maxDetectDistance, _detectionMask, QueryTriggerInteraction.Collide);
            if (hitCount > 0)
            {
                // Simple insertion sort by distance (zero GC allocation)
                for (int i = 1; i < hitCount; i++)
                {
                    RaycastHit key = _rayHits[i];
                    int j = i - 1;
                    while (j >= 0 && _rayHits[j].distance > key.distance)
                    {
                        _rayHits[j + 1] = _rayHits[j];
                        j--;
                    }
                    _rayHits[j + 1] = key;
                }

                for (int i = 0; i < hitCount; i++)
                {
                    Collider col = _rayHits[i].collider;
                    if (col == null) continue;
                    // Skip the player's own capsule so 3rd-person camera aiming never hides the crop tooltip
                    if (col.GetComponentInParent<FarmASU.Player.PlayerController>() != null) continue;

                    FarmSoilPlot farmPlot = col.GetComponentInParent<FarmSoilPlot>();
                    if (farmPlot != null && farmPlot.HasPlantedCrop)
                    {
                        TrackLookedPlot(farmPlot);
                        ShowRealTimeCropInfo(
                            farmPlot.transform.position,
                            farmPlot.CropDisplayName,
                            farmPlot.IsSpeedBoosted,
                            farmPlot.IsMature,
                            FormatReadableRemaining(farmPlot.EffectiveRemainingSeconds),
                            farmPlot.GrowthProgress01);
                        return;
                    }

                    DemoInteractablePlot demoPlot = col.GetComponentInParent<DemoInteractablePlot>();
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

                    SoilPlotVisual plot = col.GetComponentInParent<SoilPlotVisual>();
                    CropVisualizer crop = col.GetComponentInParent<CropVisualizer>();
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

                    // Stop ray at solid non-plot obstacles (walls, terrain)
                    if (!col.isTrigger) break;
                }
            }

            _isVisible = false;
            if ((Time.unscaledTime - _lastHitUnscaledTime) > _leaveGraceDuration)
            {
                _lastLookedPlot = null;
            }
        }

        private void TrackLookedPlot(Component plotTarget)
        {
            _lastLookedPlot = plotTarget;
            _lastHitUnscaledTime = Time.unscaledTime;
        }

        private static string FormatReadableRemaining(float seconds)
        {
            int totalSec = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            int mins = totalSec / 60;
            int secs = totalSec % 60;
            if (mins > 0)
            {
                return secs > 0 ? $"{mins} dk {secs} sn" : $"{mins} dk";
            }
            return $"{secs} sn";
        }

        private static string CleanCropName(string rawName)
        {
            if (string.IsNullOrEmpty(rawName)) return "Buğday";
            return rawName.Replace("(Clone)", "").Replace("_", " ").Trim();
        }
    }
}
