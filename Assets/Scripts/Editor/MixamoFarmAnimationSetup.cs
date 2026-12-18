#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Automatically imports all Mixamo farming FBX animations under Assets/Art/Characters/Animation/
    /// as Unity Humanoid with locked in-place root motion, and wires a clean "FarmActions" layer
    /// into Assets/Art/Characters/PlayerAnimator.controller so PlayerActionAnimationController
    /// plays genuine motion-captured animations with zero manual setup!
    /// </summary>
    [InitializeOnLoad]
    public sealed class MixamoFarmAnimationSetup : AssetPostprocessor
    {
        private const string AnimFolder = "Assets/Art/Characters/Animation";
        private const string ControllerPath = "Assets/Art/Characters/PlayerAnimator.controller";
        private const string ActionLayerName = "FarmActions";

        private static readonly (string StateName, string FileName, float Speed, bool Loop)[] ClipMappings =
        {
            ("Action_HoeTill",       "Ch49_nonPBR@Digging.fbx",                        1.30f, true),
            ("Action_ChopOrMine",    "Ch49_nonPBR@Standing Melee Attack Downward.fbx", 1.65f, false),
            ("Action_WaterPour",     "watering.fbx",                                   1.35f, false),
            ("Action_SickleHarvest", "pull plant.fbx",                                 1.50f, false),
            ("Action_PlantSeeds",    "dig and plant seeds.fbx",                        1.65f, false),
            ("Action_PickFruit",     "pick fruit.fbx",                                 1.45f, false),
            ("Action_CowMilking",    "cow milking.fbx",                                1.35f, false),
            ("Action_PlantTree",     "plant tree.fbx",                                 1.50f, false),
            ("Action_KneelRest",     "kneeling idle.fbx",                              1.00f, true),
            ("Action_RepairWork",    "Ch49_nonPBR@Working On Device.fbx",              1.35f, false),
            ("Action_ChaseWolfShoo", "Ch49_nonPBR@Yelling.fbx",                        1.30f, false),
            ("Action_RingBell",      "Ch49_nonPBR@Waving.fbx",                         1.35f, false),
            ("Action_Talking",       "Ch49_nonPBR@Talking.fbx",                        1.15f, false)
        };

        static MixamoFarmAnimationSetup()
        {
            EditorApplication.delayCall += SyncIfNeededOnLoad;
        }

        private void OnPreprocessModel()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string norm = assetPath.Replace('\\', '/');
            if (!norm.StartsWith(AnimFolder + "/", StringComparison.OrdinalIgnoreCase)) return;
            if (!norm.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) return;

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null) return;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importBlendShapes = false;
            importer.importCameras = false;
            importer.importLights = false;
        }

        private void OnPreprocessAnimation()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string norm = assetPath.Replace('\\', '/');
            if (!norm.StartsWith(AnimFolder + "/", StringComparison.OrdinalIgnoreCase)) return;

            ModelImporter importer = assetImporter as ModelImporter;
            if (importer == null) return;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }
            if (clips == null || clips.Length == 0) return;

            string fileName = Path.GetFileName(norm);
            bool shouldLoop = false;
            for (int m = 0; m < ClipMappings.Length; m++)
            {
                if (string.Equals(fileName, ClipMappings[m].FileName, StringComparison.OrdinalIgnoreCase))
                {
                    shouldLoop = ClipMappings[m].Loop;
                    break;
                }
            }

            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].lockRootPositionXZ = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootRotation = true;
                clips[i].keepOriginalPositionXZ = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].loopTime = shouldLoop;
                clips[i].loopPose = shouldLoop;
            }
            importer.clipAnimations = clips;
        }

        private static void SyncIfNeededOnLoad()
        {
            if (Application.isPlaying) return;
            if (!AssetDatabase.IsValidFolder(AnimFolder)) return;

            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) return;

            // Check if FarmActions layer already exists and has clips assigned
            for (int i = 0; i < controller.layers.Length; i++)
            {
                if (controller.layers[i].name == ActionLayerName)
                {
                    AnimatorStateMachine sm = controller.layers[i].stateMachine;
                    if (sm != null && sm.states.Length >= ClipMappings.Length)
                    {
                        bool allHaveMotion = true;
                        for (int s = 0; s < sm.states.Length; s++)
                        {
                            if (sm.states[s].state.name.StartsWith("Action_") && sm.states[s].state.motion == null)
                            {
                                allHaveMotion = false;
                                break;
                            }
                        }
                        if (allHaveMotion) return;
                    }
                }
            }

            SyncMixamoAnimationsIntoPlayerController();
        }

        [MenuItem("Valley of Legacy/Animations/Sync Mixamo Farming Animations")]
        public static void SyncMixamoAnimationsIntoPlayerController()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
            {
                Debug.LogWarning($"[MixamoFarmAnimationSetup] PlayerAnimator not found at {ControllerPath}");
                return;
            }

            // 1. Ensure every mapped FBX is imported as Humanoid
            for (int i = 0; i < ClipMappings.Length; i++)
            {
                string fbxPath = $"{AnimFolder}/{ClipMappings[i].FileName}";
                ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
                if (importer == null) continue;

                if (importer.animationType != ModelImporterAnimationType.Human)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.materialImportMode = ModelImporterMaterialImportMode.None;
                    importer.SaveAndReimport();
                }
            }

            // 2. Find or create the dedicated "FarmActions" layer (defaultWeight = 0 so locomotion is untouched)
            int layerIndex = -1;
            for (int i = 0; i < controller.layers.Length; i++)
            {
                if (controller.layers[i].name == ActionLayerName)
                {
                    layerIndex = i;
                    break;
                }
            }

            if (layerIndex < 0)
            {
                controller.AddLayer(ActionLayerName);
                layerIndex = controller.layers.Length - 1;
            }

            AnimatorControllerLayer[] layers = controller.layers;
            AnimatorControllerLayer actionLayer = layers[layerIndex];
            actionLayer.defaultWeight = 0f;
            actionLayer.blendingMode = AnimatorLayerBlendingMode.Override;
            AnimatorStateMachine sm = actionLayer.stateMachine;

            // Ensure empty default Idle state
            AnimatorState idleState = FindState(sm, "Action_Idle");
            if (idleState == null)
            {
                idleState = sm.AddState("Action_Idle", new Vector3(240f, 40f, 0f));
            }
            sm.defaultState = idleState;

            // 3. Create/update each real Mixamo clip state
            int boundCount = 0;
            for (int i = 0; i < ClipMappings.Length; i++)
            {
                var map = ClipMappings[i];
                string fbxPath = $"{AnimFolder}/{map.FileName}";
                AnimationClip clip = LoadFirstAnimationClip(fbxPath);
                if (clip == null)
                {
                    Debug.LogWarning($"[MixamoFarmAnimationSetup] Clip not found in {fbxPath}");
                    continue;
                }

                AnimatorState state = FindState(sm, map.StateName);
                if (state == null)
                {
                    state = sm.AddState(map.StateName, new Vector3(520f, 40f + i * 64f, 0f));
                }
                state.motion = clip;
                state.speed = map.Speed;
                state.writeDefaultValues = true;
                boundCount++;
            }

            layers[layerIndex] = actionLayer;
            controller.layers = layers;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();

            Debug.Log($"[MixamoFarmAnimationSetup] Synced {boundCount}/{ClipMappings.Length} Mixamo Humanoid animations into {ControllerPath} (Layer: {ActionLayerName}).");
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            if (sm == null) return null;
            ChildAnimatorState[] states = sm.states;
            for (int i = 0; i < states.Length; i++)
            {
                if (states[i].state != null && states[i].state.name == name)
                {
                    return states[i].state;
                }
            }
            return null;
        }

        private static AnimationClip LoadFirstAnimationClip(string fbxPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            if (assets == null) return null;
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    return clip;
                }
            }
            return null;
        }
    }
}
#endif
