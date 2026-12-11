using UnityEngine;

namespace FarmASU.Farming.Animals
{
    public enum BeeAnimMode
    {
        Flying = 0,
        LandingFlare = 1,
        Crawling = 2,
        Resting = 3,
        SippingFlower = 4
    }

    /// <summary>
    /// Drives the 13-bone articulated Honeybee rig exported in ari.fbx:
    /// - High-frequency shimmering wing beat in flight & smooth neat wing folding over the abdomen when landed/crawling
    /// - Landing flare posture (nose-up brake + all 6 legs reaching forward/downward to touch wood or flower petals)
    /// - Authentic insect alternating tripod walking gait (FL+MR+BL vs FR+ML+BR) synced 1:1 while crawling into/out of hive holes
    /// - Lively independent antennae scanning, rhythmic abdomen breathing pump, flower nectar dipping, and entrance wing-fanning
    /// </summary>
    public class BeeProceduralAnimator : MonoBehaviour
    {
        private struct BoneRig
        {
            public Transform Tf;
            public Quaternion RestLocalRot;
            public Vector3 RestLocalPos;
            public Vector3 PitchAxis; // Bee local Right (+X): +pitch tilts nose DOWN
            public Vector3 YawAxis;   // Bee local Up (+Y): +yaw turns RIGHT
            public Vector3 RollAxis;  // Bee local Forward (+Z): wings flap around roll/yaw

            public bool Valid => Tf != null;
        }

        private BoneRig _root;
        private BoneRig _head;
        private BoneRig _antL, _antR;
        private BoneRig _abdomen;
        private BoneRig _wingL, _wingR;
        private BoneRig _legFL, _legFR;
        private BoneRig _legML, _legMR;
        private BoneRig _legBL, _legBR;

        private bool _initialized;
        private BeeAnimMode _mode = BeeAnimMode.Flying;
        private float _wingFoldBlend;     // 0 = spread/flying, 1 = folded neatly back over abdomen
        private float _flightBlend = 1f;  // 1 = airborne, 0 = grounded
        private float _flareBlend;        // 1 = landing leg-reach flare
        private float _crawlPhase;
        private float _time;
        private float _seed;
        private bool _fanningWings;

        public BeeAnimMode Mode
        {
            get => _mode;
            set => _mode = value;
        }

        public bool FanningWings
        {
            get => _fanningWings;
            set => _fanningWings = value;
        }

        private void Awake()
        {
            InitializeRig();
        }

        private void Start()
        {
            if (!_initialized) InitializeRig();
            _seed = Random.Range(0f, 100f);
        }

        private void InitializeRig()
        {
            _root = BindBone("Root");
            _head = BindBone("Head");
            _antL = BindBone("Antenna_L");
            _antR = BindBone("Antenna_R");
            _abdomen = BindBone("Abdomen");
            _wingL = BindBone("Wing_L");
            _wingR = BindBone("Wing_R");
            _legFL = BindBone("Leg_FL");
            _legFR = BindBone("Leg_FR");
            _legML = BindBone("Leg_ML");
            _legMR = BindBone("Leg_MR");
            _legBL = BindBone("Leg_BL");
            _legBR = BindBone("Leg_BR");

            _initialized = _wingL.Valid || _root.Valid;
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

        /// <summary>
        /// Advances the alternating tripod leg phase proportionally to actual crawl distance so feet never slide.
        /// </summary>
        public void AdvanceCrawlDistance(float metersMoved)
        {
            if (metersMoved > 0f)
            {
                // ~22 tiny crisp insect steps per meter (~1.5 steps per bee body length!)
                _crawlPhase += metersMoved * 22f * Mathf.PI * 2f;
            }
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            float dt = Time.deltaTime;
            if (dt <= 1e-5f) return;

            _time += dt;
            float t = _time + _seed;

            bool airborne = _mode == BeeAnimMode.Flying || _mode == BeeAnimMode.LandingFlare;
            bool foldWings = !airborne && !_fanningWings;

            _flightBlend = Mathf.MoveTowards(_flightBlend, airborne ? 1f : 0f, dt * 7.5f);
            _wingFoldBlend = Mathf.MoveTowards(_wingFoldBlend, foldWings ? 1f : 0f, dt * 6.5f);
            _flareBlend = Mathf.MoveTowards(_flareBlend, _mode == BeeAnimMode.LandingFlare ? 1f : 0f, dt * 7.0f);

            // 1. Wings: high-frequency shimmering flap in flight / fanning, OR neatly folded back when crawling into hive!
            float flapDrive = Mathf.Max(_flightBlend, _fanningWings ? 0.85f : 0f) * (1f - _wingFoldBlend * 0.92f);
            float beatHz = _fanningWings ? 36f : 46f;
            float flapWave = Mathf.Sin(t * beatHz * Mathf.PI * 2f);
            float flapAmp = _fanningWings ? 34f : 52f;

            // Folded wings sweep inward toward spine and flatten slightly downward so bee slips smoothly through hive slots!
            float foldRoll = -24f * _wingFoldBlend;
            float foldYaw = 20f * _wingFoldBlend;
            float foldPitch = -10f * _wingFoldBlend;

            if (_wingL.Valid)
            {
                float flapRoll = flapWave * flapAmp * flapDrive;
                float flapPitch = Mathf.Cos(t * beatHz * Mathf.PI * 2f) * 14f * flapDrive;
                ApplyBoneEuler(_wingL, foldPitch + flapPitch, -foldYaw, foldRoll + flapRoll);
            }
            if (_wingR.Valid)
            {
                float flapRoll = -flapWave * flapAmp * flapDrive;
                float flapPitch = Mathf.Cos(t * beatHz * Mathf.PI * 2f) * 14f * flapDrive;
                ApplyBoneEuler(_wingR, foldPitch + flapPitch, foldYaw, -foldRoll + flapRoll);
            }

            // 2. Root micro-motion (subtle airborne hover vibration or tiny insect step bounce when crawling)
            if (_root.Valid)
            {
                float hoverJitter = Mathf.Sin(t * 28f) * 0.012f * _flightBlend;
                float crawlBob = _mode == BeeAnimMode.Crawling ? Mathf.Abs(Mathf.Sin(_crawlPhase)) * 0.018f : 0f;
                float bodyPitch = -14f * _flareBlend; // Nose-up braking flare right before landing!
                ApplyBoneEuler(_root, bodyPitch, 0f, 0f);
                Vector3 upInParent = _root.Tf.parent.InverseTransformDirection(transform.up).normalized;
                _root.Tf.localPosition = _root.RestLocalPos + upInParent * (hoverJitter + crawlBob);
            }

            // 3. Abdomen: realistic honeybee breathing pump when landed/sipping + subtle tuck in flight
            if (_abdomen.Valid)
            {
                float breathRate = _mode == BeeAnimMode.SippingFlower ? 2.6f : 1.75f;
                float breathAmp = _mode == BeeAnimMode.Flying ? 3.5f : 7.5f;
                float abdPitch = Mathf.Sin(t * breathRate * Mathf.PI * 2f) * breathAmp + _flightBlend * 8.5f;
                ApplyBoneEuler(_abdomen, abdPitch, 0f, 0f);
            }

            // 4. Head & Lively Scanning Antennae
            if (_head.Valid)
            {
                float headPitch = 0f;
                float headYaw = 0f;
                if (_mode == BeeAnimMode.SippingFlower)
                {
                    // Dipping head into flower center to sip nectar!
                    headPitch = 22f + Mathf.Sin(t * 4.2f) * 9.5f;
                    headYaw = Mathf.Sin(t * 2.1f) * 10f;
                }
                else if (_mode == BeeAnimMode.Crawling)
                {
                    // Head lowered slightly sensing the entrance hole & landing board
                    headPitch = 10f + Mathf.Sin(_crawlPhase * 0.5f) * 3.5f;
                    headYaw = Mathf.Sin(t * 3.4f) * 8f;
                }
                else if (_mode == BeeAnimMode.Resting)
                {
                    headPitch = 5f + Mathf.Sin(t * 1.4f) * 5f;
                    headYaw = Mathf.Sin(t * 0.9f) * 14f;
                }
                else
                {
                    headPitch = -4f * _flareBlend;
                }
                ApplyBoneEuler(_head, headPitch, headYaw, 0f);
            }

            // Independent quick insect antennae twitches (very readable when player inspects close up!)
            float antActivity = _mode == BeeAnimMode.Flying ? 0.35f : 1.0f;
            if (_antL.Valid)
            {
                float aPitch = (Mathf.Sin(t * 7.8f) * 14f + Mathf.Sin(t * 13.5f) * 6f) * antActivity - _flightBlend * 10f;
                float aYaw = Mathf.Sin(t * 5.2f + 0.4f) * 12f * antActivity;
                ApplyBoneEuler(_antL, aPitch, aYaw, 0f);
            }
            if (_antR.Valid)
            {
                float aPitch = (Mathf.Sin(t * 8.3f + 1.1f) * 14f + Mathf.Sin(t * 12.9f) * 6f) * antActivity - _flightBlend * 10f;
                float aYaw = Mathf.Sin(t * 4.9f + 2.1f) * 12f * antActivity;
                ApplyBoneEuler(_antR, aPitch, aYaw, 0f);
            }

            // 5. Six Articulated Legs:
            //    - Flying: tucked smoothly backward/downward under body
            //    - LandingFlare: extended forward & downward reaching for the landing board / petal
            //    - Crawling: authentic insect alternating tripod gait (FL+MR+BL vs FR+ML+BR)!
            float crawlActive = _mode == BeeAnimMode.Crawling ? 1f : 0f;
            float tripodA = Mathf.Sin(_crawlPhase);
            float tripodB = Mathf.Sin(_crawlPhase + Mathf.PI);
            float liftA = Mathf.Max(0f, Mathf.Cos(_crawlPhase)) * crawlActive;
            float liftB = Mathf.Max(0f, Mathf.Cos(_crawlPhase + Mathf.PI)) * crawlActive;

            ApplyInsectLeg(_legFL, isLeft: true, tuckPitch: 24f, flarePitch: -26f, stride: tripodA * crawlActive, lift: liftA);
            ApplyInsectLeg(_legMR, isLeft: false, tuckPitch: 18f, flarePitch: -14f, stride: tripodA * crawlActive, lift: liftA);
            ApplyInsectLeg(_legBL, isLeft: true, tuckPitch: 28f, flarePitch: -12f, stride: tripodA * crawlActive, lift: liftA);

            ApplyInsectLeg(_legFR, isLeft: false, tuckPitch: 24f, flarePitch: -26f, stride: tripodB * crawlActive, lift: liftB);
            ApplyInsectLeg(_legML, isLeft: true, tuckPitch: 18f, flarePitch: -14f, stride: tripodB * crawlActive, lift: liftB);
            ApplyInsectLeg(_legBR, isLeft: false, tuckPitch: 28f, flarePitch: -12f, stride: tripodB * crawlActive, lift: liftB);
        }

        private void ApplyInsectLeg(BoneRig leg, bool isLeft, float tuckPitch, float flarePitch, float stride, float lift)
        {
            if (!leg.Valid) return;

            float airPitch = Mathf.Lerp(tuckPitch, flarePitch, _flareBlend) * _flightBlend;
            float stepSwing = -stride * 22f;
            float liftRoll = (isLeft ? -1f : 1f) * lift * 16f;
            float airRoll = (isLeft ? 1f : -1f) * (10f * _flightBlend * (1f - _flareBlend));

            ApplyBoneEuler(leg, airPitch + stepSwing, 0f, liftRoll + airRoll);
        }

        private static void ApplyBoneEuler(BoneRig bone, float pitchDeg, float yawDeg, float rollDeg)
        {
            Quaternion delta =
                Quaternion.AngleAxis(yawDeg, bone.YawAxis) *
                Quaternion.AngleAxis(pitchDeg, bone.PitchAxis) *
                Quaternion.AngleAxis(rollDeg, bone.RollAxis);
            bone.Tf.localRotation = delta * bone.RestLocalRot;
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
