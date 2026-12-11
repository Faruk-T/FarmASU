using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Autonomous Honeybee AI with richly inspectable close-up behaviors:
    /// 1) Curved natural bee flight with gentle hover weaving & banked turns.
    /// 2) Slow, detailed landing flare (nose-up braking + legs extending down) onto the hive's wooden flight board or oval hole rim.
    /// 3) Pause on entrance ledge (wings folded neatly back, antennae scanning, occasional fanner-bee wing buzz).
    /// 4) Step-by-step tripod-gait crawl across the board straight INTO the dark hive entrance slot or oval hole.
    /// 5) Stays inside delivering nectar/pollen, then visibly crawls head-first BACK OUT onto the ledge and lifts off.
    /// 6) Forages surrounding wildflowers & farm crops: hovers above petals, lands gently, dips head to sip nectar, then flies home!
    /// 7) Also lands & rests on the galvanized hive roof and wooden flight board edges.
    /// </summary>
    public class BeeAgentAI : MonoBehaviour
    {
        private enum BeeState
        {
            OrbitHover = 0,
            FlyToEntryApproach = 1,
            LandingFlareOnLedge = 2,
            PauseOnLedgeBeforeEnter = 3,
            CrawlLedgeToMouth = 4,
            CrawlMouthToInside = 5,
            InsideHive = 6,
            CrawlInsideToMouth = 7,
            CrawlMouthToLedge = 8,
            PauseBeforeTakeoff = 9,
            TakeoffAscent = 10,
            FlyToFlower = 11,
            HoverOverFlower = 12,
            LandOnFlower = 13,
            SipFlower = 14,
            FlyToRest = 15,
            LandOnRest = 16,
            RestOnHive = 17
        }

        private BeehiveColonyController _colony;
        private BeeProceduralAnimator _anim;
        private Renderer[] _renderers;

        private BeeState _state = BeeState.OrbitHover;
        private BeehiveColonyController.HiveEntryPath _activeEntry;

        private Vector3 _startPos;
        private Vector3 _ctrlPos;
        private Vector3 _targetPos;
        private Vector3 _targetForward = Vector3.forward;
        private float _moveDuration = 1f;
        private float _moveElapsed;
        private float _stateTimer;
        private float _seed;
        private bool _carryingNectar;

        // Smooth crawl speed (slow enough that inspecting the hive up close clearly shows every leg step & wing fold!)
        private const float CrawlSpeed = 0.085f;
        private const float FlightSpeed = 1.15f;

        public void Initialize(BeehiveColonyController colony, int index)
        {
            _colony = colony;
            _anim = GetComponent<BeeProceduralAnimator>();
            if (_anim == null) _anim = gameObject.AddComponent<BeeProceduralAnimator>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _seed = index * 13.7f + Random.Range(0f, 5f);

            // Stagger initial behaviors so from the very first second bees are visibly entering holes, exiting,
            // sipping wildflowers, resting on the hive, and buzzing around!
            int bucket = index % 5;
            if (bucket == 0)
            {
                BeginApproachHiveEntry(immediateClose: true);
            }
            else if (bucket == 1)
            {
                BeginStartInsideAndCrawlOut();
            }
            else if (bucket == 2)
            {
                BeginFlyToFlower();
            }
            else if (bucket == 3)
            {
                BeginFlyToRestPerch();
            }
            else
            {
                BeginOrbitHover(Random.Range(1.2f, 2.8f));
            }
        }

        private void OnDestroy()
        {
            if (_colony != null && _activeEntry != null)
            {
                _colony.ReleaseEntry(_activeEntry, this);
                _activeEntry = null;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying || _colony == null) return;
            float dt = Time.deltaTime;
            if (dt <= 1e-5f) return;

            switch (_state)
            {
                case BeeState.OrbitHover:
                    UpdateOrbitHover(dt);
                    break;
                case BeeState.FlyToEntryApproach:
                    UpdateCurvedFlight(dt, onArrive: BeginLandingFlareOnLedge);
                    break;
                case BeeState.LandingFlareOnLedge:
                    UpdateLandingDescent(dt, nextState: BeeState.PauseOnLedgeBeforeEnter, pauseMin: 0.7f, pauseMax: 1.45f,
                        onLand: () =>
                        {
                            _anim.Mode = BeeAnimMode.Resting;
                            _anim.FanningWings = Random.value < 0.25f;
                        });
                    break;
                case BeeState.PauseOnLedgeBeforeEnter:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _anim.FanningWings = false;
                        BeginCrawlToMouth();
                    }
                    break;
                case BeeState.CrawlLedgeToMouth:
                    UpdateCrawlSegment(dt, onArrive: BeginCrawlToInside);
                    break;
                case BeeState.CrawlMouthToInside:
                    UpdateCrawlSegment(dt, onArrive: EnterDarkInterior);
                    break;
                case BeeState.InsideHive:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        BeginCrawlOutFromInside();
                    }
                    break;
                case BeeState.CrawlInsideToMouth:
                    UpdateCrawlSegment(dt, onArrive: BeginCrawlMouthToLedge);
                    break;
                case BeeState.CrawlMouthToLedge:
                    UpdateCrawlSegment(dt, onArrive: () =>
                    {
                        _state = BeeState.PauseBeforeTakeoff;
                        _stateTimer = Random.Range(0.45f, 0.95f);
                        _anim.Mode = BeeAnimMode.Resting;
                        _anim.FanningWings = false;
                    });
                    break;
                case BeeState.PauseBeforeTakeoff:
                    _stateTimer -= dt;
                    // Spread & rev wings cleanly for the final 0.28s before lifting off!
                    if (_stateTimer < 0.28f)
                    {
                        _anim.Mode = BeeAnimMode.LandingFlare;
                    }
                    if (_stateTimer <= 0f)
                    {
                        BeginTakeoffFromLedge();
                    }
                    break;
                case BeeState.TakeoffAscent:
                    UpdateCurvedFlight(dt, onArrive: () =>
                    {
                        ReleaseActiveEntry();
                        PickNextOutdoorActivity();
                    });
                    break;
                case BeeState.FlyToFlower:
                    UpdateCurvedFlight(dt, onArrive: () =>
                    {
                        _state = BeeState.HoverOverFlower;
                        _stateTimer = Random.Range(0.55f, 1.15f);
                        _anim.Mode = BeeAnimMode.Flying;
                    });
                    break;
                case BeeState.HoverOverFlower:
                    UpdateFlowerHover(dt);
                    break;
                case BeeState.LandOnFlower:
                    UpdateLandingDescent(dt, nextState: BeeState.SipFlower, pauseMin: 2.6f, pauseMax: 5.2f,
                        onLand: () =>
                        {
                            _anim.Mode = BeeAnimMode.SippingFlower;
                            _anim.FanningWings = false;
                            _carryingNectar = true;
                        });
                    break;
                case BeeState.SipFlower:
                    _stateTimer -= dt;
                    // Gently rotate slightly on flower center as bee sips around petals
                    transform.Rotate(Vector3.up, Mathf.Sin((Time.time + _seed) * 1.1f) * 18f * dt, Space.World);
                    if (_stateTimer <= 0f)
                    {
                        // Take off upward from flower & return to hive or visit another flower!
                        Vector3 liftTarget = transform.position + Vector3.up * Random.Range(0.45f, 0.80f) + Random.insideUnitSphere * 0.25f;
                        liftTarget.y = Mathf.Max(transform.position.y + 0.35f, liftTarget.y);
                        SetupCurvedFlight(liftTarget, 0.72f);
                        _state = BeeState.TakeoffAscent;
                        _anim.Mode = BeeAnimMode.Flying;
                    }
                    break;
                case BeeState.FlyToRest:
                    UpdateCurvedFlight(dt, onArrive: BeginLandOnRest);
                    break;
                case BeeState.LandOnRest:
                    UpdateLandingDescent(dt, nextState: BeeState.RestOnHive, pauseMin: 2.4f, pauseMax: 5.0f,
                        onLand: () =>
                        {
                            _anim.Mode = BeeAnimMode.Resting;
                            _anim.FanningWings = Random.value < 0.30f;
                        });
                    break;
                case BeeState.RestOnHive:
                    _stateTimer -= dt;
                    if (_stateTimer <= 0f)
                    {
                        _anim.FanningWings = false;
                        Vector3 liftTarget = transform.position + Vector3.up * 0.38f + transform.forward * 0.22f;
                        SetupCurvedFlight(liftTarget, 0.65f);
                        _state = BeeState.TakeoffAscent;
                        _anim.Mode = BeeAnimMode.Flying;
                    }
                    break;
            }
        }

        private void PickNextOutdoorActivity()
        {
            float r = Random.value;
            if (_carryingNectar)
            {
                // Returning with nectar -> high chance to head right back into a hive hole!
                if (r < 0.75f) BeginApproachHiveEntry(immediateClose: false);
                else BeginFlyToFlower();
                return;
            }

            if (r < 0.42f) BeginFlyToFlower();
            else if (r < 0.74f) BeginApproachHiveEntry(immediateClose: false);
            else if (r < 0.90f) BeginFlyToRestPerch();
            else BeginOrbitHover(Random.Range(1.8f, 3.6f));
        }

        private void BeginOrbitHover(float duration)
        {
            ReleaseActiveEntry();
            _state = BeeState.OrbitHover;
            _stateTimer = duration;
            _anim.Mode = BeeAnimMode.Flying;
            _anim.FanningWings = false;
            SetVisualVisible(true);
        }

        private void UpdateOrbitHover(float dt)
        {
            _stateTimer -= dt;
            Vector3 hub = _colony.GetHoverHubWorldPos();
            float t = Time.time * 1.45f + _seed;
            // Classic figure-8 honeybee orientation dance in front of the beehive!
            Vector3 desired = hub + new Vector3(
                Mathf.Sin(t) * 0.58f,
                Mathf.Sin(t * 2.1f) * 0.18f + 0.08f,
                Mathf.Sin(t * 2.0f) * 0.34f);

            Vector3 prev = transform.position;
            transform.position = Vector3.Lerp(prev, desired, 1f - Mathf.Exp(-dt * 3.4f));
            Vector3 vel = (transform.position - prev) / dt;
            if (vel.sqrMagnitude > 0.002f)
            {
                Vector3 flatDir = vel.normalized;
                Quaternion targetRot = Quaternion.LookRotation(flatDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 6.5f);
            }

            if (_stateTimer <= 0f)
            {
                PickNextOutdoorActivity();
            }
        }

        private void BeginApproachHiveEntry(bool immediateClose)
        {
            ReleaseActiveEntry();
            _activeEntry = _colony.TryReserveEntry(this, preferFront: true);
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                BeginOrbitHover(2.0f);
                return;
            }

            SetVisualVisible(true);
            Vector3 outDir = _activeEntry.OutwardDir;
            Vector3 approachPt = _activeEntry.LedgePos + outDir * 0.24f + Vector3.up * 0.13f;

            if (immediateClose)
            {
                transform.position = approachPt + outDir * 0.28f + Vector3.up * 0.08f;
            }

            SetupCurvedFlight(approachPt, FlightSpeed);
            _state = BeeState.FlyToEntryApproach;
            _anim.Mode = BeeAnimMode.Flying;
            _anim.FanningWings = false;
        }

        private void BeginLandingFlareOnLedge()
        {
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                BeginOrbitHover(1.5f);
                return;
            }

            _startPos = transform.position;
            _targetPos = _activeEntry.LedgePos;
            _targetForward = -_activeEntry.OutwardDir; // Face straight INTO the hive hole!
            _moveDuration = 0.52f;
            _moveElapsed = 0f;
            _state = BeeState.LandingFlareOnLedge;
            _anim.Mode = BeeAnimMode.LandingFlare;
        }

        private void BeginCrawlToMouth()
        {
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                BeginOrbitHover(1.5f);
                return;
            }

            _startPos = transform.position;
            _targetPos = _activeEntry.MouthPos;
            float dist = Vector3.Distance(_startPos, _targetPos);
            _moveDuration = Mathf.Max(0.45f, dist / CrawlSpeed);
            _moveElapsed = 0f;
            _state = BeeState.CrawlLedgeToMouth;
            _anim.Mode = BeeAnimMode.Crawling;
            _anim.FanningWings = false;
        }

        private void BeginCrawlToInside()
        {
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                BeginOrbitHover(1.5f);
                return;
            }

            _startPos = transform.position;
            _targetPos = _activeEntry.InsidePos;
            float dist = Vector3.Distance(_startPos, _targetPos);
            _moveDuration = Mathf.Max(0.65f, dist / (CrawlSpeed * 0.92f));
            _moveElapsed = 0f;
            _state = BeeState.CrawlMouthToInside;
            _anim.Mode = BeeAnimMode.Crawling;
        }

        private void EnterDarkInterior()
        {
            _carryingNectar = false;
            SetVisualVisible(false);
            _state = BeeState.InsideHive;
            _stateTimer = Random.Range(2.8f, 6.2f);
            _anim.Mode = BeeAnimMode.Resting;
        }

        private void BeginStartInsideAndCrawlOut()
        {
            _activeEntry = _colony.TryReserveEntry(this, preferFront: true);
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                BeginOrbitHover(1.5f);
                return;
            }

            transform.position = _activeEntry.InsidePos;
            transform.rotation = Quaternion.LookRotation(_activeEntry.OutwardDir, Vector3.up);
            SetVisualVisible(false);
            _state = BeeState.InsideHive;
            _stateTimer = Random.Range(0.4f, 1.4f);
        }

        private void BeginCrawlOutFromInside()
        {
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                SetVisualVisible(true);
                BeginOrbitHover(1.5f);
                return;
            }

            SetVisualVisible(true);
            _startPos = _activeEntry.InsidePos;
            _targetPos = _activeEntry.MouthPos;
            transform.position = _startPos;
            transform.rotation = Quaternion.LookRotation(_activeEntry.OutwardDir, Vector3.up);
            float dist = Vector3.Distance(_startPos, _targetPos);
            _moveDuration = Mathf.Max(0.65f, dist / (CrawlSpeed * 0.92f));
            _moveElapsed = 0f;
            _state = BeeState.CrawlInsideToMouth;
            _anim.Mode = BeeAnimMode.Crawling;
            _anim.FanningWings = false;
        }

        private void BeginCrawlMouthToLedge()
        {
            if (_activeEntry == null || !_activeEntry.IsValid)
            {
                BeginOrbitHover(1.5f);
                return;
            }

            _startPos = transform.position;
            _targetPos = _activeEntry.LedgePos;
            float dist = Vector3.Distance(_startPos, _targetPos);
            _moveDuration = Mathf.Max(0.45f, dist / CrawlSpeed);
            _moveElapsed = 0f;
            _state = BeeState.CrawlMouthToLedge;
            _anim.Mode = BeeAnimMode.Crawling;
        }

        private void BeginTakeoffFromLedge()
        {
            Vector3 outDir = _activeEntry != null && _activeEntry.IsValid ? _activeEntry.OutwardDir : transform.forward;
            Vector3 climbTarget = transform.position + outDir * Random.Range(0.32f, 0.55f) + Vector3.up * Random.Range(0.24f, 0.45f);
            SetupCurvedFlight(climbTarget, 0.78f);
            _state = BeeState.TakeoffAscent;
            _anim.Mode = BeeAnimMode.Flying;
            _anim.FanningWings = false;
        }

        private void BeginFlyToFlower()
        {
            ReleaseActiveEntry();
            SetVisualVisible(true);
            Vector3 petalPos = _colony.PickFlowerLandingPoint();
            _targetPos = petalPos;
            Vector3 hoverAbove = petalPos + Vector3.up * 0.24f;
            SetupCurvedFlight(hoverAbove, FlightSpeed * Random.Range(0.85f, 1.15f));
            _state = BeeState.FlyToFlower;
            _anim.Mode = BeeAnimMode.Flying;
            _anim.FanningWings = false;
        }

        private void UpdateFlowerHover(float dt)
        {
            _stateTimer -= dt;
            Vector3 flowerCenter = _targetPos - Vector3.up * 0.24f;
            float t = Time.time * 4.5f + _seed;
            Vector3 hoverPt = flowerCenter + new Vector3(Mathf.Sin(t) * 0.055f, 0.16f + Mathf.Cos(t * 1.3f) * 0.025f, Mathf.Cos(t) * 0.055f);
            transform.position = Vector3.Lerp(transform.position, hoverPt, dt * 6f);

            Vector3 look = flowerCenter - transform.position;
            look.y = -0.18f;
            if (look.sqrMagnitude > 1e-5f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized, Vector3.up), dt * 7f);
            }

            if (_stateTimer <= 0f)
            {
                _startPos = transform.position;
                _targetPos = flowerCenter;
                float yaw = Random.Range(0f, 360f);
                _targetForward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                _moveDuration = 0.48f;
                _moveElapsed = 0f;
                _state = BeeState.LandOnFlower;
                _anim.Mode = BeeAnimMode.LandingFlare;
            }
        }

        private void BeginFlyToRestPerch()
        {
            ReleaseActiveEntry();
            SetVisualVisible(true);
            _colony.TryPickRestPerch(out Vector3 perchPos, out Vector3 forwardDir);
            _targetForward = forwardDir;
            Vector3 hoverAbove = perchPos + Vector3.up * 0.20f;
            SetupCurvedFlight(hoverAbove, FlightSpeed * 0.9f);
            _state = BeeState.FlyToRest;
            _anim.Mode = BeeAnimMode.Flying;
            _anim.FanningWings = false;
        }

        private void BeginLandOnRest()
        {
            _startPos = transform.position;
            _targetPos = _targetPos - Vector3.up * 0.20f;
            _moveDuration = 0.48f;
            _moveElapsed = 0f;
            _state = BeeState.LandOnRest;
            _anim.Mode = BeeAnimMode.LandingFlare;
        }

        private void SetupCurvedFlight(Vector3 dest, float speed)
        {
            _startPos = transform.position;
            _targetPos = dest;
            Vector3 mid = (_startPos + dest) * 0.5f;
            float dist = Vector3.Distance(_startPos, dest);
            Vector3 side = Vector3.Cross((dest - _startPos).normalized, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            _ctrlPos = mid + Vector3.up * Mathf.Clamp(dist * 0.26f, 0.14f, 0.75f) + side.normalized * Random.Range(-0.45f, 0.45f) * Mathf.Clamp01(dist);
            _moveDuration = Mathf.Clamp(dist / Mathf.Max(0.35f, speed), 0.45f, 4.8f);
            _moveElapsed = 0f;
        }

        private void UpdateCurvedFlight(float dt, System.Action onArrive)
        {
            _moveElapsed += dt;
            float rawT = Mathf.Clamp01(_moveElapsed / Mathf.Max(0.05f, _moveDuration));
            float u = rawT * rawT * (3f - 2f * rawT); // Smooth ease-in-out

            Vector3 prev = transform.position;
            float inv = 1f - u;
            Vector3 p = inv * inv * _startPos + 2f * inv * u * _ctrlPos + u * u * _targetPos;
            // Subtle natural bee flight bob & weave
            float weave = Mathf.Sin(rawT * Mathf.PI) * 0.032f;
            p.y += Mathf.Sin((Time.time + _seed) * 7.5f) * weave;
            transform.position = p;

            Vector3 vel = p - prev;
            if (vel.sqrMagnitude > 1e-7f)
            {
                Vector3 dir = vel.normalized;
                Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
                // Slight aerodynamic bank into turns
                transform.rotation = Quaternion.Slerp(transform.rotation, look, dt * 8.5f);
            }

            if (rawT >= 1f)
            {
                onArrive?.Invoke();
            }
        }

        private void UpdateLandingDescent(float dt, BeeState nextState, float pauseMin, float pauseMax, System.Action onLand)
        {
            _moveElapsed += dt;
            float rawT = Mathf.Clamp01(_moveElapsed / Mathf.Max(0.08f, _moveDuration));
            float u = 1f - (1f - rawT) * (1f - rawT); // Gentle decelerating touchdown!

            transform.position = Vector3.Lerp(_startPos, _targetPos, u);
            if (_targetForward.sqrMagnitude > 1e-4f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_targetForward.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 9f);
            }

            if (rawT >= 1f)
            {
                transform.position = _targetPos;
                _state = nextState;
                _stateTimer = Random.Range(pauseMin, pauseMax);
                onLand?.Invoke();
            }
        }

        private void UpdateCrawlSegment(float dt, System.Action onArrive)
        {
            _moveElapsed += dt;
            float rawT = Mathf.Clamp01(_moveElapsed / Mathf.Max(0.08f, _moveDuration));

            Vector3 prev = transform.position;
            Vector3 next = Vector3.Lerp(_startPos, _targetPos, rawT);
            transform.position = next;

            float moved = Vector3.Distance(prev, next);
            _anim.AdvanceCrawlDistance(moved);

            Vector3 dir = _targetPos - _startPos;
            if (dir.sqrMagnitude > 1e-6f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir.normalized, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, dt * 11f);
            }

            if (rawT >= 1f)
            {
                transform.position = _targetPos;
                onArrive?.Invoke();
            }
        }

        private void ReleaseActiveEntry()
        {
            if (_colony != null && _activeEntry != null)
            {
                _colony.ReleaseEntry(_activeEntry, this);
                _activeEntry = null;
            }
        }

        private void SetVisualVisible(bool visible)
        {
            if (_renderers == null) return;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null) _renderers[i].enabled = visible;
            }
        }
    }
}
