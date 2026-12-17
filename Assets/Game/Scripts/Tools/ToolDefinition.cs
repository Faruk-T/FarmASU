using System;
using UnityEngine;

namespace FarmASU.Tools
{
    [Serializable]
    public struct ToolTransformOffset
    {
        public Vector3 localPosition;
        public Vector3 localEulerAngles;
        public Vector3 localScale;

        public static ToolTransformOffset Identity => new ToolTransformOffset
        {
            localPosition = Vector3.zero,
            localEulerAngles = Vector3.zero,
            localScale = Vector3.one
        };
    }

    /// <summary>
    /// Universal ScriptableObject definition for any custom agricultural/survival tool.
    /// Stores identity, prefab, icon, FP & TP attachment transforms, anatomical 5-finger HandPoseData,
    /// wrist offsets, IK targets, optional two-handed grip settings, and animation timings.
    /// Adding future tools requires only creating a new ToolDefinition asset — zero C# rewrites!
    /// </summary>
    [CreateAssetMenu(fileName = "ToolDef_New", menuName = "Valley of Legacy/Tools/Tool Definition")]
    public class ToolDefinition : ScriptableObject
    {
        [Header("Identity & Inventory Link")]
        [Tooltip("Matches Valley of Legacy ItemDatabase item ID (e.g. 'scythe', 'axe', 'hoe', 'pickaxe').")]
        public string toolId = "axe";

        [Tooltip("Optional alias IDs mapped to this tool (e.g. 'sickle' -> 'scythe').")]
        public string[] aliasItemIds = Array.Empty<string>();

        public string displayName = "El Yapımı Balta";
        public ToolCategory category = ToolCategory.Woodcutting;
        public ToolType toolType = ToolType.Axe;

        [Header("Visuals & Prefab")]
        public GameObject toolPrefab;
        public Sprite toolIcon;

        [Header("Physical Handle Geometry (Meters, in Tool Local Space)")]
        [Tooltip("Measured outer radius of the handle at the primary grip zone.")]
        public float handleRadiusMeters = 0.0185f;

        [Tooltip("Primary right-hand grip origin on the handle (tool local space).")]
        public Vector3 primaryGripLocalPosition = Vector3.zero;

        [Tooltip("Optional secondary left-hand grip point along the shaft (for two-handed Axe/Hoe/Pickaxe).")]
        public Vector3 secondaryGripLocalPosition = new Vector3(0f, 0.24f, 0f);

        [Tooltip("Safe lower/upper Y bounds on handle clear of brass collar/ferrule/pommel.")]
        public Vector2 safeGripZoneY = new Vector2(-0.07f, 0.07f);

        [Header("First-Person Attachment & IK")]
        public ToolTransformOffset firstPersonAttach = ToolTransformOffset.Identity;
        public Vector3 firstPersonWristOffset = Vector3.zero;
        public Vector3 firstPersonHandTargetPosition = new Vector3(0.24f, -0.22f, 0.42f);
        public Vector3 firstPersonHandTargetEuler = new Vector3(12f, -14f, 8f);

        [Header("Third-Person Attachment & IK")]
        public ToolTransformOffset thirdPersonAttach = ToolTransformOffset.Identity;
        public Vector3 thirdPersonWristOffset = Vector3.zero;
        public Vector3 thirdPersonHandIKOffset = new Vector3(0.28f, 0.96f, 0.30f);
        public Vector3 thirdPersonHandIKEuler = Vector3.zero;
        [Range(0f, 1f)]
        public float thirdPersonArmIKWeight = 0.42f;

        [Header("Anatomical Five-Finger Grip Poses")]
        public HandPoseData rightHandPose;
        public bool supportsTwoHandedGrip;
        [Range(0f, 1f)]
        public float twoHandedOffhandWeight = 0.72f;
        public HandPoseData leftHandPose;

        [Header("Animation Clips & Transition Timings")]
        public AnimationClip pickupAnimation;
        public AnimationClip equipAnimation;
        public AnimationClip unequipAnimation;
        public AnimationClip idleHoldAnimation;

        [Range(0.10f, 1.0f)] public float equipDuration = 0.32f;
        [Range(0.10f, 1.0f)] public float unequipDuration = 0.24f;
        [Range(0.20f, 1.2f)] public float pickupReachDuration = 0.42f;
        [Range(0.08f, 0.6f)] public float fingerBlendDuration = 0.18f;

        public bool MatchesItemId(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            if (string.Equals(toolId, itemId, StringComparison.OrdinalIgnoreCase)) return true;
            if (aliasItemIds != null)
            {
                for (int i = 0; i < aliasItemIds.Length; i++)
                {
                    if (string.Equals(aliasItemIds[i], itemId, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>
        /// Builds a calibrated runtime ToolDefinition preset for any of the 4 custom Blender tools.
        /// Used by ToolSystemAssetSetup to author persistent ScriptableObject assets and as a resilient runtime fallback.
        /// </summary>
        public static ToolDefinition CreateCalibratedDefault(ToolType type, GameObject prefab = null, Sprite icon = null, HandPoseData rightPose = null, HandPoseData leftPose = null)
        {
            ToolDefinition def = CreateInstance<ToolDefinition>();
            def.toolType = type;
            def.toolPrefab = prefab;
            def.toolIcon = icon;
            def.rightHandPose = rightPose != null ? rightPose : HandPoseData.CreatePresetFor(type, isOffhand: false);

            switch (type)
            {
                case ToolType.Sickle:
                    def.toolId = "scythe";
                    def.aliasItemIds = new[] { "sickle", "orak" };
                    def.displayName = "Geleneksel Orak";
                    def.category = ToolCategory.Harvesting;
                    def.handleRadiusMeters = 0.0165f;
                    def.primaryGripLocalPosition = Vector3.zero;
                    def.safeGripZoneY = new Vector2(-0.045f, 0.045f);
                    // Blade curves naturally inward/forward clear of brass ferrule and pommel
                    def.firstPersonAttach = new ToolTransformOffset
                    {
                        localPosition = new Vector3(-0.012f, 0.008f, 0.004f),
                        localEulerAngles = new Vector3(14f, -72f, -8f),
                        localScale = Vector3.one
                    };
                    def.firstPersonHandTargetPosition = new Vector3(0.22f, -0.20f, 0.40f);
                    def.firstPersonHandTargetEuler = new Vector3(8f, -12f, 10f);
                    def.thirdPersonAttach = new ToolTransformOffset
                    {
                        localPosition = new Vector3(0f, 0f, 0f),
                        localEulerAngles = new Vector3(68f, -14f, -8f),
                        localScale = Vector3.one
                    };
                    def.thirdPersonHandIKOffset = new Vector3(0.28f, 0.94f, 0.28f);
                    def.thirdPersonArmIKWeight = 0.35f;
                    def.supportsTwoHandedGrip = false;
                    break;

                case ToolType.Axe:
                    def.toolId = "axe";
                    def.aliasItemIds = new[] { "balta" };
                    def.displayName = "El Yapımı Balta";
                    def.category = ToolCategory.Woodcutting;
                    def.handleRadiusMeters = 0.0185f;
                    def.primaryGripLocalPosition = Vector3.zero;
                    def.secondaryGripLocalPosition = new Vector3(0f, 0.16f, 0f);
                    def.safeGripZoneY = new Vector2(-0.08f, 0.08f);
                    def.firstPersonAttach = new ToolTransformOffset
                    {
                        localPosition = new Vector3(-0.014f, 0.006f, 0.005f),
                        localEulerAngles = new Vector3(28f, -18f, -6f),
                        localScale = Vector3.one
                    };
                    def.firstPersonHandTargetPosition = new Vector3(0.24f, -0.24f, 0.46f);
                    def.firstPersonHandTargetEuler = new Vector3(10f, -16f, 6f);
                    def.thirdPersonAttach = new ToolTransformOffset
                    {
                        localPosition = Vector3.zero,
                        localEulerAngles = new Vector3(52f, 0f, -6f),
                        localScale = Vector3.one
                    };
                    def.thirdPersonHandIKOffset = new Vector3(0.28f, 0.96f, 0.30f);
                    def.thirdPersonArmIKWeight = 0.40f;
                    def.supportsTwoHandedGrip = true;
                    def.twoHandedOffhandWeight = 0.0f; // 1H idle, 2H toggleable in Inspector or during heavy chop
                    def.leftHandPose = leftPose != null ? leftPose : HandPoseData.CreatePresetFor(type, isOffhand: true);
                    break;

                case ToolType.Hoe:
                    def.toolId = "hoe";
                    def.aliasItemIds = new[] { "capa", "çapa" };
                    def.displayName = "Geleneksel Çapa";
                    def.category = ToolCategory.Agricultural;
                    def.handleRadiusMeters = 0.0190f;
                    def.primaryGripLocalPosition = Vector3.zero;
                    def.secondaryGripLocalPosition = new Vector3(0f, 0.30f, 0f);
                    def.safeGripZoneY = new Vector2(-0.08f, 0.09f);
                    def.firstPersonAttach = new ToolTransformOffset
                    {
                        localPosition = new Vector3(-0.015f, 0.006f, 0.006f),
                        localEulerAngles = new Vector3(36f, -16f, -8f),
                        localScale = Vector3.one
                    };
                    def.firstPersonHandTargetPosition = new Vector3(0.26f, -0.27f, 0.48f);
                    def.firstPersonHandTargetEuler = new Vector3(14f, -18f, 8f);
                    def.thirdPersonAttach = new ToolTransformOffset
                    {
                        localPosition = Vector3.zero,
                        localEulerAngles = new Vector3(48f, 0f, -8f),
                        localScale = Vector3.one
                    };
                    def.thirdPersonHandIKOffset = new Vector3(0.27f, 0.96f, 0.34f);
                    def.thirdPersonArmIKWeight = 0.48f;
                    def.supportsTwoHandedGrip = true;
                    def.twoHandedOffhandWeight = 0.65f; // Long-shaft agricultural hoe supported naturally by left hand
                    def.leftHandPose = leftPose != null ? leftPose : HandPoseData.CreatePresetFor(type, isOffhand: true);
                    break;

                case ToolType.Pickaxe:
                    def.toolId = "pickaxe";
                    def.aliasItemIds = new[] { "kazma" };
                    def.displayName = "Çift Uçlu Kazma";
                    def.category = ToolCategory.Mining;
                    def.handleRadiusMeters = 0.0185f;
                    def.primaryGripLocalPosition = Vector3.zero;
                    def.secondaryGripLocalPosition = new Vector3(0f, 0.28f, 0f);
                    def.safeGripZoneY = new Vector2(-0.08f, 0.09f);
                    def.firstPersonAttach = new ToolTransformOffset
                    {
                        localPosition = new Vector3(-0.015f, 0.006f, 0.005f),
                        localEulerAngles = new Vector3(34f, -14f, -6f),
                        localScale = Vector3.one
                    };
                    def.firstPersonHandTargetPosition = new Vector3(0.26f, -0.26f, 0.48f);
                    def.firstPersonHandTargetEuler = new Vector3(12f, -16f, 6f);
                    def.thirdPersonAttach = new ToolTransformOffset
                    {
                        localPosition = Vector3.zero,
                        localEulerAngles = new Vector3(50f, 0f, -8f),
                        localScale = Vector3.one
                    };
                    def.thirdPersonHandIKOffset = new Vector3(0.27f, 0.96f, 0.34f);
                    def.thirdPersonArmIKWeight = 0.48f;
                    def.supportsTwoHandedGrip = true;
                    def.twoHandedOffhandWeight = 0.65f; // Heavy double-ended pickaxe supported naturally by left hand
                    def.leftHandPose = leftPose != null ? leftPose : HandPoseData.CreatePresetFor(type, isOffhand: true);
                    break;
            }

            return def;
        }
    }
}
