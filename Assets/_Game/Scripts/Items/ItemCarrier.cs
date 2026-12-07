using System.Collections.Generic;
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
    /// Lives on the Player. Carries up to <see cref="Capacity"/> items (a small inventory).
    /// Only the selected item is shown in the hand; mouse wheel or keys 1-5 switch between them.
    /// E on an item = pick it up too, E on a shelf slot = put the selected item there
    /// (only in the right department), Q / right mouse = drop the selected item.
    /// When aiming at a free matching slot the selected item previews right on the slot.
    /// </summary>
    [DefaultExecutionOrder(-10)] // before InteractionRaycaster: placing on a shelf wins over picking up
    [DisallowMultipleComponent]
    public class ItemCarrier : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform view;
        [SerializeField] private PlayerInputReader input;
        [SerializeField] private InteractionRaycaster raycaster;
        [SerializeField] private FirstPersonController controller;

        [Header("Inventory")]
        [SerializeField, Range(1, 9)] private int capacity = 5;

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
        [SerializeField] private string fullMessage = "Руки заняты: можно нести не больше {0} предметов.";

        private readonly RaycastHit[] _hits = new RaycastHit[24];
        private readonly List<PickupItem> _items = new List<PickupItem>();
        private int _selected;

        /// <summary>Everything carried, in pick-up order.</summary>
        public IReadOnlyList<PickupItem> Items => _items;
        public int Capacity => capacity;
        public int SelectedIndex => _selected;

        /// <summary>The selected item (the one in the hand), or null.</summary>
        public PickupItem Carried => _items.Count > 0 ? _items[_selected] : null;
        public bool IsCarrying => _items.Count > 0;
        public bool IsFull => _items.Count >= capacity;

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
            if (item == null || item.IsCarried || _items.Contains(item)) return false;
            if (IsFull)
            {
                GameMessages.Show(string.Format(fullMessage, capacity));
                return false;
            }

            item.OnPickedUp();
            _items.Add(item);
            Select(_items.Count - 1); // the new item goes into the hand
            return true;
        }

        private void Update()
        {
            _items.RemoveAll(i => i == null);
            if (_selected >= _items.Count) _selected = Mathf.Max(0, _items.Count - 1);

            bool canControl = (controller == null || controller.InputEnabled)
                              && Cursor.lockState == CursorLockMode.Locked;

            FindTarget();

            bool handledInteract = false;
            if (canControl && input != null && IsCarrying)
            {
                HandleSelectionInput();

                if (input.InteractPressed && TargetSlot != null)
                {
                    TryPlace();
                    handledInteract = true;
                }
                else if (input.DropPressed)
                {
                    Drop();
                }
            }

            // While aiming at a shelf with something in hand, E means "place", not "pick up".
            if (raycaster != null) raycaster.Suppressed = handledInteract || (IsCarrying && TargetSlot != null);
        }

        private void HandleSelectionInput()
        {
            if (_items.Count < 2) return;
            int newIndex = _selected;
            if (input.ScrollDelta > 0.01f) newIndex--;
            else if (input.ScrollDelta < -0.01f) newIndex++;
            if (input.SelectSlotPressed >= 0 && input.SelectSlotPressed < _items.Count) newIndex = input.SelectSlotPressed;
            newIndex = (newIndex % _items.Count + _items.Count) % _items.Count; // wrap around
            if (newIndex != _selected) Select(newIndex);
        }

        private void Select(int index)
        {
            _selected = Mathf.Clamp(index, 0, Mathf.Max(0, _items.Count - 1));
            for (int i = 0; i < _items.Count; i++) _items[i].SetStowed(i != _selected);
            // Start the newly selected item at the hand, not where it was hidden.
            if (Carried != null)
            {
                GetHoldPose(out Vector3 p, out Quaternion r);
                Carried.transform.SetPositionAndRotation(p, r);
            }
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

            // Hidden items travel with the player so they're never left behind in another room.
            for (int i = 0; i < _items.Count; i++)
                if (i != _selected) _items[i].transform.position = view.position;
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
                if (c.transform.IsChildOf(transform)) continue;                       // the player
                if (IsCarriedCollider(c)) continue;                                   // carried items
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
                // Looking straight at an item on a shelf: if there's room in the hands, let the player
                // pick it up; otherwise treat it as its (occupied) slot.
                var placed = bestCollider.GetComponentInParent<PickupItem>();
                if (placed != null && placed.IsPlaced && IsFull) slot = placed.Slot;
            }
            if (slot == null) return;

            LookedAtSlot = slot;
            if (Carried == null) return;

            TargetSlot = slot;
            if (!slot.IsFree) Target = PlacementTarget.Occupied;
            else if (!slot.Accepts(Carried.Definition)) Target = PlacementTarget.WrongDepartment;
            else Target = PlacementTarget.FreeSlot;
        }

        private bool IsCarriedCollider(Collider c)
        {
            foreach (PickupItem item in _items)
                if (item != null && c.transform.IsChildOf(item.transform)) return true;
            return false;
        }

        private void TryPlace()
        {
            switch (Target)
            {
                case PlacementTarget.FreeSlot:
                    PickupItem item = Carried;
                    PlacementSlot slot = TargetSlot;
                    RemoveSelected();
                    item.OnPlaced(slot);
                    TargetSlot = null;
                    Target = PlacementTarget.None;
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

        /// <summary>Drops the selected item in front of the player.</summary>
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
            RemoveSelected();
            TargetSlot = null;
            Target = PlacementTarget.None;
            item.OnDropped(pos, rot, view.forward * dropSpeed);
        }

        private void RemoveSelected()
        {
            if (_items.Count == 0) return;
            _items.RemoveAt(_selected);
            Select(Mathf.Min(_selected, _items.Count - 1));
        }
    }
}
