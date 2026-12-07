using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// Optional interface for interactables that require holding [E] or Left-Click to complete
    /// (such as chopping wild trees with an Axe or breaking boulders with a Pickaxe).
    /// All standard farming & station interactables stay instant single-tap [E].
    /// </summary>
    public interface IHoldInteractable : IInteractable
    {
        float GetHoldDurationSeconds(GameObject interactor);
        void OnHoldTick(GameObject interactor, float progress01);
        void OnHoldCancelled();
    }

    /// <summary>
    /// Resolves how long the player must hold Interact before an action fires (0 = instant single-tap [E]).
    /// Only IHoldInteractable targets (e.g. chopping trees with Axe / breaking rocks with Pickaxe) use hold;
    /// all standard farming & station interactions respond immediately on [E] tap.
    /// </summary>
    public static class InteractableHoldRules
    {
        public static float GetHoldDurationSeconds(IInteractable target, GameObject interactor)
        {
            if (target is IHoldInteractable holdTarget)
            {
                return Mathf.Max(0f, holdTarget.GetHoldDurationSeconds(interactor));
            }
            return 0f;
        }

        public static bool RequiresHold(IInteractable target, GameObject interactor)
        {
            return GetHoldDurationSeconds(target, interactor) > 0.01f;
        }
    }
}
