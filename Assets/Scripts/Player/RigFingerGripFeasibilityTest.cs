using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmASU.Player
{
    /// <summary>
    /// TEMPORARY CHARACTER RIGGING FEASIBILITY TEST (does NOT modify full tool system).
    /// Press [F9] in Play Mode to toggle a temporary wooden cylinder tool-handle grip test on the Player,
    /// press [V] to switch between Third-Person and First-Person camera modes, and press [F10] in FP mode
    /// to compare current FP hidden-body behavior vs. forced-visible body (head/neck shrunk).
    ///
    /// Audits all 30 Unity Humanoid finger bone slots, attempts independent 5-finger grip with realistic
    /// thumb opposition around the cylinder, and renders a live diagnostic overlay.
    /// </summary>
    [DefaultExecutionOrder(95)]
    public class RigFingerGripFeasibilityTest : MonoBehaviour
    {
        private static readonly HumanBodyBones[] RightThumbBones =
        {
            HumanBodyBones.RightThumbProximal,
            HumanBodyBones.RightThumbIntermediate,
            HumanBodyBones.RightThumbDistal
        };

        private static readonly HumanBodyBones[] RightIndexBones =
        {
            HumanBodyBones.RightIndexProximal,
            HumanBodyBones.RightIndexIntermediate,
            HumanBodyBones.RightIndexDistal
        };

        private static readonly HumanBodyBones[] RightMiddleBones =
        {
            HumanBodyBones.RightMiddleProximal,
            HumanBodyBones.RightMiddleIntermediate,
            HumanBodyBones.RightMiddleDistal
        };

        private static readonly HumanBodyBones[] RightRingBones =
        {
            HumanBodyBones.RightRingProximal,
            HumanBodyBones.RightRingIntermediate,
            HumanBodyBones.RightRingDistal
        };

        private static readonly HumanBodyBones[] RightLittleBones =
        {
            HumanBodyBones.RightLittleProximal,
            HumanBodyBones.RightLittleIntermediate,
            HumanBodyBones.RightLittleDistal
        };

        [Header("Feasibility Test Controls")]
        [Tooltip("Toggle ON/OFF at runtime with [F9]. Keep false by default so normal gameplay is unaffected.")]
        [SerializeField] private bool _testActive;

        [Tooltip("When in First-Person mode during the test, force the character mesh visible (shrinking Head/Neck) to inspect FP hand grip & clipping. Toggle with [F10].")]
        [SerializeField] private bool _forceShowBodyInFirstPerson = true;

        [Header("Temporary Wooden Cylinder Handle")]
        [SerializeField] private float _handleRadius = 0.020f;
        [SerializeField] private float _handleLength = 0.78f;

        [Header("Finger Curl & Thumb Opposition Tuning (Degrees)")]
        [SerializeField] private Vector3 _indexCurlProximal = new Vector3(0f, 0f, 70f);
        [SerializeField] private Vector3 _indexCurlIntermediate = new Vector3(0f, 0f, 80f);
        [SerializeField] private Vector3 _indexCurlDistal = new Vector3(0f, 0f, 55f);
        [SerializeField] private Vector3 _thumbOpposeProximal = new Vector3(36f, 22f, 30f);
        [SerializeField] private Vector3 _thumbOpposeIntermediate = new Vector3(12f, 0f, 42f);
        [SerializeField] private Vector3 _thumbOpposeDistal = new Vector3(8f, 0f, 46f);

        private Animator _animator;
        private PlayerCameraTarget _cameraTarget;
        private PlayerHeldItemHandler _heldItemHandler;
        private SkinnedMeshRenderer[] _skinnedRenderers;

        private Transform _headBone;
        private Transform _neckBone;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform[] _rightThumb = new Transform[3];
        private Transform[] _rightIndex = new Transform[3];
        private Transform[] _rightMiddle = new Transform[3];
        private Transform[] _rightRing = new Transform[3];
        private Transform[] _rightLittle = new Transform[3];

        private Vector3 _savedHeadScale = Vector3.one;
        private Vector3 _savedNeckScale = Vector3.one;
        private bool _scalesSaved;

        private GameObject _tempCylinder;
        private Material _tempWoodMat;
        private string _auditSummaryText = string.Empty;
        private int _rightFingerChainsPresent;
        private int _rightFingerBonesPresent;
        private int _leftFingerBonesPresent;
        private int _skinnedMeshCount;
        private bool _auditLogged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoAttachToPlayer()
        {
            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc != null && pc.GetComponent<RigFingerGripFeasibilityTest>() == null)
            {
                pc.gameObject.AddComponent<RigFingerGripFeasibilityTest>();
            }
        }

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnDestroy()
        {
            DeactivateTest();
            if (_tempWoodMat != null)
            {
                Destroy(_tempWoodMat);
                _tempWoodMat = null;
            }
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (kb.f9Key.wasPressedThisFrame)
            {
                if (_testActive)
                {
                    DeactivateTest();
                }
                else
                {
                    ActivateTest();
                }
            }

            if (_testActive && kb.f10Key.wasPressedThisFrame)
            {
                _forceShowBodyInFirstPerson = !_forceShowBodyInFirstPerson;
                ApplyFirstPersonRendererOverride();
            }
        }

        private void LateUpdate()
        {
            if (!_testActive) return;

            if (_animator == null || _rightHand == null)
            {
                ResolveReferences();
                if (_rightHand == null) return;
            }

            bool isFirstPerson = _cameraTarget != null && _cameraTarget.IsFirstPerson;

            // 1. Apply FP mesh visibility test mode (so we can compare current hidden-body FP vs. forced body FP)
            ApplyFirstPersonRendererOverride();

            // 2. Raise right arm into a clean inspectable tool-holding pose (different offset for FP vs TP)
            ApplyArmHoldPose(isFirstPerson);

            // 3. Apply independent 5-finger grip pose + thumb opposition (gracefully skips missing bones)
            ApplyFiveFingerGripPose();

            // 4. Position the temporary wooden cylinder cleanly inside the gripped palm
            UpdateTemporaryCylinderPose(isFirstPerson);
        }

        public void ActivateTest()
        {
            ResolveReferences();
            RunRigAudit();

            _testActive = true;
            if (_heldItemHandler != null)
            {
                _heldItemHandler.SetHeldVisualVisible(false);
            }

            EnsureTemporaryWoodenCylinder();
            if (_tempCylinder != null)
            {
                _tempCylinder.SetActive(true);
            }

            if (_headBone != null && !_scalesSaved)
            {
                _savedHeadScale = _headBone.localScale;
                _savedNeckScale = _neckBone != null ? _neckBone.localScale : Vector3.one;
                _scalesSaved = true;
            }
        }

        public void DeactivateTest()
        {
            _testActive = false;

            if (_tempCylinder != null)
            {
                Destroy(_tempCylinder);
                _tempCylinder = null;
            }

            if (_scalesSaved)
            {
                if (_headBone != null) _headBone.localScale = _savedHeadScale;
                if (_neckBone != null) _neckBone.localScale = _savedNeckScale;
                _scalesSaved = false;
            }

            // Restore camera renderer visibility cleanly
            if (_cameraTarget != null)
            {
                _cameraTarget.SetFirstPerson(_cameraTarget.IsFirstPerson);
            }

            if (_heldItemHandler != null)
            {
                _heldItemHandler.SetHeldVisualVisible(true);
            }
        }

        private void ResolveReferences()
        {
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_cameraTarget == null) _cameraTarget = FindAnyObjectByType<PlayerCameraTarget>();
            if (_heldItemHandler == null) _heldItemHandler = GetComponent<PlayerHeldItemHandler>();
            _skinnedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            _skinnedMeshCount = _skinnedRenderers != null ? _skinnedRenderers.Length : 0;

            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman) return;

            _headBone = _animator.GetBoneTransform(HumanBodyBones.Head);
            _neckBone = _animator.GetBoneTransform(HumanBodyBones.Neck);
            _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);

            CacheChain(RightThumbBones, _rightThumb);
            CacheChain(RightIndexBones, _rightIndex);
            CacheChain(RightMiddleBones, _rightMiddle);
            CacheChain(RightRingBones, _rightRing);
            CacheChain(RightLittleBones, _rightLittle);
        }

        private void CacheChain(HumanBodyBones[] ids, Transform[] target)
        {
            for (int i = 0; i < ids.Length && i < target.Length; i++)
            {
                target[i] = _animator.GetBoneTransform(ids[i]);
            }
        }

        private void RunRigAudit()
        {
            _rightFingerChainsPresent = 0;
            _rightFingerBonesPresent = 0;
            _leftFingerBonesPresent = 0;

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== PLAYER RIG 5-FINGER FEASIBILITY AUDIT ===");

            bool isHuman = _animator != null && _animator.avatar != null && _animator.avatar.isHuman;
            sb.AppendLine($"Animator Humanoid: {(isHuman ? "YES" : "NO")} | Avatar: {(_animator != null && _animator.avatar != null ? _animator.avatar.name : "NONE")}");
            sb.AppendLine($"SkinnedMeshRenderers: {_skinnedMeshCount} ({(_skinnedMeshCount == 1 ? "MONOLITHIC - Head & Hands fused in 1 mesh" : "Multi-mesh")})");

            if (isHuman)
            {
                AuditChain(sb, "Right Thumb ", RightThumbBones, ref _rightFingerChainsPresent, ref _rightFingerBonesPresent);
                AuditChain(sb, "Right Index ", RightIndexBones, ref _rightFingerChainsPresent, ref _rightFingerBonesPresent);
                AuditChain(sb, "Right Middle", RightMiddleBones, ref _rightFingerChainsPresent, ref _rightFingerBonesPresent);
                AuditChain(sb, "Right Ring  ", RightRingBones, ref _rightFingerChainsPresent, ref _rightFingerBonesPresent);
                AuditChain(sb, "Right Little", RightLittleBones, ref _rightFingerChainsPresent, ref _rightFingerBonesPresent);

                HumanBodyBones[] leftAll =
                {
                    HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
                    HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
                    HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
                    HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
                    HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
                };
                for (int i = 0; i < leftAll.Length; i++)
                {
                    if (_animator.GetBoneTransform(leftAll[i]) != null) _leftFingerBonesPresent++;
                }

                sb.AppendLine($"Right Hand Finger Bones: {_rightFingerBonesPresent}/15 ({_rightFingerChainsPresent}/5 fingers) | Left Hand: {_leftFingerBonesPresent}/15");
                sb.AppendLine(_rightFingerChainsPresent == 5
                    ? "VERDICT: 5-finger independent skeleton supported."
                    : "VERDICT: FAIL - Missing Middle, Ring, Little finger bones (2-chain Thumb + fused Index mitten rig).");
            }

            _auditSummaryText = sb.ToString();
            if (!_auditLogged)
            {
                _auditLogged = true;
                Debug.Log(_auditSummaryText);
            }
        }

        private void AuditChain(
            StringBuilder sb,
            string label,
            HumanBodyBones[] bones,
            ref int chainsPresent,
            ref int totalBonesPresent)
        {
            int count = 0;
            for (int i = 0; i < bones.Length; i++)
            {
                if (_animator.GetBoneTransform(bones[i]) != null)
                {
                    count++;
                    totalBonesPresent++;
                }
            }
            if (count > 0) chainsPresent++;
            sb.AppendLine($"  {label}: {count}/3 phalanges {(count == 3 ? "[OK]" : "[MISSING]")}");
        }

        private void ApplyFirstPersonRendererOverride()
        {
            bool isFirstPerson = _cameraTarget != null && _cameraTarget.IsFirstPerson;
            if (_skinnedRenderers == null) return;

            if (isFirstPerson && _forceShowBodyInFirstPerson)
            {
                for (int i = 0; i < _skinnedRenderers.Length; i++)
                {
                    if (_skinnedRenderers[i] != null) _skinnedRenderers[i].enabled = true;
                }
                if (_headBone != null) _headBone.localScale = new Vector3(0.001f, 0.001f, 0.001f);
                if (_neckBone != null) _neckBone.localScale = new Vector3(0.55f, 0.55f, 0.55f);
            }
            else if (isFirstPerson)
            {
                for (int i = 0; i < _skinnedRenderers.Length; i++)
                {
                    if (_skinnedRenderers[i] != null) _skinnedRenderers[i].enabled = false;
                }
                if (_scalesSaved)
                {
                    if (_headBone != null) _headBone.localScale = _savedHeadScale;
                    if (_neckBone != null) _neckBone.localScale = _savedNeckScale;
                }
            }
            else
            {
                for (int i = 0; i < _skinnedRenderers.Length; i++)
                {
                    if (_skinnedRenderers[i] != null) _skinnedRenderers[i].enabled = true;
                }
                if (_scalesSaved)
                {
                    if (_headBone != null) _headBone.localScale = _savedHeadScale;
                    if (_neckBone != null) _neckBone.localScale = _savedNeckScale;
                }
            }
        }

        private void ApplyArmHoldPose(bool isFirstPerson)
        {
            if (_rightUpperArm == null || _rightLowerArm == null || _rightHand == null) return;

            // Aim upper arm & forearm so the right hand holds the wooden cylinder cleanly in front of the player
            Vector3 shoulder = _rightUpperArm.position;
            Vector3 targetHandPos = isFirstPerson
                ? transform.position + transform.forward * 0.44f + transform.right * 0.22f + Vector3.up * 1.30f
                : transform.position + transform.forward * 0.34f + transform.right * 0.28f + Vector3.up * 1.04f;
            Vector3 elbowHint = shoulder + transform.right * 0.28f - Vector3.up * 0.30f - transform.forward * 0.12f;

            SolveTwoBoneArm(_rightUpperArm, _rightLowerArm, _rightHand, targetHandPos, elbowHint);
        }

        private void ApplyFiveFingerGripPose()
        {
            // Curl all 4 non-thumb chains (Index works on Peasant Man; Middle/Ring/Little are null and skipped)
            ApplyFingerCurl(_rightIndex, _indexCurlProximal, _indexCurlIntermediate, _indexCurlDistal);
            ApplyFingerCurl(_rightMiddle, _indexCurlProximal * 1.04f, _indexCurlIntermediate * 1.04f, _indexCurlDistal * 1.04f);
            ApplyFingerCurl(_rightRing, _indexCurlProximal * 1.08f, _indexCurlIntermediate * 1.08f, _indexCurlDistal * 1.08f);
            ApplyFingerCurl(_rightLittle, _indexCurlProximal * 1.12f, _indexCurlIntermediate * 1.12f, _indexCurlDistal * 1.12f);

            // Apply opposing Thumb wrap across the opposite side of the wooden handle
            ApplyFingerCurl(_rightThumb, _thumbOpposeProximal, _thumbOpposeIntermediate, _thumbOpposeDistal);
        }

        private static void ApplyFingerCurl(Transform[] chain, Vector3 proxEuler, Vector3 interEuler, Vector3 distalEuler)
        {
            if (chain == null || chain.Length < 3) return;
            if (chain[0] != null) chain[0].localRotation *= Quaternion.Euler(proxEuler);
            if (chain[1] != null) chain[1].localRotation *= Quaternion.Euler(interEuler);
            if (chain[2] != null) chain[2].localRotation *= Quaternion.Euler(distalEuler);
        }

        private void EnsureTemporaryWoodenCylinder()
        {
            if (_tempCylinder != null) return;

            _tempCylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _tempCylinder.name = "[TEMP] WoodenToolHandleCylinder";
            Collider col = _tempCylinder.GetComponent<Collider>();
            if (col != null) Destroy(col);

            // Unity PrimitiveType.Cylinder has radius 0.5 and height 2.0
            _tempCylinder.transform.localScale = new Vector3(_handleRadius * 2f, _handleLength * 0.5f, _handleRadius * 2f);

            if (_tempWoodMat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _tempWoodMat = new Material(urpLit);
                _tempWoodMat.color = new Color(0.52f, 0.31f, 0.14f, 1f);
                if (_tempWoodMat.HasProperty("_BaseColor"))
                {
                    _tempWoodMat.SetColor("_BaseColor", new Color(0.52f, 0.31f, 0.14f, 1f));
                }
                if (_tempWoodMat.HasProperty("_Smoothness"))
                {
                    _tempWoodMat.SetFloat("_Smoothness", 0.25f);
                }
            }

            Renderer r = _tempCylinder.GetComponent<Renderer>();
            if (r != null) r.sharedMaterial = _tempWoodMat;
        }

        private void UpdateTemporaryCylinderPose(bool isFirstPerson)
        {
            if (_tempCylinder == null || _rightHand == null) return;

            // Compute exact palm pocket between index knuckle, curled finger pad, and opposing thumb
            Vector3 palmCenter;
            if (_rightIndex[0] != null && _rightIndex[1] != null && _rightThumb[1] != null)
            {
                palmCenter = (_rightIndex[0].position + _rightIndex[1].position + _rightThumb[1].position) / 3f;
            }
            else
            {
                Vector3 handDir = (_rightHand.position - _rightLowerArm.position).normalized;
                palmCenter = _rightHand.position + handDir * 0.085f;
            }

            Vector3 shaftUp = isFirstPerson
                ? (transform.forward * 0.35f + Vector3.up * 0.90f - transform.right * 0.12f).normalized
                : (transform.forward * 0.62f + Vector3.up * 0.78f).normalized;

            // Place cylinder so the lower third sits right inside the curled fingers + thumb opposition
            _tempCylinder.transform.position = palmCenter + shaftUp * (_handleLength * 0.18f);
            _tempCylinder.transform.rotation = Quaternion.FromToRotation(Vector3.up, shaftUp);
        }

        private static void SolveTwoBoneArm(Transform upper, Transform lower, Transform hand, Vector3 targetPos, Vector3 elbowHint)
        {
            Vector3 shoulder = upper.position;
            float uLen = Vector3.Distance(shoulder, lower.position);
            float lLen = Vector3.Distance(lower.position, hand.position);
            if (uLen < 0.01f || lLen < 0.01f) return;

            Vector3 toTarget = targetPos - shoulder;
            float rawDist = toTarget.magnitude;
            if (rawDist < 1e-4f) return;

            float clamped = Mathf.Clamp(rawDist, Mathf.Abs(uLen - lLen) + 0.015f, (uLen + lLen) * 0.985f);
            Vector3 dir = toTarget / rawDist;

            float cosA = Mathf.Clamp((uLen * uLen + clamped * clamped - lLen * lLen) / (2f * uLen * clamped), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

            Vector3 toHint = elbowHint - shoulder;
            Vector3 bend = toHint - dir * Vector3.Dot(toHint, dir);
            if (bend.sqrMagnitude < 1e-5f) bend = -Vector3.up;
            bend.Normalize();

            Vector3 solvedElbow = shoulder + dir * (uLen * cosA) + bend * (uLen * sinA);
            upper.rotation = Quaternion.FromToRotation((lower.position - shoulder).normalized, (solvedElbow - shoulder).normalized) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation((hand.position - lower.position).normalized, (targetPos - lower.position).normalized) * lower.rotation;
        }

        private void OnGUI()
        {
            if (!_testActive) return;

            bool isFp = _cameraTarget != null && _cameraTarget.IsFirstPerson;
            string camLabel = isFp
                ? $"FIRST-PERSON [V] | Body Override [F10]: {(_forceShowBodyInFirstPerson ? "FORCED ON (Head Shrunk)" : "GAME DEFAULT (Body Hidden)")}"
                : "THIRD-PERSON [V]";

            GUIStyle boxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 13,
                wordWrap = true,
                padding = new RectOffset(10, 10, 8, 8)
            };
            boxStyle.normal.textColor = new Color(1f, 0.95f, 0.82f);

            string text =
                $"RIG FEASIBILITY TEST ACTIVE ([F9] Exit | [V] TP/FP | [F10] FP Body)\n" +
                $"Camera: {camLabel}\n\n" +
                _auditSummaryText;

            GUI.Box(new Rect(14f, 14f, 540f, 245f), text, boxStyle);
        }
    }
}
