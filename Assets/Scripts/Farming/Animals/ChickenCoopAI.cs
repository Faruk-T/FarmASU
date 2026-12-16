using FarmASU.Environment;
using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Pairs each chicken automatically with the nearest ChickenCoopController and respects the physical coop door:
    /// - Daytime: when the coop door is OPEN, indoor chickens walk outside and roam freely across the yard!
    ///   If the coop door is CLOSED, indoor chickens stay inside until the player opens the door.
    /// - Dusk/Night (18:30-06:00): outdoor chickens walk to the coop door.
    ///   * If the coop door is OPEN, they enter automatically and flutter-hop up onto their wooden perch ("Tünek").
    ///   * If the coop door is CLOSED, they wait patiently right outside the closed door until the player opens it!
    /// </summary>
    public class ChickenCoopAI : MonoBehaviour
    {
        private enum CoopBehaviorState
        {
            DayForageOutside = 0,
            DayInsideCoop = 1,
            WalkToTrough = 2,
            EatOrDrinkAtTrough = 3,
            WalkToCoopDoorNight = 4,
            WaitOutsideClosedDoor = 5,
            WalkInsideCoop = 6,
            HopToPerch = 7,
            RoostingOnPerch = 8,
            HopOffPerch = 9,
            WalkOutToYardMorning = 10
        }

        [SerializeField] private float _walkSpeed = 0.95f;
        [SerializeField] private float _hopDuration = 0.72f;

        private ChickenCoopController _pairedCoop;
        private int _perchSlotIndex;
        private CoopBehaviorState _state = CoopBehaviorState.DayForageOutside;

        private FarmAnimalWanderer _wanderer;
        private ChickenProceduralAnimator _animator;
        private BoxCollider _bodyCollider;
        private AudioSource _voiceSource;
        private static AudioClip s_sharedChickenLoopClip;

        private float _pairSearchTimer;
        private float _nextTroughVisitTimer;
        private float _stateTimer;
        private bool _visitingWater;
        private bool _exitingPassedDoor;

        private Vector3 _hopStartPos;
        private Quaternion _hopStartRot;
        private Vector3 _hopEndPos;
        private Quaternion _hopEndRot;
        private float _hopElapsed;

        public ChickenCoopController PairedCoop => _pairedCoop;

        public bool IsShelteredInsideCoop
        {
            get
            {
                if (_state == CoopBehaviorState.DayInsideCoop ||
                    _state == CoopBehaviorState.WalkInsideCoop ||
                    _state == CoopBehaviorState.HopToPerch ||
                    _state == CoopBehaviorState.RoostingOnPerch)
                {
                    return true;
                }
                return _pairedCoop != null && _pairedCoop.IsPointInsideCoop(transform.position);
            }
        }

        public void CommandCallToCoop()
        {
            if (_pairedCoop == null) TryPairWithNearestCoop();
            if (_pairedCoop == null) return;
            _pairedCoop.SetDoorOpen(true);
            if (!IsShelteredInsideCoop)
            {
                BeginGoToRoost();
            }
        }

        public void CommandReleaseToYard()
        {
            if (_pairedCoop == null) return;
            _pairedCoop.SetDoorOpen(true);
            if (_state == CoopBehaviorState.RoostingOnPerch || _state == CoopBehaviorState.HopToPerch || _state == CoopBehaviorState.DayInsideCoop)
            {
                BeginExitToYard();
            }
        }

        private void Awake()
        {
            _wanderer = GetComponent<FarmAnimalWanderer>();
            _animator = GetComponent<ChickenProceduralAnimator>();
            _bodyCollider = GetComponent<BoxCollider>();
            if (GetComponent<ChickenVoice>() == null)
            {
                gameObject.AddComponent<ChickenVoice>();
            }
        }

        private void Start()
        {
            _nextTroughVisitTimer = Random.Range(14f, 32f);
            TryPairWithNearestCoop();

            if (_pairedCoop != null)
            {
                if (ChickenCoopController.IsNightRoostTime())
                {
                    BeginGoToRoost();
                }
                else if (_pairedCoop.IsPointInsideCoop(transform.position))
                {
                    EnterDayInsideCoop();
                }
                else
                {
                    EnterDayForageOutside();
                }
            }
            else
            {
                EnterDayForageOutside();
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

        private void SetupLoopingChickenVoice()
        {
            if (s_sharedChickenLoopClip == null)
            {
                s_sharedChickenLoopClip = Resources.Load<AudioClip>("Audio/ChickenLoop");
            }
            if (s_sharedChickenLoopClip == null) return;

            _voiceSource = GetComponent<AudioSource>();
            if (_voiceSource == null)
            {
                _voiceSource = gameObject.AddComponent<AudioSource>();
            }

            _voiceSource.clip = s_sharedChickenLoopClip;
            _voiceSource.loop = true;
            _voiceSource.playOnAwake = false;
            _voiceSource.spatialBlend = 1.0f;
            _voiceSource.rolloffMode = AudioRolloffMode.Linear;
            _voiceSource.minDistance = 2.0f;
            _voiceSource.maxDistance = 18.0f;
            _voiceSource.volume = 0.42f;
            _voiceSource.pitch = Random.Range(0.94f, 1.07f);

            if (s_sharedChickenLoopClip.length > 0.1f)
            {
                _voiceSource.time = Random.Range(0f, s_sharedChickenLoopClip.length * 0.9f);
            }
            _voiceSource.Play();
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

                if (_state != CoopBehaviorState.DayForageOutside)
                {
                    EnterDayForageOutside();
                }
                return;
            }

            bool isNight = ChickenCoopController.IsNightRoostTime();
            bool doorOpen = _pairedCoop.IsDoorOpen;

            switch (_state)
            {
                case CoopBehaviorState.DayForageOutside:
                    if (isNight)
                    {
                        BeginGoToRoost();
                        return;
                    }

                    // If chicken happens to be inside the coop during the day, switch to indoor logic so opening the door lets it out!
                    if (_pairedCoop.IsPointInsideCoop(transform.position))
                    {
                        if (doorOpen)
                        {
                            BeginExitToYard();
                        }
                        else
                        {
                            EnterDayInsideCoop();
                        }
                        return;
                    }

                    // Occasionally walk inside to eat/drink ONLY when the coop door is open!
                    _nextTroughVisitTimer -= Time.deltaTime;
                    if (_nextTroughVisitTimer <= 0f)
                    {
                        _nextTroughVisitTimer = Random.Range(24f, 44f);
                        if (doorOpen && _pairedCoop.HasFeedAndWater && Vector3.Distance(transform.position, _pairedCoop.transform.position) < 26f)
                        {
                            _visitingWater = Random.value > 0.5f;
                            SetWanderEnabled(false);
                            _state = CoopBehaviorState.WalkToTrough;
                            _stateTimer = 24f;
                        }
                    }
                    break;

                case CoopBehaviorState.DayInsideCoop:
                    if (isNight)
                    {
                        BeginGoToRoost();
                        return;
                    }

                    // The instant the player opens the coop door during daytime, exit outside to roam freely!
                    if (doorOpen)
                    {
                        BeginExitToYard();
                        return;
                    }

                    // While door is closed during daytime, occasionally visit indoor feed/water troughs
                    _nextTroughVisitTimer -= Time.deltaTime;
                    if (_nextTroughVisitTimer <= 0f)
                    {
                        _nextTroughVisitTimer = Random.Range(18f, 34f);
                        if (_pairedCoop.HasFeedAndWater)
                        {
                            _visitingWater = Random.value > 0.5f;
                            SetWanderEnabled(false);
                            _state = CoopBehaviorState.WalkToTrough;
                            _stateTimer = 8f;
                        }
                    }
                    break;

                case CoopBehaviorState.WalkToTrough:
                    if (isNight)
                    {
                        BeginGoToRoost();
                        return;
                    }
                    bool insideCoop = _pairedCoop.IsPointInsideCoop(transform.position);
                    // If outside and door was shut before entering, cancel trough visit cleanly
                    if (!doorOpen && !insideCoop)
                    {
                        EnterDayForageOutside();
                        return;
                    }
                    _stateTimer -= Time.deltaTime;
                    if (_stateTimer <= 0f)
                    {
                        // Never enter EatOrDrinkAtTrough in thin air outdoors on timeout
                        if (insideCoop) EnterDayInsideCoop();
                        else EnterDayForageOutside();
                        return;
                    }
                    // Route outdoor chickens through the open coop doorway so they never walk through solid coop walls
                    Vector3 troughPos = _visitingWater ? _pairedCoop.WaterTroughStandWorldPos : _pairedCoop.FeedTroughStandWorldPos;
                    if (!insideCoop)
                    {
                        Vector3 doorOut = _pairedCoop.DoorOutsideWorldPos;
                        Vector3 doorIn = _pairedCoop.DoorInsideWorldPos;
                        Vector2 posXZ = new Vector2(transform.position.x, transform.position.z);
                        Vector2 outXZ = new Vector2(doorOut.x, doorOut.z);
                        Vector3 waypoint = Vector2.Distance(posXZ, outXZ) > 0.65f ? doorOut : doorIn;
                        MoveSmoothlyToward(waypoint, _walkSpeed, 0.25f);
                    }
                    else if (MoveSmoothlyToward(troughPos, _walkSpeed, 0.28f))
                    {
                        _state = CoopBehaviorState.EatOrDrinkAtTrough;
                        _stateTimer = Random.Range(3.0f, 4.5f);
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
                        if (doorOpen)
                        {
                            BeginExitToYard();
                        }
                        else
                        {
                            EnterDayInsideCoop();
                        }
                    }
                    break;

                case CoopBehaviorState.WalkToCoopDoorNight:
                    if (!isNight)
                    {
                        EnterDayForageOutside();
                        return;
                    }
                    _stateTimer -= Time.deltaTime;
                    Vector3 waitSpot = _pairedCoop.GetDoorWaitWorldPos(_perchSlotIndex);
                    if (MoveSmoothlyToward(waitSpot, _walkSpeed * 1.15f, 0.32f) || _stateTimer <= 0f)
                    {
                        if (doorOpen)
                        {
                            _state = CoopBehaviorState.WalkInsideCoop;
                            _stateTimer = 8f;
                        }
                        else
                        {
                            // Door is closed at night -> wait patiently right outside the closed coop door!
                            _state = CoopBehaviorState.WaitOutsideClosedDoor;
                        }
                    }
                    break;

                case CoopBehaviorState.WaitOutsideClosedDoor:
                    if (!isNight)
                    {
                        EnterDayForageOutside();
                        return;
                    }
                    FacePoint(_pairedCoop.DoorInsideWorldPos, Time.deltaTime * 4f);
                    // As soon as the player opens the coop door, immediately walk inside and roost!
                    if (doorOpen)
                    {
                        _state = CoopBehaviorState.WalkInsideCoop;
                        _stateTimer = 8f;
                    }
                    break;

                case CoopBehaviorState.WalkInsideCoop:
                    if (!isNight)
                    {
                        if (doorOpen) BeginExitToYard();
                        else EnterDayInsideCoop();
                        return;
                    }
                    // If door was closed while chicken is still outside, stop and wait outside!
                    if (!doorOpen && !_pairedCoop.IsPointInsideCoop(transform.position))
                    {
                        _state = CoopBehaviorState.WaitOutsideClosedDoor;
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
                        // Morning: walk outside freely ONLY if the coop door is open; otherwise stay inside until opened!
                        if (doorOpen)
                        {
                            BeginExitToYard();
                        }
                        else
                        {
                            EnterDayInsideCoop();
                        }
                    }
                    break;

                case CoopBehaviorState.WalkOutToYardMorning:
                    if (isNight)
                    {
                        BeginGoToRoost();
                        return;
                    }
                    // If the player shuts the door while chicken is still inside, stop inside cleanly!
                    if (!_exitingPassedDoor && !doorOpen && _pairedCoop.IsPointInsideCoop(transform.position))
                    {
                        EnterDayInsideCoop();
                        return;
                    }

                    _stateTimer -= Time.deltaTime;
                    if (!_exitingPassedDoor)
                    {
                        if (MoveSmoothlyToward(_pairedCoop.DoorOutsideWorldPos, _walkSpeed, 0.38f) || _stateTimer <= 0f)
                        {
                            _exitingPassedDoor = true;
                            _stateTimer = 8f;
                        }
                    }
                    else
                    {
                        Vector3 yardSpot = _pairedCoop.GetYardForageSpotWorldPos(_perchSlotIndex);
                        if (MoveSmoothlyToward(yardSpot, _walkSpeed, 0.45f) || _stateTimer <= 0f)
                        {
                            EnterDayForageOutside();
                        }
                    }
                    break;
            }
        }

        private void BeginGoToRoost()
        {
            SetWanderEnabled(false);
            _animator?.SetForcePecking(false);
            _animator?.SetRoosting(false);

            if (_pairedCoop.IsPointInsideCoop(transform.position))
            {
                _state = CoopBehaviorState.WalkInsideCoop;
                _stateTimer = 6f;
            }
            else
            {
                _state = CoopBehaviorState.WalkToCoopDoorNight;
                _stateTimer = 45f;
            }
        }

        private void BeginExitToYard()
        {
            SetWanderEnabled(false);
            _animator?.SetForcePecking(false);
            _animator?.SetRoosting(false);
            _exitingPassedDoor = !_pairedCoop.IsPointInsideCoop(transform.position);
            _state = CoopBehaviorState.WalkOutToYardMorning;
            _stateTimer = 10f;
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
            if (_bodyCollider != null) _bodyCollider.enabled = false;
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

        private void EnterDayForageOutside()
        {
            _state = CoopBehaviorState.DayForageOutside;
            _animator?.SetRoosting(false);
            _animator?.SetForcePecking(false);
            if (_bodyCollider != null) _bodyCollider.enabled = true;
            SetWanderEnabled(true);

            if (_wanderer != null)
            {
                Vector3 villageCenter = new Vector3(
                    LandExpansionManager.VillageCenterX,
                    transform.position.y,
                    LandExpansionManager.VillageCenterZ);
                Vector3 anchor = _pairedCoop != null
                    ? Vector3.Lerp(villageCenter, _pairedCoop.transform.position, 0.35f)
                    : villageCenter;

                _wanderer.ConfigureFreeVillageRoam(
                    villageAnchor: anchor,
                    maxRoamRadius: 19.0f,
                    minLegDist: 2.8f,
                    maxLegDist: 8.5f,
                    moveSpeed: 0.92f);
            }
        }

        private void EnterDayInsideCoop()
        {
            _state = CoopBehaviorState.DayInsideCoop;
            _animator?.SetRoosting(false);
            _animator?.SetForcePecking(false);
            if (_bodyCollider != null) _bodyCollider.enabled = true;
            SetWanderEnabled(true);
            _wanderer?.Configure(1.4f, 0.65f);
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
