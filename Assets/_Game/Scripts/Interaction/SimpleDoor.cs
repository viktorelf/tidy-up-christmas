using UnityEngine;

namespace TidyUp.Interaction
{
    /// <summary>
    /// Greybox door: put on the hinge (pivot) object; the door panel with a collider is a child.
    /// Interact toggles between closed and open by rotating around the local Y axis.
    /// </summary>
    public class SimpleDoor : MonoBehaviour, IInteractable
    {
        [SerializeField] private float openAngle = -100f;
        [SerializeField, Min(1f)] private float speed = 180f;
        [SerializeField] private bool startOpen;
        [SerializeField] private string openPrompt = "Open";
        [SerializeField] private string closePrompt = "Close";

        private Quaternion _closedRotation;
        private bool _isOpen;

        public bool IsOpen => _isOpen;
        public string InteractionPrompt => _isOpen ? closePrompt : openPrompt;

        private void Awake()
        {
            _closedRotation = transform.localRotation;
            _isOpen = startOpen;
            transform.localRotation = TargetRotation;
        }

        private Quaternion TargetRotation =>
            _isOpen ? _closedRotation * Quaternion.Euler(0f, openAngle, 0f) : _closedRotation;

        public bool CanInteract(GameObject interactor) => enabled;

        public void Interact(GameObject interactor) => _isOpen = !_isOpen;

        private void Update()
        {
            transform.localRotation = Quaternion.RotateTowards(transform.localRotation, TargetRotation,
                speed * Time.deltaTime);
        }
    }
}
