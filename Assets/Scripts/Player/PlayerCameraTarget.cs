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
        [SerializeField] private float _minPitch = -25.0f;

        [Tooltip("Maximum vertical angle (looking down from above).")]
        [SerializeField] private float _maxPitch = 60.0f;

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
        private float _savedTpDistance = 4.5f;
        private float _savedTpArmLength = 0.2f;
        private Vector3 _savedTpDamping = new Vector3(0.1f, 0.1f, 0.1f);
        private bool _savedDeoccluderEnabled = true;
        private Renderer[] _characterRenderers;

        public bool IsFirstPerson => _isFirstPerson;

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
                    _savedTpArmLength = _tpFollow.VerticalArmLength;
                    _savedTpDamping = _tpFollow.Damping;
                }
                _deoccluder = _vcam.GetComponent<CinemachineDeoccluder>();
                if (_deoccluder != null)
                {
                    _savedDeoccluderEnabled = _deoccluder.enabled;
                }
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

            // Maintain stable height & over-the-shoulder right offset in 3rd-person so character stays slightly left of center dot
            float height = _isFirstPerson ? _firstPersonEyeHeight : _targetHeight;
            Vector3 shoulderRight = _isFirstPerson
                ? Vector3.zero
                : (Quaternion.Euler(0f, _yaw, 0f) * Vector3.right * _thirdPersonShoulderOffsetX);
            transform.position = _targetToFollow.position + Vector3.up * height + shoulderRight;

            // Always enforce world rotation every frame so character body rotation never drags camera
            UpdateRotation();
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
}
