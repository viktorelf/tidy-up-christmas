using TidyUp.Game;
using TidyUp.Interaction;
using TidyUp.Player;
using UnityEngine;

namespace TidyUp.Items
{
    public enum PlacementTarget
    {
        None,
        FreeSlot,
        WrongDepartment,
        Occupied
    }

    /// <summary>
    /// Lives on the Player. Holds one PickupItem in front of the camera.
    /// While carrying: aim at a shelf slot, E = place (only in the right department),
    /// Q / right mouse = drop. When aiming at a free matching slot the item previews
    /// right on the slot, so the player sees where it will stand.
    /// </summary>
    [DefaultExecutionOrder(10)] // after InteractionRaycaster, so one E press never does two things
    [DisallowMultipleComponent]
    public class ItemCarrier : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform view;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private InteractionRaycaster raycaster;
        [SerializeField] private FirstPersonController controller;

        [Header("Holding")]
        [Tooltip("Where the item is held, relative to the camera (x right, y up, z forward).")]
        [SerializeField] private Vector3 holdOffset = new Vector3(0.3f, -0.25f, 0.6f);
        [SerializeField, Min(1f)] private float followSharpness = 18f;

        [Header("Placing")]
        [SerializeField, Min(0.5f)] private float placeRange = 3f;
        [SerializeField] private LayerMask placeLayers = Physics.DefaultRaycastLayers;
        [SerializeField] private bool previewOnSlot = true;

        [Header("Dropping")]
        [SerializeField, Min(0f)] private float dropSpeed = 1.5f;

        [Header("Messages")]
        [SerializeField] private string wrongDepartmentMessage = "Это не сюда. «{0}» лежит в отделе «{1}».";
        [SerializeField] private string occupiedMessage = "Это место уже занято.";

        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private int _pickupFrame = -1;

        public PickupItem Carried { get; private set; }
        public bool IsCarrying => Carried != null;
        public PlacementSlot TargetSlot { get; private set; }
        public PlacementTarget Target { get; private set; }

        /// <summary>Any shelf slot under the crosshair (also when empty-handed), for the HUD.</summary>
        public PlacementSlot LookedAtSlot { get; private set; }

        private void Awake()
        {
            // Player prefabs saved with the first version keep the old, too-central hold position.
            if (holdOffset == new Vector3(0.22f, -0.28f, 0.65f)) holdOffset = new Vector3(0.3f, -0.25f, 0.6f);
            if (input == null) input = GetComponentInParent<PlayerInputReader>();
            if (raycaster == null) raycaster = GetComponentInParent<InteractionRaycaster>();
            if (controller == null) controller = GetComponentInParent<FirstPersonController>();
            if (view == null)
            {
                var cam = GetComponentInChildren<Camera>();
                view = cam != null ? cam.transform : transform;
            }
        }

        public bool TryPickUp(PickupItem item)
        {
            if (item == null || IsCarrying || item.IsCarried) return false;
            Carried = item;
            _pickupFrame = Time.frameCount;
            item.OnPickedUp();
            if (raycaster != null) raycaster.Suppressed = true;
            return true;
        }

        private void Update()
        {
            bool canControl = (controller == null || controller.InputEnabled)
                              && Cursor.lockState == CursorLockMode.Locked;

            FindTarget();

            if (Carried == null)
            {
                if (raycaster != null && raycaster.Suppressed) raycaster.Suppressed = false;
                return;
            }

            if (!canControl || input == null || Time.frameCount == _pickupFrame) return;

            if (input.InteractPressed) TryPlace();
            else if (input.DropPressed) Drop();
        }

        private void LateUpdate()
        {
            if (Carried == null) return;

            Vector3 targetPos;
            Quaternion targetRot;
            if (previewOnSlot && Target == PlacementTarget.FreeSlot && TargetSlot != null)
            {
                targetPos = TargetSlot.AnchorPosition;
                targetRot = TargetSlot.AnchorRotation;
            }
            else
            {
                GetHoldPose(out targetPos, out targetRot);
            }

            float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            Transform item = Carried.transform;
            item.SetPositionAndRotation(Vector3.Lerp(item.position, targetPos, t),
                Quaternion.Slerp(item.rotation, targetRot, t));
        }

        private void GetHoldPose(out Vector3 position, out Quaternion rotation)
        {
            Vector3 offset = holdOffset;
            if (Carried != null && Carried.Definition != null && Carried.Definition.HoldOffset != Vector3.zero)
                offset = Carried.Definition.HoldOffset;
            position = view.TransformPoint(offset);
            // Item front (+Z) looks back at the player; keep it upright.
            Vector3 flatForward = Vector3.ProjectOnPlane(view.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f) flatForward = transform.forward;
            rotation = Quaternion.LookRotation(-flatForward.normalized, Vector3.up);
        }

        private void FindTarget()
        {
            TargetSlot = null;
            Target = PlacementTarget.None;
            LookedAtSlot = null;
            if (Cursor.lockState != CursorLockMode.Locked) return;

            int count = Physics.RaycastNonAlloc(view.position, view.forward, _hits, placeRange, placeLayers,
                QueryTriggerInteraction.Collide);

            float best = float.MaxValue;
            Collider bestCollider = null;
            for (int i = 0; i < count; i++)
            {
                Collider c = _hits[i].collider;
                if (c.transform.IsChildOf(transform)) continue;                 // the player
                if (Carried != null && c.transform.IsChildOf(Carried.transform)) continue; // the carried item
                if (c.isTrigger && c.GetComponent<PlacementSlot>() == null) continue; // other triggers
                if (_hits[i].distance < best)
                {
                    best = _hits[i].distance;
                    bestCollider = c;
                }
            }
            if (bestCollider == null) return;

            PlacementSlot slot = bestCollider.GetComponent<PlacementSlot>();
            if (slot == null)
            {
                // Looking straight at an item that already stands on a shelf.
                var placed = bestCollider.GetComponentInParent<PickupItem>();
                if (placed != null && placed.IsPlaced) slot = placed.Slot;
            }
            if (slot == null) return;

            LookedAtSlot = slot;
            if (Carried == null) return;

            TargetSlot = slot;
            if (!slot.IsFree) Target = PlacementTarget.Occupied;
            else if (!slot.Accepts(Carried.Definition)) Target = PlacementTarget.WrongDepartment;
            else Target = PlacementTarget.FreeSlot;
        }

        private void TryPlace()
        {
            switch (Target)
            {
                case PlacementTarget.FreeSlot:
                    PickupItem item = Carried;
                    Carried = null;
                    item.OnPlaced(TargetSlot);
                    TargetSlot = null;
                    Target = PlacementTarget.None;
                    if (raycaster != null) raycaster.Suppressed = false;
                    break;

                case PlacementTarget.WrongDepartment:
                    DepartmentDefinition dept = Carried.Department;
                    GameMessages.Show(string.Format(wrongDepartmentMessage, Carried.DisplayName,
                        dept != null ? dept.DisplayName : "?"));
                    break;

                case PlacementTarget.Occupied:
                    GameMessages.Show(occupiedMessage);
                    break;
            }
        }

        public void Drop()
        {
            if (Carried == null) return;

            GetHoldPose(out Vector3 pos, out Quaternion rot);

            // Don't push the item into a wall when standing close to it.
            Vector3 dir = pos - view.position;
            float dist = dir.magnitude;
            if (dist > 0.001f && Physics.Raycast(view.position, dir / dist, out RaycastHit hit, dist + 0.15f,
                    placeLayers, QueryTriggerInteraction.Ignore))
                pos = view.position + dir / dist * Mathf.Max(0.05f, hit.distance - 0.2f);

            PickupItem item = Carried;
            Carried = null;
            TargetSlot = null;
            Target = PlacementTarget.None;
            item.OnDropped(pos, rot, view.forward * dropSpeed);
            if (raycaster != null) raycaster.Suppressed = false;
        }
    }
}
