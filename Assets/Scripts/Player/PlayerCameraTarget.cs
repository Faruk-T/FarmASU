using UnityEngine;
using Unity.Cinemachine;

namespace FarmASU.Player
{
    /// <summary>
    /// Manages the orientation and positioning of the camera follow target.
    /// Orbit rotations (yaw and pitch) are applied here so Cinemachine can track it cleanly
    /// without inheriting the player character's body rotation (preventing spinning feedback loops).
    /// </summary>
    public class PlayerCameraTarget : MonoBehaviour
    {
        [Header("Target Offsets")]
        [Tooltip("Height offset from player pivot (chest/shoulder level).")]
        [SerializeField] private float _targetHeight = 1.4f;

        [Tooltip("Horizontal right shoulder offset in 3rd-person so character sits slightly left of the center crosshair.")]
        [SerializeField] private float _thirdPersonShoulderOffsetX = 0.58f;

        [Header("Sensitivity Settings")]
        [Tooltip("Horizontal look sensitivity (mouse/gamepad).")]
        [SerializeField] private float _mouseSensitivityX = 0.15f;

        [Tooltip("Vertical look sensitivity (mouse/gamepad).")]
        [SerializeField] private float _mouseSensitivityY = 0.12f;

        [Tooltip("Gamepad look sensitivity multiplier.")]
        [SerializeField] private float _gamepadMultiplier = 120.0f;

        [Header("Pitch Limits")]
        [Tooltip("Minimum vertical angle (looking up from below).")]
        [SerializeField] private float _minPitch = -18.0f;

        [Tooltip("Maximum vertical angle (looking down from above).")]
        [SerializeField] private float _maxPitch = 65.0f;

        [Header("Ground & Wall Collision Safety")]
        [Tooltip("Minimum height above terrain kept by the third-person camera so it never clips underground.")]
        [SerializeField] private float _minGroundClearance = 0.42f;
        [SerializeField] private float _wallCollisionRadius = 0.26f;
        [SerializeField] private float _wallCollisionPadding = 0.18f;
        [SerializeField] private float _minWallPullDistance = 0.42f;

        private readonly RaycastHit[] _camHitBuffer = new RaycastHit[24];

        [Header("Invert Options")]
        [SerializeField] private bool _invertY = false;

        [Header("First-Person Settings")]
        [Tooltip("Eye-level height offset from player pivot in First-Person mode.")]
        [SerializeField] private float _firstPersonEyeHeight = 1.62f;

        [SerializeField] private float _fpMinPitch = -65.0f;
        [SerializeField] private float _fpMaxPitch = 75.0f;

        private float _yaw;
        private float _pitch = 15.0f; // Default pleasant downward viewing angle
        private float _sensitivityMultiplier = 1.0f;
        private Transform _targetToFollow;
        private bool _isFirstPerson;

        private CinemachineCamera _vcam;
        private CinemachineThirdPersonFollow _tpFollow;
        private CinemachineDeoccluder _deoccluder;
        private CinemachineGroundClampExtension _groundClamp;
        private float _savedTpDistance = 4.5f;
        private float _savedTpArmLength = 0.2f;
        private Vector3 _savedTpDamping = new Vector3(0.1f, 0.1f, 0.1f);
        private bool _savedDeoccluderEnabled = true;
        private float _currentDynamicTpDistance = 4.5f;
        private Renderer[] _characterRenderers;
        private Transform _ignoredVehicleRoot;
        private float _vehicleCameraDistanceOverride;

        public bool IsFirstPerson => _isFirstPerson;

        public void SetVehicleCameraMode(Transform vehicleRoot, float distance = 6.2f)
        {
            _ignoredVehicleRoot = vehicleRoot;
            _vehicleCameraDistanceOverride = vehicleRoot != null ? Mathf.Max(4.2f, distance) : 0f;
            if (vehicleRoot != null)
            {
                _yaw = vehicleRoot.eulerAngles.y;
                _pitch = Mathf.Clamp(16f, _minPitch, _maxPitch);
                UpdateRotation();
            }
        }

        public void ToggleFirstPerson()
        {
            SetFirstPerson(!_isFirstPerson);
        }

        public void SetFirstPerson(bool firstPerson)
        {
            _isFirstPerson = firstPerson;
            CacheCinemachineAndRenderers();

            if (_tpFollow != null)
            {
                if (firstPerson)
                {
                    _tpFollow.CameraDistance = 0f;
                    _tpFollow.VerticalArmLength = 0f;
                    _tpFollow.Damping = Vector3.zero;
                }
                else
                {
                    _currentDynamicTpDistance = _savedTpDistance;
                    _tpFollow.CameraDistance = _savedTpDistance;
                    _tpFollow.VerticalArmLength = _savedTpArmLength;
                    _tpFollow.Damping = _savedTpDamping;
                }
            }

            if (_deoccluder != null)
            {
                _deoccluder.enabled = firstPerson ? false : _savedDeoccluderEnabled;
            }

            if (_characterRenderers != null)
            {
                for (int i = 0; i < _characterRenderers.Length; i++)
                {
                    if (_characterRenderers[i] != null)
                    {
                        _characterRenderers[i].enabled = !firstPerson;
                    }
                }
            }

            float minP = firstPerson ? _fpMinPitch : _minPitch;
            float maxP = firstPerson ? _fpMaxPitch : _maxPitch;
            _pitch = Mathf.Clamp(_pitch, minP, maxP);
            UpdateRotation();
        }

        private void CacheCinemachineAndRenderers()
        {
            if (_vcam == null)
            {
                _vcam = FindAnyObjectByType<CinemachineCamera>();
            }
            if (_vcam != null && _tpFollow == null)
            {
                _tpFollow = _vcam.GetComponent<CinemachineThirdPersonFollow>();
                if (_tpFollow != null)
                {
                    _savedTpDistance = _tpFollow.CameraDistance > 0.1f ? _tpFollow.CameraDistance : 4.5f;
                    _currentDynamicTpDistance = _savedTpDistance;
                    _savedTpArmLength = _tpFollow.VerticalArmLength;
                    _savedTpDamping = _tpFollow.Damping;
                }
                _deoccluder = _vcam.GetComponent<CinemachineDeoccluder>();
                if (_deoccluder != null)
                {
                    _savedDeoccluderEnabled = _deoccluder.enabled;
                }
                _groundClamp = _vcam.GetComponent<CinemachineGroundClampExtension>();
                if (_groundClamp == null)
                {
                    _groundClamp = _vcam.gameObject.AddComponent<CinemachineGroundClampExtension>();
                }
                _groundClamp.MinGroundClearance = _minGroundClearance;
                _groundClamp.WallProbeRadius = _wallCollisionRadius;
                _groundClamp.WallPadding = _wallCollisionPadding;
                _groundClamp.PlayerRoot = _targetToFollow;
            }

            if (_characterRenderers == null && _targetToFollow != null)
            {
                _characterRenderers = _targetToFollow.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            }
        }

        public void SetSensitivityMultiplier(float multiplier)
        {
            _sensitivityMultiplier = Mathf.Clamp(multiplier, 0.1f, 3.0f);
        }

        public void SetTarget(Transform target)
        {
            _targetToFollow = target;
        }

        private void Awake()
        {
            // Initialize yaw with current target rotation
            _yaw = transform.eulerAngles.y;
            _pitch = 15.0f;

            if (transform.parent != null)
            {
                _targetToFollow = transform.parent;
                // Detach from parent so the character's body rotation never twists the camera target!
                transform.SetParent(null);
            }
            else if (_targetToFollow == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    _targetToFollow = player.transform;
                }
            }

            UpdateRotation();
        }

        private void Start()
        {
            // Ensure Cinemachine is tracking THIS target and NOT the rotating character mesh/root
            CacheCinemachineAndRenderers();
            if (_vcam != null)
            {
                if (_vcam.Target.TrackingTarget == null || (_targetToFollow != null && _vcam.Target.TrackingTarget == _targetToFollow))
                {
                    _vcam.Target.TrackingTarget = transform;
                    _vcam.Target.LookAtTarget = null;
                    _vcam.Target.CustomLookAtTarget = false;
                    Debug.Log("[PlayerCameraTarget] Automatically connected Cinemachine TrackingTarget to CameraTarget.");
                }
            }
        }

        private void LateUpdate()
        {
            if (_targetToFollow == null)
            {
                GameObject player = GameObject.FindWithTag("Player");
                if (player != null)
                {
                    _targetToFollow = player.transform;
                }
                else
                {
                    return; // Wait safely without destroying self
                }
            }

            // Maintain stable height & wall-safe over-the-shoulder right offset in 3rd-person (centered on truck when driving in 3rd-person)
            bool inVehicle = _ignoredVehicleRoot != null;
            Vector3 chestCenter;
            if (inVehicle && !_isFirstPerson)
            {
                chestCenter = _ignoredVehicleRoot.position + Vector3.up * 1.55f;
            }
            else if (inVehicle && _isFirstPerson)
            {
                // Account for seated driver's 0.68x cab scale so FP camera sits right behind the windshield, not inside the roof
                float scaledEye = Mathf.Clamp(_firstPersonEyeHeight * Mathf.Abs(_targetToFollow.lossyScale.y) * 0.88f, 0.85f, 1.25f);
                chestCenter = _targetToFollow.position + Vector3.up * scaledEye;
            }
            else
            {
                float height = _isFirstPerson ? _firstPersonEyeHeight : _targetHeight;
                chestCenter = _targetToFollow.position + Vector3.up * height;
            }
            Vector3 desiredShoulder = (_isFirstPerson || inVehicle)
                ? Vector3.zero
                : (Quaternion.Euler(0f, _yaw, 0f) * Vector3.right * _thirdPersonShoulderOffsetX);

            if (!_isFirstPerson && desiredShoulder.sqrMagnitude > 0.0001f)
            {
                float shoulderDist = desiredShoulder.magnitude;
                Vector3 shoulderDir = desiredShoulder / shoulderDist;
                if (TryFindClosestSolidObstacle(chestCenter, shoulderDir, shoulderDist + 0.12f, 0.20f, out float hitDist))
                {
                    float safeShoulder = Mathf.Max(0f, hitDist - 0.16f);
                    desiredShoulder = shoulderDir * safeShoulder;
                }
            }

            transform.position = chestCenter + desiredShoulder;

            if (_groundClamp != null)
            {
                _groundClamp.PlayerRoot = _targetToFollow;
                _groundClamp.IgnoredVehicleRoot = _ignoredVehicleRoot;
                _groundClamp.TargetChestWorldPos = chestCenter;
                _groundClamp.IsFirstPerson = _isFirstPerson;
            }

            // Always enforce world rotation every frame so character body rotation never drags camera
            UpdateRotation();

            // Pull third-person camera closer when obstacles (walls/barns/trees) or terrain block the arm!
            UpdateGroundSafeCameraDistance(chestCenter);
        }

        private bool TryFindClosestSolidObstacle(Vector3 origin, Vector3 dir, float maxDistance, float radius, out float closestDist)
        {
            closestDist = maxDistance;
            if (maxDistance <= 0.01f) return false;

            int count = Physics.SphereCastNonAlloc(
                origin,
                radius,
                dir,
                _camHitBuffer,
                maxDistance,
                Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);

            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = _camHitBuffer[i];
                Collider col = h.collider;
                if (col == null || col.isTrigger) continue;
                if (_targetToFollow != null && (col.transform == _targetToFollow || col.transform.IsChildOf(_targetToFollow))) continue;
                if (_ignoredVehicleRoot != null && (col.transform == _ignoredVehicleRoot || col.transform.IsChildOf(_ignoredVehicleRoot))) continue;
                if (col is CharacterController) continue;

                // If SphereCast starts intersecting an adjacent wall, h.distance is 0 — still treat as immediate wall block
                float d = h.distance;
                if (d < closestDist)
                {
                    closestDist = d;
                    found = true;
                }
            }

            return found;
        }

        private void UpdateGroundSafeCameraDistance(Vector3 chestCenter)
        {
            if (_isFirstPerson) return;
            if (_tpFollow == null) CacheCinemachineAndRenderers();
            if (_tpFollow == null) return;

            Vector3 pivotPos = transform.position + Vector3.up * _savedTpArmLength;
            Vector3 backDir = -(transform.rotation * Vector3.forward);
            float baseMaxDist = _vehicleCameraDistanceOverride > 0.1f ? _vehicleCameraDistanceOverride : _savedTpDistance;
            float desiredDist = baseMaxDist;

            // 1. Solid building / wall / fence / tree collision check from BOTH chest center & shoulder pivot
            if (TryFindClosestSolidObstacle(pivotPos, backDir, baseMaxDist, _wallCollisionRadius, out float wallDist))
            {
                float safeWallDist = Mathf.Clamp(wallDist - _wallCollisionPadding, _minWallPullDistance, baseMaxDist);
                desiredDist = Mathf.Min(desiredDist, safeWallDist);
            }

            Vector3 desiredCamPos = pivotPos + backDir * desiredDist;
            Vector3 fromChest = desiredCamPos - chestCenter;
            float chestDist = fromChest.magnitude;
            if (chestDist > 0.1f &&
                TryFindClosestSolidObstacle(chestCenter, fromChest / chestDist, chestDist, _wallCollisionRadius * 0.9f, out float chestWallDist))
            {
                float safeChestDist = Mathf.Clamp(chestWallDist - _wallCollisionPadding, _minWallPullDistance, desiredDist);
                desiredDist = Mathf.Min(desiredDist, safeChestDist);
            }

            // 2. Check ground height at desired camera point & midpoint so slopes or low pitches never push camera underground
            Vector3 farCamPos = pivotPos + backDir * desiredDist;
            Vector3 midCamPos = pivotPos + backDir * (desiredDist * 0.5f);
            float groundY = Mathf.Max(
                CinemachineGroundClampExtension.SampleTerrainHeight(farCamPos),
                CinemachineGroundClampExtension.SampleTerrainHeight(midCamPos));
            float minCamY = groundY + _minGroundClearance;

            if (farCamPos.y < minCamY && backDir.y < -0.005f)
            {
                float safeDist = (minCamY - pivotPos.y) / backDir.y;
                desiredDist = Mathf.Min(desiredDist, Mathf.Clamp(safeDist, 0.85f, _savedTpDistance));
            }

            // Pull in immediately to avoid even a single frame inside a wall or underground; ease back smoothly once clear
            if (desiredDist < _currentDynamicTpDistance)
            {
                _currentDynamicTpDistance = desiredDist;
            }
            else
            {
                _currentDynamicTpDistance = Mathf.MoveTowards(_currentDynamicTpDistance, desiredDist, Time.deltaTime * 10.0f);
            }

            _tpFollow.CameraDistance = _currentDynamicTpDistance;
        }

        /// <summary>
        /// Feeds look input vector into target rotation angles.
        /// </summary>
        /// <param name="lookInput">Delta look input (X: horizontal, Y: vertical).</param>
        /// <param name="isGamepad">Whether input is from an analog stick requiring delta time scaling.</param>
        public void ProcessLookInput(Vector2 lookInput, bool isGamepad = false)
        {
            if (lookInput.sqrMagnitude < 0.0001f)
            {
                return;
            }

            float multiplier = (isGamepad ? (_gamepadMultiplier * Time.deltaTime) : 1.0f) * _sensitivityMultiplier;
            float inputX = lookInput.x * _mouseSensitivityX * multiplier;
            float inputY = lookInput.y * _mouseSensitivityY * multiplier;

            if (_invertY)
            {
                inputY = -inputY;
            }

            _yaw += inputX;
            _pitch -= inputY;

            // Clamp vertical orbit angle so camera never goes beneath ground or flips upside down
            float minP = _isFirstPerson ? _fpMinPitch : _minPitch;
            float maxP = _isFirstPerson ? _fpMaxPitch : _maxPitch;
            _pitch = Mathf.Clamp(_pitch, minP, maxP);

            // Wrap yaw angle to maintain clean float precision
            if (_yaw < 0f) _yaw += 360f;
            if (_yaw >= 360f) _yaw -= 360f;

            UpdateRotation();
        }

        private void UpdateRotation()
        {
            transform.rotation = Quaternion.Euler(_pitch, _yaw, 0.0f);
        }

        /// <summary>
        /// Exposes current yaw rotation angle for orientation alignment.
        /// </summary>
        public float Yaw => _yaw;

        /// <summary>
        /// Exposes current pitch angle for debugging or vertical offset logic.
        /// </summary>
        public float Pitch => _pitch;
    }

    /// <summary>
    /// Final-stage Cinemachine extension that guarantees the rendered camera position
    /// NEVER clips inside building walls or drops beneath the terrain surface
    /// (even during damping, rapid yaw/pitch flicks, or standing against barns/fences).
    /// </summary>
    [DisallowMultipleComponent]
    public class CinemachineGroundClampExtension : CinemachineExtension
    {
        public float MinGroundClearance = 0.42f;
        public float WallProbeRadius = 0.24f;
        public float WallPadding = 0.16f;
        public Transform PlayerRoot;
        public Transform IgnoredVehicleRoot;
        public Vector3 TargetChestWorldPos;
        public bool IsFirstPerson;

        private readonly RaycastHit[] _hitBuffer = new RaycastHit[24];

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam,
            CinemachineCore.Stage stage,
            ref CameraState state,
            float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Finalize) return;

            Vector3 camPos = state.GetCorrectedPosition();

            // 1. Final wall anti-clip guard from player chest to final rendered camera position
            if (!IsFirstPerson && PlayerRoot != null)
            {
                Vector3 origin = TargetChestWorldPos.sqrMagnitude > 0.001f
                    ? TargetChestWorldPos
                    : (PlayerRoot.position + Vector3.up * 1.4f);
                Vector3 toCam = camPos - origin;
                float dist = toCam.magnitude;

                if (dist > 0.25f)
                {
                    Vector3 dir = toCam / dist;
                    int count = Physics.SphereCastNonAlloc(
                        origin,
                        WallProbeRadius,
                        dir,
                        _hitBuffer,
                        dist,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore);

                    float closest = dist;
                    bool blocked = false;
                    for (int i = 0; i < count; i++)
                    {
                        Collider col = _hitBuffer[i].collider;
                        if (col == null || col.isTrigger) continue;
                        if (col.transform == PlayerRoot || col.transform.IsChildOf(PlayerRoot)) continue;
                        if (IgnoredVehicleRoot != null && (col.transform == IgnoredVehicleRoot || col.transform.IsChildOf(IgnoredVehicleRoot))) continue;
                        if (col is CharacterController) continue;

                        if (_hitBuffer[i].distance < closest)
                        {
                            closest = _hitBuffer[i].distance;
                            blocked = true;
                        }
                    }

                    if (blocked)
                    {
                        float safeDist = Mathf.Max(0.35f, closest - WallPadding);
                        Vector3 clampedCamPos = origin + dir * safeDist;
                        state.PositionCorrection += (clampedCamPos - camPos);
                        camPos = clampedCamPos;
                    }
                }
            }

            // 2. Final terrain ground clearance guard
            float groundY = SampleTerrainHeight(camPos);
            float minY = groundY + MinGroundClearance;

            if (camPos.y < minY)
            {
                Vector3 corr = state.PositionCorrection;
                corr.y += (minY - camPos.y);
                state.PositionCorrection = corr;
            }
        }

        public static float SampleTerrainHeight(Vector3 worldPos)
        {
            Terrain terrain = Terrain.activeTerrain;
            if (terrain == null)
            {
                Terrain[] terrains = Terrain.activeTerrains;
                if (terrains != null && terrains.Length > 0)
                {
                    terrain = terrains[0];
                }
            }

            if (terrain != null)
            {
                return terrain.SampleHeight(worldPos) + terrain.transform.position.y;
            }

            // Fallback raycast from above if scene uses a mesh ground instead of Unity Terrain
            if (Physics.Raycast(new Vector3(worldPos.x, worldPos.y + 40f, worldPos.z), Vector3.down, out RaycastHit hit, 100f))
            {
                return hit.point.y;
            }

            return 0f;
        }
    }
}
