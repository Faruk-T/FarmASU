using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Pairs each chicken automatically with the nearest ChickenCoopController and orchestrates:
    /// - Automatic dusk/night return into the coop + winged flutter-hop onto its wooden perch ("Tünek").
    /// - Cozy sleeping/roosting pose on the perch until dawn (06:00).
    /// - Morning flutter-hop off the perch back into the coop yard to forage.
    /// - Periodic daytime walks to the coop's Feed & Water troughs to eat/drink.
    /// </summary>
    public class ChickenCoopAI : MonoBehaviour
    {
        private enum CoopBehaviorState
        {
            DayForage = 0,
            WalkToTrough = 1,
            EatOrDrinkAtTrough = 2,
            WalkToCoopDoor = 3,
            WalkInsideCoop = 4,
            HopToPerch = 5,
            RoostingOnPerch = 6,
            HopOffPerch = 7,
            ExitCoopMorning = 8
        }

        [SerializeField] private float _walkSpeed = 0.95f;
        [SerializeField] private float _hopDuration = 0.72f;

        private ChickenCoopController _pairedCoop;
        private int _perchSlotIndex;
        private CoopBehaviorState _state = CoopBehaviorState.DayForage;

        private FarmAnimalWanderer _wanderer;
        private ChickenProceduralAnimator _animator;
        private BoxCollider _bodyCollider;

        private float _pairSearchTimer;
        private float _nextTroughVisitTimer;
        private float _stateTimer;
        private bool _visitingWater;

        private Vector3 _hopStartPos;
        private Quaternion _hopStartRot;
        private Vector3 _hopEndPos;
        private Quaternion _hopEndRot;
        private float _hopElapsed;

        public ChickenCoopController PairedCoop => _pairedCoop;

        private void Awake()
        {
            _wanderer = GetComponent<FarmAnimalWanderer>();
            _animator = GetComponent<ChickenProceduralAnimator>();
            _bodyCollider = GetComponent<BoxCollider>();
        }

        private void Start()
        {
            _nextTroughVisitTimer = Random.Range(14f, 32f);
            TryPairWithNearestCoop();

            // If spawned/loaded during nighttime while already paired, head cleanly to roost!
            if (_pairedCoop != null && ChickenCoopController.IsNightRoostTime())
            {
                BeginGoToRoost();
            }
        }

        private void OnDestroy()
        {
            if (_pairedCoop != null)
            {
                _pairedCoop.UnregisterChicken(this);
                _pairedCoop = null;
            }
        }

        private void TryPairWithNearestCoop()
        {
            if (_pairedCoop != null && _pairedCoop.isActiveAndEnabled) return;

            ChickenCoopController nearest = ChickenCoopController.FindNearestAvailableCoop(transform.position, 28f);
            if (nearest != null && nearest.RegisterChicken(this, out int slot))
            {
                _pairedCoop = nearest;
                _perchSlotIndex = slot;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (_pairedCoop == null || !_pairedCoop.isActiveAndEnabled)
            {
                _pairSearchTimer -= Time.deltaTime;
                if (_pairSearchTimer <= 0f)
                {
                    _pairSearchTimer = 2.0f;
                    TryPairWithNearestCoop();
                }

                // Ensure free wandering if no coop is nearby yet
                if (_state != CoopBehaviorState.DayForage)
                {
                    ReturnToDayForage();
                }
                return;
            }

            bool isNight = ChickenCoopController.IsNightRoostTime();

            switch (_state)
            {
                case CoopBehaviorState.DayForage:
                    if (isNight)
                    {
                        BeginGoToRoost();
                        return;
                    }

                    _nextTroughVisitTimer -= Time.deltaTime;
                    if (_nextTroughVisitTimer <= 0f)
                    {
                        _nextTroughVisitTimer = Random.Range(24f, 44f);
                        if (_pairedCoop.HasFeedAndWater && Vector3.Distance(transform.position, _pairedCoop.transform.position) < 12f)
                        {
                            _visitingWater = Random.value > 0.5f;
                            SetWanderEnabled(false);
                            _state = CoopBehaviorState.WalkToTrough;
                            _stateTimer = 10f;
                        }
                    }
                    break;

                case CoopBehaviorState.WalkToTrough:
                    if (isNight)
                    {
                        BeginGoToRoost();
                        return;
                    }
                    _stateTimer -= Time.deltaTime;
                    Vector3 troughPos = _visitingWater ? _pairedCoop.WaterTroughStandWorldPos : _pairedCoop.FeedTroughStandWorldPos;
                    if (MoveSmoothlyToward(troughPos, _walkSpeed, 0.28f) || _stateTimer <= 0f)
                    {
                        _state = CoopBehaviorState.EatOrDrinkAtTrough;
                        _stateTimer = Random.Range(3.2f, 4.8f);
                        _animator?.SetForcePecking(true);
                    }
                    break;

                case CoopBehaviorState.EatOrDrinkAtTrough:
                    if (isNight)
                    {
                        _animator?.SetForcePecking(false);
                        BeginGoToRoost();
                        return;
                    }
                    Vector3 lookPos = _visitingWater ? _pairedCoop.WaterTroughLookWorldPos : _pairedCoop.FeedTroughLookWorldPos;
                    FacePoint(lookPos, Time.deltaTime * 6f);
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        _animator?.SetForcePecking(false);
                        ReturnToDayForage();
                    }
                    break;

                case CoopBehaviorState.WalkToCoopDoor:
                    if (!isNight)
                    {
                        ReturnToDayForage();
                        return;
                    }
                    _stateTimer -= Time.deltaTime;
                    if (MoveSmoothlyToward(_pairedCoop.DoorOutsideWorldPos, _walkSpeed * 1.15f, 0.35f) || _stateTimer <= 0f)
                    {
                        _state = CoopBehaviorState.WalkInsideCoop;
                        _stateTimer = 8f;
                    }
                    break;

                case CoopBehaviorState.WalkInsideCoop:
                    if (!isNight)
                    {
                        ReturnToDayForage();
                        return;
                    }
                    _stateTimer -= Time.deltaTime;
                    if (MoveSmoothlyToward(_pairedCoop.DoorInsideWorldPos, _walkSpeed * 1.10f, 0.35f) || _stateTimer <= 0f)
                    {
                        BeginHopToPerch();
                    }
                    break;

                case CoopBehaviorState.HopToPerch:
                    if (UpdateParabolicHop(arcHeight: 0.42f))
                    {
                        _state = CoopBehaviorState.RoostingOnPerch;
                        _animator?.SetRoosting(true);
                    }
                    break;

                case CoopBehaviorState.RoostingOnPerch:
                    // Keep chicken gently seated on its assigned perch bar until dawn
                    if (_pairedCoop.GetPerchSlotWorldPose(_perchSlotIndex, out Vector3 pPos, out Quaternion pRot))
                    {
                        transform.position = pPos;
                        transform.rotation = Quaternion.Slerp(transform.rotation, pRot, Time.deltaTime * 4f);
                    }
                    if (!isNight)
                    {
                        BeginHopOffPerch();
                    }
                    break;

                case CoopBehaviorState.HopOffPerch:
                    if (UpdateParabolicHop(arcHeight: 0.32f))
                    {
                        _state = CoopBehaviorState.ExitCoopMorning;
                        _stateTimer = 8f;
                    }
                    break;

                case CoopBehaviorState.ExitCoopMorning:
                    _stateTimer -= Time.deltaTime;
                    if (MoveSmoothlyToward(_pairedCoop.DoorOutsideWorldPos, _walkSpeed, 0.40f) || _stateTimer <= 0f)
                    {
                        ReturnToDayForage();
                    }
                    break;
            }
        }

        private void BeginGoToRoost()
        {
            SetWanderEnabled(false);
            _animator?.SetForcePecking(false);
            _animator?.SetRoosting(false);

            // If chicken is already inside the coop footprint, skip outside door and go straight to inside -> perch!
            Vector3 localInCoop = _pairedCoop.transform.InverseTransformPoint(transform.position);
            bool alreadyInside = Mathf.Abs(localInCoop.x) < 3.1f && localInCoop.z > -2.0f && localInCoop.z < 0.75f;
            if (alreadyInside)
            {
                _state = CoopBehaviorState.WalkInsideCoop;
                _stateTimer = 6f;
            }
            else
            {
                _state = CoopBehaviorState.WalkToCoopDoor;
                _stateTimer = 18f;
            }
        }

        private void BeginHopToPerch()
        {
            _pairedCoop.GetPerchSlotWorldPose(_perchSlotIndex, out Vector3 targetPos, out Quaternion targetRot);
            _hopStartPos = transform.position;
            _hopStartRot = transform.rotation;
            _hopEndPos = targetPos;
            _hopEndRot = targetRot;
            _hopElapsed = 0f;
            _state = CoopBehaviorState.HopToPerch;
            if (_bodyCollider != null) _bodyCollider.enabled = false; // Avoid catching on lower perch rail mid-flutter
            _animator?.TriggerWingFlap(_hopDuration + 0.15f);
        }

        private void BeginHopOffPerch()
        {
            _animator?.SetRoosting(false);
            _hopStartPos = transform.position;
            _hopStartRot = transform.rotation;
            _hopEndPos = _pairedCoop.DoorInsideWorldPos;
            Vector3 dir = _hopEndPos - _hopStartPos;
            dir.y = 0f;
            _hopEndRot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : transform.rotation;
            _hopElapsed = 0f;
            _state = CoopBehaviorState.HopOffPerch;
            if (_bodyCollider != null) _bodyCollider.enabled = false;
            _animator?.TriggerWingFlap(_hopDuration + 0.12f);
        }

        private bool UpdateParabolicHop(float arcHeight)
        {
            _hopElapsed += Time.deltaTime;
            float u = Mathf.Clamp01(_hopElapsed / Mathf.Max(0.25f, _hopDuration));
            float smooth = Mathf.SmoothStep(0f, 1f, u);
            Vector3 pos = Vector3.Lerp(_hopStartPos, _hopEndPos, smooth);
            pos.y += Mathf.Sin(u * Mathf.PI) * arcHeight;
            transform.position = pos;
            transform.rotation = Quaternion.Slerp(_hopStartRot, _hopEndRot, smooth);

            if (u >= 1f)
            {
                transform.position = _hopEndPos;
                transform.rotation = _hopEndRot;
                if (_bodyCollider != null) _bodyCollider.enabled = true;
                return true;
            }
            return false;
        }

        private void ReturnToDayForage()
        {
            _state = CoopBehaviorState.DayForage;
            _animator?.SetRoosting(false);
            _animator?.SetForcePecking(false);
            if (_bodyCollider != null) _bodyCollider.enabled = true;
            SetWanderEnabled(true);
            _wanderer?.ResetHomeToCurrentPosition();
        }

        private void SetWanderEnabled(bool enabledState)
        {
            if (_wanderer != null)
            {
                _wanderer.enabled = enabledState;
            }
        }

        private bool MoveSmoothlyToward(Vector3 targetWorldPos, float speed, float arriveThreshold)
        {
            Vector3 to = targetWorldPos - transform.position;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float dist = flat.magnitude;
            if (dist <= arriveThreshold)
            {
                return true;
            }

            Vector3 dir = flat / dist;
            float step = Mathf.Min(dist, speed * Time.deltaTime);
            Vector3 next = transform.position + dir * step;
            next.y = Mathf.Lerp(transform.position.y, targetWorldPos.y, Time.deltaTime * 6f);
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), Time.deltaTime * 6f);
            return false;
        }

        private void FacePoint(Vector3 worldTarget, float slerpT)
        {
            Vector3 dir = worldTarget - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), slerpT);
        }
    }
}
