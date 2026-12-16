using UnityEngine;

namespace FarmASU.Farming.Animals
{
    /// <summary>
    /// Procedural quadruped animator for the rigged 1:1 Kangal Shepherd Dog (coban_kopegi.fbx).
    /// Drives the 13-bone KangalArmature smoothly across Idle, Walk/Trot, Athletic Run/Gallop,
    /// Eating at Bowl, and Happy Hop animations!
    /// </summary>
    public class ShepherdDogAnimator : MonoBehaviour
    {
        private Transform _rootBone;
        private Transform _spineBone;
        private Transform _neckBone;
        private Transform _headBone;
        private Transform _tailBone;

        private Transform _upperFL, _lowerFL;
        private Transform _upperFR, _lowerFR;
        private Transform _upperBL, _lowerBL;
        private Transform _upperBR, _lowerBR;

        private Quaternion _bindRoot, _bindSpine, _bindNeck, _bindHead, _bindTail;
        private Quaternion _bindUFL, _bindLFL, _bindUFR, _bindLFR;
        private Quaternion _bindUBL, _bindLBL, _bindUBR, _bindLBR;
        private Vector3 _bindRootPos;

        private bool _hasValidRig;
        private float _currentSpeed;
        private float _gaitPhase;
        private float _tailPhase;
        private float _idlePhase;
        private float _eatBlend;
        private float _happyJumpTimer;
        private bool _isEating;
        private bool _isHappy = true;

        public bool HasValidRig => _hasValidRig;

        public void SetMovementSpeed(float speedMetersPerSec)
        {
            _currentSpeed = Mathf.Max(0f, speedMetersPerSec);
        }

        public void SetEating(bool eating)
        {
            _isEating = eating;
        }

        public void SetHappy(bool happy)
        {
            _isHappy = happy;
        }

        public void TriggerHappyJump()
        {
            _happyJumpTimer = 0.65f;
        }

        private void Awake()
        {
            BindRigBones();
        }

        private void Start()
        {
            if (!_hasValidRig) BindRigBones();
        }

        public void BindRigBones()
        {
            Transform[] all = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Transform t = all[i];
                switch (t.name)
                {
                    case "Root":        _rootBone  = t; break;
                    case "Spine":       _spineBone = t; break;
                    case "Neck":        _neckBone  = t; break;
                    case "Head":        _headBone  = t; break;
                    case "Tail":        _tailBone  = t; break;
                    case "UpperLeg_FL": _upperFL   = t; break;
                    case "LowerLeg_FL": _lowerFL   = t; break;
                    case "UpperLeg_FR": _upperFR   = t; break;
                    case "LowerLeg_FR": _lowerFR   = t; break;
                    case "UpperLeg_BL": _upperBL   = t; break;
                    case "LowerLeg_BL": _lowerBL   = t; break;
                    case "UpperLeg_BR": _upperBR   = t; break;
                    case "LowerLeg_BR": _lowerBR   = t; break;
                }
            }

            _hasValidRig = _rootBone != null && _upperFL != null && _upperFR != null && _upperBL != null && _upperBR != null;
            if (!_hasValidRig) return;

            _bindRootPos = _rootBone.localPosition;
            _bindRoot    = _rootBone.localRotation;
            if (_spineBone != null) _bindSpine = _spineBone.localRotation;
            if (_neckBone  != null) _bindNeck  = _neckBone.localRotation;
            if (_headBone  != null) _bindHead  = _headBone.localRotation;
            if (_tailBone  != null) _bindTail  = _tailBone.localRotation;

            _bindUFL = _upperFL.localRotation;
            _bindUFR = _upperFR.localRotation;
            _bindUBL = _upperBL.localRotation;
            _bindUBR = _upperBR.localRotation;

            if (_lowerFL != null) _bindLFL = _lowerFL.localRotation;
            if (_lowerFR != null) _bindLFR = _lowerFR.localRotation;
            if (_lowerBL != null) _bindLBL = _lowerBL.localRotation;
            if (_lowerBR != null) _bindLBR = _lowerBR.localRotation;

            _idlePhase = Random.Range(0f, Mathf.PI * 2f);
            _tailPhase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void LateUpdate()
        {
            if (!_hasValidRig) return;

            float dt = Time.deltaTime;
            _idlePhase += dt * 2.1f;

            // Blend between Idle (0), Walk/Trot (0..1), and Gallop/Run (0..1)
            float moveBlend = Mathf.Clamp01(_currentSpeed / 1.15f);
            float runBlend  = Mathf.Clamp01((_currentSpeed - 2.0f) / 1.4f);

            // Advance gait cycle smoothly faster during gallop than during trot
            float strideFreq = Mathf.Lerp(5.8f, 11.2f, runBlend);
            if (moveBlend > 0.02f)
            {
                _gaitPhase += dt * strideFreq * Mathf.Lerp(0.65f, 1.0f, moveBlend);
            }

            // Excited fast tail wag when happy/eating/running, gentle sway when idle
            float tailFreq = _isEating ? 11.5f : (_isHappy ? Mathf.Lerp(5.2f, 8.4f, moveBlend) : 2.6f);
            float tailAmp  = _isEating ? 26f   : (_isHappy ? Mathf.Lerp(15f, 22f, moveBlend) : 7f);
            _tailPhase += dt * tailFreq;

            _eatBlend = Mathf.MoveTowards(_eatBlend, _isEating ? 1f : 0f, dt * 3.8f);

            float jumpOffsetY = 0f;
            float jumpPitch = 0f;
            if (_happyJumpTimer > 0f)
            {
                _happyJumpTimer = Mathf.Max(0f, _happyJumpTimer - dt);
                float u = 1f - (_happyJumpTimer / 0.65f);
                jumpOffsetY = Mathf.Sin(u * Mathf.PI) * 0.28f;
                jumpPitch = Mathf.Sin(u * Mathf.PI) * -12f;
            }

            // Compute leg swing angles (in degrees) for Walk (diagonal trot) vs Run (bounding gallop)
            float walkFL = Mathf.Sin(_gaitPhase) * 26f;
            float walkBR = Mathf.Sin(_gaitPhase) * 24f;
            float walkFR = Mathf.Sin(_gaitPhase + Mathf.PI) * 26f;
            float walkBL = Mathf.Sin(_gaitPhase + Mathf.PI) * 24f;

            // Gallop: front pair reaches together slightly offset, hind pair pushes together out-of-phase
            float runFL = Mathf.Sin(_gaitPhase) * 38f;
            float runFR = Mathf.Sin(_gaitPhase + 0.42f) * 38f;
            float runBL = Mathf.Sin(_gaitPhase + Mathf.PI) * 36f;
            float runBR = Mathf.Sin(_gaitPhase + Mathf.PI + 0.42f) * 36f;

            float swingFL = Mathf.Lerp(walkFL, runFL, runBlend) * moveBlend;
            float swingFR = Mathf.Lerp(walkFR, runFR, runBlend) * moveBlend;
            float swingBL = Mathf.Lerp(walkBL, runBL, runBlend) * moveBlend;
            float swingBR = Mathf.Lerp(walkBR, runBR, runBlend) * moveBlend;

            // Knee/hock bend on leg lift
            float kneeFL = Mathf.Max(0f, Mathf.Cos(_gaitPhase)) * Mathf.Lerp(22f, 40f, runBlend) * moveBlend;
            float kneeFR = Mathf.Max(0f, Mathf.Cos(_gaitPhase + Mathf.Lerp(Mathf.PI, 0.42f, runBlend))) * Mathf.Lerp(22f, 40f, runBlend) * moveBlend;
            float kneeBL = Mathf.Max(0f, -Mathf.Cos(_gaitPhase + Mathf.PI)) * Mathf.Lerp(18f, 34f, runBlend) * moveBlend;
            float kneeBR = Mathf.Max(0f, -Mathf.Cos(_gaitPhase + Mathf.Lerp(0f, Mathf.PI + 0.42f, runBlend))) * Mathf.Lerp(18f, 34f, runBlend) * moveBlend;

            // Root vertical bounce & subtle body pitch/roll
            float bounceAmp = Mathf.Lerp(0.022f, 0.068f, runBlend) * moveBlend;
            float bounceY = Mathf.Abs(Mathf.Sin(_gaitPhase)) * bounceAmp + Mathf.Sin(_idlePhase) * 0.008f * (1f - moveBlend);
            float bodyPitch = (Mathf.Sin(_gaitPhase) * Mathf.Lerp(2.2f, 8.5f, runBlend) * moveBlend) + jumpPitch;
            float bodyRoll  = Mathf.Cos(_gaitPhase) * Mathf.Lerp(2.5f, 1.5f, runBlend) * moveBlend;

            // Note: Blender armature bones have local Y along bone length; local X pitches leg forward/back!
            _rootBone.localPosition = _bindRootPos + new Vector3(0f, bounceY + jumpOffsetY, 0f);
            _rootBone.localRotation = _bindRoot * Quaternion.Euler(bodyPitch, 0f, bodyRoll);

            if (_spineBone != null)
            {
                float spineFlex = Mathf.Sin(_gaitPhase - 0.5f) * Mathf.Lerp(2.5f, 9.5f, runBlend) * moveBlend;
                float breathe   = Mathf.Sin(_idlePhase) * 1.4f * (1f - moveBlend);
                _spineBone.localRotation = _bindSpine * Quaternion.Euler(spineFlex + breathe, 0f, 0f);
            }

            if (_neckBone != null)
            {
                float eatNeckPitch = _eatBlend * 38f;
                float runLean      = runBlend * moveBlend * 10f;
                float idleYaw      = Mathf.Sin(_idlePhase * 0.45f) * 8f * (1f - moveBlend) * (1f - _eatBlend);
                _neckBone.localRotation = _bindNeck * Quaternion.Euler(eatNeckPitch + runLean, idleYaw, 0f);
            }

            if (_headBone != null)
            {
                float eatMunch = _eatBlend * (16f + Mathf.Sin(Time.time * 9.5f) * 6f);
                float headBob  = Mathf.Sin(_gaitPhase * 2f) * 3.5f * moveBlend;
                float headLook = Mathf.Sin(_idlePhase * 0.35f + 0.8f) * 12f * (1f - moveBlend) * (1f - _eatBlend);
                _headBone.localRotation = _bindHead * Quaternion.Euler(eatMunch + headBob, headLook, 0f);
            }

            if (_tailBone != null)
            {
                float wag = Mathf.Sin(_tailPhase) * tailAmp;
                _tailBone.localRotation = _bindTail * Quaternion.Euler(0f, wag, wag * 0.45f);
            }

            // Apply articulated 4-leg swing + lower-leg knee/hock bend
            _upperFL.localRotation = _bindUFL * Quaternion.Euler(swingFL, 0f, 0f);
            _upperFR.localRotation = _bindUFR * Quaternion.Euler(swingFR, 0f, 0f);
            _upperBL.localRotation = _bindUBL * Quaternion.Euler(swingBL, 0f, 0f);
            _upperBR.localRotation = _bindUBR * Quaternion.Euler(swingBR, 0f, 0f);

            if (_lowerFL != null) _lowerFL.localRotation = _bindLFL * Quaternion.Euler(-kneeFL, 0f, 0f);
            if (_lowerFR != null) _lowerFR.localRotation = _bindLFR * Quaternion.Euler(-kneeFR, 0f, 0f);
            if (_lowerBL != null) _lowerBL.localRotation = _bindLBL * Quaternion.Euler(kneeBL, 0f, 0f);
            if (_lowerBR != null) _lowerBR.localRotation = _bindLBR * Quaternion.Euler(kneeBR, 0f, 0f);
        }
    }
}
