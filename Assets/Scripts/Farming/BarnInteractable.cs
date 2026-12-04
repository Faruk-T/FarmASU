using FarmASU.Core;
using UnityEngine;

namespace FarmASU.Farming
{
    /// <summary>
    /// Interactive Barn ("Ambar") controller that lets the player toggle between
    /// the closed exterior model (ambar.3mf) and the detailed interior cutaway (ambar iç kısım.3mf) with [E].
    /// </summary>
    public class BarnInteractable : MonoBehaviour, IInteractable
    {
        private GameObject _exteriorVisual;
        private GameObject _interiorVisual;
        private BoxCollider _frontDoorBlocker;
        private bool _isInteriorOpen;

        public string InteractionPrompt => _isInteriorOpen ? "Ambar Kapısını Kapat" : "Ambar İçini Aç";

        public void Initialize(GameObject exteriorVisual, GameObject interiorVisual, BoxCollider frontDoorBlocker)
        {
            _exteriorVisual = exteriorVisual;
            _interiorVisual = interiorVisual;
            _frontDoorBlocker = frontDoorBlocker;
            ApplyState();
        }

        public bool CanInteract(GameObject interactor)
        {
            return _exteriorVisual != null && _interiorVisual != null;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract(interactor)) return;
            _isInteriorOpen = !_isInteriorOpen;
            ApplyState();
        }

        private void ApplyState()
        {
            if (_exteriorVisual != null) _exteriorVisual.SetActive(!_isInteriorOpen);
            if (_interiorVisual != null) _interiorVisual.SetActive(_isInteriorOpen);
            if (_frontDoorBlocker != null) _frontDoorBlocker.enabled = !_isInteriorOpen;
        }
    }
}
