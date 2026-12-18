using FarmASU.Player;
using FarmASU.Tools;
using UnityEditor;
using UnityEngine;

namespace FarmASU.Editor
{
    /// <summary>
    /// Interactive Unity Editor Workflow for live five-finger gripping, thumb opposition,
    /// wrist alignment, and FP/TP attachment calibration without editing C# source code.
    /// Open via: Valley of Legacy > Tools > 5-Finger Grip & Pose Tuner
    /// </summary>
    public class ToolGripTuningWindow : EditorWindow
    {
        private ToolDefinition _selectedTool;
        private Vector2 _scroll;
        private bool _editOffhandPose;

        [MenuItem("Valley of Legacy/Tools/5-Finger Grip & Pose Tuner")]
        public static void OpenWindow()
        {
            ToolGripTuningWindow win = GetWindow<ToolGripTuningWindow>("5-Finger Grip Tuner");
            win.minSize = new Vector2(420f, 560f);
            win.Show();
        }

        private void OnEnable()
        {
            if (_selectedTool == null)
            {
                ToolDefinition[] all = Resources.LoadAll<ToolDefinition>("Game/Tools");
                if (all != null && all.Length > 0) _selectedTool = all[0];
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Custom Agricultural Tool — 5-Finger Grip & Pose Tuner", EditorStyles.boldLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                _selectedTool = (ToolDefinition)EditorGUILayout.ObjectField("Tool Definition", _selectedTool, typeof(ToolDefinition), false);
                if (GUILayout.Button("Setup / Refresh", GUILayout.Width(110f)))
                {
                    ToolSystemAssetSetup.SetupAllTools();
                }
            }

            if (_selectedTool == null)
            {
                EditorGUILayout.HelpBox("Select a ToolDefinition asset from Assets/Resources/Game/Tools/ (or click Setup / Refresh to generate all 4).", MessageType.Info);
                return;
            }

            // Live Play Mode controls so the artist can test FP & TP grips immediately while tuning!
            if (Application.isPlaying)
            {
                EditorGUILayout.Space(4);
                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    if (GUILayout.Button("Equip In Play Mode"))
                    {
                        ToolManager.EnsureOnPlayer()?.EquipTool(_selectedTool, instant: true);
                    }
                    if (GUILayout.Button("Toggle FP / TP [V]"))
                    {
                        PlayerCameraTarget cam = Object.FindAnyObjectByType<PlayerCameraTarget>();
                        if (cam != null) cam.ToggleFirstPerson();
                    }
                    if (GUILayout.Button("Unequip"))
                    {
                        ToolManager.EnsureOnPlayer()?.UnequipCurrentTool(instant: false);
                    }
                }
            }

            _scroll = EditorGUILayout.BeginScrollView(_scroll);
            Undo.RecordObject(_selectedTool, "Tune Tool Definition");

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("1. First-Person Attachment & Wrist", EditorStyles.boldLabel);
            _selectedTool.firstPersonAttach.localPosition = EditorGUILayout.Vector3Field("FP Position Offset", _selectedTool.firstPersonAttach.localPosition);
            _selectedTool.firstPersonAttach.localEulerAngles = EditorGUILayout.Vector3Field("FP Rotation Offset", _selectedTool.firstPersonAttach.localEulerAngles);
            _selectedTool.firstPersonWristOffset = EditorGUILayout.Vector3Field("FP Wrist Rotation", _selectedTool.firstPersonWristOffset);
            _selectedTool.firstPersonHandTargetPosition = EditorGUILayout.Vector3Field("FP Hand Target Pos", _selectedTool.firstPersonHandTargetPosition);
            _selectedTool.firstPersonHandTargetEuler = EditorGUILayout.Vector3Field("FP Hand Target Rot", _selectedTool.firstPersonHandTargetEuler);

            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("2. Third-Person Attachment, IK & Two-Handed", EditorStyles.boldLabel);
            _selectedTool.thirdPersonAttach.localPosition = EditorGUILayout.Vector3Field("TP Position Offset", _selectedTool.thirdPersonAttach.localPosition);
            _selectedTool.thirdPersonAttach.localEulerAngles = EditorGUILayout.Vector3Field("TP Rotation Offset", _selectedTool.thirdPersonAttach.localEulerAngles);
            _selectedTool.thirdPersonWristOffset = EditorGUILayout.Vector3Field("TP Wrist Rotation", _selectedTool.thirdPersonWristOffset);
            _selectedTool.thirdPersonHandIKOffset = EditorGUILayout.Vector3Field("TP Right Hand IK Offset", _selectedTool.thirdPersonHandIKOffset);
            _selectedTool.thirdPersonArmIKWeight = EditorGUILayout.Slider("TP Arm IK Weight", _selectedTool.thirdPersonArmIKWeight, 0f, 1f);
            _selectedTool.supportsTwoHandedGrip = EditorGUILayout.Toggle("Supports Two-Handed Grip", _selectedTool.supportsTwoHandedGrip);
            if (_selectedTool.supportsTwoHandedGrip)
            {
                _selectedTool.twoHandedOffhandWeight = EditorGUILayout.Slider("Offhand Grip Weight", _selectedTool.twoHandedOffhandWeight, 0f, 1f);
                _selectedTool.secondaryGripLocalPosition = EditorGUILayout.Vector3Field("Secondary Grip Point", _selectedTool.secondaryGripLocalPosition);
            }

            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("3. Anatomical Five-Finger Pose", EditorStyles.boldLabel);
                if (_selectedTool.supportsTwoHandedGrip)
                {
                    _editOffhandPose = GUILayout.Toggle(_editOffhandPose, _editOffhandPose ? "Editing: Left Offhand" : "Editing: Right Primary", "Button", GUILayout.Width(160f));
                }
                else
                {
                    _editOffhandPose = false;
                }
            }

            HandPoseData pose = _editOffhandPose ? _selectedTool.leftHandPose : _selectedTool.rightHandPose;
            if (pose != null)
            {
                Undo.RecordObject(pose, "Tune Hand Pose");
                pose.handleDiameterMeters = EditorGUILayout.Slider("Handle Diameter (m)", pose.handleDiameterMeters, 0.015f, 0.080f);
                pose.wristRotationOffset = EditorGUILayout.Vector3Field("Pose Wrist Offset", pose.wristRotationOffset);

                DrawThumbSection(ref pose.thumb);
                DrawFingerSection("Index Finger", ref pose.index);
                DrawFingerSection("Middle Finger", ref pose.middle);
                DrawFingerSection("Ring Finger", ref pose.ring);
                DrawFingerSection("Little Finger", ref pose.little);

                if (GUI.changed)
                {
                    EditorUtility.SetDirty(pose);
                }
            }
            else
            {
                EditorGUILayout.HelpBox("No HandPoseData assigned for this hand.", MessageType.Warning);
            }

            if (GUI.changed)
            {
                EditorUtility.SetDirty(_selectedTool);
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(6);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save Configuration Assets", GUILayout.Height(28f)))
                {
                    EditorUtility.SetDirty(_selectedTool);
                    if (_selectedTool.rightHandPose != null) EditorUtility.SetDirty(_selectedTool.rightHandPose);
                    if (_selectedTool.leftHandPose != null) EditorUtility.SetDirty(_selectedTool.leftHandPose);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[ToolGripTuningWindow] Saved grip configuration for {_selectedTool.displayName}.");
                }
                if (GUILayout.Button("Reset Pose To Calibrated Preset", GUILayout.Height(28f)))
                {
                    if (pose != null)
                    {
                        HandPoseData preset = HandPoseData.CreatePresetFor(_selectedTool.toolType, _editOffhandPose);
                        EditorUtility.CopySerialized(preset, pose);
                        DestroyImmediate(preset);
                        EditorUtility.SetDirty(pose);
                    }
                }
            }
        }

        private static void DrawThumbSection(ref ThumbJointPose thumb)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Thumb (Opposition + 3 Phalanges)", EditorStyles.boldLabel);
            thumb.oppositionAmount = EditorGUILayout.Slider("Opposition Amount", thumb.oppositionAmount, 0f, 1.5f);
            thumb.oppositionRotation = EditorGUILayout.Vector3Field("Opposition Rotation", thumb.oppositionRotation);
            thumb.curlAmount = EditorGUILayout.Slider("Curl Multiplier", thumb.curlAmount, 0f, 1.5f);
            thumb.proximalEuler = EditorGUILayout.Vector3Field("Proximal Euler", thumb.proximalEuler);
            thumb.intermediateEuler = EditorGUILayout.Vector3Field("Intermediate Euler", thumb.intermediateEuler);
            thumb.distalEuler = EditorGUILayout.Vector3Field("Distal Euler", thumb.distalEuler);
            thumb.individualOffset = EditorGUILayout.Vector3Field("Fine Offset", thumb.individualOffset);
            EditorGUILayout.EndVertical();
        }

        private static void DrawFingerSection(string title, ref FingerJointPose finger)
        {
            EditorGUILayout.Space(3);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            finger.curlAmount = EditorGUILayout.Slider("Curl Multiplier", finger.curlAmount, 0f, 1.5f);
            finger.spreadAmount = EditorGUILayout.Slider("Spread (Deg)", finger.spreadAmount, -25f, 25f);
            finger.proximalEuler = EditorGUILayout.Vector3Field("Proximal Euler", finger.proximalEuler);
            finger.intermediateEuler = EditorGUILayout.Vector3Field("Intermediate Euler", finger.intermediateEuler);
            finger.distalEuler = EditorGUILayout.Vector3Field("Distal Euler", finger.distalEuler);
            finger.individualOffset = EditorGUILayout.Vector3Field("Fine Offset", finger.individualOffset);
            EditorGUILayout.EndVertical();
        }
    }
}
