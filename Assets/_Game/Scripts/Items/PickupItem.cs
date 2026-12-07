using System;
using System.Collections.Generic;
using TidyUp.Game;
using TidyUp.Interaction;
using UnityEngine;

namespace TidyUp.Items
{
    /// <summary>
    /// An item lying around the shop that the player can pick up, carry and put on a shelf slot.
    /// Root object: Rigidbody + BoxCollider + this component. The look comes from a child
    /// named "Visual", built from the ItemDefinition (Blender prefab or a placeholder shape).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class PickupItem : MonoBehaviour, IInteractable
    {
        public const string PlaceholderVisualName = "Visual (placeholder)";
        public const string ModelVisualName = "Visual (model)";
        private const int IgnoreRaycastLayer = 2;

        [SerializeField] private ItemDefinition definition;
        [SerializeField] private string pickUpPrompt = "Взять";

        [Tooltip("If the item stands on a matching shelf slot when the game starts, count it as already placed.")]
        [SerializeField] private bool snapToSlotOnStart;

        private static readonly List<PickupItem> AllItems = new List<PickupItem>();

        /// <summary>Every enabled item in the loaded scenes.</summary>
        public static IReadOnlyList<PickupItem> All => AllItems;

        /// <summary>Raised when any item is picked up, placed or dropped.</summary>
        public static event Action<PickupItem> AnyStateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            AllItems.Clear();
            AnyStateChanged = null;
        }

        private Rigidbody _rb;
        private readonly List<(GameObject go, int layer)> _savedLayers = new List<(GameObject, int)>();

        public ItemDefinition Definition => definition;
        public DepartmentDefinition Department => definition != null ? definition.Department : null;
        public string DisplayName => definition != null ? definition.DisplayName : name;
        public PlacementSlot Slot { get; private set; }
        public bool IsPlaced => Slot != null;
        public bool IsCarried { get; private set; }

        public string InteractionPrompt => $"{pickUpPrompt}: {DisplayName}";

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (definition != null) _rb.mass = definition.Mass;
            RefreshVisual();
        }

        private void Start()
        {
            if (!snapToSlotOnStart || IsPlaced || IsCarried || definition == null) return;
            Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 0.02f, 0.05f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            foreach (Collider c in hits)
            {
                var slot = c.GetComponent<PlacementSlot>();
                if (slot != null && slot.IsFree && slot.Accepts(definition))
                {
                    OnPlaced(slot);
                    return;
                }
            }
        }

        private void OnEnable()
        {
            if (!AllItems.Contains(this)) AllItems.Add(this);
        }

        private void OnDisable()
        {
            AllItems.Remove(this);
        }

        // ------------------------------------------------------------ interaction

        public bool CanInteract(GameObject interactor)
        {
            if (!enabled || IsCarried) return false;
            if (GameFlow.Instance != null && !GameFlow.Instance.CanPlay) return false;
            // Also true when the hands are full: then E shows a "hands full" message.
            return interactor.GetComponentInParent<ItemCarrier>() != null;
        }

        public void Interact(GameObject interactor)
        {
            var carrier = interactor.GetComponentInParent<ItemCarrier>();
            if (carrier != null) carrier.TryPickUp(this);
        }

        // ------------------------------------------------------------ state changes (called by ItemCarrier)

        internal void OnPickedUp()
        {
            if (Slot != null)
            {
                PlacementSlot old = Slot;
                Slot = null;
                old.ClearOccupant(this);
            }

            IsCarried = true;
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.None; // we move it ourselves every frame
            SetCollidersEnabled(false);
            SetCarriedLayer(true);
            AnyStateChanged?.Invoke(this);
        }

        internal void OnPlaced(PlacementSlot slot)
        {
            SetStowed(false);
            IsCarried = false;
            Slot = slot;
            slot.SetOccupant(this);
            transform.SetPositionAndRotation(slot.AnchorPosition, slot.AnchorRotation);
            _rb.isKinematic = true; // stays put on the shelf
            SetCollidersEnabled(true);
            SetCarriedLayer(false);
            AnyStateChanged?.Invoke(this);
        }

        internal void OnDropped(Vector3 position, Quaternion rotation, Vector3 velocity)
        {
            SetStowed(false);
            IsCarried = false;
            transform.SetPositionAndRotation(position, rotation);
            SetCollidersEnabled(true);
            SetCarriedLayer(false);
            _rb.isKinematic = false;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.linearVelocity = velocity;
            _rb.angularVelocity = Vector3.zero;
            AnyStateChanged?.Invoke(this);
        }

        /// <summary>Hidden while carried but not in the hand (it's "in the bag").</summary>
        internal void SetStowed(bool stowed)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !stowed;
        }

        private void SetCollidersEnabled(bool on)
        {
            foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = on;
        }

        /// <summary>While carried, the item is on Ignore Raycast so it never blocks the player's aim.</summary>
        private void SetCarriedLayer(bool carried)
        {
            if (carried)
            {
                _savedLayers.Clear();
                foreach (Transform t in GetComponentsInChildren<Transform>(true))
                {
                    _savedLayers.Add((t.gameObject, t.gameObject.layer));
                    t.gameObject.layer = IgnoreRaycastLayer;
                }
            }
            else
            {
                foreach (var (go, layer) in _savedLayers)
                    if (go != null) go.layer = layer;
                _savedLayers.Clear();
            }
        }

        // ------------------------------------------------------------ visual

        /// <summary>
        /// Makes sure the "Visual" child matches the definition: the Blender prefab if one is set,
        /// otherwise a placeholder shape. Then fits the root BoxCollider around it.
        /// Called on Awake and by the greybox builder in the editor.
        /// </summary>
        public void RefreshVisual()
        {
            if (definition == null) return;
            // Objects that already are a mesh themselves (e.g. greybox cardboard boxes) keep their look.
            if (definition.Prefab == null && GetComponent<MeshRenderer>() != null) return;

            Transform placeholder = transform.Find(PlaceholderVisualName);
            Transform model = transform.Find(ModelVisualName);
            bool changed = false;

            if (definition.Prefab != null)
            {
                // Always rebuild the model, so changes in the ItemDefinition (rotation, scale, material,
                // a re-exported FBX) show up without re-creating the scene objects.
                if (placeholder != null) DestroySafe(placeholder.gameObject);
                if (model != null) DestroySafe(model.gameObject);
                CreateModelVisual();
                changed = true;
            }
            else if (placeholder == null && model == null)
            {
                CreatePlaceholder();
                changed = true;
            }

            if (changed || GetComponent<BoxCollider>() == null) FitCollider();
        }

        /// <summary>
        /// "Visual (model)" is an empty wrapper; the prefab sits inside it with its own import
        /// rotation/scale untouched (Blender FBX files often have -90 on X there). The wrapper gets the
        /// fix-up rotation/scale from the definition and is moved so the model's bottom center is
        /// exactly at the item's pivot, whatever pivot was set in Blender.
        /// </summary>
        private void CreateModelVisual()
        {
            var wrapper = new GameObject(ModelVisualName).transform;
            wrapper.SetParent(transform, false);
            wrapper.localRotation = Quaternion.Euler(definition.ModelRotation);
            wrapper.localScale = Vector3.one * definition.ModelScale;
            wrapper.gameObject.layer = gameObject.layer;

            GameObject go = Instantiate(definition.Prefab, wrapper);
            go.name = definition.Prefab.name;
            Transform src = definition.Prefab.transform;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = src.localRotation;
            go.transform.localScale = src.localScale;

            if (definition.MaterialOverride != null)
            {
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = definition.MaterialOverride;
                    r.sharedMaterials = mats;
                }
            }
            // The root owns physics; extra rigidbodies/colliders on the model would fight it.
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) DestroySafe(rb);
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) DestroySafe(col);
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;

            if (TryGetVisualBounds(out Bounds b))
                wrapper.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        }

        private bool TryGetVisualBounds(out Bounds bounds)
        {
            bool has = false;
            bounds = new Bounds();
            Matrix4x4 toRoot = transform.worldToLocalMatrix;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || mf.transform.name == "__destroyed") continue;
                Encapsulate(ref bounds, ref has, mf.sharedMesh.bounds, toRoot * mf.transform.localToWorldMatrix);
            }
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Encapsulate(ref bounds, ref has, smr.localBounds, toRoot * smr.transform.localToWorldMatrix);
            return has;
        }

        private void CreatePlaceholder()
        {
            Vector3 size = definition.PlaceholderSize;
            PrimitiveType type;
            Vector3 scale;
            switch (definition.PlaceholderShape)
            {
                case PlaceholderShape.Sphere:
                    type = PrimitiveType.Sphere;
                    scale = size;
                    break;
                case PlaceholderShape.Cylinder:
                    type = PrimitiveType.Cylinder; // Unity cylinder is 2 m tall
                    scale = new Vector3(size.x, size.y * 0.5f, size.z);
                    break;
                case PlaceholderShape.Capsule:
                    type = PrimitiveType.Capsule; // Unity capsule is 2 m tall
                    scale = new Vector3(size.x, size.y * 0.5f, size.z);
                    break;
                default:
                    type = PrimitiveType.Cube;
                    scale = size;
                    break;
            }

            GameObject go = GameObject.CreatePrimitive(type);
            go.name = PlaceholderVisualName;
            DestroySafe(go.GetComponent<Collider>()); // the root BoxCollider is used instead
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f); // pivot at the bottom
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = scale;
            go.layer = gameObject.layer;
            if (definition.PlaceholderMaterial != null)
                go.GetComponent<MeshRenderer>().sharedMaterial = definition.PlaceholderMaterial;
        }

        /// <summary>Root BoxCollider around all meshes of the visual, in the root's local space.</summary>
        private void FitCollider()
        {
            var box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();

            bool hasBounds = TryGetVisualBounds(out Bounds bounds);

            if (!hasBounds)
            {
                Vector3 s = definition != null ? definition.PlaceholderSize : Vector3.one * 0.2f;
                bounds = new Bounds(new Vector3(0f, s.y * 0.5f, 0f), s);
            }

            box.center = bounds.center;
            box.size = Vector3.Max(bounds.size, Vector3.one * 0.02f);
        }

        private static void Encapsulate(ref Bounds total, ref bool has, Bounds local, Matrix4x4 m)
        {
            Vector3 c = local.center, e = local.extents;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(
                    c.x + ((i & 1) == 0 ? -e.x : e.x),
                    c.y + ((i & 2) == 0 ? -e.y : e.y),
                    c.z + ((i & 4) == 0 ? -e.z : e.z));
                Vector3 p = m.MultiplyPoint3x4(corner);
                if (!has)
                {
                    total = new Bounds(p, Vector3.zero);
                    has = true;
                }
                else total.Encapsulate(p);
            }
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (obj is GameObject go)
            {
                go.name = "__destroyed";
                go.transform.SetParent(null, false);
            }
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
