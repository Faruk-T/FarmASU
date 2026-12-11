using System;
using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Smoothly animates one or more hinged doors/gates on [E] interaction and toggles
    /// doorway blocker colliders so the player can open doors and walk inside structures.
    /// </summary>
    public class HingedDoorInteractable : MonoBehaviour, IInteractable
    {
        [Serializable]
        public class DoorLeaf
        {
            public Transform Hinge;
            public Vector3 ClosedEuler;
            public Vector3 OpenEuler;
        }

        [SerializeField] private string _openPrompt = "Kapıyı Aç";
        [SerializeField] private string _closePrompt = "Kapıyı Kapat";
        [SerializeField] private float _animDuration = 0.45f;
        [SerializeField] private DoorLeaf[] _leaves;
        [SerializeField] private Collider[] _doorBlockers;

        private bool _isOpen;
        private float _animT;

        public bool IsOpen => _isOpen;
        public string InteractionPrompt => _isOpen ? _closePrompt : _openPrompt;

        public void Configure(string openPrompt, string closePrompt, DoorLeaf[] leaves, Collider[] doorBlockers, bool startOpen = false)
        {
            _openPrompt = openPrompt;
            _closePrompt = closePrompt;
            _leaves = leaves;
            _doorBlockers = doorBlockers;
            _isOpen = startOpen;
            _animT = startOpen ? 1f : 0f;
            ApplyDoorStateImmediate();
        }

        public void CopyConfigTo(HingedDoorInteractable target)
        {
            if (target == null) return;
            target.Configure(_openPrompt, _closePrompt, _leaves, _doorBlockers, _isOpen);
        }

        public bool CanInteract(GameObject interactor)
        {
            return _leaves != null && _leaves.Length > 0;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            SetOpen(!_isOpen);
        }

        public void SetOpen(bool open)
        {
            _isOpen = open;
            ApplyBlockerState();
        }

        private void Start()
        {
            ApplyDoorStateImmediate();
        }

        private void Update()
        {
            if (_leaves == null || _leaves.Length == 0) return;

            float target = _isOpen ? 1f : 0f;
            if (Mathf.Approximately(_animT, target)) return;

            float step = Time.deltaTime / Mathf.Max(0.05f, _animDuration);
            _animT = Mathf.MoveTowards(_animT, target, step);
            float eased = Mathf.SmoothStep(0f, 1f, _animT);

            for (int i = 0; i < _leaves.Length; i++)
            {
                DoorLeaf leaf = _leaves[i];
                if (leaf == null || leaf.Hinge == null) continue;
                Quaternion qClosed = Quaternion.Euler(leaf.ClosedEuler);
                Quaternion qOpen = Quaternion.Euler(leaf.OpenEuler);
                leaf.Hinge.localRotation = Quaternion.Slerp(qClosed, qOpen, eased);
            }
        }

        private void ApplyDoorStateImmediate()
        {
            if (_leaves != null)
            {
                float eased = Mathf.SmoothStep(0f, 1f, _animT);
                for (int i = 0; i < _leaves.Length; i++)
                {
                    DoorLeaf leaf = _leaves[i];
                    if (leaf == null || leaf.Hinge == null) continue;
                    leaf.Hinge.localRotation = Quaternion.Slerp(
                        Quaternion.Euler(leaf.ClosedEuler),
                        Quaternion.Euler(leaf.OpenEuler),
                        eased);
                }
            }
            ApplyBlockerState();
        }

        private void ApplyBlockerState()
        {
            if (_doorBlockers == null) return;
            for (int i = 0; i < _doorBlockers.Length; i++)
            {
                if (_doorBlockers[i] != null)
                {
                    _doorBlockers[i].enabled = !_isOpen;
                }
            }
        }
    }
}
