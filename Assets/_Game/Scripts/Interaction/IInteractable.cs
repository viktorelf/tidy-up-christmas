using UnityEngine;

namespace TidyUp.Interaction
{
    /// <summary>
    /// Anything the player can look at and interact with (doors, items, boxes...).
    /// Put the component on the object with the collider or on any of its parents.
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Short text shown under the crosshair, e.g. "Open".</summary>
        string InteractionPrompt { get; }

        /// <summary>Return false to hide the prompt and ignore the interact button.</summary>
        bool CanInteract(GameObject interactor);

        void Interact(GameObject interactor);
    }
}
