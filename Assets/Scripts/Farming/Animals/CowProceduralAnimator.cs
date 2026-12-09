using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Drives the 16-bone anatomical rig exported in inek.fbx with a realistic 4-beat bovine walking gait
    /// (front/rear diagonal stride, natural knee/hock flexion during swing lift, hip sway, walking head bob)
    /// and cozy idle behaviors (gentle breathing, tail swishing, ear flicks, relaxed grazing/looking around).
    /// Automatically synchronizes to the cow's actual world-space movement velocity.
    /// </summary>
    public class CowProceduralAnimator : MonoBehaviour
    {
        private struct BoneRig
        {
            public Transform Tf;
            public Quaternion RestLocalRot;
            public Vector3 RestLocalPos;
            public Vector3 PitchAxis; // Cow's local Right (swing legs forward/back, nod head up/down)
            public Vector3 YawAxis;   // Cow's local Up (turn head left/right, spine counter-yaw)
            public Vector3 RollAxis;  // Cow's local Forward (hip roll, tail side-to-side swish)

            public bool Valid => Tf != null;
        }

        [Header("Walk Gait Tuning")]
        [SerializeField] private float _strideCyclesPerMeter = 0.78f;
        [SerializeField] private float _upperLegSwingDeg = 22f;
        [SerializeField] private float _frontKneeBendDeg = 28f;
        [SerializeField] private float _hindHockBendDeg = 22f;
        [SerializeField] private float _walkBlendSpeed = 7.5f;

        private BoneRig _pelvis;
        private BoneRig _spine;
        private BoneRig _neck;
        private BoneRig _head;
        private BoneRig _earL;
        private BoneRig _earR;
        private BoneRig _tailUpper;
        private BoneRig _tailLower;
        private BoneRig _legFLUpper, _legFLLower;
        private BoneRig _legFRUpper, _legFRLower;
        private BoneRig _legBLUpper, _legBLLower;
        private BoneRig _legBRUpper, _legBRLower;

        private bool _initialized;
        private Vector3 _prevWorldPos;
        private float _walkPhase;
        private float _walkBlend;
        private float _idleTime;
        private float _phaseSeed;
        private float _earFlickTimer;
        private float _earFlickProgress = 1f;
        private int _earFlickSide = 1;

        // Outdoor ground-grazing state ("yerden ot yeme")
        private bool _allowOutdoorGrazing = true;
        private float _nextGrazeTimer;
        private float _grazeElapsed = -1f;
        private float _grazeDuration = 4.6f;

        public bool HasValidRig => _initialized && _legFLUpper.Valid && _legBLUpper.Valid;

        /// <summary>
        /// Tunes stride cadence and joint flexion for the smaller, nimbler custom Sheep ("Koyun") rig.
        /// </summary>
        public void ConfigureForSheep()
        {
            _strideCyclesPerMeter = 1.05f;
            _upperLegSwingDeg = 25f;
            _frontKneeBendDeg = 30f;
            _hindHockBendDeg = 24f;
            _walkBlendSpeed = 8.5f;
        }

        public void SetAllowOutdoorGrazing(bool allow)
        {
            _allowOutdoorGrazing = allow;
            if (!allow) _grazeElapsed = -1f;
        }

        private void Awake()
        {
            InitializeRig();
        }

        private void Start()
        {
            if (!_initialized) InitializeRig();
            _prevWorldPos = transform.position;
            _phaseSeed = Random.Range(0f, 100f);
            _earFlickTimer = Random.Range(1.5f, 4.5f);
            _nextGrazeTimer = Random.Range(2.5f, 7.5f);
        }

        private void InitializeRig()
        {
            _pelvis = BindBone("Pelvis");
            _spine = BindBone("Spine");
            _neck = BindBone("Neck");
            _head = BindBone("Head");
            _earL = BindBone("Ear_L");
            _earR = BindBone("Ear_R");
            _tailUpper = BindBone("Tail_Upper");
            _tailLower = BindBone("Tail_Lower");

            _legFLUpper = BindBone("Leg_FL_Upper");
            _legFLLower = BindBone("Leg_FL_Lower");
            _legFRUpper = BindBone("Leg_FR_Upper");
            _legFRLower = BindBone("Leg_FR_Lower");
            _legBLUpper = BindBone("Leg_BL_Upper");
            _legBLLower = BindBone("Leg_BL_Lower");
            _legBRUpper = BindBone("Leg_BR_Upper");
            _legBRLower = BindBone("Leg_BR_Lower");

            _initialized = _pelvis.Valid || _legFLUpper.Valid;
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

            // Measure horizontal travel speed directly so gait matches movement 1:1 with zero foot sliding
            Vector3 curPos = transform.position;
            Vector3 delta = curPos - _prevWorldPos;
            _prevWorldPos = curPos;
            delta.y = 0f;
            float speed = delta.magnitude / dt;
            if (speed > 6f) speed = 0f; // Ignore teleport/reposition spikes

            float targetBlend = Mathf.Clamp01(speed / 0.25f);
            _walkBlend = Mathf.MoveTowards(_walkBlend, targetBlend, dt * _walkBlendSpeed);

            if (_walkBlend > 0.005f)
            {
                float cycleSpeed = Mathf.Max(0.45f, speed * _strideCyclesPerMeter);
                _walkPhase += dt * cycleSpeed * Mathf.PI * 2f;
            }

            _idleTime += dt;
            float t = _idleTime + _phaseSeed;

            // 1. Authentic 4-beat bovine walking gait (BL -> FL -> BR -> FR)
            float phaseBL = _walkPhase;
            float phaseFL = _walkPhase + Mathf.PI * 0.5f;
            float phaseBR = _walkPhase + Mathf.PI;
            float phaseFR = _walkPhase + Mathf.PI * 1.5f;

            ApplyLeg(_legFLUpper, _legFLLower, phaseFL, isFront: true, _walkBlend);
            ApplyLeg(_legFRUpper, _legFRLower, phaseFR, isFront: true, _walkBlend);
            ApplyLeg(_legBLUpper, _legBLLower, phaseBL, isFront: false, _walkBlend);
            ApplyLeg(_legBRUpper, _legBRLower, phaseBR, isFront: false, _walkBlend);

            // 2. Pelvis: gentle hip roll + subtle step vertical rhythm while walking
            if (_pelvis.Valid)
            {
                float hipRoll = Mathf.Sin(_walkPhase) * 2.4f * _walkBlend;
                float stepBounce = Mathf.Abs(Mathf.Sin(_walkPhase * 2f)) * 0.016f * _walkBlend;
                float breathY = Mathf.Sin(t * 1.45f) * 0.005f * (1f - _walkBlend * 0.5f);
                ApplyBoneEuler(_pelvis, 0f, 0f, hipRoll);
                Vector3 upInParent = _pelvis.Tf.parent.InverseTransformDirection(transform.up).normalized;
                _pelvis.Tf.localPosition = _pelvis.RestLocalPos + upInParent * (stepBounce + breathY);
            }

            // 3. Outdoor Ground Grazing cycle (smoothly bends neck & head down to grass, sweeps & munches, then lifts back up!)
            float idleFactor = 1f - _walkBlend;
            float grazeWeight = 0f;
            float grazeMunchPitch = 0f;
            float grazeSweepYaw = 0f;

            if (!_allowOutdoorGrazing || _walkBlend > 0.25f)
            {
                _grazeElapsed = -1f;
            }
            else if (_grazeElapsed >= 0f)
            {
                _grazeElapsed += dt;
                if (_grazeElapsed >= _grazeDuration)
                {
                    _grazeElapsed = -1f;
                    _nextGrazeTimer = Random.Range(4.8f, 10.5f);
                }
                else
                {
                    float u = _grazeElapsed / _grazeDuration;
                    float bendDown = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.22f));
                    float liftUp = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - u) / 0.22f));
                    grazeWeight = bendDown * liftUp * idleFactor;

                    // Realistic grass-nibbling tugs + gentle left-right sweep while muzzle is at grass height
                    grazeMunchPitch = Mathf.Sin(t * 5.2f) * 6.5f * grazeWeight;
                    grazeSweepYaw = Mathf.Sin(t * 1.85f) * 10.5f * grazeWeight;
                }
            }
            else
            {
                _nextGrazeTimer -= dt;
                if (_nextGrazeTimer <= 0f)
                {
                    _grazeElapsed = 0f;
                    _grazeDuration = Random.Range(3.8f, 5.6f);
                }
            }

            // 3b. Spine: breathing + subtle forward dip while grazing + soft lateral counter-sway during walk
            if (_spine.Valid)
            {
                float breathPitch = Mathf.Sin(t * 1.45f) * 1.15f + grazeWeight * 5.5f;
                float walkYaw = Mathf.Sin(_walkPhase + Mathf.PI * 0.25f) * 2.6f * _walkBlend;
                ApplyBoneEuler(_spine, breathPitch, walkYaw, 0f);
            }

            // 4. Neck & Head: walking bob synchronized to double-step cadence + deep outdoor grass grazing + idle look-around
            float lookScale = idleFactor * (1f - grazeWeight);
            float idleHeadYaw = (Mathf.Sin(t * 0.42f) * 10f + Mathf.Sin(t * 0.19f) * 6f) * lookScale;
            float idleNeckPitch = Mathf.Sin(t * 0.65f) * 3.0f * lookScale;
            float walkHeadBob = Mathf.Sin(_walkPhase * 2f - 0.4f) * 4.2f * _walkBlend;

            if (_neck.Valid)
            {
                float neckPitch = idleNeckPitch * 0.65f + walkHeadBob * 0.6f + grazeWeight * 48f + grazeMunchPitch * 0.45f;
                float neckYaw = idleHeadYaw * 0.55f + grazeSweepYaw * 0.45f;
                ApplyBoneEuler(_neck, neckPitch, neckYaw, 0f);
            }
            if (_head.Valid)
            {
                float headPitch = idleNeckPitch * 0.35f + walkHeadBob * 0.4f + grazeWeight * 22f + grazeMunchPitch * 0.75f;
                float headYaw = idleHeadYaw * 0.45f + grazeSweepYaw * 0.55f;
                ApplyBoneEuler(_head, headPitch, headYaw, 0f);
            }

            // 5. Periodic lively ear flicks
            _earFlickTimer -= dt;
            if (_earFlickTimer <= 0f)
            {
                _earFlickProgress = 0f;
                _earFlickSide = Random.value > 0.5f ? 1 : -1;
                _earFlickTimer = Random.Range(2.2f, 5.5f);
            }
            float earPulse = 0f;
            if (_earFlickProgress < 1f)
            {
                _earFlickProgress = Mathf.Min(1f, _earFlickProgress + dt * 5.2f);
                earPulse = Mathf.Sin(_earFlickProgress * Mathf.PI * 2f) * (1f - _earFlickProgress) * 16f;
            }
            if (_earL.Valid)
            {
                float lAng = (_earFlickSide > 0 ? earPulse : 0f) + Mathf.Sin(t * 1.1f) * 2.2f;
                ApplyBoneEuler(_earL, 0f, lAng, lAng * 0.4f);
            }
            if (_earR.Valid)
            {
                float rAng = (_earFlickSide < 0 ? -earPulse : 0f) - Mathf.Sin(t * 1.1f + 0.8f) * 2.2f;
                ApplyBoneEuler(_earR, 0f, rAng, rAng * 0.4f);
            }

            // 6. Continuous natural tail swish (secondary delayed whip on lower tail)
            float tailSpeed = Mathf.Lerp(1.6f, 3.2f, _walkBlend);
            float tailAmp = Mathf.Lerp(11f, 15f, _walkBlend);
            if (_tailUpper.Valid)
            {
                float swish1 = Mathf.Sin(t * tailSpeed) * tailAmp;
                float lift1 = Mathf.Abs(Mathf.Sin(t * tailSpeed)) * 3.5f;
                ApplyBoneEuler(_tailUpper, lift1, 0f, swish1);
            }
            if (_tailLower.Valid)
            {
                float swish2 = Mathf.Sin(t * tailSpeed - 0.85f) * (tailAmp * 1.25f);
                ApplyBoneEuler(_tailLower, 0f, 0f, swish2);
            }
        }

        private void ApplyLeg(BoneRig upper, BoneRig lower, float phase, bool isFront, float blend)
        {
            if (!upper.Valid) return;

            // Positive sin = leg swings forward; negative sin = leg pushes back on ground
            float swing = Mathf.Sin(phase) * _upperLegSwingDeg * blend;
            // Lift/flex occurs during forward recovery half of cycle (cos(phase) > 0)
            float lift = Mathf.Max(0f, Mathf.Cos(phase)) * blend;

            // In Unity left-handed coords around +Right axis: negative angle swings a downward limb forward (+Z)
            float upperAngle = -swing;
            ApplyBoneEuler(upper, upperAngle, 0f, 0f);

            if (lower.Valid)
            {
                // Front knee bends backward (+pitch) while lifting; hind hock flexes forward (-pitch)
                float kneeAngle = isFront
                    ? (lift * _frontKneeBendDeg)
                    : (-lift * _hindHockBendDeg);
                ApplyBoneEuler(lower, kneeAngle, 0f, 0f);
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
