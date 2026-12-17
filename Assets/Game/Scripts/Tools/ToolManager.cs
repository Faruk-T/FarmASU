using System.Collections.Generic;
using FarmASU.Inventory;
using FarmASU.Player;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Tools
{
    /// <summary>
    /// Authoritative Universal Tool Equipment Manager for FarmASU.
    /// Integrates seamlessly with existing HotbarController, InventoryController, PlayerHeldItemHandler,
    /// PlayerController, PlayerCameraTarget, and PlayerActionAnimationController without replacing them.
    ///
    /// Responsibilities:
    /// - Single authoritative equipped ToolDefinition state shared between First-Person and Third-Person.
    /// - Drives 5-finger anatomical grip poses on BOTH Third-Person Peasant Man (67-bone Humanoid)
    ///   and First-Person FP_FarmerArms (35-bone viewmodel).
    /// - Smooth reach -> grip-close -> attach -> equip -> switch -> unequip transitions (zero snapping/teleporting).
    /// - Two-handed arm IK support for long-shaft tools (Hoe, Pickaxe, optional 2H Axe).
    /// </summary>
    [DefaultExecutionOrder(80)]
    public class ToolManager : MonoBehaviour
    {
        private const string DefinitionsResourceFolder = "Game/Tools";

        public static ToolManager Instance { get; private set; }

        [Header("Registered Tool Definitions (Auto-loaded from Resources/Game/Tools)")]
        [SerializeField] private List<ToolDefinition> _toolDefinitions = new List<ToolDefinition>();

        private HotbarController _hotbar;
        private InventoryController _inventory;
        private ItemDatabase _itemDatabase;
        private PlayerController _playerController;
        private PlayerCameraTarget _cameraTarget;
        private PlayerHeldItemHandler _legacyHeldHandler;
        private PlayerActionAnimationController _actionAnimController;
        private Animator _tpAnimator;

        private HandPoseController _tpHandPose;
        private ToolIKController _tpArmIK;
        private ToolAnimationController _toolAnim;
        private FirstPersonArmsController _fpArms;
        private ToolCameraSynchronizer _cameraSync;

        private Transform _tpToolMount;
        private ToolController _activeTpToolVisual;
        private ToolDefinition _equippedTool;
        private ToolDefinition _pendingSwitchTool;
        private ToolPickup _activeWorldPickup;
        private bool _hidingLegacyHeldItem;
        private bool _isInitialized;

        public ToolDefinition EquippedTool => _equippedTool;
        public IReadOnlyList<ToolDefinition> ToolDefinitions => _toolDefinitions;
        public HandPoseController ThirdPersonHandPose => _tpHandPose;
        public FirstPersonArmsController FirstPersonArms => _fpArms;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrapOnPlayer()
        {
            EnsureOnPlayer();
        }

        public static ToolManager EnsureOnPlayer()
        {
            if (Instance != null) return Instance;

            ToolManager existing = FindAnyObjectByType<ToolManager>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return null;

            ToolManager mgr = pc.gameObject.AddComponent<ToolManager>();
            return mgr;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            InitializeSystem();
        }

        private void Start()
        {
            InitializeSystem();
            BindHotbar();
            SyncFromCurrentHotbarSlot(instant: true);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_hotbar != null) _hotbar.OnSelectedSlotChanged -= HandleHotbarSlotChanged;
            if (_toolAnim != null)
            {
                _toolAnim.OnPickupAttachMoment -= HandlePickupAttachMoment;
                _toolAnim.OnSwitchSwapMoment -= HandleSwitchSwapMoment;
                _toolAnim.OnUnequipFinished -= HandleUnequipFinished;
            }
        }

        private void Update()
        {
            if (_hotbar == null)
            {
                BindHotbar();
            }

            if (_toolAnim != null)
            {
                _toolAnim.Tick(Time.deltaTime);
            }
        }

        private void LateUpdate()
        {
            if (!_isInitialized) return;

            bool inVehicle = _playerController != null && _playerController.IsInVehicle;
            if (inVehicle)
            {
                if (_cameraSync != null)
                {
                    _cameraSync.SetAuthoritativeState(_equippedTool, _activeTpToolVisual, suppressedForVehicle: true);
                }
                return;
            }

            if (_cameraSync != null)
            {
                _cameraSync.SyncEachFrame();
            }

            bool isFirstPerson = _cameraSync != null && _cameraSync.IsFirstPerson;
            float raiseW = _toolAnim != null ? _toolAnim.EquipRaiseWeight : 1f;
            float gripW = _toolAnim != null ? _toolAnim.FingerGripWeight : (_equippedTool != null ? 1f : 0f);
            float reachW = _toolAnim != null ? _toolAnim.PickupReachWeight : 0f;

            bool playingFullBodySwing = _actionAnimController != null && _actionAnimController.IsPlayingAction;

            // 1. Third-Person Presentation (Peasant Man 67-bone 5-finger Humanoid)
            if (!isFirstPerson)
            {
                UpdateThirdPersonPresentation(raiseW, gripW, reachW, playingFullBodySwing);
            }
            // 2. First-Person Presentation (35-bone 5-finger FP_FarmerArms)
            else if (_fpArms != null && _equippedTool != null)
            {
                float moveSpeed = _playerController != null ? _playerController.CurrentSpeed : 0f;
                bool grounded = _playerController == null || _playerController.IsGrounded;
                _fpArms.UpdatePresentationLate(Time.deltaTime, raiseW, gripW, moveSpeed, grounded);
            }
        }

        private void InitializeSystem()
        {
            if (_isInitialized) return;
            _isInitialized = true;

            _playerController = GetComponent<PlayerController>();
            _legacyHeldHandler = GetComponent<PlayerHeldItemHandler>();
            _actionAnimController = GetComponent<PlayerActionAnimationController>();
            _inventory = GetComponent<InventoryController>() ?? FindAnyObjectByType<InventoryController>();
            _cameraTarget = GetComponentInChildren<PlayerCameraTarget>() ?? FindAnyObjectByType<PlayerCameraTarget>();
            _tpAnimator = GetComponentInChildren<Animator>();

            LoadToolDefinitions();

            // Setup modular animation, IK, hand-pose, FP viewmodel, and camera-sync components
            _tpHandPose = GetComponent<HandPoseController>() ?? gameObject.AddComponent<HandPoseController>();
            _tpHandPose.BindSkeleton(transform, _tpAnimator, HandRigAxisProfile.MixamoHumanoid);

            _tpArmIK = GetComponent<ToolIKController>() ?? gameObject.AddComponent<ToolIKController>();
            _tpArmIK.BindToAnimator(_tpAnimator);

            _toolAnim = GetComponent<ToolAnimationController>() ?? gameObject.AddComponent<ToolAnimationController>();
            _toolAnim.OnPickupAttachMoment += HandlePickupAttachMoment;
            _toolAnim.OnSwitchSwapMoment += HandleSwitchSwapMoment;
            _toolAnim.OnUnequipFinished += HandleUnequipFinished;

            _fpArms = GetComponent<FirstPersonArmsController>() ?? gameObject.AddComponent<FirstPersonArmsController>();
            _cameraSync = GetComponent<ToolCameraSynchronizer>() ?? gameObject.AddComponent<ToolCameraSynchronizer>();
            _cameraSync.Initialize(_cameraTarget, _fpArms);

            // Scale-(1,1,1) TP tool mount child directly under Player (immune to Peasant Man 0.01 bone scale!)
            Transform existingMount = transform.Find("CustomTool_TP_Mount");
            if (existingMount != null)
            {
                _tpToolMount = existingMount;
            }
            else
            {
                GameObject mGo = new GameObject("CustomTool_TP_Mount");
                mGo.transform.SetParent(transform, false);
                _tpToolMount = mGo.transform;
            }
            _tpToolMount.localScale = Vector3.one;
        }

        private void LoadToolDefinitions()
        {
            ToolDefinition[] loaded = Resources.LoadAll<ToolDefinition>(DefinitionsResourceFolder);
            if (loaded != null && loaded.Length > 0)
            {
                for (int i = 0; i < loaded.Length; i++)
                {
                    if (loaded[i] != null && !_toolDefinitions.Contains(loaded[i]))
                    {
                        _toolDefinitions.Add(loaded[i]);
                    }
                }
            }
        }

        public ToolDefinition FindDefinitionByItemId(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            for (int i = 0; i < _toolDefinitions.Count; i++)
            {
                if (_toolDefinitions[i] != null && _toolDefinitions[i].MatchesItemId(itemId))
                {
                    return _toolDefinitions[i];
                }
            }
            return null;
        }

        public ToolDefinition FindDefinitionByType(ToolType type)
        {
            for (int i = 0; i < _toolDefinitions.Count; i++)
            {
                if (_toolDefinitions[i] != null && _toolDefinitions[i].toolType == type)
                {
                    return _toolDefinitions[i];
                }
            }
            return null;
        }

        /// <summary>
        /// Smoothly equips a tool by definition (with unequip -> swap -> equip transition when switching).
        /// </summary>
        public void EquipTool(ToolDefinition newTool, bool instant = false)
        {
            if (newTool == null)
            {
                UnequipCurrentTool(instant);
                return;
            }

            if (_equippedTool == newTool && _activeTpToolVisual != null)
            {
                return;
            }

            if (instant || _equippedTool == null)
            {
                _pendingSwitchTool = null;
                ApplyEquippedToolNow(newTool);
                if (instant)
                {
                    _toolAnim?.BeginEquip(0.01f);
                    _tpHandPose?.SnapClosure(1f, newTool.supportsTwoHandedGrip ? newTool.twoHandedOffhandWeight : 0f);
                }
                else
                {
                    _toolAnim?.BeginEquip(newTool.equipDuration);
                }
            }
            else
            {
                // Smooth switch out old tool, swap at lowest point, then raise new tool!
                _pendingSwitchTool = newTool;
                _toolAnim?.BeginSwitchOut(_equippedTool.unequipDuration);
            }
        }

        public void UnequipCurrentTool(bool instant = false)
        {
            _pendingSwitchTool = null;
            if (_equippedTool == null)
            {
                SetLegacyHeldOverride(suppressLegacy: false);
                return;
            }

            if (instant)
            {
                ClearEquippedVisuals();
                _toolAnim?.ForceEmptyIdle();
                SetLegacyHeldOverride(suppressLegacy: false);
            }
            else
            {
                _toolAnim?.BeginUnequip(_equippedTool.unequipDuration);
            }
        }

        /// <summary>
        /// Initiates the realistic physical world pickup sequence (Reach -> Close 5 Fingers -> Attach -> Equip).
        /// </summary>
        public void BeginWorldPickup(ToolPickup pickup)
        {
            if (pickup == null) return;
            if (_activeWorldPickup != null) return;

            _activeWorldPickup = pickup;
            ToolDefinition def = pickup.Definition != null ? pickup.Definition : FindDefinitionByType(pickup.FallbackToolType);
            float reachDur = def != null ? def.pickupReachDuration : 0.42f;
            _toolAnim?.BeginPickupReach(reachDur);
        }

        private void HandlePickupAttachMoment()
        {
            if (_activeWorldPickup == null) return;

            ToolPickup pickup = _activeWorldPickup;
            _activeWorldPickup = null;

            ToolDefinition def = pickup.Definition != null ? pickup.Definition : FindDefinitionByType(pickup.FallbackToolType);
            if (def == null)
            {
                pickup.CancelPickup();
                return;
            }

            // Add tool into existing Valley of Legacy InventoryController (never replaces existing inventory!)
            ResolveItemDatabase();
            if (_inventory != null && _itemDatabase != null)
            {
                ItemDefinition itemDef = _itemDatabase.GetItem(def.toolId);
                if (itemDef != null && !_inventory.HasItem(def.toolId, 1))
                {
                    _inventory.TryAddItem(itemDef, 1);
                }
            }

            pickup.CompletePickupRemoval();
            ApplyEquippedToolNow(def);
            ToastNotificationUI.Show($"Alındı: {def.displayName}", ToastType.Success, def.toolIcon);
        }

        private void HandleSwitchSwapMoment()
        {
            if (_pendingSwitchTool != null)
            {
                ToolDefinition next = _pendingSwitchTool;
                _pendingSwitchTool = null;
                ApplyEquippedToolNow(next);
                _toolAnim?.BeginEquip(next.equipDuration);
            }
            else
            {
                ClearEquippedVisuals();
                SetLegacyHeldOverride(suppressLegacy: false);
            }
        }

        private void HandleUnequipFinished()
        {
            ClearEquippedVisuals();
            SetLegacyHeldOverride(suppressLegacy: false);
        }

        private void ApplyEquippedToolNow(ToolDefinition def)
        {
            ClearEquippedVisuals();
            _equippedTool = def;

            if (def == null || def.toolPrefab == null)
            {
                SetLegacyHeldOverride(suppressLegacy: false);
                return;
            }

            // Suppress legacy primitive tool mesh ONLY while our high-detail custom tool is active
            SetLegacyHeldOverride(suppressLegacy: true);

            GameObject tpGo = Instantiate(def.toolPrefab, _tpToolMount, false);
            tpGo.name = $"TP_Tool_{def.toolType}";
            tpGo.transform.localPosition = Vector3.zero;
            tpGo.transform.localRotation = Quaternion.identity;
            tpGo.transform.localScale = Vector3.one;

            _activeTpToolVisual = tpGo.GetComponent<ToolController>();
            if (_activeTpToolVisual == null) _activeTpToolVisual = tpGo.AddComponent<ToolController>();
            _activeTpToolVisual.Initialize(def, equippedVisual: true);

            bool inVehicle = _playerController != null && _playerController.IsInVehicle;
            _cameraSync?.SetAuthoritativeState(_equippedTool, _activeTpToolVisual, inVehicle);
        }

        private void ClearEquippedVisuals()
        {
            if (_activeTpToolVisual != null)
            {
                Destroy(_activeTpToolVisual.gameObject);
                _activeTpToolVisual = null;
            }
            _equippedTool = null;
            _cameraSync?.SetAuthoritativeState(null, null, suppressedForVehicle: false);
        }

        private void UpdateThirdPersonPresentation(float raiseW, float gripW, float reachW, bool playingFullBodySwing)
        {
            if (_tpHandPose == null || _tpArmIK == null) return;

            // 1. Optional Reach-to-Pickup IK (while approaching & grabbing world ToolPickup)
            if (reachW > 0.01f && _activeWorldPickup != null)
            {
                Vector3 reachTarget = _activeWorldPickup.WorldGripTargetPosition;
                Vector3 elbowHint = transform.position + transform.right * 0.45f + Vector3.up * 0.88f - transform.forward * 0.15f;
                _tpArmIK.SolveRightArm(reachTarget, elbowHint, reachW * 0.92f);

                ToolDefinition pickupDef = _activeWorldPickup.Definition ?? FindDefinitionByType(_activeWorldPickup.FallbackToolType);
                _tpHandPose.ApplyToolPose(pickupDef, gripW, 0f, 0.14f);
                _tpHandPose.EvaluateLateUpdate(Time.deltaTime);
                return;
            }

            if (_equippedTool == null || _activeTpToolVisual == null)
            {
                _tpHandPose.ApplyToolPose(null, 0f, 0f, 0.18f);
                _tpHandPose.EvaluateLateUpdate(Time.deltaTime);
                return;
            }

            // 2. Subtle natural right-arm carry IK (yields completely during full-body Mixamo swing clips!)
            float ikScale = playingFullBodySwing ? 0f : (_equippedTool.thirdPersonArmIKWeight * raiseW);
            if (ikScale > 0.01f)
            {
                // Reduce arm stiffness slightly while sprinting so arm swings organically with locomotion
                float moveFactor = _playerController != null ? Mathf.Clamp01(_playerController.CurrentSpeed / 4.5f) : 0f;
                float effectiveW = ikScale * Mathf.Lerp(1f, 0.55f, moveFactor);

                Vector3 rightTarget = transform.TransformPoint(_equippedTool.thirdPersonHandIKOffset);
                Vector3 rightElbow = transform.position + transform.right * 0.48f + Vector3.up * 0.92f - transform.forward * 0.18f;
                _tpArmIK.SolveRightArm(rightTarget, rightElbow, effectiveW);
            }

            // 3. Apply anatomical 5-finger wrap around the handle on Peasant Man's right hand!
            bool useTwoHand = !playingFullBodySwing && _equippedTool.supportsTwoHandedGrip && _equippedTool.twoHandedOffhandWeight > 0.05f;
            float leftGrip = useTwoHand ? (gripW * _equippedTool.twoHandedOffhandWeight) : 0f;

            _tpHandPose.ApplyToolPose(_equippedTool, gripW, leftGrip, _equippedTool.fingerBlendDuration);
            _tpHandPose.EvaluateLateUpdate(Time.deltaTime);

            // 4. Seat the TP tool handle directly inside the live 5-finger palm pocket (zero floating!)
            AlignTpToolToPalm(raiseW);

            // 5. Optional Two-Handed Left-Arm IK onto SecondaryGripPoint along the shaft
            if (useTwoHand && _activeTpToolVisual.GripController != null &&
                _activeTpToolVisual.GripController.TryGetSecondaryGripWorldPos(out Vector3 secGripWorld))
            {
                Vector3 leftElbow = transform.position - transform.right * 0.45f + Vector3.up * 0.90f - transform.forward * 0.15f;
                _tpArmIK.SolveLeftArm(secGripWorld, leftElbow, _equippedTool.twoHandedOffhandWeight * raiseW);
            }
        }

        private void AlignTpToolToPalm(float raiseW)
        {
            if (_tpToolMount == null || _equippedTool == null || _tpHandPose == null) return;

            if (_tpHandPose.TryComputeRightPalmCenterWorld(out Vector3 palmWorld, out Quaternion _))
            {
                Transform rightHand = _tpArmIK.RightHandBone;
                Transform lowerArm = _tpArmIK.RightLowerArmBone;
                Vector3 armDownDir = (rightHand != null && lowerArm != null && (rightHand.position - lowerArm.position).sqrMagnitude > 0.0004f)
                    ? (rightHand.position - lowerArm.position).normalized
                    : -transform.up;

                Vector3 gripFwd = Vector3.ProjectOnPlane(transform.forward, armDownDir);
                if (gripFwd.sqrMagnitude < 0.01f) gripFwd = transform.forward;
                gripFwd.Normalize();

                Quaternion basisRot = Quaternion.LookRotation(gripFwd, -armDownDir);
                ToolTransformOffset cfg = _equippedTool.thirdPersonAttach;

                _tpToolMount.position = palmWorld + basisRot * cfg.localPosition;
                Quaternion targetRot = basisRot * Quaternion.Euler(cfg.localEulerAngles + _equippedTool.thirdPersonWristOffset);
                _tpToolMount.rotation = targetRot;
                _tpToolMount.localScale = cfg.localScale == Vector3.zero ? Vector3.one : cfg.localScale;
            }
        }

        private void BindHotbar()
        {
            if (_hotbar == null) _hotbar = FindAnyObjectByType<HotbarController>();
            if (_hotbar == null) return;

            _hotbar.OnSelectedSlotChanged -= HandleHotbarSlotChanged;
            _hotbar.OnSelectedSlotChanged += HandleHotbarSlotChanged;
        }

        private void HandleHotbarSlotChanged(int slotIndex, InventorySlot slot, ItemDefinition itemDef)
        {
            if (slot.IsEmpty || itemDef == null)
            {
                UnequipCurrentTool(instant: false);
                return;
            }

            ToolDefinition matched = FindDefinitionByItemId(itemDef.Id);
            if (matched != null)
            {
                EquipTool(matched, instant: false);
            }
            else
            {
                UnequipCurrentTool(instant: true);
            }
        }

        private void SyncFromCurrentHotbarSlot(bool instant)
        {
            if (_hotbar == null) return;
            var (slot, itemDef) = _hotbar.GetSelectedItem();
            if (slot.IsEmpty || itemDef == null)
            {
                UnequipCurrentTool(instant);
                return;
            }

            ToolDefinition matched = FindDefinitionByItemId(itemDef.Id);
            if (matched != null)
            {
                EquipTool(matched, instant);
            }
        }

        private void SetLegacyHeldOverride(bool suppressLegacy)
        {
            if (_legacyHeldHandler == null) return;
            if (_hidingLegacyHeldItem == suppressLegacy) return;
            _hidingLegacyHeldItem = suppressLegacy;
            _legacyHeldHandler.SetHeldVisualVisible(!suppressLegacy);
        }

        private void ResolveItemDatabase()
        {
            if (_itemDatabase != null) return;
            if (_hotbar != null && _hotbar.ItemDatabase != null) _itemDatabase = _hotbar.ItemDatabase;
            if (_itemDatabase == null) _itemDatabase = Resources.Load<ItemDatabase>("ItemDatabase");
        }
    }
}
