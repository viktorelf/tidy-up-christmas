using System;
using TidyUp.Player;
using UnityEngine;

namespace TidyUp.Interaction
{
    /// <summary>
    /// Casts a ray from the camera every frame, remembers which IInteractable the
    /// player is looking at and calls Interact() when the interact button is pressed.
    /// This is the base for the future pickup / placement system.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(0)]
    public class InteractionRaycaster : MonoBehaviour
    {
        [SerializeField] private Transform rayOrigin;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private FirstPersonController controller;
        [SerializeField, Min(0.1f)] private float maxDistance = 2.5f;
        [SerializeField] private LayerMask layers = Physics.DefaultRaycastLayers;
        [SerializeField] private bool drawDebugRay = true;

        private readonly RaycastHit[] _hits = new RaycastHit[16];

        public IInteractable Current { get; private set; }
        public RaycastHit CurrentHit { get; private set; }
        public bool HasTarget => Current != null;

        /// <summary>Set by other systems (e.g. while carrying an item) to stop normal interaction.</summary>
        public bool Suppressed { get; set; }
        public string CurrentPrompt => Current != null ? Current.InteractionPrompt : string.Empty;

        /// <summary>Raised when the looked-at interactable changes (may be null).</summary>
        public event Action<IInteractable> TargetChanged;

        private void Awake()
        {
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            if (controller == null) controller = GetComponentInParent<FirstPersonController>();
            if (rayOrigin == null)
            {
                var cam = GetComponentInChildren<Camera>();
                rayOrigin = cam != null ? cam.transform : transform;
            }
        }

        /// <summary>
        /// Closest hit that is not part of the player itself. The camera sits inside the
        /// player's CharacterController capsule, and a plain Raycast can report that capsule
        /// as the first hit, which made the target flicker / only show while moving.
        /// </summary>
        private bool TryGetClosestHit(out RaycastHit closest)
        {
            closest = default;
            int count = Physics.RaycastNonAlloc(rayOrigin.position, rayOrigin.forward, _hits, maxDistance,
                layers, QueryTriggerInteraction.Ignore);

            float best = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit h = _hits[i];
                if (h.collider.transform.IsChildOf(transform)) continue; // ignore own colliders
                if (h.distance < best)
                {
                    best = h.distance;
                    closest = h;
                    found = true;
                }
            }
            return found;
        }

        private void Update()
        {
            IInteractable found = null;
            bool active = Cursor.lockState == CursorLockMode.Locked && !Suppressed
                          && (controller == null || controller.InputEnabled);

            if (active && TryGetClosestHit(out RaycastHit hit))
            {
                CurrentHit = hit;
                var candidate = hit.collider.GetComponentInParent<IInteractable>();
                if (candidate != null && candidate.CanInteract(gameObject)) found = candidate;
            }

            if (!ReferenceEquals(found, Current))
            {
                Current = found;
                TargetChanged?.Invoke(Current);
            }

            if (Current != null && input != null && input.InteractPressed)
                Current.Interact(gameObject);

            if (drawDebugRay)
                Debug.DrawRay(rayOrigin.position, rayOrigin.forward * maxDistance,
                    Current != null ? Color.green : Color.yellow);
        }
    }
}
