using FarmASU.Core;
using FarmASU.Farming;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FarmASU.Environment
{
    /// <summary>
    /// Full drivable restored vintage farm pickup truck controller:
    /// - Smooth animated enter/exit transitions ([E] to enter, [E] or [F] to exit onto a clear side).
    /// - Seats the player inside the cab directly behind the steering wheel, auto-calibrated so the character's
    ///   head, torso, and steering arms remain 100% clearly visible from outside through the transparent glass windows.
    /// - Smooth arcade-realistic driving physics (WASD / Arrow keys, Space handbrake), multi-wheel terrain slope
    ///   following, solid collision guards against buildings/fences/trees/locked zones, spinning 4 wheels,
    ///   steering front wheels, suspension pitch/roll, dusk/night headlights, and compact on-screen driving HUD.
    /// </summary>
    public class FarmTruckVehicleController : MonoBehaviour, IInteractable
    {
        private const string TruckRepairedPrefsKey = "FarmASU_TruckRepaired_v1";
        public const int RepairRequiredPlanks = 6;
        public const int RepairRequiredBolts = 4;

        public static FarmTruckVehicleController ActiveTruck { get; private set; }
        public static bool IsPlayerDrivingAnyTruck => ActiveTruck != null && ActiveTruck.IsOccupied;

        public static bool IsTruckRepaired =>
            GameTestMode.UnlimitedResources || PlayerPrefs.GetInt(TruckRepairedPrefsKey, 0) == 1;

        public static void ResetTruckRepairForNewGame()
        {
            PlayerPrefs.SetInt(TruckRepairedPrefsKey, 0);
            PlayerPrefs.Save();
        }

        private enum SeatTransitionState
        {
            Parked,
            Entering,
            Driving,
            Exiting
        }

        [Header("Rig References (Wired by RepairedCarPrefabSync)")]
        [SerializeField] private Transform _bodyVisual;
        [SerializeField] private Transform _driverSeatAnchor;
        [SerializeField] private Transform _steeringWheelAnchor;
        [SerializeField] private float _steeringWheelRadius = 0.185f;
        [SerializeField] private Transform _exitPointLeft;
        [SerializeField] private Transform _exitPointRight;
        [SerializeField] private Transform _steerPivotFL;
        [SerializeField] private Transform _steerPivotFR;
        [SerializeField] private Transform[] _wheelSpinPivots;
        [SerializeField] private Light[] _headlights;
        [SerializeField] private float _cabGlassMinY = 1.31f;
        [SerializeField] private float _cabGlassMaxY = 1.77f;
        [SerializeField] private float _seatedDriverScale = 0.68f;

        [Header("Driving Tuning")]
        [SerializeField] private float _maxForwardSpeed = 13.5f;   // ~48 km/h
        [SerializeField] private float _maxReverseSpeed = 5.5f;    // ~20 km/h
        [SerializeField] private float _acceleration = 9.2f;
        [SerializeField] private float _reverseAcceleration = 6.5f;
        [SerializeField] private float _brakeDeceleration = 18.0f;
        [SerializeField] private float _coastDeceleration = 4.2f;
        [SerializeField] private float _maxSteerWheelAngle = 30.0f;
        [SerializeField] private float _turnSpeedDegPerSec = 82.0f;
        [SerializeField] private float _wheelRadius = 0.395f;

        private SeatTransitionState _state = SeatTransitionState.Parked;
        private float _transitionT;
        private const float EnterDuration = 0.48f;
        private const float ExitDuration = 0.38f;
        private float _exitCooldown;

        private PlayerController _driver;
        private CharacterController _driverCC;
        private PlayerInteractionDetector _driverDetector;
        private PlayerCameraTarget _driverCamTarget;
        private PlayerHeldItemHandler _driverHeldHandler;
        private Vector3 _enterStartPos;
        private Quaternion _enterStartRot;
        private Vector3 _savedDriverScale = Vector3.one;
        private Vector3 _exitStartPos;
        private Quaternion _exitStartRot;
        private Vector3 _exitTargetPos;
        private Quaternion _exitTargetRot;
        private Vector3 _calibratedSeatLocalPos;
        private bool _seatCalibrated;

        private float _forwardSpeed;
        private float _smoothedSteer;
        private float _wheelSpinAngle;
        private float _suspensionBounce;
        private float _suspensionVel;
        private float _engineIdlePhase;

        private readonly RaycastHit[] _sweepBuffer = new RaycastHit[16];

        // Compact driving HUD bar (created lazily while driving)
        private static GameObject _drivingHudRoot;
        private static TextMeshProUGUI _drivingHudSpeedText;

        public bool IsOccupied => _state != SeatTransitionState.Parked;
        public float CurrentSpeedMetersPerSec => _forwardSpeed;

        public string InteractionPrompt
        {
            get
            {
                if (_state != SeatTransitionState.Parked) return string.Empty;
                if (IsTruckRepaired) return "Çiftlik Kamyonetine Bin";

                int planks = CountAvailableMaterial(FarmStorageManager.PlankItemId);
                int bolts = CountAvailableMaterial(FarmStorageManager.BoltItemId);
                return $"Eski Kırmızı Kamyonet — Tamir Et (Kalas {planks}/{RepairRequiredPlanks}, Civata {bolts}/{RepairRequiredBolts})";
            }
        }

        public void ConfigureRigReferences(
            Transform bodyVisual,
            Transform seatAnchor,
            Transform steeringWheelAnchor,
            float steeringWheelRadius,
            Transform exitLeft,
            Transform exitRight,
            Transform steerFL,
            Transform steerFR,
            Transform[] spinPivots,
            Light[] headlights,
            float glassMinY,
            float glassMaxY)
        {
            _bodyVisual = bodyVisual;
            _driverSeatAnchor = seatAnchor;
            _steeringWheelAnchor = steeringWheelAnchor;
            _steeringWheelRadius = steeringWheelRadius > 0.05f ? steeringWheelRadius : 0.185f;
            _exitPointLeft = exitLeft;
            _exitPointRight = exitRight;
            _steerPivotFL = steerFL;
            _steerPivotFR = steerFR;
            _wheelSpinPivots = spinPivots;
            _headlights = headlights;
            _cabGlassMinY = glassMinY;
            _cabGlassMaxY = glassMaxY;
        }

        private void OnEnable()
        {
            ActiveTruck = this;
            SnapToGroundAndSlope(instant: true);
        }

        private void OnDisable()
        {
            if (IsOccupied)
            {
                ForceRestoreDriverImmediate();
            }
            if (ActiveTruck == this) ActiveTruck = null;
            SetDrivingHudVisible(false);
        }

        public bool CanInteract(GameObject interactor)
        {
            return _state == SeatTransitionState.Parked && interactor != null;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;

            if (!IsTruckRepaired)
            {
                TryRepairTruck(interactor);
                return;
            }

            PlayerController pc = interactor.GetComponent<PlayerController>()
                ?? interactor.GetComponentInParent<PlayerController>()
                ?? FindAnyObjectByType<PlayerController>();
            if (pc == null) return;

            BeginEnterTruck(pc);
        }

        private void TryRepairTruck(GameObject interactor)
        {
            int planks = CountAvailableMaterial(FarmStorageManager.PlankItemId);
            int bolts = CountAvailableMaterial(FarmStorageManager.BoltItemId);

            if (planks < RepairRequiredPlanks || bolts < RepairRequiredBolts)
            {
                FarmAudioAndVfxFeedback.PlayBuildFeedback(transform.position + Vector3.up * 1.1f);
                ToastNotificationUI.Show(
                    $"Kamyoneti tamir etmek için {RepairRequiredPlanks} Kalas ve {RepairRequiredBolts} Civata gerekli! (Mevcut: {planks} Kalas, {bolts} Civata)",
                    ToastType.Warning);
                return;
            }

            ConsumeMaterial(FarmStorageManager.PlankItemId, RepairRequiredPlanks);
            ConsumeMaterial(FarmStorageManager.BoltItemId, RepairRequiredBolts);

            PlayerPrefs.SetInt(TruckRepairedPrefsKey, 1);
            PlayerPrefs.Save();

            StoryMilestoneCinematicController.PlayTruckRestoredCinematic(transform);
        }

        private static int CountAvailableMaterial(string itemId)
        {
            int total = 0;
            if (FarmStorageManager.Instance != null)
            {
                total += FarmStorageManager.Instance.GetItemCount(FarmStorageKind.Barn, itemId);
            }

            InventoryController inv = FindAnyObjectByType<InventoryController>();
            if (inv != null)
            {
                total += inv.CountItem(itemId);
            }
            return total;
        }

        private static void ConsumeMaterial(string itemId, int amount)
        {
            int remaining = amount;
            if (remaining > 0 && FarmStorageManager.Instance != null)
            {
                int inBarn = FarmStorageManager.Instance.GetItemCount(FarmStorageKind.Barn, itemId);
                int take = Mathf.Min(inBarn, remaining);
                if (take > 0)
                {
                    FarmStorageManager.Instance.TryWithdraw(FarmStorageKind.Barn, itemId, take);
                    remaining -= take;
                }
            }

            if (remaining > 0)
            {
                InventoryController inv = FindAnyObjectByType<InventoryController>();
                if (inv != null)
                {
                    inv.RemoveItem(itemId, remaining);
                }
            }
        }

        private void BeginEnterTruck(PlayerController pc)
        {
            if (_driverSeatAnchor == null)
            {
                _driverSeatAnchor = transform.Find("BodyVisual/DriverSeatAnchor") ?? transform;
            }

            _driver = pc;
            _driverCC = pc.GetComponent<CharacterController>();
            _driverDetector = pc.GetComponent<PlayerInteractionDetector>();
            _driverCamTarget = FindAnyObjectByType<PlayerCameraTarget>();
            _driverHeldHandler = pc.GetComponent<PlayerHeldItemHandler>();

            if (_driverCC != null) _driverCC.enabled = false;
            if (_driverDetector != null) _driverDetector.enabled = false;
            if (_driverHeldHandler != null)
            {
                _driverHeldHandler.SetHeldVisualVisible(false);
                _driverHeldHandler.enabled = false;
            }

            _driver.SetVehicleDrivingState(true, 0f);
            _driver.SetVehicleSteeringWheelTarget(_steeringWheelAnchor, _steeringWheelRadius);
            _driver.SetInputLocked(false); // Keep camera look & [V] active!

            _enterStartPos = _driver.transform.position;
            _enterStartRot = _driver.transform.rotation;
            _savedDriverScale = _driver.transform.localScale;
            _seatCalibrated = false;
            _calibratedSeatLocalPos = _driverSeatAnchor.localPosition;
            _transitionT = 0f;
            _exitCooldown = 0.45f;
            _state = SeatTransitionState.Entering;

            if (_driverCamTarget != null)
            {
                // Make sure 3rd person shows the character clearly through the glass windows!
                if (_driverCamTarget.IsFirstPerson) _driverCamTarget.SetFirstPerson(false);
                _driverCamTarget.SetVehicleCameraMode(transform, 6.2f);
            }

            // Gentle downward cab suspension bounce as farmer steps onto running board
            _suspensionVel = -0.65f;
            SetDrivingHudVisible(true);
            UpdateDrivingHud();
        }

        private void BeginExitTruck()
        {
            if (_driver == null || _state != SeatTransitionState.Driving) return;

            _forwardSpeed = 0f;
            _smoothedSteer = 0f;
            _driver.transform.SetParent(null, worldPositionStays: true);

            _exitStartPos = _driver.transform.position;
            _exitStartRot = _driver.transform.rotation;
            _exitTargetPos = ResolveSafeExitWorldPosition();
            _exitTargetRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            _transitionT = 0f;
            _state = SeatTransitionState.Exiting;
            _suspensionVel = 0.55f;
            SetDrivingHudVisible(false);
        }

        public Vector3 GetSafeExitPositionForSave()
        {
            return ResolveSafeExitWorldPosition();
        }

        private void FinishEnterTruck()
        {
            if (_driver == null)
            {
                _state = SeatTransitionState.Parked;
                return;
            }

            _driver.transform.SetParent(_driverSeatAnchor, worldPositionStays: false);
            _driver.transform.localPosition = Vector3.zero;
            _driver.transform.localRotation = Quaternion.identity;
            _driver.transform.localScale = _savedDriverScale * _seatedDriverScale;
            _driver.SetVehicleSteeringWheelTarget(_steeringWheelAnchor, _steeringWheelRadius);

            // Guarantee driver character meshes stay 100% visible through the transparent windshield & side windows
            SkinnedMeshRenderer[] skins = _driver.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] != null) skins[i].enabled = true;
            }

            CalibrateSeatedDriverVisibility();
            StartCoroutine(RecalibrateSeatedDriverNextFrame());
            _state = SeatTransitionState.Driving;
            _suspensionVel = -0.45f;
            ToastNotificationUI.Show("Kamyonete binildi — [WASD] Sür · [Space] El Freni · [E] İn", ToastType.Info);
        }

        private System.Collections.IEnumerator RecalibrateSeatedDriverNextFrame()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            if (_state == SeatTransitionState.Driving && _driver != null)
            {
                _seatCalibrated = false;
                CalibrateSeatedDriverVisibility();
            }
        }

        /// <summary>
        /// Auto-adjusts the driver's local seated Y inside the cab so the character's head & shoulders
        /// sit cleanly inside the transparent windshield & side window opening (never poking through the roof
        /// and never hidden below the dashboard!).
        /// </summary>
        private void CalibrateSeatedDriverVisibility()
        {
            if (_driver == null || _driverSeatAnchor == null || _seatCalibrated) return;
            _seatCalibrated = true;

            // Frame the comfortably scaled farmer cleanly inside the cab with generous headroom under the red roof
            // and eyes/beard/steering hands clearly visible through the windshield & side windows!
            float targetHeadTopY = transform.TransformPoint(new Vector3(0f, _cabGlassMaxY - 0.14f, 0f)).y;
            float measuredTopY = float.NegativeInfinity;

            SkinnedMeshRenderer[] skins = _driver.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skins.Length; i++)
            {
                if (skins[i] != null) measuredTopY = Mathf.Max(measuredTopY, skins[i].bounds.max.y);
            }

            Animator anim = _driver.GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                Transform head = anim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    measuredTopY = Mathf.Max(measuredTopY, head.position.y + 0.18f * _seatedDriverScale);
                }
            }

            if (!float.IsNegativeInfinity(measuredTopY))
            {
                float currentLocalY = _driver.transform.localPosition.y;
                float deltaY = targetHeadTopY - measuredTopY;
                float clampedY = Mathf.Clamp(currentLocalY + deltaY, -1.05f, 0.45f);
                _driver.transform.localPosition = new Vector3(0f, clampedY, 0f);
            }
        }

        private void FinishExitTruck()
        {
            if (_driver != null)
            {
                _driver.transform.SetParent(null, worldPositionStays: true);
                _driver.transform.position = _exitTargetPos;
                _driver.transform.rotation = _exitTargetRot;
                _driver.transform.localScale = _savedDriverScale;
                _driver.SetVehicleSteeringWheelTarget(null, 0.185f);
                _driver.SetVehicleDrivingState(false, 0f);
            }

            if (_driverCC != null) _driverCC.enabled = true;
            if (_driverDetector != null) _driverDetector.enabled = true;
            if (_driverHeldHandler != null)
            {
                _driverHeldHandler.enabled = true;
                _driverHeldHandler.SetHeldVisualVisible(true);
            }
            if (_driverCamTarget != null) _driverCamTarget.SetVehicleCameraMode(null);

            _driver = null;
            _driverCC = null;
            _driverDetector = null;
            _driverHeldHandler = null;
            _state = SeatTransitionState.Parked;
            SetDrivingHudVisible(false);
        }

        private void ForceRestoreDriverImmediate()
        {
            if (_driver != null)
            {
                _driver.transform.SetParent(null, worldPositionStays: true);
                _driver.transform.position = ResolveSafeExitWorldPosition();
                _driver.transform.localScale = _savedDriverScale;
                _driver.SetVehicleSteeringWheelTarget(null, 0.185f);
                _driver.SetVehicleDrivingState(false, 0f);
            }
            if (_driverCC != null) _driverCC.enabled = true;
            if (_driverDetector != null) _driverDetector.enabled = true;
            if (_driverHeldHandler != null)
            {
                _driverHeldHandler.enabled = true;
                _driverHeldHandler.SetHeldVisualVisible(true);
            }
            if (_driverCamTarget != null) _driverCamTarget.SetVehicleCameraMode(null);
            _driver = null;
            _state = SeatTransitionState.Parked;
        }

        private Vector3 ResolveSafeExitWorldPosition()
        {
            Vector3[] candidates =
            {
                _exitPointLeft != null ? _exitPointLeft.position : transform.TransformPoint(new Vector3(-1.65f, 0.05f, 0f)),
                _exitPointRight != null ? _exitPointRight.position : transform.TransformPoint(new Vector3(1.65f, 0.05f, 0f)),
                transform.TransformPoint(new Vector3(0f, 0.05f, -3.1f)),
                transform.TransformPoint(new Vector3(0f, 0.05f, 3.1f))
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                Vector3 c = candidates[i];

                SoilPlotPlacer.SampleGroundPointAndNormal(c, out Vector3 groundPos, out _);
                Vector3 checkCenter = groundPos + Vector3.up * 1.0f;
                bool blocked = false;
                Collider[] hits = Physics.OverlapSphere(checkCenter, 0.42f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits.Length; h++)
                {
                    if (hits[h] == null || hits[h].isTrigger) continue;
                    if (hits[h].transform == transform || hits[h].transform.IsChildOf(transform)) continue;
                    if (_driver != null && (hits[h].transform == _driver.transform || hits[h].transform.IsChildOf(_driver.transform))) continue;
                    if (hits[h] is TerrainCollider) continue;
                    blocked = true;
                    break;
                }

                if (!blocked)
                {
                    return groundPos + Vector3.up * 0.04f;
                }
            }

            SoilPlotPlacer.SampleGroundPointAndNormal(candidates[0], out Vector3 fallbackGround, out _);
            return fallbackGround + Vector3.up * 0.05f;
        }

        private void Update()
        {
            UpdateHeadlights();

            if (_state == SeatTransitionState.Parked)
            {
                UpdateSuspensionAndVisuals(0f, 0f, 0f);
                return;
            }

            if (_exitCooldown > 0f) _exitCooldown -= Time.deltaTime;

            if (_state == SeatTransitionState.Entering)
            {
                _transitionT += Time.deltaTime / EnterDuration;
                float u = Mathf.Clamp01(_transitionT);
                float eased = Mathf.SmoothStep(0f, 1f, u);

                if (_driver != null && _driverSeatAnchor != null)
                {
                    Vector3 targetPos = _driverSeatAnchor.position;
                    Vector3 pos = Vector3.Lerp(_enterStartPos, targetPos, eased);
                    pos.y += Mathf.Sin(eased * Mathf.PI) * 0.28f; // Natural step-up arc onto running board
                    _driver.transform.position = pos;
                    _driver.transform.rotation = Quaternion.Slerp(_enterStartRot, _driverSeatAnchor.rotation, eased);
                    _driver.transform.localScale = Vector3.Lerp(_savedDriverScale, _savedDriverScale * _seatedDriverScale, eased);
                }

                UpdateSuspensionAndVisuals(0f, 0f, 0f);
                if (u >= 1f) FinishEnterTruck();
                return;
            }

            if (_state == SeatTransitionState.Exiting)
            {
                _transitionT += Time.deltaTime / ExitDuration;
                float u = Mathf.Clamp01(_transitionT);
                float eased = Mathf.SmoothStep(0f, 1f, u);

                if (_driver != null)
                {
                    Vector3 pos = Vector3.Lerp(_exitStartPos, _exitTargetPos, eased);
                    pos.y += Mathf.Sin(eased * Mathf.PI) * 0.22f;
                    _driver.transform.position = pos;
                    _driver.transform.rotation = Quaternion.Slerp(_exitStartRot, _exitTargetRot, eased);
                    _driver.transform.localScale = Vector3.Lerp(_savedDriverScale * _seatedDriverScale, _savedDriverScale, eased);
                }

                UpdateSuspensionAndVisuals(0f, 0f, 0f);
                if (u >= 1f) FinishExitTruck();
                return;
            }

            // DRIVING STATE
            bool modalOpen = UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen;
            Keyboard kb = Keyboard.current;

            if (!modalOpen && _exitCooldown <= 0f && kb != null && (kb.eKey.wasPressedThisFrame || kb.fKey.wasPressedThisFrame))
            {
                BeginExitTruck();
                return;
            }

            float throttle = 0f;
            float steerInput = 0f;
            bool handbrake = false;

            if (!modalOpen && kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) throttle += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) throttle -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) steerInput += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) steerInput -= 1f;
                handbrake = kb.spaceKey.isPressed;
            }

            float dt = Time.deltaTime;
            float prevSpeed = _forwardSpeed;

            if (handbrake)
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, _brakeDeceleration * 1.4f * dt);
            }
            else if (throttle > 0.01f)
            {
                float rate = _forwardSpeed < -0.2f ? _brakeDeceleration : _acceleration;
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, _maxForwardSpeed * throttle, rate * dt);
            }
            else if (throttle < -0.01f)
            {
                float rate = _forwardSpeed > 0.2f ? _brakeDeceleration : _reverseAcceleration;
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, _maxReverseSpeed * throttle, rate * dt);
            }
            else
            {
                _forwardSpeed = Mathf.MoveTowards(_forwardSpeed, 0f, _coastDeceleration * dt);
            }

            _smoothedSteer = Mathf.MoveTowards(_smoothedSteer, steerInput, 5.5f * dt);

            // Turn yaw proportionally when rolling forward or backward (reverses steering direction in reverse!)
            float absSpeed = Mathf.Abs(_forwardSpeed);
            if (absSpeed > 0.08f && Mathf.Abs(_smoothedSteer) > 0.005f)
            {
                float speedFactor = Mathf.Clamp01(absSpeed / 3.2f);
                float dirSign = _forwardSpeed >= 0f ? 1f : -1f;
                float yawDelta = _smoothedSteer * _turnSpeedDegPerSec * speedFactor * dirSign * dt;
                transform.Rotate(0f, yawDelta, 0f, Space.World);
            }

            // Swept forward/reverse movement with solid collision & locked-zone boundary checks
            Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            flatForward.Normalize();

            float stepDist = _forwardSpeed * dt;
            if (Mathf.Abs(stepDist) > 0.0002f)
            {
                Vector3 moveDir = stepDist >= 0f ? flatForward : -flatForward;
                float absStep = Mathf.Abs(stepDist);
                Vector3 proposedPos = transform.position + moveDir * absStep;

                // Allow driving freely across locked expansion zones; only clamp to the outer valley rim
                float maxValleySpan = LandExpansionManager.OuterHalfExtent - 2.5f;
                bool outsideValleyRim = Mathf.Abs(proposedPos.x - LandExpansionManager.VillageCenterX) > maxValleySpan ||
                                        Mathf.Abs(proposedPos.z - LandExpansionManager.VillageCenterZ) > maxValleySpan;

                if (outsideValleyRim)
                {
                    _forwardSpeed = 0f;
                }
                else if (IsBlockedAhead(moveDir, absStep, out float allowedDist))
                {
                    if (allowedDist > 0.002f)
                    {
                        transform.position += moveDir * allowedDist;
                    }
                    _forwardSpeed *= 0.15f;
                }
                else
                {
                    transform.position = proposedPos;
                }
            }

            SnapToGroundAndSlope(instant: false);

            float accel = (_forwardSpeed - prevSpeed) / Mathf.Max(0.0001f, dt);
            UpdateSuspensionAndVisuals(accel, _smoothedSteer, _forwardSpeed);

            if (_driver != null)
            {
                _driver.UpdateVehicleDrivingPose(_smoothedSteer, _forwardSpeed / Mathf.Max(1f, _maxForwardSpeed));
            }

            UpdateDrivingHud();
        }

        private bool IsBlockedAhead(Vector3 moveDir, float stepDist, out float allowedDist)
        {
            allowedDist = stepDist;
            Vector3 halfExtents = new Vector3(0.95f, 0.72f, 2.15f);
            Vector3 boxCenter = transform.position + Vector3.up * 1.02f;
            Quaternion boxRot = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            float castDist = stepDist + 0.14f;

            int count = Physics.BoxCastNonAlloc(
                boxCenter,
                halfExtents,
                moveDir,
                _sweepBuffer,
                boxRot,
                castDist,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool blocked = false;
            float minHit = castDist;
            for (int i = 0; i < count; i++)
            {
                Collider col = _sweepBuffer[i].collider;
                if (col == null || col.isTrigger) continue;
                if (col.transform == transform || col.transform.IsChildOf(transform)) continue;
                if (_driver != null && (col.transform == _driver.transform || col.transform.IsChildOf(_driver.transform))) continue;
                if (col is TerrainCollider) continue;

                if (_sweepBuffer[i].distance < minHit)
                {
                    minHit = _sweepBuffer[i].distance;
                    blocked = true;
                }
            }

            if (blocked)
            {
                allowedDist = Mathf.Max(0f, minHit - 0.12f);
            }
            return blocked;
        }

        private void SnapToGroundAndSlope(bool instant)
        {
            // Sample 4 wheel ground heights so the truck sits flush & pitches/rolls naturally on slopes
            Vector3 pFL = transform.TransformPoint(new Vector3(-0.82f, 0f, 1.48f));
            Vector3 pFR = transform.TransformPoint(new Vector3(0.82f, 0f, 1.48f));
            Vector3 pRL = transform.TransformPoint(new Vector3(-0.82f, 0f, -1.35f));
            Vector3 pRR = transform.TransformPoint(new Vector3(0.82f, 0f, -1.35f));

            float hFL = SoilPlotPlacer.SampleGroundHeight(pFL).y;
            float hFR = SoilPlotPlacer.SampleGroundHeight(pFR).y;
            float hRL = SoilPlotPlacer.SampleGroundHeight(pRL).y;
            float hRR = SoilPlotPlacer.SampleGroundHeight(pRR).y;

            float avgY = 0.25f * (hFL + hFR + hRL + hRR);
            Vector3 pos = transform.position;
            pos.y = instant ? avgY : Mathf.Lerp(pos.y, avgY, Time.deltaTime * 14f);
            transform.position = pos;

            float frontAvg = 0.5f * (hFL + hFR);
            float rearAvg = 0.5f * (hRL + hRR);
            float leftAvg = 0.5f * (hFL + hRL);
            float rightAvg = 0.5f * (hFR + hRR);

            float pitchDeg = Mathf.Clamp(-Mathf.Atan2(frontAvg - rearAvg, 2.83f) * Mathf.Rad2Deg, -22f, 22f);
            float rollDeg = Mathf.Clamp(Mathf.Atan2(leftAvg - rightAvg, 1.64f) * Mathf.Rad2Deg, -18f, 18f);

            Quaternion targetRot = Quaternion.Euler(pitchDeg, transform.eulerAngles.y, rollDeg);
            transform.rotation = instant ? targetRot : Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
        }

        private void UpdateSuspensionAndVisuals(float accel, float steer, float speed)
        {
            float dt = Time.deltaTime;

            // Spring-damper bounce for entering/exiting cab
            _suspensionVel += (-42f * _suspensionBounce - 8.5f * _suspensionVel) * dt;
            _suspensionBounce += _suspensionVel * dt;

            // Subtle body squat on acceleration, dive on braking, roll in turns, and idle engine vibration
            if (_bodyVisual != null)
            {
                float engineVibe = _state == SeatTransitionState.Driving
                    ? Mathf.Sin((_engineIdlePhase += dt * (28f + Mathf.Abs(speed) * 3.5f))) * 0.0045f
                    : 0f;

                float bodyPitch = Mathf.Clamp(-accel * 0.35f, -3.5f, 3.5f);
                float bodyRoll = Mathf.Clamp(steer * Mathf.Clamp(speed / 6f, -1f, 1f) * 3.2f, -4.0f, 4.0f);

                _bodyVisual.localPosition = new Vector3(0f, Mathf.Clamp(_suspensionBounce * 0.14f, -0.09f, 0.08f) + engineVibe, 0f);
                _bodyVisual.localRotation = Quaternion.Slerp(
                    _bodyVisual.localRotation,
                    Quaternion.Euler(bodyPitch, 0f, bodyRoll),
                    dt * 10f);
            }

            // Front wheel steering
            float steerDeg = steer * _maxSteerWheelAngle;
            Quaternion steerQ = Quaternion.Euler(0f, steerDeg, 0f);
            if (_steerPivotFL != null) _steerPivotFL.localRotation = steerQ;
            if (_steerPivotFR != null) _steerPivotFR.localRotation = steerQ;

            // 4-wheel spin proportional to ground speed
            if (Mathf.Abs(speed) > 0.005f && _wheelSpinPivots != null)
            {
                float spinDelta = (speed / Mathf.Max(0.15f, _wheelRadius)) * Mathf.Rad2Deg * dt;
                _wheelSpinAngle = (_wheelSpinAngle + spinDelta) % 360f;
                Quaternion spinQ = Quaternion.Euler(_wheelSpinAngle, 0f, 0f);
                for (int i = 0; i < _wheelSpinPivots.Length; i++)
                {
                    if (_wheelSpinPivots[i] != null) _wheelSpinPivots[i].localRotation = spinQ;
                }
            }
        }

        private void UpdateHeadlights()
        {
            if (_headlights == null || _headlights.Length == 0) return;
            bool isNight = DayNightAtmosphereController.Instance != null && DayNightAtmosphereController.Instance.IsNightOrDusk;
            bool on = _state == SeatTransitionState.Driving && isNight;
            for (int i = 0; i < _headlights.Length; i++)
            {
                if (_headlights[i] != null && _headlights[i].enabled != on)
                {
                    _headlights[i].enabled = on;
                }
            }
        }

        private void UpdateDrivingHud()
        {
            if (_drivingHudSpeedText == null) return;
            int kmh = Mathf.RoundToInt(Mathf.Abs(_forwardSpeed) * 3.6f);
            string gear = _forwardSpeed > 0.25f ? "İLERİ" : (_forwardSpeed < -0.25f ? "GERİ" : "PARK");
            _drivingHudSpeedText.text = $"<b>{kmh} km/s</b>  ({gear})   ·   [WASD] Sür   ·   [Space] Fren   ·   [V] Kamera   ·   [E] İn";
        }

        private static void SetDrivingHudVisible(bool visible)
        {
            if (visible && _drivingHudRoot == null)
            {
                BuildDrivingHud();
            }
            if (_drivingHudRoot != null)
            {
                _drivingHudRoot.SetActive(visible);
            }
        }

        private static void BuildDrivingHud()
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Canvas host = null;
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] != null && canvases[i].isRootCanvas && canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    if (host == null || canvases[i].sortingOrder >= host.sortingOrder) host = canvases[i];
                }
            }
            if (host == null) return;

            _drivingHudRoot = new GameObject("TruckDrivingHudBar", typeof(RectTransform), typeof(Image));
            _drivingHudRoot.transform.SetParent(host.transform, false);
            RectTransform rt = _drivingHudRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 96f);
            rt.sizeDelta = new Vector2(650f, 40f);
            _drivingHudRoot.GetComponent<Image>().color = new Color32(42, 28, 16, 224);
            Outline outline = _drivingHudRoot.AddComponent<Outline>();
            outline.effectColor = new Color32(218, 174, 72, 220);
            outline.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject textGo = new GameObject("SpeedAndHint", typeof(RectTransform), typeof(TextMeshProUGUI));
            textGo.transform.SetParent(_drivingHudRoot.transform, false);
            RectTransform trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(14f, 4f);
            trt.offsetMax = new Vector2(-14f, -4f);

            _drivingHudSpeedText = textGo.GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI refTmp = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            if (refTmp != null && refTmp.font != null) _drivingHudSpeedText.font = refTmp.font;
            _drivingHudSpeedText.fontSize = 15.5f;
            _drivingHudSpeedText.color = new Color32(255, 242, 210, 255);
            _drivingHudSpeedText.alignment = TextAlignmentOptions.Center;
            _drivingHudSpeedText.raycastTarget = false;
        }
    }
}
