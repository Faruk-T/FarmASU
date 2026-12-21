using FarmASU.Core;
using FarmASU.Farming;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmASU.Player
{
    /// <summary>
    /// Core third-person player controller.
    /// Handles camera-relative physical locomotion, smooth rotation, acceleration, and grounding.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement Tuning")]
        [Tooltip("Standard walking speed in meters per second.")]
        [SerializeField] private float _walkSpeed = 2.2f;

        [Tooltip("Running / sprinting speed in meters per second.")]
        [SerializeField] private float _runSpeed = 4.5f;

        [Tooltip("Acceleration rate towards maximum speed.")]
        [SerializeField] private float _acceleration = 8.0f;

        [Tooltip("Deceleration rate when stopping.")]
        [SerializeField] private float _deceleration = 8.0f;

        [Tooltip("Rotation speed in degrees per second.")]
        [SerializeField] private float _rotationSpeed = 720.0f;

        [Header("Grounding & Gravity")]
        [Tooltip("Gravity acceleration applied when falling.")]
        [SerializeField] private float _gravity = -18.0f;

        [Tooltip("Constant downward force applied while grounded to stick to uneven terrain.")]
        [SerializeField] private float _groundedStickForce = -2.5f;

        [Header("Jump Tuning")]
        [Tooltip("Initial jump height in meters.")]
        [SerializeField] private float _jumpHeight = 0.1f;

        [Header("Component References")]
        [Tooltip("Reference to the camera follow target script.")]
        [SerializeField] private PlayerCameraTarget _cameraTarget;

        [Tooltip("Main camera transform used for directional reference. Defaults to Camera.main.")]
        [SerializeField] private Transform _cameraTransform;

        [Tooltip("Animator component controlling character locomotion.")]
        [SerializeField] private Animator _animator;

        [Header("Pick-Up Animation Tuning")]
        [Tooltip("Duration in seconds of the pick-up bending animation.")]
        [SerializeField] private float _pickUpDuration = 0.5f;

        [Tooltip("Forward spine bend angle in degrees during ground pickup.")]
        [SerializeField] private float _pickUpSpineAngle = 35.0f;

        // Internal State
        private CharacterController _characterController;
        private FarmASUInputActions _inputActions;
        private float _currentSpeed;
        private float _verticalVelocity;
        private Vector2 _moveInput;
        private Vector2 _lookInput;
        private float _pickUpTimer;
        private Transform _spineBone;
        private Transform _rightUpperArmBone;
        private Transform _leftUpperArmBone;
        private Transform _rightLowerArmBone;
        private Transform _leftLowerArmBone;
        private Transform _leftHandBone;
        private Transform _rightHandBone;
        private Transform _leftUpperLegBone;
        private Transform _rightUpperLegBone;
        private Transform _leftLowerLegBone;
        private Transform _rightLowerLegBone;
        private Transform _leftFootBone;
        private Transform _rightFootBone;
        private Transform _headBone;
        private bool _isInputLocked;
        private bool _isInVehicle;
        private float _vehicleSteerNormalized;
        private float _vehicleSpeedNormalized;
        private float _vehiclePoseBlend;
        private Transform _vehicleSteeringWheelAnchor;
        private float _vehicleSteeringWheelRadius = 0.185f;
        private Transform[] _gripFingerBones;

        public bool IsPickingUp => _pickUpTimer > 0.0f;
        public bool IsInputLocked => _isInputLocked;
        public bool IsInVehicle => _isInVehicle;

        public void SetVehicleSteeringWheelTarget(Transform wheelAnchor, float wheelRadius)
        {
            _vehicleSteeringWheelAnchor = wheelAnchor;
            _vehicleSteeringWheelRadius = wheelRadius > 0.05f ? wheelRadius : 0.185f;
        }

        public void SetVehicleDrivingState(bool inVehicle, float steerNormalized = 0f)
        {
            _isInVehicle = inVehicle;
            _vehicleSteerNormalized = Mathf.Clamp(steerNormalized, -1f, 1f);
            if (inVehicle)
            {
                _moveInput = Vector2.zero;
                _currentSpeed = 0f;
                _verticalVelocity = 0f;
            }
            else
            {
                _vehicleSteerNormalized = 0f;
                _vehicleSpeedNormalized = 0f;
                _vehiclePoseBlend = 0f;
            }
        }

        public void UpdateVehicleDrivingPose(float steerNormalized, float speedNormalized)
        {
            _vehicleSteerNormalized = Mathf.Clamp(steerNormalized, -1f, 1f);
            _vehicleSpeedNormalized = Mathf.Clamp(speedNormalized, -1f, 1f);
        }

        /// <summary>
        /// Locks or unlocks player movement and camera look input (used by UIManager when modal windows open).
        /// </summary>
        public void SetInputLocked(bool locked)
        {
            _isInputLocked = locked;
            if (locked)
            {
                _moveInput = Vector2.zero;
                _lookInput = Vector2.zero;
                _currentSpeed = 0.0f;
            }
        }

        public void PlayPickUpAnimation()
        {
            _pickUpTimer = _pickUpDuration;

            if (_animator != null && AnimatorHasParameter(_animator, "PickUp", AnimatorControllerParameterType.Trigger))
            {
                _animator.SetTrigger("PickUp");
            }
        }

        public static bool AnimatorHasParameter(Animator animator, string parameterName, AnimatorControllerParameterType type)
        {
            if (animator == null || !animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                return false;
            }

            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].type == type && parameters[i].name == parameterName)
                {
                    return true;
                }
            }

            return false;
        }

        private void Awake()
        {
            _characterController = GetComponent<CharacterController>();

            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (_cameraTarget == null)
            {
                _cameraTarget = GetComponentInChildren<PlayerCameraTarget>();
                if (_cameraTarget == null)
                {
                    _cameraTarget = FindAnyObjectByType<PlayerCameraTarget>();
                }
            }

            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
            }
            if (_animator != null)
            {
                _animator.applyRootMotion = false;
            }

            if (_groundedStickForce > -5.5f)
            {
                _groundedStickForce = -6.0f;
            }

            _inputActions = new FarmASUInputActions();
        }

        private void Start()
        {
            // Legacy scenes kept Y from old hills after terrain flatten (hayday flat-world merge).
            Vector3 ground = SoilPlotPlacer.SampleGroundHeight(transform.position);
            float lift = transform.position.y - ground.y;
            if (lift > 0.2f)
            {
                bool ccWasEnabled = _characterController.enabled;
                _characterController.enabled = false;
                transform.position = new Vector3(transform.position.x, ground.y + 0.02f, transform.position.z);
                _characterController.enabled = ccWasEnabled;
            }

            StartCoroutine(AlignVisualFeetOnce());
        }

        private System.Collections.IEnumerator AlignVisualFeetOnce()
        {
            // Wait a few frames so Animator & Mixamo Humanoid pose finish initial evaluation
            yield return null;
            yield return null;
            yield return null;
            AlignVisualFeetNow();
            // Re-check once after initial idle blend settles
            yield return new WaitForSeconds(0.65f);
            if (!_isInVehicle && _characterController != null && _characterController.isGrounded && _currentSpeed < 0.05f)
            {
                AlignVisualFeetNow();
            }
        }

        private void AlignVisualFeetNow()
        {
            if (_characterController == null) return;

            Transform visual = _animator != null ? _animator.transform : null;
            if (visual == null)
            {
                SkinnedMeshRenderer firstSkin = GetComponentInChildren<SkinnedMeshRenderer>(false);
                if (firstSkin != null) visual = firstSkin.transform;
            }
            if (visual == null) return;

            while (visual.parent != null && visual.parent != transform)
            {
                visual = visual.parent;
            }

            // Compute exact physical bottom of the CharacterController (including skinWidth = 0.08m!)
            // so the character's boots rest firmly on grass/soil with zero floating gap.
            float controllerBottomY = transform.position.y
                + _characterController.center.y
                - (_characterController.height * 0.5f)
                - _characterController.skinWidth;

            float minY = float.PositiveInfinity;
            float scaleY = Mathf.Max(0.25f, transform.lossyScale.y);

            // 1. Prefer live Humanoid toe/foot bone positions (always works even when FBX isReadable == 0
            //    and never gets fooled by Blender/Mixamo cached SkinnedMeshRenderer AABB overshoot!).
            if (_animator != null && _animator.isHuman)
            {
                Transform lToe = _animator.GetBoneTransform(HumanBodyBones.LeftToes);
                Transform rToe = _animator.GetBoneTransform(HumanBodyBones.RightToes);
                if (lToe != null) minY = Mathf.Min(minY, lToe.position.y - 0.028f * scaleY);
                if (rToe != null) minY = Mathf.Min(minY, rToe.position.y - 0.028f * scaleY);

                if (float.IsPositiveInfinity(minY))
                {
                    Transform lFoot = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Transform rFoot = _animator.GetBoneTransform(HumanBodyBones.RightFoot);
                    if (lFoot != null) minY = Mathf.Min(minY, lFoot.position.y - 0.095f * scaleY);
                    if (rFoot != null) minY = Mathf.Min(minY, rFoot.position.y - 0.095f * scaleY);
                }
            }

            // 2. Fallback to baked vertices only when mesh is readable
            if (float.IsPositiveInfinity(minY))
            {
                SkinnedMeshRenderer[] skins = GetComponentsInChildren<SkinnedMeshRenderer>(false);
                Mesh baked = null;
                for (int i = 0; i < skins.Length; i++)
                {
                    SkinnedMeshRenderer smr = skins[i];
                    if (smr == null || smr.sharedMesh == null || !smr.sharedMesh.isReadable) continue;
                    string n = smr.name;
                    if (n.IndexOf("FP_", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                        n.IndexOf("Tool", System.StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        continue;
                    }
                    if (baked == null) baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    Vector3[] verts = baked.vertices;
                    for (int v = 0; v < verts.Length; v++)
                    {
                        Vector3 wp = smr.transform.position + (smr.transform.rotation * verts[v]);
                        if (wp.y < minY) minY = wp.y;
                    }
                }
                if (baked != null) Destroy(baked);
            }

            if (float.IsPositiveInfinity(minY)) return;

            // Seat boots 2cm into soft ground/grass so feet always look firmly planted
            float desiredBottomY = controllerBottomY - 0.02f * scaleY;
            float gap = Mathf.Clamp(minY - desiredBottomY, -0.35f, 1.10f);
            if (Mathf.Abs(gap) < 0.005f) return;

            visual.position -= new Vector3(0f, gap, 0f);
        }

        private void OnEnable()
        {
            _inputActions.Enable();
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnDisable()
        {
            _inputActions.Disable();
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void Update()
        {
            if (!_isInputLocked)
            {
                if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame && _cameraTarget != null)
                {
                    _cameraTarget.ToggleFirstPerson();
                    FarmASU.UI.ToastNotificationUI.Show(
                        _cameraTarget.IsFirstPerson ? "Birinci Şahıs Görüşü (FP) [V]" : "Üçüncü Şahıs Görüşü (TP) [V]",
                        FarmASU.UI.ToastType.Info);
                }

                ReadInput();
                HandleLook();
                if (!_isInVehicle)
                {
                    HandleMovement();
                }
            }
            else if (!_isInVehicle)
            {
                HandleMovement();
            }

            UpdateAnimation();
        }

        private void LateUpdate()
        {
            if (_isInVehicle)
            {
                _vehiclePoseBlend = Mathf.MoveTowards(_vehiclePoseBlend, 1f, Time.deltaTime * 4.5f);
                ApplySeatedDrivingBonePose(_vehiclePoseBlend);
                return;
            }

            if (_pickUpTimer > 0.0f)
            {
                _pickUpTimer -= Time.deltaTime;
                float progress = 1.0f - Mathf.Clamp01(_pickUpTimer / _pickUpDuration);
                float bendWeight = Mathf.Sin(progress * Mathf.PI);

                if (_spineBone == null && _animator != null)
                {
                    _spineBone = _animator.GetBoneTransform(HumanBodyBones.Spine);
                    _rightUpperArmBone = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                }

                if (_spineBone != null)
                {
                    _spineBone.localRotation *= Quaternion.Euler(_pickUpSpineAngle * bendWeight, 0f, 0f);
                }

                if (_rightUpperArmBone != null)
                {
                    _rightUpperArmBone.localRotation *= Quaternion.Euler(25f * bendWeight, 0f, -20f * bendWeight);
                }
            }
        }

        private void UpdateAnimation()
        {
            if (_animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
                if (_animator == null)
                {
                    return;
                }
            }

            // Map physical movement speed to Blend Tree thresholds:
            // 0.0 = Happy Idle, 0.5 = Dwarf Walk, 1.0 = Fast Run
            float targetBlendSpeed = 0.0f;
            if (_currentSpeed > 0.05f)
            {
                if (_currentSpeed <= _walkSpeed)
                {
                    // Map [0, _walkSpeed] to [0.0, 0.5]
                    targetBlendSpeed = Mathf.Lerp(0.0f, 0.5f, _currentSpeed / _walkSpeed);
                }
                else
                {
                    // Map (_walkSpeed, _runSpeed] to [0.5, 1.0]
                    float sprintRatio = (_currentSpeed - _walkSpeed) / Mathf.Max(0.01f, _runSpeed - _walkSpeed);
                    targetBlendSpeed = Mathf.Lerp(0.5f, 1.0f, Mathf.Clamp01(sprintRatio));
                }
            }

            // Apply dampening for smooth crossfades (prevents abrupt stopping or instant snapping)
            if (_isInVehicle)
            {
                _animator.SetFloat("Speed", 0f, 0.08f, Time.deltaTime);
                _animator.SetBool("IsGrounded", true);
                return;
            }

            _animator.SetFloat("Speed", targetBlendSpeed, 0.15f, Time.deltaTime);
            bool groundedForAnim = _characterController.isGrounded && _verticalVelocity <= 0.1f;
            _animator.SetBool("IsGrounded", groundedForAnim);
        }

        private void ApplySeatedDrivingBonePose(float w)
        {
            if (_animator == null || !_animator.isHuman || w <= 0.001f) return;

            if (_spineBone == null) _spineBone = _animator.GetBoneTransform(HumanBodyBones.Spine);
            if (_headBone == null) _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (_leftUpperArmBone == null) _leftUpperArmBone = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (_rightUpperArmBone == null) _rightUpperArmBone = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (_leftLowerArmBone == null) _leftLowerArmBone = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (_rightLowerArmBone == null) _rightLowerArmBone = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (_leftHandBone == null) _leftHandBone = _animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (_rightHandBone == null) _rightHandBone = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (_leftUpperLegBone == null) _leftUpperLegBone = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            if (_rightUpperLegBone == null) _rightUpperLegBone = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (_leftLowerLegBone == null) _leftLowerLegBone = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            if (_rightLowerLegBone == null) _rightLowerLegBone = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (_leftFootBone == null) _leftFootBone = _animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            if (_rightFootBone == null) _rightFootBone = _animator.GetBoneTransform(HumanBodyBones.RightFoot);

            Vector3 fwd = transform.forward;
            Vector3 up = transform.up;
            Vector3 right = transform.right;
            float steer = _vehicleSteerNormalized;

            // 1. World-space seated legs (rig-independent! thighs forward under dashboard, shins down to pedals)
            Vector3 desiredThighDir = (fwd * 0.94f - up * 0.24f).normalized;
            Vector3 desiredShinDir = (-up * 0.90f + fwd * 0.32f).normalized;
            AimBoneWorldDirection(_leftUpperLegBone, _leftLowerLegBone, desiredThighDir, w);
            AimBoneWorldDirection(_rightUpperLegBone, _rightLowerLegBone, desiredThighDir, w);
            AimBoneWorldDirection(_leftLowerLegBone, _leftFootBone, desiredShinDir, w);
            AimBoneWorldDirection(_rightLowerLegBone, _rightFootBone, desiredShinDir, w);

            // 2. Subtle natural upper-body & head turn toward steering direction (world-space axes!)
            if (_spineBone != null)
            {
                Quaternion lean = Quaternion.AngleAxis(steer * 5f * w, up) * Quaternion.AngleAxis(-steer * 4f * w, fwd);
                _spineBone.rotation = lean * _spineBone.rotation;
            }
            if (_headBone != null)
            {
                Quaternion headTurn = Quaternion.AngleAxis(steer * 18f * w, up);
                _headBone.rotation = headTurn * _headBone.rotation;
            }

            // 3. Rig-independent 2-Bone Analytic World-Space Arm IK directly onto the ACTUAL 3D steering wheel rim!
            // Both palms & curled fingers wrap tightly onto 9 o'clock & 3 o'clock of SteeringWheelAnchor and turn ±72 deg!
            if (_leftUpperArmBone != null && _rightUpperArmBone != null)
            {
                Vector3 wheelCenter;
                Vector3 wheelRight;
                Vector3 wheelUp;
                Vector3 wheelForward;
                float wheelRadius;

                if (_vehicleSteeringWheelAnchor != null)
                {
                    wheelCenter = _vehicleSteeringWheelAnchor.position;
                    wheelRight = _vehicleSteeringWheelAnchor.right;
                    wheelUp = _vehicleSteeringWheelAnchor.up;
                    wheelForward = _vehicleSteeringWheelAnchor.forward;
                    wheelRadius = _vehicleSteeringWheelRadius;
                }
                else
                {
                    Vector3 shoulderMid = 0.5f * (_leftUpperArmBone.position + _rightUpperArmBone.position);
                    wheelCenter = shoulderMid + fwd * 0.30f - up * 0.04f;
                    wheelForward = (fwd * 0.92f - up * 0.38f).normalized;
                    wheelRight = right;
                    wheelUp = Vector3.Cross(wheelForward, wheelRight).normalized;
                    wheelRadius = 0.185f;
                }

                // Clockwise rotation when steering right (steer > 0): left hand rises, right hand drops!
                float wheelAngleRad = -steer * 72f * Mathf.Deg2Rad;
                float c = Mathf.Cos(wheelAngleRad);
                float s = Mathf.Sin(wheelAngleRad);

                Vector3 rimDirRight = wheelRight * c + wheelUp * s;

                // Pull wrist target ~5.5cm back from the rim toward the driver so the PALM & FINGERS wrap right ON the rim
                // instead of poking past the steering wheel!
                float palmPullBack = 0.055f * Mathf.Max(0.55f, transform.lossyScale.y);
                Vector3 leftRimPoint = wheelCenter - rimDirRight * wheelRadius;
                Vector3 rightRimPoint = wheelCenter + rimDirRight * wheelRadius;
                Vector3 leftWristTarget = leftRimPoint - wheelForward * palmPullBack;
                Vector3 rightWristTarget = rightRimPoint - wheelForward * palmPullBack;

                // Keep elbows tucked naturally down & slightly inward INSIDE the cab doors
                Vector3 leftElbowHint = _leftUpperArmBone.position - up * 0.32f - fwd * 0.08f - right * 0.04f;
                Vector3 rightElbowHint = _rightUpperArmBone.position - up * 0.32f - fwd * 0.08f + right * 0.04f;

                SolveTwoBoneArmIK(_leftUpperArmBone, _leftLowerArmBone, _leftHandBone, leftWristTarget, leftElbowHint, w);
                SolveTwoBoneArmIK(_rightUpperArmBone, _rightLowerArmBone, _rightHandBone, rightWristTarget, rightElbowHint, w);

                // Curl fingers smoothly around the steering wheel rim for a realistic grip
                ApplySteeringFingerCurl(w);
            }
        }

        private void ApplySteeringFingerCurl(float w)
        {
            if (_animator == null || !_animator.isHuman || w <= 0.001f) return;

            if (_gripFingerBones == null)
            {
                HumanBodyBones[] fingerIds =
                {
                    HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate,
                    HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate,
                    HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate,
                    HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate,
                    HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate,
                    HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate,
                    HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate,
                    HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate
                };
                var list = new System.Collections.Generic.List<Transform>(fingerIds.Length);
                for (int i = 0; i < fingerIds.Length; i++)
                {
                    Transform b = _animator.GetBoneTransform(fingerIds[i]);
                    if (b != null) list.Add(b);
                }
                _gripFingerBones = list.ToArray();
            }

            Quaternion curl = Quaternion.Euler(0f, 0f, 48f * w);
            for (int i = 0; i < _gripFingerBones.Length; i++)
            {
                if (_gripFingerBones[i] != null)
                {
                    _gripFingerBones[i].localRotation *= curl;
                }
            }
        }

        private static void AimBoneWorldDirection(Transform bone, Transform childBone, Vector3 desiredWorldDir, float weight)
        {
            if (bone == null || childBone == null || weight <= 0.001f) return;
            Vector3 curDir = childBone.position - bone.position;
            if (curDir.sqrMagnitude < 1e-6f) return;
            Quaternion delta = Quaternion.FromToRotation(curDir.normalized, desiredWorldDir.normalized);
            bone.rotation = Quaternion.Slerp(bone.rotation, delta * bone.rotation, weight);
        }

        private static void SolveTwoBoneArmIK(
            Transform upper,
            Transform lower,
            Transform hand,
            Vector3 targetWorldPos,
            Vector3 elbowHintWorldPos,
            float weight)
        {
            if (upper == null || lower == null || hand == null || weight <= 0.001f) return;

            Vector3 shoulderPos = upper.position;
            float upperLen = Vector3.Distance(shoulderPos, lower.position);
            float lowerLen = Vector3.Distance(lower.position, hand.position);
            if (upperLen < 0.01f || lowerLen < 0.01f) return;

            Vector3 toTarget = targetWorldPos - shoulderPos;
            float rawDist = toTarget.magnitude;
            if (rawDist < 1e-4f) return;

            float minDist = Mathf.Abs(upperLen - lowerLen) + 0.015f;
            float maxDist = (upperLen + lowerLen) * 0.985f;
            float clampedDist = Mathf.Clamp(rawDist, minDist, maxDist);
            Vector3 dirToTarget = toTarget / rawDist;

            float cosAngle = Mathf.Clamp(
                (upperLen * upperLen + clampedDist * clampedDist - lowerLen * lowerLen) / (2f * upperLen * clampedDist),
                -1f, 1f);
            float sinAngle = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAngle * cosAngle));

            Vector3 toHint = elbowHintWorldPos - shoulderPos;
            Vector3 bendDir = toHint - dirToTarget * Vector3.Dot(toHint, dirToTarget);
            if (bendDir.sqrMagnitude < 1e-5f)
            {
                bendDir = -Vector3.up - dirToTarget * Vector3.Dot(-Vector3.up, dirToTarget);
            }
            bendDir.Normalize();

            Vector3 solvedElbowPos = shoulderPos + dirToTarget * (upperLen * cosAngle) + bendDir * (upperLen * sinAngle);

            // Aim upper arm from shoulder -> solved elbow
            Vector3 curUpperDir = (lower.position - shoulderPos).normalized;
            Vector3 desUpperDir = (solvedElbowPos - shoulderPos).normalized;
            upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(curUpperDir, desUpperDir) * upper.rotation, weight);

            // Re-read updated lower/hand world positions and aim forearm from elbow -> steering wheel grip
            Vector3 newElbowPos = lower.position;
            Vector3 curLowerDir = (hand.position - newElbowPos).normalized;
            Vector3 desLowerDir = (targetWorldPos - newElbowPos).normalized;
            lower.rotation = Quaternion.Slerp(lower.rotation, Quaternion.FromToRotation(curLowerDir, desLowerDir) * lower.rotation, weight);
        }

        private void ReadInput()
        {
            _moveInput = _inputActions.Player.Move.ReadValue<Vector2>();
            _lookInput = _inputActions.Player.Look.ReadValue<Vector2>();

            // Normalize diagonal movement vector to prevent faster movement on diagonals
            if (_moveInput.sqrMagnitude > 1.0f)
            {
                _moveInput.Normalize();
            }
        }

        private void HandleLook()
        {
            if (_cameraTarget == null)
            {
                _cameraTarget = FindAnyObjectByType<PlayerCameraTarget>();
                if (_cameraTarget == null)
                {
                    return;
                }
            }

            bool isGamepad = Gamepad.current != null &&
                             Gamepad.current.rightStick.ReadValue().sqrMagnitude > 0.001f;

            _cameraTarget.ProcessLookInput(_lookInput, isGamepad);
        }

        private void HandleMovement()
        {
            // 1. Resolve camera-relative horizontal movement direction
            Vector3 camForward = Vector3.forward;
            Vector3 camRight = Vector3.right;

            if (_cameraTransform == null && Camera.main != null)
            {
                _cameraTransform = Camera.main.transform;
            }

            if (_cameraTransform != null)
            {
                camForward = _cameraTransform.forward;
                camForward.y = 0.0f;
                camForward.Normalize();

                camRight = _cameraTransform.right;
                camRight.y = 0.0f;
                camRight.Normalize();
            }

            Vector3 targetDirection = (camForward * _moveInput.y + camRight * _moveInput.x);
            bool hasMovementInput = _moveInput.sqrMagnitude > 0.01f;

            // 2. Smoothly accelerate / decelerate speed (supports walking and Left/Right Shift sprint with energy drain)
            bool wantsSprint = Keyboard.current != null && (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
            bool isSprinting = false;
            if (wantsSprint && hasMovementInput)
            {
                PlayerEnergyManager energyMgr = PlayerEnergyManager.Instance;
                isSprinting = energyMgr == null || energyMgr.TryDrainSprintEnergy(Time.deltaTime);
            }
            float maxMoveSpeed = isSprinting ? _runSpeed : _walkSpeed;
            float targetSpeed = hasMovementInput ? maxMoveSpeed : 0.0f;
            if (_pickUpTimer > 0.0f) targetSpeed *= 0.15f;
            float accelRate = targetSpeed > _currentSpeed ? _acceleration : _deceleration;
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, accelRate * Time.deltaTime);

            bool isFirstPerson = _cameraTarget != null && _cameraTarget.IsFirstPerson;

            // 3. Rotate character towards look yaw (First-Person) or movement direction (Third-Person)
            if (isFirstPerson)
            {
                transform.rotation = Quaternion.Euler(0f, _cameraTarget.Yaw, 0f);
            }
            else if (hasMovementInput && targetDirection.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation = Quaternion.LookRotation(targetDirection.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    _rotationSpeed * Time.deltaTime
                );
            }

            // 4. Grounding, Jumping and Gravity calculation
            bool isGrounded = _characterController.isGrounded;
            bool jumpRequested = !_isInputLocked &&
                ((Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame)
                || (_inputActions != null && _inputActions.Player.Dodge.WasPressedThisFrame()));

            if (isGrounded)
            {
                if (jumpRequested)
                {
                    _verticalVelocity = Mathf.Sqrt(2.0f * Mathf.Abs(_gravity) * _jumpHeight);
                    if (_animator != null && AnimatorHasParameter(_animator, "Jump", AnimatorControllerParameterType.Trigger))
                    {
                        _animator.SetTrigger("Jump");
                    }
                }
                else
                {
                    _verticalVelocity = _groundedStickForce;
                }
            }
            else
            {
                _verticalVelocity += _gravity * Time.deltaTime;
            }

            // 5. Construct final physical motion (preserve last move dir during FP deceleration so releasing S/A/D doesn't lunge forward!)
            if (targetDirection.sqrMagnitude > 0.001f)
            {
                _lastMoveDir = targetDirection.normalized;
            }
            Vector3 moveDir = isFirstPerson
                ? (_lastMoveDir.sqrMagnitude > 0.001f ? _lastMoveDir : transform.forward)
                : transform.forward;
            Vector3 horizontalVelocity = moveDir * _currentSpeed;
            Vector3 motion = (horizontalVelocity * Time.deltaTime) + (Vector3.up * (_verticalVelocity * Time.deltaTime));

            _characterController.Move(motion);
        }

        private Vector3 _lastMoveDir = Vector3.forward;

        /// <summary>
        /// Exposes current horizontal movement speed for animation or debugging.
        /// </summary>
        public float CurrentSpeed => _currentSpeed;

        /// <summary>
        /// Exposes grounded status directly from the CharacterController.
        /// </summary>
        public bool IsGrounded => _characterController.isGrounded;
    }
}
