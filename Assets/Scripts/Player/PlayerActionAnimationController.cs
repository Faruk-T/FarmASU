using FarmASU.Environment;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarmASU.Player
{
    public enum PlayerActionKind
    {
        None = 0,
        HoeTill = 1,
        ChopOrMine = 2,
        WaterPour = 3,
        SickleHarvest = 4,
        PlantSeeds = 5,
        EatFood = 6,
        RingBell = 7,
        ChaseWolfShoo = 8,
        BenchRest = 9,
        PickFruit = 10,
        CowMilking = 11,
        PlantTree = 12,
        RepairWork = 13,
        Talking = 14
    }

    /// <summary>
    /// Procedural Humanoid Upper-Body & Action Animation Layer for the Player Character.
    /// Runs cleanly in LateUpdate after Unity's locomotion Animator using world-space bone deltas
    /// (rig-independent, zero AnimatorController asset fragility, automatically yields while driving).
    /// Covers: Hoe Till, Axe/Pickaxe Swing, Watering Can Pour (+ 3D water stream), Sickle Sweep,
    /// Seed Scattering, Eating Food [G], Bell Ring, Wolf Shoo/Chase, and Bench Rest!
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class PlayerActionAnimationController : MonoBehaviour
    {
        public static PlayerActionAnimationController Instance { get; private set; }

        private Animator _animator;
        private Transform _hips;
        private Transform _spine;
        private Transform _chest;
        private Transform _head;
        private Transform _leftUpperArm;
        private Transform _leftLowerArm;
        private Transform _rightUpperArm;
        private Transform _rightLowerArm;
        private Transform _rightHand;
        private Transform _leftUpperLeg;
        private Transform _rightUpperLeg;
        private Transform _leftLowerLeg;
        private Transform _rightLowerLeg;

        private PlayerActionKind _activeAction = PlayerActionKind.None;
        private float _actionElapsed;
        private float _actionDuration;
        private bool _playingMixamoClip;
        private int _activeMixamoHash;
        private int _actionLayerIndex = -1;
        private float _currentLayerWeight;
        private CharacterController _charController;

        // Continuous chaining state for repetitive actions (e.g. HoeTill across adjacent plots)
        private float _chainGraceUntil;
        private float _sustainedMoveTime;
        private PlayerActionKind _lastChainAction = PlayerActionKind.None;
        private float _lastChainEndTime = -10f;
        private bool _lastChainWasMixamo;

        // Bench sitting state
        private bool _isSeatedOnBench;
        private Transform _activeBench;
        private Vector3 _benchStandExitPos;
        private Vector3 _savedHipsLocalPos;
        private bool _hasSavedHipsLocalPos;

        // Reusable lightweight water stream ParticleSystem attached near right hand during WaterPour
        private ParticleSystem _waterPourParticles;
        private Material _waterMat;

        public bool IsPlayingAction => _activeAction != PlayerActionKind.None;

        public static PlayerActionAnimationController EnsureOnPlayer()
        {
            if (Instance != null) return Instance;

            PlayerController pc = FindAnyObjectByType<PlayerController>();
            if (pc == null) return null;

            PlayerActionAnimationController existing = pc.GetComponent<PlayerActionAnimationController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }

            Instance = pc.gameObject.AddComponent<PlayerActionAnimationController>();
            return Instance;
        }

        public static void Play(PlayerActionKind kind)
        {
            PlayerActionAnimationController ctrl = EnsureOnPlayer();
            if (ctrl != null) ctrl.TriggerAction(kind);
        }

        public static void PlayBenchSit(Transform benchTransform)
        {
            PlayerActionAnimationController ctrl = EnsureOnPlayer();
            if (ctrl != null) ctrl.StartBenchSit(benchTransform);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            ResolveBones();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_waterMat != null) Destroy(_waterMat);
        }

        public void TriggerAction(PlayerActionKind kind)
        {
            if (kind == PlayerActionKind.None) return;
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck) return;

            if (_isSeatedOnBench) return;

            ResolveBones();

            // Continuous chaining (e.g. tilling 1st -> 2nd -> 3rd plot back-to-back):
            // Never reset from frame 0; smoothly extend the active animation so it loops seamlessly!
            if (_activeAction == kind && IsChainableAction(kind))
            {
                float extension = GetChainExtensionFor(kind);
                _actionDuration = Mathf.Max(_actionDuration, _actionElapsed + extension);
                _chainGraceUntil = Time.time + 0.55f;
                _sustainedMoveTime = 0f;
                return;
            }

            // Never interrupt or restart a different currently playing action animation from frame 0!
            if (_activeAction != PlayerActionKind.None) return;

            // If the previous chainable action JUST ended and is still blending out, resume seamlessly
            // from its current Animator phase instead of snapping back to frame 0.
            bool resumeSeamlessly = IsChainableAction(kind)
                && _lastChainAction == kind
                && _lastChainWasMixamo
                && (Time.time - _lastChainEndTime) <= 0.45f
                && _currentLayerWeight > 0.12f
                && _animator != null
                && _actionLayerIndex >= 0;

            _activeAction = kind;
            _actionElapsed = 0f;
            _actionDuration = GetDurationFor(kind);
            _playingMixamoClip = resumeSeamlessly;
            _activeMixamoHash = 0;
            _chainGraceUntil = IsChainableAction(kind) ? Time.time + 0.55f : 0f;
            _sustainedMoveTime = 0f;

            // Prefer REAL Mixamo Humanoid clip on the "FarmActions" Animator layer when available!
            if (!resumeSeamlessly)
            {
                string mixamoState = GetMixamoStateName(kind);
                if (!string.IsNullOrEmpty(mixamoState) && _animator != null && _actionLayerIndex >= 0)
                {
                    int hash = Animator.StringToHash(mixamoState);
                    if (_animator.HasState(_actionLayerIndex, hash))
                    {
                        _playingMixamoClip = true;
                        _activeMixamoHash = hash;
                        _animator.CrossFadeInFixedTime(hash, 0.10f, _actionLayerIndex, 0f);
                    }
                }
            }

            if (kind == PlayerActionKind.WaterPour)
            {
                StartWaterPourStream();
            }
            else
            {
                StopWaterPourStream();
            }
        }

        public void StartBenchSit(Transform benchTransform)
        {
            if (benchTransform == null || FarmTruckVehicleController.IsPlayerDrivingAnyTruck) return;
            if (_isSeatedOnBench)
            {
                EndBenchSit();
                _activeAction = PlayerActionKind.None;
                return;
            }
            if (_activeAction != PlayerActionKind.None) return;

            ResolveBones();
            _activeBench = benchTransform;
            _isSeatedOnBench = true;
            _activeAction = PlayerActionKind.BenchRest;
            _actionElapsed = 0f;
            _actionDuration = float.PositiveInfinity; // Stay seated until the player explicitly moves or stands up!
            _playingMixamoClip = false;
            StopWaterPourStream();

            Vector3 seatPos = benchTransform.position + benchTransform.forward * 0.14f;
            _benchStandExitPos = benchTransform.position + benchTransform.forward * 0.88f;

            if (_charController != null) _charController.enabled = false;
            transform.position = seatPos;
            Vector3 benchFwd = benchTransform.forward;
            benchFwd.y = 0f;
            if (benchFwd.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(benchFwd.normalized, Vector3.up);
            }
            if (_hips != null)
            {
                _savedHipsLocalPos = _hips.localPosition;
                _hasSavedHipsLocalPos = true;
            }
        }

        private void EndBenchSit()
        {
            if (!_isSeatedOnBench) return;
            _isSeatedOnBench = false;
            if (_hips != null && _hasSavedHipsLocalPos)
            {
                _hips.localPosition = _savedHipsLocalPos;
            }
            transform.position = _benchStandExitPos;
            if (_charController != null) _charController.enabled = true;
            _activeBench = null;
        }

        private static string GetMixamoStateName(PlayerActionKind kind)
        {
            switch (kind)
            {
                case PlayerActionKind.HoeTill: return "Action_HoeTill";
                case PlayerActionKind.ChopOrMine: return "Action_ChopOrMine";
                case PlayerActionKind.WaterPour: return "Action_WaterPour";
                case PlayerActionKind.SickleHarvest: return "Action_SickleHarvest";
                case PlayerActionKind.PlantSeeds: return "Action_PlantSeeds";
                case PlayerActionKind.PickFruit: return "Action_PickFruit";
                case PlayerActionKind.CowMilking: return "Action_CowMilking";
                case PlayerActionKind.PlantTree: return "Action_PlantTree";
                case PlayerActionKind.RepairWork: return "Action_RepairWork";
                case PlayerActionKind.ChaseWolfShoo: return "Action_ChaseWolfShoo";
                case PlayerActionKind.RingBell: return "Action_RingBell";
                case PlayerActionKind.Talking: return "Action_Talking";
                default: return null;
            }
        }

        private static bool IsChainableAction(PlayerActionKind kind)
        {
            return kind == PlayerActionKind.HoeTill;
        }

        private static bool PlaysThroughMovement(PlayerActionKind kind)
        {
            return kind == PlayerActionKind.PlantSeeds
                || kind == PlayerActionKind.PlantTree
                || kind == PlayerActionKind.WaterPour;
        }

        private static float GetChainExtensionFor(PlayerActionKind kind)
        {
            switch (kind)
            {
                case PlayerActionKind.HoeTill: return 1.55f;
                default: return GetDurationFor(kind);
            }
        }

        private static float GetDurationFor(PlayerActionKind kind)
        {
            switch (kind)
            {
                case PlayerActionKind.HoeTill: return 1.85f;
                case PlayerActionKind.ChopOrMine: return 0.65f;
                case PlayerActionKind.WaterPour: return 1.25f;
                case PlayerActionKind.SickleHarvest: return 0.95f;
                case PlayerActionKind.PlantSeeds: return 1.15f;
                case PlayerActionKind.PickFruit: return 1.20f;
                case PlayerActionKind.CowMilking: return 1.45f;
                case PlayerActionKind.PlantTree: return 1.35f;
                case PlayerActionKind.RepairWork: return 1.35f;
                case PlayerActionKind.Talking: return 1.55f;
                case PlayerActionKind.EatFood: return 0.76f;
                case PlayerActionKind.RingBell: return 1.15f;
                case PlayerActionKind.ChaseWolfShoo: return 1.25f;
                case PlayerActionKind.BenchRest: return 1.85f;
                default: return 0.55f;
            }
        }

        private void ResolveBones()
        {
            if (_charController == null) _charController = GetComponent<CharacterController>();
            if (_animator == null) _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _actionLayerIndex < 0)
            {
                _actionLayerIndex = _animator.GetLayerIndex("FarmActions");
            }
            if (_animator == null || !_animator.isHuman) return;

            if (_hips == null) _hips = _animator.GetBoneTransform(HumanBodyBones.Hips);
            if (_spine == null) _spine = _animator.GetBoneTransform(HumanBodyBones.Spine);
            if (_chest == null) _chest = _animator.GetBoneTransform(HumanBodyBones.Chest);
            if (_head == null) _head = _animator.GetBoneTransform(HumanBodyBones.Head);
            if (_leftUpperArm == null) _leftUpperArm = _animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (_leftLowerArm == null) _leftLowerArm = _animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            if (_rightUpperArm == null) _rightUpperArm = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (_rightLowerArm == null) _rightLowerArm = _animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            if (_rightHand == null) _rightHand = _animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (_leftUpperLeg == null) _leftUpperLeg = _animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            if (_rightUpperLeg == null) _rightUpperLeg = _animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            if (_leftLowerLeg == null) _leftLowerLeg = _animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            if (_rightLowerLeg == null) _rightLowerLeg = _animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
        }

        private void Update()
        {
            // Stay seated indefinitely on the bench until player presses WASD, Space, Esc, or E (after 0.30s debounce)
            if (_isSeatedOnBench && _actionElapsed > 0.30f && Keyboard.current != null)
            {
                if (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.sKey.wasPressedThisFrame ||
                    Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.dKey.wasPressedThisFrame ||
                    Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)
                {
                    EndBenchSit();
                    _activeAction = PlayerActionKind.None;
                }
            }

            if (_animator == null || _actionLayerIndex < 0) return;

            bool shouldBlendIn = _activeAction != PlayerActionKind.None && _playingMixamoClip && !FarmTruckVehicleController.IsPlayerDrivingAnyTruck;

            // Cancel smoothly if player starts walking/running mid-animation so controls always feel responsive!
            // - PlantSeeds / PlantTree / WaterPour always play through to completion even while moving.
            // - Chainable actions (HoeTill) tolerate brief side-steps onto the next soil plot before fading out.
            if (shouldBlendIn && _charController != null && !PlaysThroughMovement(_activeAction))
            {
                Vector3 horizVel = _charController.velocity;
                horizVel.y = 0f;
                if (IsChainableAction(_activeAction))
                {
                    if (Time.time >= _chainGraceUntil && horizVel.sqrMagnitude > 1.0f)
                    {
                        _sustainedMoveTime += Time.deltaTime;
                        if (_sustainedMoveTime >= 0.45f)
                        {
                            EndActiveAction(recordChain: true);
                            shouldBlendIn = false;
                        }
                    }
                    else
                    {
                        _sustainedMoveTime = Mathf.Max(0f, _sustainedMoveTime - Time.deltaTime * 2f);
                    }
                }
                else if (_actionElapsed > 0.22f && horizVel.sqrMagnitude > 0.35f)
                {
                    EndActiveAction(recordChain: false);
                    shouldBlendIn = false;
                }
            }

            float targetWeight = shouldBlendIn ? 1f : 0f;
            float blendSpeed = shouldBlendIn ? 10f : 7.5f;
            _currentLayerWeight = Mathf.MoveTowards(_currentLayerWeight, targetWeight, Time.deltaTime * blendSpeed);
            _animator.SetLayerWeight(_actionLayerIndex, _currentLayerWeight);
        }

        private void EndActiveAction(bool recordChain)
        {
            if (recordChain && IsChainableAction(_activeAction))
            {
                _lastChainAction = _activeAction;
                _lastChainEndTime = Time.time;
                _lastChainWasMixamo = _playingMixamoClip;
            }
            _activeAction = PlayerActionKind.None;
            _playingMixamoClip = false;
            _activeMixamoHash = 0;
            _sustainedMoveTime = 0f;
            StopWaterPourStream();
        }

        private void LateUpdate()
        {
            if (_activeAction == PlayerActionKind.None) return;
            if (FarmTruckVehicleController.IsPlayerDrivingAnyTruck)
            {
                EndBenchSit();
                EndActiveAction(recordChain: false);
                return;
            }

            _actionElapsed += Time.deltaTime;

            bool waitForFullClip = _playingMixamoClip && PlaysThroughMovement(_activeAction)
                && _animator != null && _actionLayerIndex >= 0 && _activeMixamoHash != 0;

            if (waitForFullClip)
            {
                bool clipFinished = _actionElapsed >= 4.5f; // Hard safety ceiling
                if (!clipFinished && !_animator.IsInTransition(_actionLayerIndex))
                {
                    AnimatorStateInfo cur = _animator.GetCurrentAnimatorStateInfo(_actionLayerIndex);
                    if (cur.shortNameHash == _activeMixamoHash)
                    {
                        if (!cur.loop)
                        {
                            clipFinished = cur.normalizedTime >= 0.98f;
                        }
                        else
                        {
                            float fullCycle = Mathf.Max(_actionDuration, cur.length);
                            clipFinished = _actionElapsed >= fullCycle;
                        }
                    }
                    else if (_actionElapsed >= _actionDuration)
                    {
                        clipFinished = true;
                    }
                }

                if (clipFinished)
                {
                    EndActiveAction(recordChain: false);
                    return;
                }
            }
            else if (!_isSeatedOnBench && _actionElapsed >= _actionDuration)
            {
                EndActiveAction(recordChain: true);
                return;
            }

            if (_animator == null || !_animator.isHuman) ResolveBones();
            if (_animator == null || !_animator.isHuman) return;

            // When playing a REAL Mixamo Humanoid clip on the FarmActions layer, update water pour & loop guard
            if (_playingMixamoClip)
            {
                // Safeguard: keep chained actions smoothly looping even if the imported clip has loopTime disabled
                if (IsChainableAction(_activeAction) && _actionLayerIndex >= 0 && !_animator.IsInTransition(_actionLayerIndex))
                {
                    AnimatorStateInfo st = _animator.GetCurrentAnimatorStateInfo(_actionLayerIndex);
                    if (!st.loop && st.normalizedTime >= 0.94f)
                    {
                        _animator.CrossFadeInFixedTime(st.shortNameHash, 0.18f, _actionLayerIndex, 0f);
                    }
                }

                if (_activeAction == PlayerActionKind.WaterPour && _waterPourParticles != null && _rightHand != null)
                {
                    Vector3 pUp = transform.up;
                    Vector3 pFwd = transform.forward;
                    _waterPourParticles.transform.position = _rightHand.position + pFwd * 0.34f - pUp * 0.06f;
                    _waterPourParticles.transform.rotation = Quaternion.LookRotation((pFwd * 0.65f - pUp * 0.76f).normalized, pUp);
                }
                return;
            }

            bool isChained = IsChainableAction(_activeAction);
            float u = _isSeatedOnBench
                ? _actionElapsed
                : (isChained
                    ? Mathf.Repeat(_actionElapsed / Mathf.Max(0.01f, GetDurationFor(_activeAction)), 1f)
                    : Mathf.Clamp01(_actionElapsed / Mathf.Max(0.01f, _actionDuration)));
            // Smooth entry & exit envelope so bone transitions never snap (bench stays at full 1.0 until player stands)
            float env = _isSeatedOnBench
                ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_actionElapsed / 0.28f))
                : (isChained
                    ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_actionElapsed / 0.18f))
                      * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((_actionDuration - _actionElapsed) / 0.25f))
                    : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.16f))
                      * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.22f)));

            Vector3 right = transform.right;
            Vector3 up = transform.up;
            Vector3 fwd = transform.forward;

            switch (_activeAction)
            {
                case PlayerActionKind.HoeTill:
                    ApplyHoeTill(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.ChopOrMine:
                    ApplyChopOrMine(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.WaterPour:
                    ApplyWaterPour(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.SickleHarvest:
                    ApplySickleHarvest(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.PlantSeeds:
                    ApplyPlantSeeds(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.EatFood:
                    ApplyEatFood(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.RingBell:
                    ApplyRingBell(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.ChaseWolfShoo:
                    ApplyChaseWolfShoo(u, env, right, up, fwd);
                    break;
                case PlayerActionKind.BenchRest:
                    ApplyBenchRest(u, env, right, up, fwd);
                    break;
            }
        }

        private void ApplyHoeTill(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Wind-up (0..0.38) -> crisp downward hoe strike (0.38..0.68) -> recovery
            float swing = u < 0.38f
                ? Mathf.Lerp(0f, -62f, Mathf.SmoothStep(0f, 1f, u / 0.38f))
                : (u < 0.68f
                    ? Mathf.Lerp(-62f, 54f, Mathf.SmoothStep(0f, 1f, (u - 0.38f) / 0.30f))
                    : Mathf.Lerp(54f, 0f, Mathf.SmoothStep(0f, 1f, (u - 0.68f) / 0.32f)));

            float spineLean = Mathf.Lerp(-8f, 24f, Mathf.Clamp01((swing + 62f) / 116f));
            RotateWorld(_spine, right, spineLean * env);
            RotateWorld(_rightUpperArm, right, swing * env);
            RotateWorld(_leftUpperArm, right, swing * 0.72f * env);
            RotateWorld(_rightLowerArm, right, -22f * env);
        }

        private void ApplyChopOrMine(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Diagonal two-handed axe/pickaxe swing with energetic torso twist
            float phase = u < 0.40f
                ? Mathf.Lerp(0f, -1f, Mathf.SmoothStep(0f, 1f, u / 0.40f))
                : (u < 0.72f
                    ? Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, (u - 0.40f) / 0.32f))
                    : Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0f, 1f, (u - 0.72f) / 0.28f)));

            RotateWorld(_spine, up, -phase * 22f * env);
            RotateWorld(_spine, right, (phase * 14f + 8f) * env);
            RotateWorld(_rightUpperArm, right, phase * 76f * env);
            RotateWorld(_rightUpperArm, fwd, -24f * env);
            RotateWorld(_leftUpperArm, right, phase * 64f * env);
            RotateWorld(_leftUpperArm, fwd, 18f * env);
            RotateWorld(_rightLowerArm, right, -28f * env);
        }

        private void ApplyWaterPour(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Lean slightly forward, extend right arm with watering can tilted downward, gentle side sway
            float sway = Mathf.Sin(u * Mathf.PI * 3f) * 14f;
            RotateWorld(_spine, right, 16f * env);
            RotateWorld(_spine, up, sway * 0.45f * env);
            RotateWorld(_rightUpperArm, right, -46f * env);
            RotateWorld(_rightUpperArm, up, sway * env);
            RotateWorld(_rightLowerArm, right, -18f * env);
            RotateWorld(_rightHand, right, 46f * env); // Pour tilt!
            RotateWorld(_head, right, 14f * env);

            if (_waterPourParticles != null && _rightHand != null)
            {
                _waterPourParticles.transform.position = _rightHand.position + fwd * 0.34f - up * 0.06f;
                _waterPourParticles.transform.rotation = Quaternion.LookRotation((fwd * 0.65f - up * 0.76f).normalized, up);
            }
        }

        private void ApplySickleHarvest(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Wide horizontal scythe sweep across crops (right -> left)
            float arc = Mathf.Lerp(-1f, 1f, Mathf.SmoothStep(0f, 1f, u));
            RotateWorld(_spine, right, 24f * env);
            RotateWorld(_spine, up, -arc * 36f * env);
            RotateWorld(_rightUpperArm, right, -32f * env);
            RotateWorld(_rightUpperArm, up, -arc * 68f * env);
            RotateWorld(_rightLowerArm, up, -26f * env);
            RotateWorld(_leftUpperArm, right, 16f * env);
        }

        private void ApplyPlantSeeds(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Two rhythmic seed-scattering tosses with right hand while left holds pouch near hip
            float toss = Mathf.Sin(u * Mathf.PI * 4f);
            RotateWorld(_spine, right, 14f * env);
            RotateWorld(_leftUpperArm, right, -26f * env);
            RotateWorld(_leftLowerArm, up, 35f * env);
            RotateWorld(_rightUpperArm, right, (-28f + toss * 26f) * env);
            RotateWorld(_rightUpperArm, up, toss * 18f * env);
            RotateWorld(_rightLowerArm, right, (-24f + toss * 16f) * env);
            RotateWorld(_head, right, 16f * env);
        }

        private void ApplyEatFood(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Raise right hand toward mouth and take two happy bites
            float chew = Mathf.Sin(u * Mathf.PI * 6f) * 8f;
            RotateWorld(_rightUpperArm, right, -82f * env);
            RotateWorld(_rightUpperArm, up, -24f * env);
            RotateWorld(_rightLowerArm, right, -58f * env);
            RotateWorld(_head, right, (-10f + chew) * env);
        }

        private void ApplyRingBell(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Reach up & pull/ring the brass shelter bell twice
            float pull = Mathf.Sin(u * Mathf.PI * 4f) * 18f;
            RotateWorld(_rightUpperArm, right, (-105f + pull) * env);
            RotateWorld(_rightLowerArm, right, -24f * env);
            RotateWorld(_head, right, -12f * env);
        }

        private void ApplyChaseWolfShoo(float u, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Energetic two-arm overhead wave ("Hoşt!") to scare night wolves
            float wave = Mathf.Sin(u * Mathf.PI * 6f) * 28f;
            RotateWorld(_spine, right, 12f * env);
            RotateWorld(_rightUpperArm, right, -122f * env);
            RotateWorld(_rightUpperArm, fwd, (-22f + wave) * env);
            RotateWorld(_leftUpperArm, right, -118f * env);
            RotateWorld(_leftUpperArm, fwd, (22f - wave) * env);
            RotateWorld(_head, right, -8f * env);
        }

        private void ApplyBenchRest(float timeSec, float env, Vector3 right, Vector3 up, Vector3 fwd)
        {
            // Genuine full-body seated bench pose: hips settled onto seat plank, thighs horizontal, shins hanging down, hands on knees
            if (_hips != null && _hasSavedHipsLocalPos)
            {
                _hips.localPosition = _savedHipsLocalPos + new Vector3(0f, -0.34f * env, -0.08f * env);
            }

            float breath = Mathf.Sin(timeSec * 1.6f) * 3.0f;
            RotateWorld(_spine, right, (-10f + breath) * env);
            RotateWorld(_head, right, (-4f + breath * 0.5f) * env);
            RotateWorld(_head, up, Mathf.Sin(timeSec * 0.55f) * 20f * env);

            // Thighs forward 84 deg, shins hanging 82 deg straight down
            RotateWorld(_leftUpperLeg, right, -84f * env);
            RotateWorld(_rightUpperLeg, right, -84f * env);
            RotateWorld(_leftLowerLeg, right, 82f * env);
            RotateWorld(_rightLowerLeg, right, 82f * env);

            // Arms resting comfortably forward on thighs/knees
            RotateWorld(_leftUpperArm, right, -34f * env);
            RotateWorld(_rightUpperArm, right, -34f * env);
            RotateWorld(_leftLowerArm, right, -28f * env);
            RotateWorld(_rightLowerArm, right, -28f * env);
        }

        private static void RotateWorld(Transform bone, Vector3 worldAxis, float degrees)
        {
            if (bone == null || Mathf.Abs(degrees) < 0.01f) return;
            bone.rotation = Quaternion.AngleAxis(degrees, worldAxis) * bone.rotation;
        }

        private void StartWaterPourStream()
        {
            if (_waterPourParticles == null)
            {
                GameObject psGo = new GameObject("WateringCanPourStream");
                psGo.transform.SetParent(transform, false);
                _waterPourParticles = psGo.AddComponent<ParticleSystem>();

                ParticleSystem.MainModule main = _waterPourParticles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.44f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.5f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
                main.startColor = new ParticleSystem.MinMaxGradient(
                    new Color(0.58f, 0.86f, 1.0f, 0.88f),
                    new Color(0.84f, 0.96f, 1.0f, 0.76f));
                main.gravityModifier = 1.4f;
                main.maxParticles = 45;

                ParticleSystem.EmissionModule em = _waterPourParticles.emission;
                em.rateOverTime = 42f;

                ParticleSystem.ShapeModule sh = _waterPourParticles.shape;
                sh.shapeType = ParticleSystemShapeType.Cone;
                sh.angle = 12f;
                sh.radius = 0.04f;

                Shader s = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
                if (s != null)
                {
                    _waterMat = new Material(s);
                    _waterMat.color = new Color(0.68f, 0.90f, 1.0f, 0.85f);
                    ParticleSystemRenderer psr = psGo.GetComponent<ParticleSystemRenderer>();
                    if (psr != null) psr.sharedMaterial = _waterMat;
                }
            }

            if (!_waterPourParticles.isPlaying) _waterPourParticles.Play();
        }

        private void StopWaterPourStream()
        {
            if (_waterPourParticles != null && _waterPourParticles.isPlaying)
            {
                _waterPourParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}
