using UnityEngine;

namespace TidyUp.Items
{
    /// <summary>
    /// A shop department (category): "Ornaments", "Tableware"...
    /// Shelves and items point to the same asset, so a slot only accepts items of its department.
    /// Create: Project window > right click > Create > Tidy Up > Department.
    /// </summary>
    [CreateAssetMenu(menuName = "Tidy Up/Department", fileName = "Dept_New", order = 0)]
    public class DepartmentDefinition : ScriptableObject
    {
        [Tooltip("Stable id for code and saves, e.g. \"ornaments\". Don't change after release.")]
        [SerializeField] private string id;

        [Tooltip("Name shown to the player.")]
        [SerializeField] private string displayName;

        [Tooltip("Color for signs, shelf stripes, the progress panel and greybox placeholders.")]
        [SerializeField] private Color color = Color.white;

        [Tooltip("Order in the progress panel (smaller = higher).")]
        [SerializeField] private int sortOrder;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public Color Color => color;
        public int SortOrder => sortOrder;

#if UNITY_EDITOR
        /// <summary>Used by the greybox builder to fill a freshly created asset.</summary>
        public void EditorInit(string newId, string newDisplayName, Color newColor, int newSortOrder)
        {
            id = newId;
            displayName = newDisplayName;
            color = newColor;
            sortOrder = newSortOrder;
        }
#endif
    }
}
