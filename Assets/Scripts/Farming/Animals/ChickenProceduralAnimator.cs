using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Drives the 10-bone chicken rig exported in tavuk.fbx with lively, authentic poultry behaviors:
    /// 1) Speed-synced bipedal walking with crisp leg stride, waddle, tail bounce, and iconic chicken head-bob.
    /// 2) Periodic ground-pecking / feed-eating sequences (body tilts forward with feet planted, neck/head peck rapidly, lower beak snaps).
    /// 3) Periodic energetic wing flapping bursts (4-5 full symmetric wing beats with slight body rear-up & flutter hop).
    /// 4) Crisp curious idle head glances and gentle breathing.
    /// </summary>
    public class ChickenProceduralAnimator : MonoBehaviour
    {
        private struct BoneRig
        {
            public Transform Tf;
            public Quaternion RestLocalRot;
            public Vector3 RestLocalPos;
            public Vector3 PitchAxis; // Chicken local Right (+X): +pitch tilts nose/body DOWN toward ground
            public Vector3 YawAxis;   // Chicken local Up (+Y): head turns left/right
            public Vector3 RollAxis;  // Chicken local Forward (+Z): wings lift/flap outward, body waddles

            public bool Valid => Tf != null;
        }

        [Header("Walk Gait Tuning")]
        [SerializeField] private float _strideCyclesPerMeter = 2.35f;
        [SerializeField] private float _legSwingDeg = 30f;
        [SerializeField] private float _walkBlendSpeed = 9.0f;

        private BoneRig _root;
        private BoneRig _body;
        private BoneRig _neck;
        private BoneRig _head;
        private BoneRig _beakLower;
        private BoneRig _wingL;
        private BoneRig _wingR;
        private BoneRig _tail;
        private BoneRig _legL;
        private BoneRig _legR;

        private bool _initialized;
        private Vector3 _prevWorldPos;
        private float _walkPhase;
        private float _walkBlend;
        private float _idleTime;
        private float _seed;

        // Wing flap state
        private float _nextFlapTimer;
        private float _flapElapsed = -1f;
        private float _flapDuration = 1.05f;

        // Ground pecking / feed eating state
        private float _nextPeckTimer;
        private float _peckElapsed = -1f;
        private float _peckDuration = 2.25f;

        // Crisp chicken idle head glance target
        private float _nextGlanceTimer;
        private float _targetHeadYaw;
        private float _targetHeadRoll;
        private float _curHeadYaw;
        private float _curHeadRoll;

        // External AI overrides (night roosting on perch, trough eating/drinking, perch hop wing-flap)
        private bool _isRoosting;
        private float _roostBlend;
        private bool _forcePecking;

        public bool HasValidRig => _initialized && _body.Valid && _wingL.Valid && _wingR.Valid;

        public void SetRoosting(bool roosting)
        {
            _isRoosting = roosting;
            if (roosting)
            {
                _peckElapsed = -1f;
                _flapElapsed = -1f;
            }
        }

        public void SetForcePecking(bool active)
        {
            _forcePecking = active;
        }

        public void TriggerWingFlap(float duration = 0.85f)
        {
            _peckElapsed = -1f;
            _flapElapsed = 0f;
            _flapDuration = Mathf.Clamp(duration, 0.45f, 1.5f);
        }

        private void Awake()
        {
            InitializeRig();
        }

        private void Start()
        {
            if (!_initialized) InitializeRig();
            _prevWorldPos = transform.position;
            _seed = Random.Range(0f, 100f);
            _nextFlapTimer = Random.Range(3.5f, 9.5f);
            _nextPeckTimer = Random.Range(1.8f, 5.5f);
            _nextGlanceTimer = Random.Range(0.8f, 2.2f);
        }

        private void InitializeRig()
        {
            _root = BindBone("Root");
            _body = BindBone("Body");
            _neck = BindBone("Neck");
            _head = BindBone("Head");
            _beakLower = BindBone("Beak_Lower");
            _wingL = BindBone("Wing_L");
            _wingR = BindBone("Wing_R");
            _tail = BindBone("Tail");
            _legL = BindBone("Leg_L");
            _legR = BindBone("Leg_R");

            _initialized = _body.Valid || _legL.Valid;
        }

        private BoneRig BindBone(string boneName)
        {
            Transform t = FindDeepChild(transform, boneName);
            if (t == null || t.parent == null) return default;
            Transform p = t.parent;
            return new BoneRig
            {
                Tf = t,
                RestLocalRot = t.localRotation,
                RestLocalPos = t.localPosition,
                PitchAxis = p.InverseTransformDirection(transform.right).normalized,
                YawAxis = p.InverseTransformDirection(transform.up).normalized,
                RollAxis = p.InverseTransformDirection(transform.forward).normalized
            };
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            float dt = Time.deltaTime;
            if (dt <= 1e-5f) return;

            // 1. Measure real horizontal speed for 1:1 foot-synced walking
            Vector3 curPos = transform.position;
            Vector3 delta = curPos - _prevWorldPos;
            _prevWorldPos = curPos;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            if (speed > 6f) speed = 0f;

            float targetWalk = Mathf.Clamp01(speed / 0.22f);
            _walkBlend = Mathf.MoveTowards(_walkBlend, targetWalk, dt * _walkBlendSpeed);
            if (_walkBlend > 0.005f)
            {
                float cycleHz = Mathf.Max(1.1f, speed * _strideCyclesPerMeter);
                _walkPhase += dt * cycleHz * Mathf.PI * 2f;
            }

            _idleTime += dt;
            float t = _idleTime + _seed;
            _roostBlend = Mathf.MoveTowards(_roostBlend, _isRoosting ? 1f : 0f, dt * 3.5f);
            float activeMask = 1f - _roostBlend;
            float idleFactor = (1f - _walkBlend) * activeMask;

            // 2. Update Wing Flap timer & envelope (disabled while sleeping on perch)
            float flapWeight = 0f;
            float flapBeat = 0f;
            if (_isRoosting)
            {
                _flapElapsed = -1f;
            }
            else if (_flapElapsed >= 0f)
            {
                _flapElapsed += dt;
                if (_flapElapsed >= _flapDuration)
                {
                    _flapElapsed = -1f;
                    _nextFlapTimer = Random.Range(6.5f, 14.0f);
                }
                else
                {
                    float u = _flapElapsed / _flapDuration;
                    // Smooth fade-in and fade-out envelope with 5 crisp wing beats
                    flapWeight = Mathf.Sin(Mathf.Clamp01(u * 4.5f) * Mathf.PI * 0.5f) *
                                 Mathf.Sin(Mathf.Clamp01((1f - u) * 4.5f) * Mathf.PI * 0.5f);
                    flapBeat = Mathf.Sin(u * Mathf.PI * 2f * 4.8f); // ~4.8 beats per burst
                }
            }
            else if (_peckElapsed < 0f && !_forcePecking)
            {
                _nextFlapTimer -= dt;
                if (_nextFlapTimer <= 0f)
                {
                    _flapElapsed = 0f;
                    _flapDuration = Random.Range(0.85f, 1.25f);
                }
            }

            // 3. Update Ground Pecking / Eating Feed sequence (supports forced eating at coop feed/water troughs!)
            float peckWeight = 0f;
            float peckTap = 0f;
            float beakOpen = 0f;
            if (_isRoosting || _walkBlend > 0.35f || flapWeight > 0.1f)
            {
                _peckElapsed = -1f;
            }
            else if (_forcePecking)
            {
                peckWeight = 0.85f * idleFactor;
                float wave = Mathf.Sin(t * 2.4f * Mathf.PI * 2f);
                peckTap = Mathf.Pow(Mathf.Clamp01(wave), 1.5f) * peckWeight;
                beakOpen = Mathf.Clamp01(Mathf.Sin(t * 2.4f * Mathf.PI * 2f + 0.6f)) * peckWeight;
            }
            else if (_peckElapsed >= 0f)
            {
                _peckElapsed += dt;
                if (_peckElapsed >= _peckDuration)
                {
                    _peckElapsed = -1f;
                    _nextPeckTimer = Random.Range(3.2f, 7.8f);
                }
                else
                {
                    float u = _peckElapsed / _peckDuration;
                    // Lean down quickly, peck 3-4 times at ground, then stand back up smoothly
                    float leanIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.18f));
                    float leanOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.20f));
                    peckWeight = leanIn * leanOut * idleFactor;

                    // Sharp double/triple beak pecks during the middle of the sequence
                    if (u > 0.14f && u < 0.84f)
                    {
                        float peckCycles = (u - 0.14f) / 0.70f * 3.5f;
                        float wave = Mathf.Sin(peckCycles * Mathf.PI * 2f);
                        peckTap = Mathf.Pow(Mathf.Clamp01(wave), 1.6f) * peckWeight;
                        beakOpen = Mathf.Clamp01(Mathf.Sin(peckCycles * Mathf.PI * 2f + 0.6f)) * peckWeight;
                    }
                }
            }
            else
            {
                _nextPeckTimer -= dt;
                if (_nextPeckTimer <= 0f)
                {
                    _peckElapsed = 0f;
                    _peckDuration = Random.Range(1.8f, 2.7f);
                }
            }

            // 4. Crisp curious idle head glances (chickens turn heads quickly then hold!)
            _nextGlanceTimer -= dt;
            if (_nextGlanceTimer <= 0f)
            {
                _targetHeadYaw = Random.Range(-34f, 34f);
                _targetHeadRoll = Random.Range(-10f, 10f);
                _nextGlanceTimer = Random.Range(1.1f, 3.0f);
            }
            float glanceScale = idleFactor * (1f - peckWeight) * (1f - flapWeight);
            _curHeadYaw = Mathf.Lerp(_curHeadYaw, _targetHeadYaw * glanceScale, dt * 11f);
            _curHeadRoll = Mathf.Lerp(_curHeadRoll, _targetHeadRoll * glanceScale, dt * 11f);

            // 5. Apply Root subtle hop (walk bounce, wing-flap lift, OR cozy crouch-down when roosting on perch!)
            if (_root.Valid)
            {
                float walkLift = Mathf.Abs(Mathf.Sin(_walkPhase)) * 0.014f * _walkBlend * activeMask;
                float flapHop = Mathf.Max(0f, Mathf.Sin(Mathf.Clamp01(_flapElapsed / Mathf.Max(0.1f, _flapDuration)) * Mathf.PI)) * 0.036f * flapWeight;
                float roostCrouch = -0.055f * _roostBlend;
                Vector3 upInParent = _root.Tf.parent.InverseTransformDirection(transform.up).normalized;
                _root.Tf.localPosition = _root.RestLocalPos + upInParent * (walkLift + flapHop + roostCrouch);
            }

            // 6. Apply Bipedal Legs (planted flat while pecking, crisp alternating stride while walking!)
            if (_legL.Valid)
            {
                float legSwingL = Mathf.Sin(_walkPhase) * _legSwingDeg * _walkBlend;
                ApplyBoneEuler(_legL, -legSwingL, 0f, 0f);
            }
            if (_legR.Valid)
            {
                float legSwingR = Mathf.Sin(_walkPhase + Mathf.PI) * _legSwingDeg * _walkBlend;
                ApplyBoneEuler(_legR, -legSwingR, 0f, 0f);
            }

            // 7. Apply Body (waddles during walk, leans forward +34 deg for pecking, rears back -12 deg during wing flap!)
            if (_body.Valid)
            {
                float breathPitch = Mathf.Sin(t * 2.2f) * 1.4f * idleFactor;
                float peckBodyPitch = peckWeight * 34f + peckTap * 7f;
                float flapBodyPitch = -flapWeight * 12f + flapBeat * 3.5f * flapWeight;
                float walkWaddleRoll = Mathf.Sin(_walkPhase) * 4.2f * _walkBlend;
                float walkWaddleYaw = Mathf.Sin(_walkPhase) * 3.5f * _walkBlend;
                ApplyBoneEuler(_body, breathPitch + peckBodyPitch + flapBodyPitch, walkWaddleYaw, walkWaddleRoll);
            }

            // 8. Apply Neck & Head (chicken walk head-bob, deep pecking dip + sharp taps, crisp idle glances, cozy sleep tuck on perch)
            float walkHeadBob = Mathf.Sin(_walkPhase * 2f) * 11f * _walkBlend * activeMask;
            float sleepBreath = Mathf.Sin(t * 1.15f) * 2.5f * _roostBlend;
            if (_neck.Valid)
            {
                float neckPitch = walkHeadBob * 0.7f + peckWeight * 32f + peckTap * 16f - flapWeight * 8f + _roostBlend * 14f + sleepBreath;
                ApplyBoneEuler(_neck, neckPitch, _curHeadYaw * 0.45f, _curHeadRoll * 0.35f);
            }
            if (_head.Valid)
            {
                float headPitch = -walkHeadBob * 0.55f + peckWeight * 14f + peckTap * 18f - flapWeight * 6f + _roostBlend * 16f + sleepBreath;
                ApplyBoneEuler(_head, headPitch, _curHeadYaw * 0.55f, _curHeadRoll * 0.65f);
            }

            // 9. Apply Lower Beak (snaps open & shut while pecking feed!)
            if (_beakLower.Valid)
            {
                float cluck = Mathf.Max(0f, Mathf.Sin(t * 1.3f) - 0.92f) * 120f * idleFactor * (1f - peckWeight);
                float beakAngle = beakOpen * 22f + cluck;
                ApplyBoneEuler(_beakLower, beakAngle, 0f, 0f);
            }

            // 10. Apply Left & Right Wings (energetic outward/upward flapping + subtle walk balance flutter!)
            // Around RollAxis (+Z forward): for Wing_L (-X left side), -roll lifts wing UP/OUT; for Wing_R (+X right side), +roll lifts UP/OUT
            float wingLiftDeg = flapWeight * (36f + flapBeat * 32f) + Mathf.Abs(Mathf.Sin(_walkPhase)) * 5.5f * _walkBlend;
            float wingSweepYaw = flapWeight * (14f + flapBeat * 10f);
            if (_wingL.Valid)
            {
                ApplyBoneEuler(_wingL, 0f, wingSweepYaw, -wingLiftDeg);
            }
            if (_wingR.Valid)
            {
                ApplyBoneEuler(_wingR, 0f, -wingSweepYaw, wingLiftDeg);
            }

            // 11. Apply Tail Fan (bobs happily while walking, flares during wing flaps, counterbalances pecking)
            if (_tail.Valid)
            {
                float tailPitch = Mathf.Sin(_walkPhase * 2f) * 7f * _walkBlend
                                  - flapWeight * (14f + flapBeat * 6f)
                                  - peckWeight * 10f
                                  + Mathf.Sin(t * 2.0f) * 2.2f * idleFactor;
                float tailYaw = Mathf.Sin(_walkPhase) * 5f * _walkBlend;
                ApplyBoneEuler(_tail, tailPitch, tailYaw, 0f);
            }
        }

        private static void ApplyBoneEuler(BoneRig rig, float pitchDeg, float yawDeg, float rollDeg)
        {
            Quaternion delta = Quaternion.identity;
            if (Mathf.Abs(yawDeg) > 1e-3f) delta = Quaternion.AngleAxis(yawDeg, rig.YawAxis) * delta;
            if (Mathf.Abs(pitchDeg) > 1e-3f) delta = Quaternion.AngleAxis(pitchDeg, rig.PitchAxis) * delta;
            if (Mathf.Abs(rollDeg) > 1e-3f) delta = Quaternion.AngleAxis(rollDeg, rig.RollAxis) * delta;
            rig.Tf.localRotation = delta * rig.RestLocalRot;
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform c = parent.GetChild(i);
                if (c.name == name) return c;
                Transform found = FindDeepChild(c, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
