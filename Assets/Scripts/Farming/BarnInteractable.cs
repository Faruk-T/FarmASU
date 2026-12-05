using FarmASU.Core;
using FarmASU.Inventory;
using FarmASU.UI;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Interactive Barn ("Ambar") controller that lets the player toggle between
    /// the closed exterior model and the detailed interior cutaway AND open the
    /// FarmStorageUI Barn storage/upgrade modal with [E].
    /// </summary>
    public class BarnInteractable : MonoBehaviour, IInteractable
    {
        private GameObject _exteriorVisual;
        private GameObject _interiorVisual;
        private BoxCollider _frontDoorBlocker;
        private bool _isInteriorOpen;

        public string InteractionPrompt
        {
            get
            {
                FarmStorageManager mgr = FarmStorageManager.Instance;
                string stat = mgr != null ? $" ({mgr.GetUsedCapacity(FarmStorageKind.Barn)}/{mgr.BarnCapacity})" : "";
                return $"Ambar Deposu Aç{stat}";
            }
        }

        public void Initialize(GameObject exteriorVisual, GameObject interiorVisual, BoxCollider frontDoorBlocker)
        {
            _exteriorVisual = exteriorVisual;
            _interiorVisual = interiorVisual;
            _frontDoorBlocker = frontDoorBlocker;
            ApplyState();
        }

        public bool CanInteract(GameObject interactor)
        {
            return true;
        }

        public void Interact(GameObject interactor)
        {
            if (_exteriorVisual != null && _interiorVisual != null && !_isInteriorOpen)
            {
                _isInteriorOpen = true;
                ApplyState();
            }

            FarmStorageUI storageUi = FarmStorageUI.EnsureInstance();
            if (storageUi != null)
            {
                storageUi.OpenFor(FarmStorageKind.Barn);
            }
        }

        private void ApplyState()
        {
            if (_exteriorVisual != null) _exteriorVisual.SetActive(!_isInteriorOpen);
            if (_interiorVisual != null) _interiorVisual.SetActive(_isInteriorOpen);
            if (_frontDoorBlocker != null) _frontDoorBlocker.enabled = !_isInteriorOpen;
        }
    }
}
