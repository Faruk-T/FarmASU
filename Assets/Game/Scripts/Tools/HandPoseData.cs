using System;
using UnityEngine;

namespace FarmASU.Tools
{
    public enum ToolCategory
    {
        Agricultural = 0,
        Woodcutting = 1,
        Mining = 2,
        Harvesting = 3
    }

    public enum ToolType
    {
        Sickle = 0,
        Axe = 1,
        Hoe = 2,
        Pickaxe = 3
    }

    [Serializable]
    public struct FingerJointPose
    {
        [Tooltip("Proximal phalanx base curl/spread angle in degrees (X=curl, Y=twist, Z=spread in canonical pose space).")]
        public Vector3 proximalEuler;

        [Tooltip("Intermediate (middle) phalanx bend angle in degrees.")]
        public Vector3 intermediateEuler;

        [Tooltip("Distal (fingertip) phalanx bend angle in degrees.")]
        public Vector3 distalEuler;

        [Range(0f, 1.5f)]
        [Tooltip("Master curl multiplier for quick Inspector tuning (1.0 = exact configured joint angles).")]
        public float curlAmount;

        [Range(-25f, 25f)]
        [Tooltip("Lateral finger spread / splay angle in degrees at the proximal knuckle.")]
        public float spreadAmount;

        [Tooltip("Additional per-finger fine offset applied at the proximal joint (degrees).")]
        public Vector3 individualOffset;

        public static FingerJointPose Create(
            float proxCurl,
            float interCurl,
            float distalCurl,
            float spread = 0f,
            float curlAmount = 1f)
        {
            return new FingerJointPose
            {
                proximalEuler = new Vector3(proxCurl, 0f, 0f),
                intermediateEuler = new Vector3(interCurl, 0f, 0f),
                distalEuler = new Vector3(distalCurl, 0f, 0f),
                curlAmount = curlAmount,
                spreadAmount = spread,
                individualOffset = Vector3.zero
            };
        }

        public static FingerJointPose Lerp(in FingerJointPose a, in FingerJointPose b, float t)
        {
            return new FingerJointPose
            {
                proximalEuler = Vector3.LerpUnclamped(a.proximalEuler, b.proximalEuler, t),
                intermediateEuler = Vector3.LerpUnclamped(a.intermediateEuler, b.intermediateEuler, t),
                distalEuler = Vector3.LerpUnclamped(a.distalEuler, b.distalEuler, t),
                curlAmount = Mathf.LerpUnclamped(a.curlAmount, b.curlAmount, t),
                spreadAmount = Mathf.LerpUnclamped(a.spreadAmount, b.spreadAmount, t),
                individualOffset = Vector3.LerpUnclamped(a.individualOffset, b.individualOffset, t)
            };
        }
    }

    [Serializable]
    public struct ThumbJointPose
    {
        [Tooltip("Carpometacarpal / proximal thumb joint angles in degrees.")]
        public Vector3 proximalEuler;

        [Tooltip("Metacarpophalangeal / intermediate thumb joint angles in degrees.")]
        public Vector3 intermediateEuler;

        [Tooltip("Interphalangeal / distal thumb tip bend angles in degrees.")]
        public Vector3 distalEuler;

        [Range(0f, 1.5f)]
        [Tooltip("Master thumb flexion multiplier.")]
        public float curlAmount;

        [Range(0f, 1.5f)]
        [Tooltip("Strength of thumb opposition rotating the thumb pad across the opposite side of the handle.")]
        public float oppositionAmount;

        [Tooltip("Euler rotation bringing the thumb into anatomical opposition against the handle.")]
        public Vector3 oppositionRotation;

        [Tooltip("Fine adjustment offset applied to the thumb base (degrees).")]
        public Vector3 individualOffset;

        public static ThumbJointPose Create(
            Vector3 oppositionRot,
            float proxCurl,
            float interCurl,
            float distalCurl,
            float opposition = 1f,
            float curl = 1f)
        {
            return new ThumbJointPose
            {
                proximalEuler = new Vector3(proxCurl, 0f, 0f),
                intermediateEuler = new Vector3(interCurl, 0f, 0f),
                distalEuler = new Vector3(distalCurl, 0f, 0f),
                curlAmount = curl,
                oppositionAmount = opposition,
                oppositionRotation = oppositionRot,
                individualOffset = Vector3.zero
            };
        }

        public static ThumbJointPose Lerp(in ThumbJointPose a, in ThumbJointPose b, float t)
        {
            return new ThumbJointPose
            {
                proximalEuler = Vector3.LerpUnclamped(a.proximalEuler, b.proximalEuler, t),
                intermediateEuler = Vector3.LerpUnclamped(a.intermediateEuler, b.intermediateEuler, t),
                distalEuler = Vector3.LerpUnclamped(a.distalEuler, b.distalEuler, t),
                curlAmount = Mathf.LerpUnclamped(a.curlAmount, b.curlAmount, t),
                oppositionAmount = Mathf.LerpUnclamped(a.oppositionAmount, b.oppositionAmount, t),
                oppositionRotation = Vector3.LerpUnclamped(a.oppositionRotation, b.oppositionRotation, t),
                individualOffset = Vector3.LerpUnclamped(a.individualOffset, b.individualOffset, t)
            };
        }
    }

    /// <summary>
    /// Reusable ScriptableObject storing an anatomical five-finger gripping pose for a single hand.
    /// Each finger (Thumb, Index, Middle, Ring, Little) has independent joint angles, curl, spread,
    /// and handle-diameter contact calibration so fingertips rest cleanly on the tool handle.
    /// </summary>
    [CreateAssetMenu(fileName = "HandPose_New", menuName = "Valley of Legacy/Tools/Hand Pose Data")]
    public class HandPoseData : ScriptableObject
    {
        [Header("Pose Identity & Geometry Validation")]
        public string poseId = "default_grip";

        [Tooltip("Actual outer handle diameter (meters) at the grip zone used to validate fingertip contact and avoid handle penetration.")]
        [Range(0.015f, 0.080f)]
        public float handleDiameterMeters = 0.038f;

        [Header("Anatomical Five-Finger Joint Configuration")]
        public ThumbJointPose thumb = ThumbJointPose.Create(new Vector3(32f, -24f, 24f), 22f, 34f, 38f);
        public FingerJointPose index = FingerJointPose.Create(62f, 70f, 48f, spread: 4f);
        public FingerJointPose middle = FingerJointPose.Create(66f, 74f, 52f, spread: 0f);
        public FingerJointPose ring = FingerJointPose.Create(70f, 78f, 54f, spread: -3f);
        public FingerJointPose little = FingerJointPose.Create(74f, 80f, 58f, spread: -6f);

        [Header("Palm & Wrist Alignment")]
        [Tooltip("Additional wrist Euler alignment offset (degrees) so the wrist aligns naturally with the wooden shaft.")]
        public Vector3 wristRotationOffset = Vector3.zero;

        [Tooltip("Palm-to-handle contact micro-offset (meters) in hand space.")]
        public Vector3 palmContactOffset = Vector3.zero;

        /// <summary>
        /// Creates a relaxed open empty-hand pose used when unequipped or reaching toward a tool before grip closure.
        /// </summary>
        public static HandPoseData CreateOpenRelaxedPose()
        {
            HandPoseData data = CreateInstance<HandPoseData>();
            data.poseId = "open_relaxed";
            data.handleDiameterMeters = 0.045f;
            data.thumb = ThumbJointPose.Create(new Vector3(6f, -6f, 4f), 8f, 10f, 8f, opposition: 0.2f, curl: 0.25f);
            data.index = FingerJointPose.Create(12f, 14f, 10f, spread: 3f, curlAmount: 1f);
            data.middle = FingerJointPose.Create(14f, 16f, 12f, spread: 0f, curlAmount: 1f);
            data.ring = FingerJointPose.Create(16f, 18f, 12f, spread: -2f, curlAmount: 1f);
            data.little = FingerJointPose.Create(18f, 20f, 14f, spread: -4f, curlAmount: 1f);
            data.wristRotationOffset = Vector3.zero;
            return data;
        }

        /// <summary>
        /// Creates an anatomically calibrated 5-finger grip pose tuned to the real measured handle dimensions
        /// of each of the four custom Blender agricultural tools.
        /// </summary>
        public static HandPoseData CreatePresetFor(ToolType toolType, bool isOffhand = false)
        {
            HandPoseData data = CreateInstance<HandPoseData>();
            switch (toolType)
            {
                case ToolType.Sickle:
                    // Narrow ergonomic walnut handle (measured diameter ~3.3cm) between brass pommel & ferrule:
                    // Deeper finger wrap with slightly extended index knuckle for blade-angle control & firm thumb opposition.
                    data.poseId = isOffhand ? "sickle_offhand" : "sickle_primary";
                    data.handleDiameterMeters = 0.033f;
                    data.thumb = ThumbJointPose.Create(new Vector3(36f, -26f, 26f), 26f, 38f, 42f, opposition: 1.05f, curl: 1.0f);
                    data.index = FingerJointPose.Create(64f, 76f, 54f, spread: 5f);
                    data.middle = FingerJointPose.Create(70f, 80f, 56f, spread: 1f);
                    data.ring = FingerJointPose.Create(74f, 82f, 58f, spread: -3f);
                    data.little = FingerJointPose.Create(78f, 84f, 60f, spread: -6f);
                    data.wristRotationOffset = new Vector3(-6f, 4f, -8f);
                    break;

                case ToolType.Axe:
                    // Hand-forged walnut axe leather-wrapped grip (measured diameter ~3.6cm):
                    // Firm power grip; index slightly braced forward for chop control, pinky locked around bottom swell.
                    data.poseId = isOffhand ? "axe_offhand" : "axe_primary";
                    data.handleDiameterMeters = 0.036f;
                    data.thumb = ThumbJointPose.Create(new Vector3(34f, -24f, 24f), 24f, 36f, 40f, opposition: 1.0f, curl: 1.0f);
                    data.index = FingerJointPose.Create(60f, 72f, 50f, spread: 4f);
                    data.middle = FingerJointPose.Create(66f, 76f, 54f, spread: 0f);
                    data.ring = FingerJointPose.Create(70f, 78f, 56f, spread: -3f);
                    data.little = FingerJointPose.Create(74f, 80f, 58f, spread: -6f);
                    data.wristRotationOffset = new Vector3(-10f, 6f, -4f);
                    break;

                case ToolType.Hoe:
                    // Agricultural hoe leather-stitched shaft (measured diameter ~3.8cm):
                    // Slightly wider shaft diameter -> slightly more open proximal/intermediate wrap so fingertips
                    // sit cleanly on the leather wrap without intersecting the wood or upper brass sleeve.
                    data.poseId = isOffhand ? "hoe_offhand" : "hoe_primary";
                    data.handleDiameterMeters = 0.038f;
                    data.thumb = ThumbJointPose.Create(new Vector3(30f, -22f, 22f), 20f, 32f, 36f, opposition: 0.96f, curl: 1.0f);
                    data.index = FingerJointPose.Create(58f, 68f, 46f, spread: 4f);
                    data.middle = FingerJointPose.Create(62f, 72f, 50f, spread: 0f);
                    data.ring = FingerJointPose.Create(66f, 74f, 52f, spread: -2f);
                    data.little = FingerJointPose.Create(70f, 76f, 54f, spread: -5f);
                    data.wristRotationOffset = new Vector3(-8f, 4f, -6f);
                    break;

                case ToolType.Pickaxe:
                    // Double-ended mining pickaxe leather-wrapped shaft (measured diameter ~3.7cm):
                    // Heavy-duty firm wrap with strong thumb lock across middle phalanx for impact stability.
                    data.poseId = isOffhand ? "pickaxe_offhand" : "pickaxe_primary";
                    data.handleDiameterMeters = 0.037f;
                    data.thumb = ThumbJointPose.Create(new Vector3(34f, -25f, 24f), 22f, 35f, 38f, opposition: 1.02f, curl: 1.0f);
                    data.index = FingerJointPose.Create(60f, 70f, 48f, spread: 4f);
                    data.middle = FingerJointPose.Create(65f, 74f, 52f, spread: 0f);
                    data.ring = FingerJointPose.Create(69f, 76f, 54f, spread: -3f);
                    data.little = FingerJointPose.Create(73f, 78f, 56f, spread: -6f);
                    data.wristRotationOffset = new Vector3(-12f, 5f, -5f);
                    break;
            }
            return data;
        }
    }
}
