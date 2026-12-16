using System;
using UnityEngine;

namespace FarmASU.Tools
{
    public enum HandRigAxisProfile
    {
        Auto = 0,
        MixamoHumanoid = 1,
        FirstPersonArms = 2
    }

    /// <summary>
    /// Procedural Five-Finger Articulation Controller.
    /// Independently drives all 15 right-hand and 15 left-hand finger phalanges (Thumb, Index, Middle, Ring, Little)
    /// using real skeleton bones, smooth interpolation, handle-diameter contact compensation, and rig-adaptive bone axes.
    /// Zero per-frame heap allocations.
    /// </summary>
    public class FingerPoseController : MonoBehaviour
    {
        public struct HandBoneSet
        {
            public Transform Hand;
            public Transform[] Thumb;   // [0]=Proximal, [1]=Intermediate, [2]=Distal
            public Transform[] Index;
            public Transform[] Middle;
            public Transform[] Ring;
            public Transform[] Little;

            public Quaternion[] RestThumb;
            public Quaternion[] RestIndex;
            public Quaternion[] RestMiddle;
            public Quaternion[] RestRing;
            public Quaternion[] RestLittle;

            public int BoundFingerChains
            {
                get
                {
                    int c = 0;
                    if (Thumb != null && Thumb[0] != null) c++;
                    if (Index != null && Index[0] != null) c++;
                    if (Middle != null && Middle[0] != null) c++;
                    if (Ring != null && Ring[0] != null) c++;
                    if (Little != null && Little[0] != null) c++;
                    return c;
                }
            }
        }

        [Header("Rig Profile")]
        [SerializeField] private HandRigAxisProfile _axisProfile = HandRigAxisProfile.Auto;

        [Header("Runtime Pose Diagnostics (Read-Only)")]
        [SerializeField] private int _rightBoundChains;
        [SerializeField] private int _leftBoundChains;

        private HandBoneSet _right;
        private HandBoneSet _left;
        private bool _isBound;
        private HandRigAxisProfile _resolvedProfile = HandRigAxisProfile.MixamoHumanoid;
        private bool _useAdditiveOverAnimator;

        // Smooth interpolation state (zero allocations during LateUpdate)
        private HandPoseData _openPose;
        private HandPoseData _rightTargetPose;
        private HandPoseData _leftTargetPose;
        private float _rightGripWeight;
        private float _rightTargetWeight;
        private float _leftGripWeight;
        private float _leftTargetWeight;
        private float _blendSpeed = 7.5f;

        public HandBoneSet RightBones => _right;
        public HandBoneSet LeftBones => _left;
        public int RightBoundFingerChains => _rightBoundChains;
        public int LeftBoundFingerChains => _leftBoundChains;
        public bool IsBound => _isBound;

        private void Awake()
        {
            EnsureOpenPose();
        }

        private void OnDestroy()
        {
            if (_openPose != null)
            {
                Destroy(_openPose);
                _openPose = null;
            }
        }

        /// <summary>
        /// Binds to a Humanoid Animator (Third-Person Peasant Man) or a Generic Armature hierarchy (First-Person Arms).
        /// </summary>
        public void BindToSkeleton(Transform skeletonRoot, Animator animator, HandRigAxisProfile profileOverride = HandRigAxisProfile.Auto)
        {
            EnsureOpenPose();
            if (profileOverride != HandRigAxisProfile.Auto)
            {
                _axisProfile = profileOverride;
            }

            _right = AllocateBoneSet();
            _left = AllocateBoneSet();

            bool boundViaHumanoid = false;
            if (animator != null && animator.avatar != null && animator.avatar.isHuman)
            {
                _right.Hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
                _left.Hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);

                BindHumanoidChain(animator, _right.Thumb, HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal);
                BindHumanoidChain(animator, _right.Index, HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal);
                BindHumanoidChain(animator, _right.Middle, HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal);
                BindHumanoidChain(animator, _right.Ring, HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal);
                BindHumanoidChain(animator, _right.Little, HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal);

                BindHumanoidChain(animator, _left.Thumb, HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal);
                BindHumanoidChain(animator, _left.Index, HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal);
                BindHumanoidChain(animator, _left.Middle, HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal);
                BindHumanoidChain(animator, _left.Ring, HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal);
                BindHumanoidChain(animator, _left.Little, HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal);

                boundViaHumanoid = _right.Hand != null;
            }

            // Fallback / Name-based binding (handles FP_FarmerArms AND any Mixamo bones not yet mapped on Avatar)
            if (skeletonRoot != null)
            {
                Transform[] all = skeletonRoot.GetComponentsInChildren<Transform>(true);
                FillMissingByName(all, ref _right, "Right");
                FillMissingByName(all, ref _left, "Left");
            }

            CaptureRestPose(ref _right);
            CaptureRestPose(ref _left);

            _rightBoundChains = _right.BoundFingerChains;
            _leftBoundChains = _left.BoundFingerChains;

            if (_axisProfile == HandRigAxisProfile.Auto)
            {
                _resolvedProfile = boundViaHumanoid
                    ? HandRigAxisProfile.MixamoHumanoid
                    : HandRigAxisProfile.FirstPersonArms;
            }
            else
            {
                _resolvedProfile = _axisProfile;
            }

            // On Humanoid Animator (TP), the Animator updates finger bones every frame so we apply relative to
            // current/rest pose in LateUpdate; on FP Arms (no Animator overwriting fingers), we apply directly from captured rest pose!
            _useAdditiveOverAnimator = boundViaHumanoid && animator != null && animator.runtimeAnimatorController != null;
            _isBound = _right.Hand != null || _left.Hand != null;
        }

        public void SetRightHandTarget(HandPoseData pose, float gripWeight, float blendDuration = 0.18f)
        {
            _rightTargetPose = pose;
            _rightTargetWeight = Mathf.Clamp01(gripWeight);
            _blendSpeed = blendDuration > 0.01f ? (1f / blendDuration) : 100f;
        }

        public void SetLeftHandTarget(HandPoseData pose, float gripWeight, float blendDuration = 0.18f)
        {
            _leftTargetPose = pose;
            _leftTargetWeight = Mathf.Clamp01(gripWeight);
            _blendSpeed = blendDuration > 0.01f ? (1f / blendDuration) : 100f;
        }

        public void SnapWeights(float rightWeight, float leftWeight)
        {
            _rightGripWeight = Mathf.Clamp01(rightWeight);
            _rightTargetWeight = _rightGripWeight;
            _leftGripWeight = Mathf.Clamp01(leftWeight);
            _leftTargetWeight = _leftGripWeight;
        }

        /// <summary>
        /// Advances smooth finger transitions and applies independent 5-finger joint rotations.
        /// Call from LateUpdate AFTER Animator & Arm IK!
        /// </summary>
        public void ApplyPoseLateUpdate(float deltaTime, float overrideHandleRadiusMeters = -1f)
        {
            if (!_isBound) return;
            EnsureOpenPose();

            _rightGripWeight = Mathf.MoveTowards(_rightGripWeight, _rightTargetWeight, _blendSpeed * deltaTime);
            _leftGripWeight = Mathf.MoveTowards(_leftGripWeight, _leftTargetWeight, _blendSpeed * deltaTime);

            if (_right.Hand != null && (_rightGripWeight > 0.001f || !_useAdditiveOverAnimator))
            {
                HandPoseData pose = _rightTargetPose != null ? _rightTargetPose : _openPose;
                ApplyHandPose(ref _right, pose, _rightGripWeight, isRightHand: true, overrideHandleRadiusMeters);
            }

            if (_left.Hand != null && (_leftGripWeight > 0.001f || !_useAdditiveOverAnimator))
            {
                HandPoseData pose = _leftTargetPose != null ? _leftTargetPose : _openPose;
                ApplyHandPose(ref _left, pose, _leftGripWeight, isRightHand: false, overrideHandleRadiusMeters);
            }
        }

        private void ApplyHandPose(ref HandBoneSet bones, HandPoseData targetPose, float weight, bool isRightHand, float overrideHandleRadiusMeters)
        {
            // Diameter contact factor: reference handle diameter is 3.6cm; thicker handles open curl slightly
            // so fingertips rest on the wood surface without penetrating the cylinder!
            float targetDiameter = overrideHandleRadiusMeters > 0.005f
                ? (overrideHandleRadiusMeters * 2f)
                : targetPose.handleDiameterMeters;
            float radiusFactor = Mathf.Clamp(0.036f / Mathf.Max(0.022f, targetDiameter), 0.78f, 1.16f);

            ThumbJointPose th = ThumbJointPose.Lerp(_openPose.thumb, targetPose.thumb, weight);
            FingerJointPose idx = FingerJointPose.Lerp(_openPose.index, targetPose.index, weight);
            FingerJointPose mid = FingerJointPose.Lerp(_openPose.middle, targetPose.middle, weight);
            FingerJointPose rng = FingerJointPose.Lerp(_openPose.ring, targetPose.ring, weight);
            FingerJointPose lit = FingerJointPose.Lerp(_openPose.little, targetPose.little, weight);

            ApplyThumbChain(bones.Thumb, bones.RestThumb, in th, weight, isRightHand, radiusFactor);
            ApplyFingerChain(bones.Index, bones.RestIndex, in idx, weight, isRightHand, radiusFactor);
            ApplyFingerChain(bones.Middle, bones.RestMiddle, in mid, weight, isRightHand, radiusFactor);
            ApplyFingerChain(bones.Ring, bones.RestRing, in rng, weight, isRightHand, radiusFactor);
            ApplyFingerChain(bones.Little, bones.RestLittle, in lit, weight, isRightHand, radiusFactor);

            // Subtle anatomical wrist alignment offset
            if (bones.Hand != null && weight > 0.001f && targetPose.wristRotationOffset.sqrMagnitude > 0.0001f)
            {
                Vector3 wEuler = targetPose.wristRotationOffset * weight;
                if (!isRightHand)
                {
                    wEuler.y = -wEuler.y;
                    wEuler.z = -wEuler.z;
                }
                bones.Hand.localRotation *= Quaternion.Euler(wEuler);
            }
        }

        private void ApplyFingerChain(
            Transform[] chain,
            Quaternion[] restRotations,
            in FingerJointPose pose,
            float weight,
            bool isRightHand,
            float radiusFactor)
        {
            if (chain == null) return;

            float cMul = pose.curlAmount * radiusFactor;
            Vector3 proxLocal = MapCanonicalFingerEuler(
                pose.proximalEuler.x * cMul + pose.individualOffset.x,
                pose.proximalEuler.y + pose.individualOffset.y,
                pose.spreadAmount + pose.proximalEuler.z + pose.individualOffset.z,
                isRightHand);

            Vector3 interLocal = MapCanonicalFingerEuler(
                pose.intermediateEuler.x * cMul,
                pose.intermediateEuler.y,
                pose.intermediateEuler.z,
                isRightHand);

            Vector3 distalLocal = MapCanonicalFingerEuler(
                pose.distalEuler.x * cMul,
                pose.distalEuler.y,
                pose.distalEuler.z,
                isRightHand);

            ApplyPhalanxRotation(chain[0], restRotations[0], Quaternion.Euler(proxLocal), weight);
            ApplyPhalanxRotation(chain[1], restRotations[1], Quaternion.Euler(interLocal), weight);
            ApplyPhalanxRotation(chain[2], restRotations[2], Quaternion.Euler(distalLocal), weight);
        }

        private void ApplyThumbChain(
            Transform[] chain,
            Quaternion[] restRotations,
            in ThumbJointPose pose,
            float weight,
            bool isRightHand,
            float radiusFactor)
        {
            if (chain == null) return;

            float cMul = pose.curlAmount * radiusFactor;
            float opp = pose.oppositionAmount;
            float sideSign = isRightHand ? 1f : -1f;

            Vector3 proxEuler;
            Vector3 interEuler;
            Vector3 distalEuler;

            if (_resolvedProfile == HandRigAxisProfile.FirstPersonArms)
            {
                // FP_FarmerArms thumb: +X curls down across palm, -Y rotates into opposition, +Z rolls pad onto shaft
                proxEuler = new Vector3(
                    (pose.oppositionRotation.x * opp) + pose.individualOffset.x,
                    (pose.oppositionRotation.y * opp * sideSign) + pose.individualOffset.y,
                    (pose.oppositionRotation.z * opp * sideSign) + pose.individualOffset.z);
                interEuler = new Vector3(pose.intermediateEuler.x * cMul, 0f, 0f);
                distalEuler = new Vector3(pose.distalEuler.x * cMul, 0f, 0f);
            }
            else
            {
                // Mixamo Humanoid (Peasant Man): Z curls thumb pad inward, X/Y swing CMC joint into opposition
                proxEuler = new Vector3(
                    (pose.oppositionRotation.x * opp) + pose.individualOffset.x,
                    (-pose.oppositionRotation.y * opp * sideSign) + pose.individualOffset.y,
                    (pose.proximalEuler.x * cMul * sideSign) + pose.individualOffset.z);
                interEuler = new Vector3(pose.intermediateEuler.x * 0.28f * cMul, 0f, pose.intermediateEuler.x * cMul * sideSign);
                distalEuler = new Vector3(pose.distalEuler.x * 0.18f * cMul, 0f, pose.distalEuler.x * cMul * sideSign);
            }

            ApplyPhalanxRotation(chain[0], restRotations[0], Quaternion.Euler(proxEuler), weight);
            ApplyPhalanxRotation(chain[1], restRotations[1], Quaternion.Euler(interEuler), weight);
            ApplyPhalanxRotation(chain[2], restRotations[2], Quaternion.Euler(distalEuler), weight);
        }

        private Vector3 MapCanonicalFingerEuler(float curlDeg, float twistDeg, float spreadDeg, bool isRightHand)
        {
            float sideSign = isRightHand ? 1f : -1f;
            if (_resolvedProfile == HandRigAxisProfile.FirstPersonArms)
            {
                // FP_FarmerArms: local +X curls inward toward palm, local Z spreads fingers
                return new Vector3(curlDeg, twistDeg * sideSign, spreadDeg * sideSign);
            }

            // Mixamo Humanoid (Peasant Man): local +Z curls Right fingers inward (-Z curls Left), Y spreads
            return new Vector3(twistDeg, spreadDeg * sideSign, curlDeg * sideSign);
        }

        private void ApplyPhalanxRotation(Transform bone, Quaternion restRot, Quaternion deltaRot, float weight)
        {
            if (bone == null) return;
            if (_useAdditiveOverAnimator)
            {
                // Blend cleanly from Animator's live bone rotation toward our precise anatomical grip rotation
                Quaternion target = restRot * deltaRot;
                bone.localRotation = Quaternion.Slerp(bone.localRotation, target, weight);
            }
            else
            {
                bone.localRotation = restRot * deltaRot;
            }
        }

        private static HandBoneSet AllocateBoneSet()
        {
            return new HandBoneSet
            {
                Thumb = new Transform[3],
                Index = new Transform[3],
                Middle = new Transform[3],
                Ring = new Transform[3],
                Little = new Transform[3],
                RestThumb = new Quaternion[3] { Quaternion.identity, Quaternion.identity, Quaternion.identity },
                RestIndex = new Quaternion[3] { Quaternion.identity, Quaternion.identity, Quaternion.identity },
                RestMiddle = new Quaternion[3] { Quaternion.identity, Quaternion.identity, Quaternion.identity },
                RestRing = new Quaternion[3] { Quaternion.identity, Quaternion.identity, Quaternion.identity },
                RestLittle = new Quaternion[3] { Quaternion.identity, Quaternion.identity, Quaternion.identity }
            };
        }

        private static void BindHumanoidChain(Animator anim, Transform[] dst, HumanBodyBones b0, HumanBodyBones b1, HumanBodyBones b2)
        {
            dst[0] = anim.GetBoneTransform(b0);
            dst[1] = anim.GetBoneTransform(b1);
            dst[2] = anim.GetBoneTransform(b2);
        }

        private static void FillMissingByName(Transform[] all, ref HandBoneSet set, string side)
        {
            string sLow = side.ToLowerInvariant();
            if (set.Hand == null) set.Hand = FindBoneByTokens(all, sLow, "hand", excludeFinger: true);

            FillFingerByName(all, set.Thumb, sLow, "thumb");
            FillFingerByName(all, set.Index, sLow, "index");
            FillFingerByName(all, set.Middle, sLow, "middle");
            FillFingerByName(all, set.Ring, sLow, "ring");
            FillFingerByName(all, set.Little, sLow, "pinky", "little");
        }

        private static void FillFingerByName(Transform[] all, Transform[] dst, string sideLow, string tokenA, string tokenB = null)
        {
            string[] idxTags = { "1", "2", "3" };
            for (int k = 0; k < 3; k++)
            {
                if (dst[k] != null) continue;
                for (int i = 0; i < all.Length; i++)
                {
                    string n = all[i].name.ToLowerInvariant();
                    if (!n.Contains(sideLow)) continue;
                    bool matchesFinger = n.Contains(tokenA) || (!string.IsNullOrEmpty(tokenB) && n.Contains(tokenB));
                    if (!matchesFinger) continue;
                    if (n.EndsWith(idxTags[k]))
                    {
                        dst[k] = all[i];
                        break;
                    }
                }
            }
        }

        private static Transform FindBoneByTokens(Transform[] all, string sideLow, string boneToken, bool excludeFinger)
        {
            for (int i = 0; i < all.Length; i++)
            {
                string n = all[i].name.ToLowerInvariant();
                if (!n.Contains(sideLow) || !n.Contains(boneToken)) continue;
                if (excludeFinger && (n.Contains("thumb") || n.Contains("index") || n.Contains("middle") || n.Contains("ring") || n.Contains("pinky") || n.Contains("little")))
                {
                    continue;
                }
                return all[i];
            }
            return null;
        }

        private static void CaptureRestPose(ref HandBoneSet set)
        {
            CaptureChain(set.Thumb, set.RestThumb);
            CaptureChain(set.Index, set.RestIndex);
            CaptureChain(set.Middle, set.RestMiddle);
            CaptureChain(set.Ring, set.RestRing);
            CaptureChain(set.Little, set.RestLittle);
        }

        private static void CaptureChain(Transform[] bones, Quaternion[] rest)
        {
            for (int i = 0; i < 3; i++)
            {
                rest[i] = bones[i] != null ? bones[i].localRotation : Quaternion.identity;
            }
        }

        private void EnsureOpenPose()
        {
            if (_openPose == null)
            {
                _openPose = HandPoseData.CreateOpenRelaxedPose();
            }
        }
    }
}
