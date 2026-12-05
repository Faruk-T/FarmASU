using FarmASU.Farming;
using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Resolves how long the player must hold Interact before an action fires (0 = instant).
    /// </summary>
    public static class InteractableHoldRules
    {
        public static float GetHoldDurationSeconds(IInteractable target, GameObject interactor)
        {
            if (target == null || interactor == null)
            {
                return 0f;
            }

            if (target is FarmSoilPlot soilPlot)
            {
                return soilPlot.GetInteractHoldDuration(interactor);
            }

            return 0f;
        }

        public static bool RequiresHold(IInteractable target, GameObject interactor)
        {
            return GetHoldDurationSeconds(target, interactor) > 0.01f;
        }
    }
}