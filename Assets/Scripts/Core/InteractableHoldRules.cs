using FarmASU.Farming;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Resolves how long the player must hold Interact before an action fires (0 = instant single-tap [E]).
    /// Hold-to-interact is disabled so all farming & station interactions respond immediately on [E] tap.
    /// </summary>
    public static class InteractableHoldRules
    {
        public static float GetHoldDurationSeconds(IInteractable target, GameObject interactor)
        {
            return 0f;
        }

        public static bool RequiresHold(IInteractable target, GameObject interactor)
        {
            return false;
        }
    }
}