using System;
using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.Farming;
using FarmASU.Farming.Animals;
using FarmASU.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace FarmASU.Player
{
    /// <summary>
    /// Scans for interactable targets and supports instant interact (UI stations) or hold-to-complete (farming).
    /// </summary>
    public class PlayerInteractionDetector : MonoBehaviour
    {
        [Header("Detection Geometry")]
        [SerializeField] private float _interactionRadius = 2.2f;
        [SerializeField] private float _crosshairMaxReach = 4.2f;
        [SerializeField] private float _forwardOffset = 0.6f;
        [SerializeField] private float _heightOffset = 0.5f;
        [Range(30f, 90f)]
        [SerializeField] private float _maxViewingAngle = 65.0f;

        [Header("Layer Filtering")]
        [SerializeField] private LayerMask _interactableLayer = ~0;

        [Header("Debug Display")]
        [SerializeField] private bool _showDebugPrompt = true;

        private readonly Collider[] _overlapResults = new Collider[64];
        private readonly Collider[] _insideTriggerResults = new Collider[32];
        private readonly RaycastHit[] _crosshairHits = new RaycastHit[32];
        private Camera _cachedMainCamera;
        private IInteractable _currentTarget;
        private FarmASUInputActions _inputActions;
        private bool _pointerInteractHeld;
        private bool _pointerInteractPressedThisFrame;
        private bool _holdActive;
        private float _holdProgress01;
        private IInteractable _holdTarget;

        public IInteractable CurrentTarget => IsAlive(_currentTarget) ? _currentTarget : null;

        private static bool IsAlive(IInteractable target)
        {
            if (target == null) return false;
            return !(target is UnityEngine.Object uo) || uo != null;
        }
        public float HoldProgress01 => _holdProgress01;
        public bool IsHoldInProgress => _holdActive && _holdProgress01 > 0f;

        public event Action<IInteractable> OnTargetChanged;
        public event Action<float> OnHoldProgressChanged;

        private void Awake()
        {
            _inputActions = new FarmASUInputActions();
        }

        private void OnEnable()
        {
            _inputActions.Enable();
        }

        private void OnDisable()
        {
            _inputActions.Disable();
            _pointerInteractHeld = false;
            _pointerInteractPressedThisFrame = false;
            CancelHold();
            SetTarget(null);
        }

        private void Update()
        {
            ScanForInteractables();
            UpdateHoldInteraction();
            _pointerInteractPressedThisFrame = false;
        }

        public void SetPointerInteractHeld(bool held)
        {
            if (held && !_pointerInteractHeld)
            {
                _pointerInteractPressedThisFrame = true;
            }
            _pointerInteractHeld = held;
        }

        public void ScanForInteractables()
        {
            if (!isActiveAndEnabled) return;

            // 1. Primary modern FPS/TPS targeting: select the exact interactable under the center crosshair dot!
            IInteractable crosshairTarget = TryFindCrosshairTarget();
            if (crosshairTarget != null)
            {
                SetTarget(crosshairTarget);
                return;
            }

            // 2. Fallback proximity cone scan (for ground pickups at player's feet or headless tests)
            Vector3 scanCenter = transform.position + (Vector3.up * _heightOffset) + (transform.forward * _forwardOffset);
            int hitCount = Physics.OverlapSphereNonAlloc(scanCenter, _interactionRadius, _overlapResults, _interactableLayer, QueryTriggerInteraction.Collide);

            IInteractable bestTarget = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _overlapResults[i];
                if (col == null || col.gameObject == gameObject)
                {
                    continue;
                }

                IInteractable interactable = col.GetComponentInParent<IInteractable>();
                if (interactable == null || !interactable.CanInteract(gameObject))
                {
                    continue;
                }

                // Direction and angle from player facing vector (use closest point on collider so large buildings like Merchant Shop, Silo & Barn work from any side)
                Vector3 probePos = transform.position + (Vector3.up * _heightOffset);
                Vector3 closestPt = (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex))
                    ? col.ClosestPoint(probePos)
                    : col.bounds.ClosestPoint(probePos);

                Vector3 toTarget = closestPt - transform.position;
                toTarget.y = 0.0f; // Horizontal projection
                float horizontalDist = toTarget.magnitude;

                if (horizontalDist < 0.001f)
                {
                    bestTarget = interactable;
                    break;
                }

                Vector3 targetDir = toTarget / horizontalDist;
                float dot = Vector3.Dot(transform.forward, targetDir);
                float angle = Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg;

                if (angle > _maxViewingAngle)
                {
                    continue;
                }

                float score = horizontalDist * (1.0f + (1.0f - dot) * 0.5f);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestTarget = interactable;
                }
            }

            SetTarget(bestTarget);
        }

        private IInteractable TryFindCrosshairTarget()
        {
            if (!Application.isPlaying) return null;
            if (_cachedMainCamera == null) _cachedMainCamera = Camera.main;
            Camera cam = _cachedMainCamera;
            if (cam == null) return null;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float camToPlayer = Vector3.Distance(cam.transform.position, transform.position);
            float maxRayDist = camToPlayer + _crosshairMaxReach + 2.5f;

            int hitCount = Physics.RaycastNonAlloc(ray, _crosshairHits, maxRayDist, _interactableLayer, QueryTriggerInteraction.Collide);
            if (hitCount <= 0) return null;

            // Zero-GC insertion sort by distance
            for (int i = 1; i < hitCount; i++)
            {
                RaycastHit key = _crosshairHits[i];
                int j = i - 1;
                while (j >= 0 && _crosshairHits[j].distance > key.distance)
                {
                    _crosshairHits[j + 1] = _crosshairHits[j];
                    j--;
                }
                _crosshairHits[j + 1] = key;
            }

            Vector3 playerPos = transform.position + Vector3.up * _heightOffset;
            for (int i = 0; i < hitCount; i++)
            {
                Collider col = _crosshairHits[i].collider;
                if (col == null || col.gameObject == gameObject) continue;
                if (col is TerrainCollider) continue;
                if (col.GetComponentInParent<PlayerController>() != null) continue;
                // Ignore obstacles/interactables sitting behind the player (between 3rd-person camera and player)
                if (Vector3.Dot(_crosshairHits[i].point - playerPos, ray.direction) < -0.35f) continue;

                // Prioritize an interactable directly on the hit collider (e.g. DoorInteractTrigger / StallGateInteract / Barn trigger)
                IInteractable directInteractable = col.GetComponent<IInteractable>();
                IInteractable interactable = directInteractable ?? col.GetComponentInParent<IInteractable>();

                // If the ray hit a solid wall/floor/prop of a building while the player is standing INSIDE
                // a dedicated station trigger zone (Ambar/Değirmen/Mandıra), resolve that station cleanly
                // (Physics.RaycastNonAlloc skips trigger colliders that contain the camera origin!).
                if (!col.isTrigger && (interactable == null || interactable is HingedDoorInteractable))
                {
                    IInteractable containingStation = TryFindContainingStationTrigger(playerPos, col.transform);
                    if (containingStation != null)
                    {
                        return containingStation;
                    }
                }

                if (interactable == null || !interactable.CanInteract(gameObject))
                {
                    // Stop if a solid non-interactable wall blocks the crosshair
                    if (!col.isTrigger) break;
                    continue;
                }

                // Verify the hit point (or closest point on collider) is within comfortable player reach
                Vector3 closestPt = (col is BoxCollider || col is SphereCollider || col is CapsuleCollider || (col is MeshCollider mc && mc.convex))
                    ? col.ClosestPoint(playerPos)
                    : col.bounds.ClosestPoint(playerPos);

                float distToHit = Vector3.Distance(playerPos, _crosshairHits[i].point);
                float distToClosest = Vector3.Distance(playerPos, closestPt);
                if (Mathf.Min(distToHit, distToClosest) <= _crosshairMaxReach)
                {
                    return interactable;
                }
            }

            return null;
        }

        private IInteractable TryFindContainingStationTrigger(Vector3 playerPos, Transform hitTransform)
        {
            int count = Physics.OverlapSphereNonAlloc(playerPos, 0.45f, _insideTriggerResults, _interactableLayer, QueryTriggerInteraction.Collide);
            if (count <= 0) return null;

            Transform hitRoot = hitTransform != null ? hitTransform.root : null;
            IInteractable fallbackStation = null;

            for (int i = 0; i < count; i++)
            {
                Collider c = _insideTriggerResults[i];
                if (c == null || !c.isTrigger || c.gameObject == gameObject) continue;

                IInteractable st = c.GetComponent<IInteractable>() ?? c.GetComponentInParent<IInteractable>();
                if (st == null || st is HingedDoorInteractable || !st.CanInteract(gameObject)) continue;

                if (hitRoot != null && c.transform.root == hitRoot)
                {
                    return st;
                }

                if (fallbackStation == null)
                {
                    fallbackStation = st;
                }
            }

            return fallbackStation;
        }

        private void SetTarget(IInteractable newTarget)
        {
            if (!IsAlive(newTarget)) newTarget = null;
            if (!IsAlive(_currentTarget)) _currentTarget = null;

            if (_currentTarget == newTarget)
            {
                return;
            }

            if (_holdActive && _holdTarget != newTarget)
            {
                CancelHold();
            }

            _currentTarget = newTarget;
            OnTargetChanged?.Invoke(_currentTarget);
        }

        private void UpdateHoldInteraction()
        {
            if (IsInteractionBlocked())
            {
                _pointerInteractHeld = false;
                CancelHold();
                return;
            }

            bool pressed = IsInteractPressed();
            bool pressedThisFrame = IsInteractPressedThisFrame();

            IInteractable target = CurrentTarget;
            if (!IsAlive(target) || !target.CanInteract(gameObject))
            {
                CancelHold();
                return;
            }

            float holdDuration = InteractableHoldRules.GetHoldDurationSeconds(target, gameObject);
            if (holdDuration <= 0.01f)
            {
                CancelHold();
                if (pressedThisFrame)
                {
                    TriggerInteract();
                }

                return;
            }

            bool holdPressed = pressed || IsHoldMousePressed();
            if (!holdPressed)
            {
                CancelHold();
                return;
            }

            if (!_holdActive || _holdTarget != target)
            {
                _holdActive = true;
                _holdTarget = target;
                _holdProgress01 = 0f;
                SetHoldProgress(0f);
            }

            _holdProgress01 += Time.deltaTime / holdDuration;
            SetHoldProgress(_holdProgress01);

            if (target is IHoldInteractable holdTickTarget)
            {
                holdTickTarget.OnHoldTick(gameObject, _holdProgress01);
            }

            if (_holdProgress01 >= 1f)
            {
                CompleteHold();
            }
        }

        private static bool IsHoldMousePressed()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.isPressed) return false;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            return true;
        }

        private void CompleteHold()
        {
            IInteractable target = _holdTarget;
            CancelHold();
            if (IsAlive(target) && target.CanInteract(gameObject))
            {
                ExecuteInteract(target);
            }
        }

        private void CancelHold()
        {
            if (!_holdActive && _holdProgress01 <= 0f)
            {
                return;
            }

            IInteractable prevTarget = _holdTarget;
            _holdActive = false;
            _holdTarget = null;
            SetHoldProgress(0f);

            if (IsAlive(prevTarget) && prevTarget is IHoldInteractable holdCancelTarget)
            {
                holdCancelTarget.OnHoldCancelled();
            }
        }

        private void SetHoldProgress(float value)
        {
            _holdProgress01 = Mathf.Clamp01(value);
            OnHoldProgressChanged?.Invoke(_holdProgress01);
        }

        private bool IsInteractionBlocked()
        {
            if (UIManager.Instance != null && UIManager.Instance.IsAnyModalOpen)
            {
                return true;
            }

            if (BuildMenuUI.Instance != null && BuildMenuUI.Instance.IsOpen)
            {
                return true;
            }

            if (SettingsUI.Instance != null && SettingsUI.Instance.IsWaitingForRebind)
            {
                return true;
            }

            return false;
        }

        private bool IsInteractPressed()
        {
            if (_pointerInteractHeld)
            {
                return true;
            }

            if (_inputActions.Player.Interact.IsPressed())
            {
                return true;
            }

            Keyboard kb = Keyboard.current;
            return kb != null && SettingsUI.InteractKey != Key.None && kb[SettingsUI.InteractKey].isPressed;
        }

        private bool IsInteractPressedThisFrame()
        {
            if (_pointerInteractPressedThisFrame)
            {
                return true;
            }

            if (_inputActions.Player.Interact.WasPressedThisFrame())
            {
                return true;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && SettingsUI.InteractKey != Key.None && kb[SettingsUI.InteractKey].wasPressedThisFrame)
            {
                return true;
            }

            return IsInstantClickMousePressedThisFrame();
        }

        private static bool IsInstantClickMousePressedThisFrame()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame) return false;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return false;
            if (BuildMenuUI.Instance != null && (BuildMenuUI.Instance.IsOpen || BuildMenuUI.Instance.IsPlacing || BuildMenuUI.Instance.IsRemoving))
            {
                return false;
            }
            if (SoilPlotPlacer.Instance != null && SoilPlotPlacer.Instance.IsPlacementPreviewActive)
            {
                return false;
            }
            return true;
        }

        /// <summary>Instant interact (stations, info toasts). Farming charges use hold in Update.</summary>
        public bool TriggerInteract()
        {
            IInteractable target = CurrentTarget;
            if (!IsAlive(target) || !target.CanInteract(gameObject))
            {
                return false;
            }

            float hold = InteractableHoldRules.GetHoldDurationSeconds(target, gameObject);
            if (hold > 0.01f)
            {
                return false;
            }

            ExecuteInteract(target);
            return true;
        }

        private void ExecuteInteract(IInteractable target)
        {
            if (!IsAlive(target)) return;

            // Skip generic PickUp waist-bend on interactables that manage their own dedicated Mixamo/seated animations
            // (prevents awkward waist-bending when clicking already-watered/tilled soil or sitting on a bench!)
            bool usesDedicatedAnimation =
                target is FarmSoilPlot ||
                target is FruitTreePlot ||
                target is CowBarnAI ||
                target is ClearableNatureNode ||
                target is RestBenchInteractable ||
                target is ShelterHerdBellInteractable ||
                target is ShelterUpgradeSignInteractable ||
                target is BrokenFenceInteractable ||
                target is StrollingVillagerChatInteractable ||
                target is VillageVisitorNPC ||
                target is FarmASU.Production.ProductionMachine ||
                target is WolfChaseInteractable;

            if (!usesDedicatedAnimation)
            {
                PlayerController pc = GetComponent<PlayerController>();
                if (pc != null)
                {
                    pc.PlayPickUpAnimation();
                }
                else
                {
                    Animator anim = GetComponentInChildren<Animator>();
                    if (anim != null && PlayerController.AnimatorHasParameter(anim, "PickUp", AnimatorControllerParameterType.Trigger))
                    {
                        anim.SetTrigger("PickUp");
                    }
                }
            }

            target.Interact(gameObject);
            if (isActiveAndEnabled)
            {
                ScanForInteractables();
            }
        }

        private void OnGUI()
        {
            IInteractable target = CurrentTarget;
            if (!_showDebugPrompt || !IsAlive(target))
            {
                return;
            }

            string promptText = target.InteractionPrompt;
            if (string.IsNullOrEmpty(promptText))
            {
                return;
            }

            GUIStyle style = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 16,
                fontStyle = FontStyle.Bold
            };
            style.normal.textColor = Color.white;

            float width = 300f;
            float height = 38f;
            float x = (Screen.width - width) * 0.5f;
            float y = Screen.height - 120f;

            GUI.Box(new Rect(x, y, width, height), promptText, style);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.2f, 0.8f, 0.3f, 0.3f);
            Vector3 center = transform.position + (Vector3.up * _heightOffset) + (transform.forward * _forwardOffset);
            Gizmos.DrawWireSphere(center, _interactionRadius);

            Gizmos.color = Color.yellow;
            Vector3 leftBoundary = Quaternion.Euler(0, -_maxViewingAngle, 0) * transform.forward * _interactionRadius;
            Vector3 rightBoundary = Quaternion.Euler(0, _maxViewingAngle, 0) * transform.forward * _interactionRadius;
            Gizmos.DrawRay(transform.position + Vector3.up * _heightOffset, leftBoundary);
            Gizmos.DrawRay(transform.position + Vector3.up * _heightOffset, rightBoundary);
        }
    }
}