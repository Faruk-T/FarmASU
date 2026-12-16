using System;
using UnityEngine;

namespace FarmASU.Tools
{
    public enum ToolAnimState
    {
        EmptyIdle = 0,
        ReachingForPickup = 1,
        ClosingGrip = 2,
        Equipping = 3,
        EquippedIdle = 4,
        SwitchingOut = 5,
        Unequipping = 6,
        Releasing = 7
    }

    /// <summary>
    /// Smooth procedural tool animation & transition state machine:
    /// EmptyIdle -> ReachingForPickup -> ClosingGrip -> Equipping -> EquippedIdle -> SwitchingOut / Unequipping -> Releasing -> EmptyIdle.
    /// Guarantees tools never snap or teleport into the player's hand.
    /// </summary>
    public class ToolAnimationController : MonoBehaviour
    {
        public event Action OnPickupAttachMoment;
        public event Action OnSwitchSwapMoment;
        public event Action OnUnequipFinished;

        private ToolAnimState _state = ToolAnimState.EmptyIdle;
        private float _stateElapsed;
        private float _stateDuration = 0.25f;
        private bool _attachEventFired;

        public ToolAnimState CurrentState => _state;
        public float StateNormalizedTime => _stateDuration > 0.001f ? Mathf.Clamp01(_stateElapsed / _stateDuration) : 1f;

        /// <summary>0 = lowered/holstered, 1 = fully raised in ready holding pose.</summary>
        public float EquipRaiseWeight { get; private set; }

        /// <summary>0 = open relaxed hand, 1 = full five-finger wrap around handle.</summary>
        public float FingerGripWeight { get; private set; }

        /// <summary>0 = normal holding IK, 1 = reaching toward world ToolPickup grip point.</summary>
        public float PickupReachWeight { get; private set; }

        public void BeginEquip(float duration)
        {
            _state = ToolAnimState.Equipping;
            _stateElapsed = 0f;
            _stateDuration = Mathf.Max(0.10f, duration);
        }

        public void BeginSwitchOut(float unequipDuration)
        {
            _state = ToolAnimState.SwitchingOut;
            _stateElapsed = 0f;
            _stateDuration = Mathf.Max(0.08f, unequipDuration * 0.7f);
        }

        public void BeginUnequip(float duration)
        {
            _state = ToolAnimState.Unequipping;
            _stateElapsed = 0f;
            _stateDuration = Mathf.Max(0.10f, duration);
        }

        public void BeginPickupReach(float reachDuration)
        {
            _state = ToolAnimState.ReachingForPickup;
            _stateElapsed = 0f;
            _stateDuration = Mathf.Max(0.18f, reachDuration);
            _attachEventFired = false;
        }

        public void ForceEmptyIdle()
        {
            _state = ToolAnimState.EmptyIdle;
            _stateElapsed = 0f;
            EquipRaiseWeight = 0f;
            FingerGripWeight = 0f;
            PickupReachWeight = 0f;
        }

        public void Tick(float deltaTime)
        {
            _stateElapsed += deltaTime;
            float t = StateNormalizedTime;
            float smooth = t * t * (3f - 2f * t);

            switch (_state)
            {
                case ToolAnimState.EmptyIdle:
                    EquipRaiseWeight = 0f;
                    FingerGripWeight = 0f;
                    PickupReachWeight = 0f;
                    break;

                case ToolAnimState.ReachingForPickup:
                    PickupReachWeight = smooth;
                    FingerGripWeight = Mathf.Lerp(0.1f, 0.45f, smooth);
                    EquipRaiseWeight = 0f;
                    if (t >= 1f)
                    {
                        _state = ToolAnimState.ClosingGrip;
                        _stateElapsed = 0f;
                        _stateDuration = 0.18f;
                    }
                    break;

                case ToolAnimState.ClosingGrip:
                    PickupReachWeight = 1f;
                    FingerGripWeight = Mathf.Lerp(0.45f, 1f, smooth);
                    if (!_attachEventFired && t >= 0.55f)
                    {
                        _attachEventFired = true;
                        OnPickupAttachMoment?.Invoke();
                    }
                    if (t >= 1f)
                    {
                        _state = ToolAnimState.Equipping;
                        _stateElapsed = 0f;
                        _stateDuration = 0.30f;
                    }
                    break;

                case ToolAnimState.Equipping:
                    PickupReachWeight = Mathf.Lerp(PickupReachWeight, 0f, smooth);
                    EquipRaiseWeight = smooth;
                    FingerGripWeight = Mathf.Lerp(0.25f, 1f, Mathf.Clamp01(t * 1.4f));
                    if (t >= 1f)
                    {
                        _state = ToolAnimState.EquippedIdle;
                        EquipRaiseWeight = 1f;
                        FingerGripWeight = 1f;
                        PickupReachWeight = 0f;
                    }
                    break;

                case ToolAnimState.EquippedIdle:
                    EquipRaiseWeight = 1f;
                    FingerGripWeight = 1f;
                    PickupReachWeight = 0f;
                    break;

                case ToolAnimState.SwitchingOut:
                    EquipRaiseWeight = 1f - smooth;
                    FingerGripWeight = 1f - smooth * 0.75f;
                    PickupReachWeight = 0f;
                    if (t >= 1f)
                    {
                        OnSwitchSwapMoment?.Invoke();
                    }
                    break;

                case ToolAnimState.Unequipping:
                    EquipRaiseWeight = 1f - smooth;
                    FingerGripWeight = 1f - smooth;
                    PickupReachWeight = 0f;
                    if (t >= 1f)
                    {
                        _state = ToolAnimState.Releasing;
                        _stateElapsed = 0f;
                        _stateDuration = 0.10f;
                    }
                    break;

                case ToolAnimState.Releasing:
                    EquipRaiseWeight = 0f;
                    FingerGripWeight = Mathf.Lerp(FingerGripWeight, 0f, smooth);
                    PickupReachWeight = 0f;
                    if (t >= 1f)
                    {
                        _state = ToolAnimState.EmptyIdle;
                        EquipRaiseWeight = 0f;
                        FingerGripWeight = 0f;
                        OnUnequipFinished?.Invoke();
                    }
                    break;
            }
        }
    }
}
