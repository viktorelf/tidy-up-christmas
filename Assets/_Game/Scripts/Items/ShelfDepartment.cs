using UnityEngine;

namespace TidyUp.Items
{
    /// <summary>
    /// Put on the root of a shelf. All PlacementSlots below it take this department
    /// (unless a slot has its own override). Change it here to re-assign the whole shelf.
    /// </summary>
    [DisallowMultipleComponent]
    public class ShelfDepartment : MonoBehaviour
    {
        [SerializeField] private DepartmentDefinition department;

        public DepartmentDefinition Department
        {
            get => department;
            set => department = value;
        }
    }
}
