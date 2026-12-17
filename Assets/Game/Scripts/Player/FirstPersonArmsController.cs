using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Dedicated First-Person Five-Finger Arms & Tool Presentation Controller.
    /// Instantiates the 35-bone FP_FarmerArms viewmodel (matching Peasant Man's sleeves & skin),
    /// renders ONLY during First-Person camera mode, drives all 5 fingers independently via HandPoseController,
    /// aligns each tool's physical handle to the right palm pocket, and applies subtle locomotion bob & equip transitions.
    /// </summary>
    public class FirstPersonArmsController : MonoBehaviour
    {
        private const string FpArmsResourcePath = "Game/Characters/FP_FarmerArms";

        [Header("Viewmodel Tuning")]
        [SerializeField] private Vector3 _baseViewmodelOffset = new Vector3(0.02f, -0.02f, 0.06f);
        [SerializeField] private float _loweredEquipDropY = -0.34f;
        [SerializeField] private float _idleBreathAmplitude = 0.0045f;
        [SerializeField] private float _walkBobAmplitude = 0.014f;
        [SerializeField] private float _walkBobFrequency = 8.5f;

        private GameObject _armsRoot;
        private Transform _rightForeArm;
        private Transform _leftForeArm;
        private Transform _rightHand;
        private Transform _leftHand;
        private Quaternion _rightForeArmRest = Quaternion.identity;
        private Quaternion _leftForeArmRest = Quaternion.identity;
        private Vector3 _leftForeArmRestPos = Vector3.zero;
        private Renderer[] _armRenderers;

        private HandPoseController _handPose;
        private Transform _fpToolMount;
        private ToolController _activeFpTool;
        private ToolDefinition _activeToolDef;

        private Camera _boundCamera;
        private bool _isVisible;
        private float _bobTimer;
        private float _smoothedSpeed;

        public bool IsReady => _armsRoot != null;
        public HandPoseController HandPose => _handPose;
        public ToolController ActiveToolVisual => _activeFpTool;

        public void EnsureInitialized(Camera targetCamera)
        {
            if (targetCamera == null) targetCamera = Camera.main;
            if (targetCamera == null) return;

            if (_armsRoot == null)
            {
                GameObject prefab = Resources.Load<GameObject>(FpArmsResourcePath);
                if (prefab == null)
                {
                    Debug.LogWarning($"[FirstPersonArmsController] Could not load FP viewmodel at Resources/{FpArmsResourcePath}.");
                    return;
                }

                _armsRoot = Instantiate(prefab);
                _armsRoot.name = "FP_FarmerArms_Viewmodel";
                _armsRoot.transform.SetParent(targetCamera.transform, false);
                _armsRoot.transform.localPosition = _baseViewmodelOffset;
                _armsRoot.transform.localRotation = Quaternion.identity;
                _armsRoot.transform.localScale = Vector3.one;

                // Ensure FP arms never cast distracting headless shadows onto the ground
                _armRenderers = _armsRoot.GetComponentsInChildren<Renderer>(true);
                for (int i = 0; i < _armRenderers.Length; i++)
                {
                    if (_armRenderers[i] != null)
                    {
                        _armRenderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        _armRenderers[i].receiveShadows = true;
                    }
                }

                // Cache forearm & hand transforms
                Transform[] all = _armsRoot.GetComponentsInChildren<Transform>(true);
                for (int i = 0; i < all.Length; i++)
                {
                    string n = all[i].name;
                    if (n == "RightForeArm") { _rightForeArm = all[i]; _rightForeArmRest = all[i].localRotation; }
                    else if (n == "LeftForeArm") { _leftForeArm = all[i]; _leftForeArmRest = all[i].localRotation; _leftForeArmRestPos = all[i].localPosition; }
                    else if (n == "RightHand") _rightHand = all[i];
                    else if (n == "LeftHand") _leftHand = all[i];
                }

                // Attach dedicated 5-finger pose controller on the FP viewmodel
                _handPose = _armsRoot.AddComponent<HandPoseController>();
                _handPose.BindSkeleton(_armsRoot.transform, null, HandRigAxisProfile.FirstPersonArms);

                // Dedicated scale-(1,1,1) tool mount parented to the FP viewmodel root
                GameObject mountGo = new GameObject("FP_ToolMount");
                mountGo.transform.SetParent(_armsRoot.transform, false);
                _fpToolMount = mountGo.transform;

                SetVisible(false);
            }

            if (_boundCamera != targetCamera && _armsRoot != null)
            {
                _boundCamera = targetCamera;
                _armsRoot.transform.SetParent(_boundCamera.transform, false);
                // Ensure camera near clip plane prevents close-up hand/handle clipping
                if (_boundCamera.nearClipPlane > 0.06f)
                {
                    _boundCamera.nearClipPlane = 0.05f;
                }
            }
        }

        public void SetEquippedTool(ToolDefinition def)
        {
            if (_activeToolDef == def && _activeFpTool != null)
            {
                return;
            }

            ClearToolVisual();
            _activeToolDef = def;

            if (def == null || def.toolPrefab == null || _fpToolMount == null)
            {
                return;
            }

            GameObject inst = Instantiate(def.toolPrefab, _fpToolMount, false);
            inst.name = $"FP_Tool_{def.toolType}";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            _activeFpTool = inst.GetComponent<ToolController>();
            if (_activeFpTool == null) _activeFpTool = inst.AddComponent<ToolController>();
            _activeFpTool.Initialize(def, equippedVisual: true);
            _activeFpTool.SetRenderVisible(_isVisible, castShadows: false);
        }

        public void ClearToolVisual()
        {
            if (_activeFpTool != null)
            {
                Destroy(_activeFpTool.gameObject);
                _activeFpTool = null;
            }
            _activeToolDef = null;
        }

        public void SetVisible(bool visible)
        {
            _isVisible = visible;
            if (_armsRoot != null && _armsRoot.activeSelf != visible)
            {
                _armsRoot.SetActive(visible);
            }
            if (_activeFpTool != null)
            {
                _activeFpTool.SetRenderVisible(visible, castShadows: false);
            }
        }

        public void UpdatePresentationLate(
            float deltaTime,
            float equipRaiseWeight,
            float fingerGripWeight,
            float movementSpeed,
            bool isGrounded)
        {
            if (!_isVisible || _armsRoot == null) return;

            _smoothedSpeed = Mathf.Lerp(_smoothedSpeed, movementSpeed, Mathf.Clamp01(deltaTime * 10f));
            float speed01 = Mathf.Clamp01(_smoothedSpeed / 4.2f);
            _bobTimer += deltaTime * (1.8f + speed01 * _walkBobFrequency);

            float breathY = Mathf.Sin(Time.time * 1.9f) * _idleBreathAmplitude;
            float bobX = isGrounded ? Mathf.Cos(_bobTimer * 0.5f) * (_walkBobAmplitude * 0.65f * speed01) : 0f;
            float bobY = isGrounded ? Mathf.Abs(Mathf.Sin(_bobTimer * 0.5f)) * (-_walkBobAmplitude * speed01) : -0.015f;

            // Smooth equip raise/lower curve
            float dropY = Mathf.Lerp(_loweredEquipDropY, 0f, equipRaiseWeight);
            float raisePitch = Mathf.Lerp(26f, 0f, equipRaiseWeight);

            Vector3 targetOffset = _baseViewmodelOffset;
            Vector3 targetEuler = Vector3.zero;
            if (_activeToolDef != null)
            {
                // Apply tool-specific FP viewmodel offset relative to default ready stance
                targetOffset += (_activeToolDef.firstPersonHandTargetPosition - new Vector3(0.24f, -0.22f, 0.42f)) * 0.45f;
                targetEuler = _activeToolDef.firstPersonHandTargetEuler * 0.35f;
            }

            _armsRoot.transform.localPosition = targetOffset + new Vector3(bobX, breathY + bobY + dropY, 0f);
            _armsRoot.transform.localRotation = Quaternion.Euler(targetEuler.x + raisePitch, targetEuler.y, targetEuler.z);

            // Pose right forearm subtly + lower left arm out of view unless holding a 2H tool
            if (_rightForeArm != null)
            {
                Vector3 wristOff = _activeToolDef != null ? _activeToolDef.firstPersonWristOffset : Vector3.zero;
                _rightForeArm.localRotation = _rightForeArmRest * Quaternion.Euler(wristOff * 0.35f);
            }

            bool useTwoHands = _activeToolDef != null && _activeToolDef.supportsTwoHandedGrip && _activeToolDef.twoHandedOffhandWeight > 0.1f;
            float leftGrip = useTwoHands ? fingerGripWeight * _activeToolDef.twoHandedOffhandWeight : 0f;
            if (_leftForeArm != null)
            {
                if (useTwoHands)
                {
                    _leftForeArm.localPosition = Vector3.Lerp(_leftForeArmRestPos, _leftForeArmRestPos + new Vector3(0.08f, 0.05f, 0.04f), equipRaiseWeight);
                    _leftForeArm.localRotation = _leftForeArmRest * Quaternion.Euler(-8f, 22f, -10f);
                }
                else
                {
                    // Tuck offhand arm comfortably below camera frame for clean 1H Sickle/Axe view
                    _leftForeArm.localPosition = _leftForeArmRestPos + new Vector3(-0.08f, -0.18f, -0.06f);
                    _leftForeArm.localRotation = _leftForeArmRest * Quaternion.Euler(35f, 0f, 0f);
                }
            }

            // Apply anatomical 5-finger grip pose on FP_FarmerArms!
            if (_handPose != null)
            {
                float blendDur = _activeToolDef != null ? _activeToolDef.fingerBlendDuration : 0.18f;
                _handPose.ApplyToolPose(_activeToolDef, fingerGripWeight, leftGrip, blendDur);
                _handPose.EvaluateLateUpdate(deltaTime);
            }

            // Align the FP tool handle physically inside the 5-finger palm pocket
            AlignFpToolToPalm();
        }

        private void AlignFpToolToPalm()
        {
            if (_fpToolMount == null || _activeFpTool == null || _activeToolDef == null || _handPose == null) return;

            if (_handPose.TryComputeRightPalmCenterWorld(out Vector3 palmWorld, out Quaternion handWorldRot))
            {
                ToolTransformOffset cfg = _activeToolDef.firstPersonAttach;
                _fpToolMount.position = palmWorld + handWorldRot * cfg.localPosition;
                _fpToolMount.rotation = handWorldRot * Quaternion.Euler(cfg.localEulerAngles);
                _fpToolMount.localScale = cfg.localScale == Vector3.zero ? Vector3.one : cfg.localScale;
            }
        }

        private void OnDestroy()
        {
            ClearToolVisual();
            if (_armsRoot != null)
            {
                Destroy(_armsRoot);
                _armsRoot = null;
            }
        }
    }
}
