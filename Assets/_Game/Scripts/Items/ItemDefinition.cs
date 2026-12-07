using UnityEngine;

namespace TidyUp.Items
{
    public enum PlaceholderShape
    {
        Box,
        Sphere,
        Cylinder,
        Capsule
    }

    /// <summary>
    /// Data for one kind of item (e.g. "Reindeer mug"). Many scene items can share one definition.
    /// Create: Project window > right click > Create > Tidy Up > Item.
    ///
    /// To swap the greybox placeholder for a Blender model: drag the model (or its prefab) into
    /// <see cref="Prefab"/>. Pivot at the bottom center of the model, front facing +Z in Unity.
    /// Every PickupItem using this definition switches to the model when Play starts.
    /// </summary>
    [CreateAssetMenu(menuName = "Tidy Up/Item", fileName = "Item_New", order = 1)]
    public class ItemDefinition : ScriptableObject
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        [SerializeField] private DepartmentDefinition department;

        [Header("Visual")]
        [Tooltip("Model from Blender (FBX or prefab). Empty = simple placeholder shape below.")]
        [SerializeField] private GameObject prefab;

        [SerializeField] private PlaceholderShape placeholderShape = PlaceholderShape.Box;
        [Tooltip("Placeholder size in meters (width, height, depth).")]
        [SerializeField] private Vector3 placeholderSize = new Vector3(0.2f, 0.2f, 0.2f);
        [SerializeField] private Material placeholderMaterial;

        [Header("Physics")]
        [SerializeField, Min(0.01f)] private float mass = 0.5f;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public DepartmentDefinition Department => department;
        public GameObject Prefab => prefab;
        public PlaceholderShape PlaceholderShape => placeholderShape;
        public Vector3 PlaceholderSize => placeholderSize;
        public Material PlaceholderMaterial => placeholderMaterial;
        public float Mass => mass;

#if UNITY_EDITOR
        /// <summary>Used by the greybox builder to fill a freshly created asset.</summary>
        public void EditorInit(string newId, string newDisplayName, DepartmentDefinition newDepartment,
            PlaceholderShape shape, Vector3 size, Material material, float newMass)
        {
            id = newId;
            displayName = newDisplayName;
            department = newDepartment;
            placeholderShape = shape;
            placeholderSize = size;
            placeholderMaterial = material;
            mass = newMass;
        }
#endif
    }
}
