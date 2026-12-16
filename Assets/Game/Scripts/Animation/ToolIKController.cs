using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Procedural Two-Bone Analytical Arm IK Controller for Third-Person tool holding, two-handed shaft support,
    /// and smooth world pickup reaching. Preserves natural shoulder & elbow pole positions during locomotion
    /// (idle, walk, run, sprint, turning, jumping) with zero per-frame allocations.
    /// </summary>
    public class ToolIKController : MonoBehaviour
    {
        private Animator _animator;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _leftHand;

        private bool _isBound;

        public Transform RightHandBone => _rightHand;
        public Transform LeftHandBone => _leftHand;
        public Transform RightLowerArmBone => _rightLowerArm;
        public bool IsBound => _isBound;

        public void BindToAnimator(Animator animator)
        {
            _animator = animator;
            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman)
            {
                _isBound = false;
                return;
            }

            _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);

            _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            _leftLowerArm = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            _leftHand = _animator.GetBoneTransform(HumanBodyBones.LeftHand);

            _isBound = _rightUpperArm != null && _rightLowerArm != null && _rightHand != null;
        }

        /// <summary>
        /// Solves right-arm IK toward a target world position (for holding pose or reaching toward a world ToolPickup).
        /// </summary>
        public void SolveRightArm(Vector3 targetWorldPos, Vector3 elbowHintWorldPos, float weight)
        {
            if (!_isBound || weight <= 0.001f) return;
            SolveTwoBoneIK(_rightUpperArm, _rightLowerArm, _rightHand, targetWorldPos, elbowHintWorldPos, Mathf.Clamp01(weight));
        }

        /// <summary>
        /// Solves left-arm IK toward a tool's SecondaryGripPoint for two-handed tools (Hoe, Pickaxe, 2H Axe).
        /// </summary>
        public void SolveLeftArm(Vector3 targetWorldPos, Vector3 elbowHintWorldPos, float weight)
        {
            if (!_isBound || _leftUpperArm == null || _leftLowerArm == null || _leftHand == null || weight <= 0.001f) return;
            SolveTwoBoneIK(_leftUpperArm, _leftLowerArm, _leftHand, targetWorldPos, elbowHintWorldPos, Mathf.Clamp01(weight));
        }

        private static void SolveTwoBoneIK(
            Transform upper,
            Transform lower,
            Transform hand,
            Vector3 targetWorldPos,
            Vector3 elbowHintWorldPos,
            float weight)
        {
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

            Vector3 curUpperDir = (lower.position - shoulderPos).normalized;
            Vector3 desUpperDir = (solvedElbowPos - shoulderPos).normalized;
            upper.rotation = Quaternion.Slerp(upper.rotation, Quaternion.FromToRotation(curUpperDir, desUpperDir) * upper.rotation, weight);

            Vector3 newElbowPos = lower.position;
            Vector3 curLowerDir = (hand.position - newElbowPos).normalized;
            Vector3 desLowerDir = (targetWorldPos - newElbowPos).normalized;
            lower.rotation = Quaternion.Slerp(lower.rotation, Quaternion.FromToRotation(curLowerDir, desLowerDir) * lower.rotation, weight);
        }
    }
}
