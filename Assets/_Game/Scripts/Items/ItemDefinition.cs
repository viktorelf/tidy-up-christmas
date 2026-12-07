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

        [Tooltip("Optional: replaces every material of the model. Lets one mesh have many color variants " +
                 "(e.g. 8 reindeer mugs = 8 items with the same Prefab and different materials).")]
        [SerializeField] private Material materialOverride;

        [Tooltip("Fix-up rotation for the model in degrees, if it comes from Blender turned the wrong way " +
                 "(e.g. Y = 180 if the item shows its back to the player).")]
        [SerializeField] private Vector3 modelRotation;

        [Tooltip("Fix-up scale for the model (1 = as exported).")]
        [SerializeField, Min(0.001f)] private float modelScale = 1f;

        [SerializeField] private PlaceholderShape placeholderShape = PlaceholderShape.Box;
        [Tooltip("Placeholder size in meters (width, height, depth).")]
        [SerializeField] private Vector3 placeholderSize = new Vector3(0.2f, 0.2f, 0.2f);
        [SerializeField] private Material placeholderMaterial;

        [Header("Holding")]
        [Tooltip("Where this item is held in front of the camera (x right, y up, z forward). " +
                 "Leave at 0,0,0 to use the player's default (ItemCarrier > Hold Offset).")]
        [SerializeField] private Vector3 holdOffset;

        [Header("Physics")]
        [SerializeField, Min(0.01f)] private float mass = 0.5f;

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
        public DepartmentDefinition Department => department;
        public GameObject Prefab => prefab;
        public Material MaterialOverride => materialOverride;
        public Vector3 ModelRotation => modelRotation;
        public float ModelScale => modelScale;
        public Vector3 HoldOffset => holdOffset;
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

        /// <summary>Used by the editor tools.</summary>
        public void EditorSetHoldOffset(Vector3 offset) => holdOffset = offset;

        /// <summary>Used by the editor tools to set up a color variant of a Blender model.</summary>
        public void EditorSetModel(GameObject newPrefab, Material newMaterialOverride)
        {
            prefab = newPrefab;
            materialOverride = newMaterialOverride;
        }
#endif
    }
}
