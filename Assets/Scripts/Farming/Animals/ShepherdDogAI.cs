using FarmASU.Core;
using FarmASU.Environment;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Lively Kangal Shepherd Dog AI paired with a DoghouseController:
    /// - Patrols and playfully runs/trots randomly around the main village (staying within unlocked land)
    /// - Drives ShepherdDogAnimator smoothly for Idle, Walk, Athletic Run, Eat at Bowl, and Happy Hop
    /// - Sprints back to the doghouse food bowl when fed via the Doghouse UI
    /// - Interactable with [E] to open the Doghouse Rename & Feed menu directly
    /// </summary>
    public class ShepherdDogAI : MonoBehaviour, IInteractable
    {
        private enum DogBehaviorState
        {
            IdlePause = 0,
            PatrolWalk = 1,
            PlayfulRun = 2,
            RunToBowl = 3,
            EatingAtBowl = 4
        }

        [SerializeField] private float _walkSpeed = 1.55f;
        [SerializeField] private float _runSpeed = 3.75f;
        [SerializeField] private float _villageRoamRadius = 21.0f;

        private DoghouseController _doghouse;
        private ShepherdDogAnimator _animator;
        private Collider[] _selfColliders;

        private DogBehaviorState _state = DogBehaviorState.IdlePause;
        private Vector3 _targetWorldPos;
        private float _stateTimer;
        private float _currentSpeed;
        private float _groundedY;
        private bool _hasGroundedY;

        public DoghouseController PairedDoghouse => _doghouse;

        public string InteractionPrompt
        {
            get
            {
                string dogName = _doghouse != null ? _doghouse.DogName : "Karabaş";
                string mood = _doghouse != null && _doghouse.Hunger01 < 0.35f ? "Acıktı" : "Mutlu";
                return $"{dogName} ({mood}) — İsim Değiştir & Besle";
            }
        }

        public bool CanInteract(GameObject interactor) => true;

        public void Interact(GameObject interactor)
        {
            if (_doghouse != null)
            {
                DoghouseMenuUI.OpenFor(_doghouse);
            }
        }

        public void PairWithDoghouse(DoghouseController doghouse)
        {
            _doghouse = doghouse;
        }

        public void CommandRunToBowlAndEat()
        {
            if (_doghouse == null) return;
            _state = DogBehaviorState.RunToBowl;
            _targetWorldPos = _doghouse.FoodBowlStandWorldPos;
            _stateTimer = 25f;
            _animator?.SetEating(false);
            _animator?.TriggerHappyJump();
        }

        public void TriggerHappyReaction()
        {
            _animator?.TriggerHappyJump();
        }

        private void Awake()
        {
            _animator = GetComponent<ShepherdDogAnimator>();
            if (_animator == null) _animator = gameObject.AddComponent<ShepherdDogAnimator>();
            _selfColliders = GetComponentsInChildren<Collider>(true);
        }

        private void Start()
        {
            SnapToGround(immediate: true);
            _targetWorldPos = transform.position;
            _state = DogBehaviorState.IdlePause;
            _stateTimer = Random.Range(0.8f, 2.2f);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            bool happy = _doghouse == null || _doghouse.Hunger01 >= 0.30f;
            _animator?.SetHappy(happy);

            float moveSpeedThisFrame = 0f;

            switch (_state)
            {
                case DogBehaviorState.IdlePause:
                    _animator?.SetEating(false);
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        PickNextVillageWaypoint();
                    }
                    break;

                case DogBehaviorState.PatrolWalk:
                case DogBehaviorState.PlayfulRun:
                    _animator?.SetEating(false);
                    float targetSpeed = _state == DogBehaviorState.PlayfulRun ? _runSpeed : _walkSpeed;
                    _stateTimer -= Time.deltaTime;
                    if (StepTowardTarget(_targetWorldPos, targetSpeed, 0.40f, out moveSpeedThisFrame) || _stateTimer <= 0f)
                    {
                        _state = DogBehaviorState.IdlePause;
                        _stateTimer = Random.Range(1.6f, 4.2f);
                    }
                    break;

                case DogBehaviorState.RunToBowl:
                    _animator?.SetEating(false);
                    if (_doghouse == null)
                    {
                        _state = DogBehaviorState.IdlePause;
                        _stateTimer = 1.5f;
                        break;
                    }
                    _targetWorldPos = _doghouse.FoodBowlStandWorldPos;
                    _stateTimer -= Time.deltaTime;
                    if (StepTowardTarget(_targetWorldPos, _runSpeed * 1.12f, 0.35f, out moveSpeedThisFrame) || _stateTimer <= 0f)
                    {
                        _state = DogBehaviorState.EatingAtBowl;
                        _stateTimer = 4.2f;
                        _animator?.SetEating(true);
                    }
                    break;

                case DogBehaviorState.EatingAtBowl:
                    if (_doghouse != null)
                    {
                        FacePoint(_doghouse.FoodBowlWorldPos, Time.deltaTime * 7f);
                    }
                    _animator?.SetEating(true);
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _animator?.SetEating(false);
                        _animator?.TriggerHappyJump();
                        _state = DogBehaviorState.IdlePause;
                        _stateTimer = Random.Range(1.0f, 2.0f);
                    }
                    break;
            }

            _currentSpeed = Mathf.Lerp(_currentSpeed, moveSpeedThisFrame, Time.deltaTime * 10f);
            _animator?.SetMovementSpeed(_currentSpeed);
            SnapToGround(immediate: false);
        }

        private void PickNextVillageWaypoint()
        {
            Vector3 anchor = ComputeVillageAnchor();
            Vector3 cur = transform.position;
            Vector3 toAnchor = new Vector3(anchor.x - cur.x, 0f, anchor.z - cur.z);
            float distFromAnchor = toAnchor.magnitude;

            // ~38% chance of an energetic sprint/run, ~62% pleasant village trot/walk
            bool shouldRun = Random.value < 0.38f;
            float minDist = shouldRun ? 6.5f : 3.2f;
            float maxDist = shouldRun ? 14.0f : 8.5f;

            for (int attempt = 0; attempt < 18; attempt++)
            {
                float leg = Random.Range(minDist, maxDist);
                float angle;
                if (distFromAnchor > _villageRoamRadius * 0.82f && toAnchor.sqrMagnitude > 0.01f)
                {
                    angle = Mathf.Atan2(toAnchor.z, toAnchor.x) + Random.Range(-0.95f, 0.95f);
                }
                else
                {
                    angle = Random.Range(0f, Mathf.PI * 2f);
                }

                Vector3 cand = new Vector3(cur.x + Mathf.Cos(angle) * leg, cur.y, cur.z + Mathf.Sin(angle) * leg);
                float candAnchorDist = Vector2.Distance(new Vector2(cand.x, cand.z), new Vector2(anchor.x, anchor.z));
                if (candAnchorDist > _villageRoamRadius && candAnchorDist >= distFromAnchor) continue;
                if (LandExpansionManager.IsPositionBlockedByLockedZone(cand, out _)) continue;
                if (IsInsideAnyBuildingOrObstacle(cand)) continue;

                // Midpoint clearance check so the dog routes naturally around buildings/fences
                Vector3 mid = Vector3.Lerp(cur, cand, 0.5f);
                if (IsInsideAnyBuildingOrObstacle(mid)) continue;

                _targetWorldPos = cand;
                _state = shouldRun ? DogBehaviorState.PlayfulRun : DogBehaviorState.PatrolWalk;
                _stateTimer = shouldRun ? 8.5f : 12.0f;
                return;
            }

            // Fallback: trot gently back toward doghouse porch
            if (_doghouse != null)
            {
                _targetWorldPos = _doghouse.PorchFrontWorldPos;
                _state = DogBehaviorState.PatrolWalk;
                _stateTimer = 8.0f;
            }
            else
            {
                _state = DogBehaviorState.IdlePause;
                _stateTimer = 1.5f;
            }
        }

        private bool StepTowardTarget(Vector3 target, float speed, float arriveDist, out float actualSpeed)
        {
            actualSpeed = 0f;
            Vector3 to = target - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float dist = flat.magnitude;
            if (dist <= arriveDist) return true;

            Vector3 dir = flat / dist;
            float step = Mathf.Min(dist, speed * Time.deltaTime);
            Vector3 probe = transform.position + dir * Mathf.Max(step, 0.55f);

            // Only apply obstacle-abort during casual roaming (never block returning to food bowl)
            if (_state != DogBehaviorState.RunToBowl)
            {
                if (LandExpansionManager.IsPositionBlockedByLockedZone(probe, out _) || IsInsideAnyBuildingOrObstacle(probe))
                {
                    return true; // Arrived/aborted -> pick fresh unobstructed path
                }
            }

            transform.position = new Vector3(
                transform.position.x + dir.x * step,
                transform.position.y,
                transform.position.z + dir.z * step);

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * (_state == DogBehaviorState.PlayfulRun ? 8.5f : 5.5f));
            actualSpeed = step / Mathf.Max(0.0001f, Time.deltaTime);
            return false;
        }

        private void FacePoint(Vector3 worldPos, float t)
        {
            Vector3 dir = worldPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), t);
        }

        private Vector3 ComputeVillageAnchor()
        {
            Vector3 villageCenter = new Vector3(
                LandExpansionManager.VillageCenterX,
                transform.position.y,
                LandExpansionManager.VillageCenterZ);
            if (_doghouse == null) return villageCenter;
            return Vector3.Lerp(villageCenter, _doghouse.transform.position, 0.42f);
        }

        private bool IsInsideAnyBuildingOrObstacle(Vector3 worldPos)
        {
            Vector3 checkCenter = new Vector3(worldPos.x, _groundedY + 0.55f, worldPos.z);
            Collider[] hits = Physics.OverlapBox(checkCenter, new Vector3(0.32f, 0.32f, 0.52f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Collider c = hits[i];
                if (c == null || !c.enabled || c.isTrigger || c is TerrainCollider) continue;
                if (IsSelfCollider(c)) continue;
                if (c.bounds.max.y <= _groundedY + 0.22f) continue;
                return true;
            }
            return false;
        }

        private bool IsSelfCollider(Collider col)
        {
            if (_selfColliders == null) return false;
            for (int i = 0; i < _selfColliders.Length; i++)
            {
                if (_selfColliders[i] == col) return true;
            }
            return false;
        }

        private void SnapToGround(bool immediate)
        {
            float groundY = SoilPlotPlacer.SampleGroundHeight(transform.position).y;
            if (!_hasGroundedY || immediate)
            {
                _groundedY = groundY;
                _hasGroundedY = true;
            }
            else
            {
                _groundedY = Mathf.Lerp(_groundedY, groundY, Time.deltaTime * 14f);
            }
            transform.position = new Vector3(transform.position.x, _groundedY, transform.position.z);
        }
    }
}
