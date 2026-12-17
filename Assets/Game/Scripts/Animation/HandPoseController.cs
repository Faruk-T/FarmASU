using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Coordinates anatomical hand pose application, palm-pocket anchor computation, and wrist orientation
    /// on top of FingerPoseController for either a First-Person or Third-Person character hand rig.
    /// </summary>
    [RequireComponent(typeof(FingerPoseController))]
    public class HandPoseController : MonoBehaviour
    {
        [SerializeField] private FingerPoseController _fingerController;

        private ToolDefinition _activeTool;
        private float _rightClosureWeight;
        private float _leftClosureWeight;

        public FingerPoseController FingerController => _fingerController;

        private void Awake()
        {
            if (_fingerController == null) _fingerController = GetComponent<FingerPoseController>();
        }

        public void BindSkeleton(Transform skeletonRoot, Animator animator, HandRigAxisProfile profile = HandRigAxisProfile.Auto)
        {
            if (_fingerController == null) _fingerController = GetComponent<FingerPoseController>();
            _fingerController.BindToSkeleton(skeletonRoot, animator, profile);
        }

        public void ApplyToolPose(ToolDefinition tool, float rightGripClosure01, float leftGripClosure01, float blendDuration = 0.18f)
        {
            _activeTool = tool;
            _rightClosureWeight = Mathf.Clamp01(rightGripClosure01);
            _leftClosureWeight = Mathf.Clamp01(leftGripClosure01);

            if (_fingerController == null) return;

            HandPoseData rPose = tool != null ? tool.rightHandPose : null;
            HandPoseData lPose = (tool != null && tool.supportsTwoHandedGrip) ? tool.leftHandPose : null;

            _fingerController.SetRightHandTarget(rPose, _rightClosureWeight, blendDuration);
            _fingerController.SetLeftHandTarget(lPose, _leftClosureWeight, blendDuration);
        }

        public void SnapClosure(float rightGripClosure01, float leftGripClosure01)
        {
            _rightClosureWeight = Mathf.Clamp01(rightGripClosure01);
            _leftClosureWeight = Mathf.Clamp01(leftGripClosure01);
            if (_fingerController != null)
            {
                _fingerController.SnapWeights(_rightClosureWeight, _leftClosureWeight);
            }
        }

        public void EvaluateLateUpdate(float deltaTime)
        {
            if (_fingerController == null) return;
            float radius = _activeTool != null ? _activeTool.handleRadiusMeters : -1f;
            _fingerController.ApplyPoseLateUpdate(deltaTime, radius);
        }

        /// <summary>
        /// Computes the true anatomical palm-pocket center in world space from the live Middle Proximal,
        /// Middle Intermediate, and Thumb Intermediate bones so the handle sits flush inside all five curled fingers.
        /// </summary>
        public bool TryComputeRightPalmCenterWorld(out Vector3 palmPos, out Quaternion palmBasis)
        {
            palmPos = Vector3.zero;
            palmBasis = Quaternion.identity;
            if (_fingerController == null || !_fingerController.IsBound) return false;

            FingerPoseController.HandBoneSet rb = _fingerController.RightBones;
            if (rb.Hand == null) return false;

            Transform knuckle = rb.Middle[0] != null ? rb.Middle[0] : rb.Index[0];
            Transform midPad = rb.Middle[1] != null ? rb.Middle[1] : rb.Index[1];
            Transform thumbPad = rb.Thumb[1] != null ? rb.Thumb[1] : rb.Thumb[0];

            if (knuckle != null && midPad != null && thumbPad != null)
            {
                // Centroid of knuckle + mid phalanx + opposing thumb pad = exact cylinder grip pocket!
                palmPos = (knuckle.position + midPad.position + thumbPad.position) * (1f / 3f);
            }
            else if (knuckle != null)
            {
                palmPos = Vector3.Lerp(rb.Hand.position, knuckle.position, 0.75f);
            }
            else
            {
                palmPos = rb.Hand.position;
            }

            palmBasis = rb.Hand.rotation;
            return true;
        }
    }
}
