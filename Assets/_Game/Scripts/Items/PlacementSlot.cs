using UnityEngine;

namespace TidyUp.Items
{
    /// <summary>
    /// One spot on a shelf where a single item can stand.
    /// The transform is the anchor: position = where the item's bottom center goes,
    /// rotation = item faces along +Z (out of the shelf).
    /// The trigger BoxCollider is what the player aims at while carrying an item.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public class PlacementSlot : MonoBehaviour
    {
        [Tooltip("Leave empty to use the department of the parent shelf (ShelfDepartment).")]
        [SerializeField] private DepartmentDefinition departmentOverride;

        private ShelfDepartment _shelf;
        private bool _shelfSearched;

        public PickupItem Occupant { get; private set; }
        public bool IsFree => Occupant == null;

        public DepartmentDefinition Department
        {
            get
            {
                if (departmentOverride != null) return departmentOverride;
                if (!_shelfSearched || _shelf == null)
                {
                    _shelf = GetComponentInParent<ShelfDepartment>();
                    _shelfSearched = true;
                }
                return _shelf != null ? _shelf.Department : null;
            }
        }

        public Vector3 AnchorPosition => transform.position;
        public Quaternion AnchorRotation => transform.rotation;

        /// <summary>A slot without any department accepts everything.</summary>
        public bool Accepts(ItemDefinition item)
        {
            if (item == null) return false;
            DepartmentDefinition dept = Department;
            return dept == null || item.Department == dept;
        }

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        private void Awake()
        {
            GetComponent<BoxCollider>().isTrigger = true;
        }

        internal void SetOccupant(PickupItem item) => Occupant = item;

        internal void ClearOccupant(PickupItem item)
        {
            if (Occupant == item) Occupant = null;
        }

        private void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) return;
            DepartmentDefinition dept = departmentOverride;
            if (dept == null)
            {
                var shelf = GetComponentInParent<ShelfDepartment>();
                if (shelf != null) dept = shelf.Department;
            }
            Color c = dept != null ? dept.Color : Color.white;
            c.a = Occupant != null ? 0.9f : 0.35f;
            Gizmos.color = c;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
