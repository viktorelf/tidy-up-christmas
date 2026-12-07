using System.Collections.Generic;
using System.Linq;
using TidyUp.Interaction;
using TidyUp.Items;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// Tidy Up > Items > Make Boxes Pickable And Move Loose Items To Shelves
    ///  1) The StorageBox prefab becomes a normal pickup item (E take, Q drop/throw). All boxes in all
    ///     scenes change with it. Boxes have no department, so they don't count in the progress.
    ///  2) In the open scene, loose items and boxes (not standing on a shelf) are moved onto the floor
    ///     right at the foot of the shelves, so they don't block the walkways. Ctrl+Z undoes the moves.
    /// </summary>
    public static class LooseItemsTool
    {
        private const string BoxPrefabPath = "Assets/_Game/Prefabs/Greybox/StorageBox.prefab";
        private const string BoxItemPath = "Assets/_Game/Data/Items/Item_cardboard_box.asset";

        [MenuItem("Tidy Up/Items/Make Boxes Pickable And Move Loose Items To Shelves", priority = 10)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Loose items", "Stop Play mode first.", "OK");
                return;
            }

            bool boxesChanged = MakeBoxPrefabPickable();
            int moved = MoveLooseItems(out int notMoved);

            string msg = (boxesChanged ? "Boxes can now be picked up (E) and dropped/thrown (Q).\n" : "") +
                         $"Moved {moved} loose items next to the shelves." +
                         (notMoved > 0 ? $"\n{notMoved} items had no free spot and stayed where they were." : "") +
                         "\n\nSave the scene with Ctrl+S. Ctrl+Z undoes the moves.";
            Debug.Log("[Loose items] " + msg);
            EditorUtility.DisplayDialog("Loose items", msg, "OK");
        }

        // ------------------------------------------------------------------ boxes

        private static bool MakeBoxPrefabPickable()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabPath);
            if (asset == null || asset.GetComponent<PickupItem>() != null) return false;

            ItemDefinition boxDef = AssetDatabase.LoadAssetAtPath<ItemDefinition>(BoxItemPath);
            if (boxDef == null)
            {
                EnsureFolder("Assets/_Game/Data/Items");
                boxDef = ScriptableObject.CreateInstance<ItemDefinition>();
                // No department: boxes are just clutter you can move around, not part of the objective.
                boxDef.EditorInit("cardboard_box", "Коробка", null, PlaceholderShape.Box,
                    new Vector3(0.45f, 0.35f, 0.35f), null, 2f);
                boxDef.EditorSetHoldOffset(new Vector3(0.1f, -0.45f, 0.9f)); // big: hold it lower and further
                AssetDatabase.CreateAsset(boxDef, BoxItemPath);
            }

            GameObject root = PrefabUtility.LoadPrefabContents(BoxPrefabPath);
            try
            {
                foreach (var dbg in root.GetComponents<DebugInteractable>()) Object.DestroyImmediate(dbg);
                if (root.GetComponent<Rigidbody>() == null) root.AddComponent<Rigidbody>().mass = 2f;
                var item = root.AddComponent<PickupItem>();
                var so = new SerializedObject(item);
                so.FindProperty("definition").objectReferenceValue = boxDef;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, BoxPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
            return true;
        }

        // ------------------------------------------------------------------ loose items

        private static int MoveLooseItems(out int notMoved)
        {
            notMoved = 0;
            var items = Object.FindObjectsByType<PickupItem>(FindObjectsSortMode.None)
                .Where(it => !StartsOnShelf(it))
                .OrderBy(it => it.Definition != null && it.Definition.Id == "cardboard_box" ? 0 : 1) // boxes first
                .ThenBy(it => it.name)
                .ToList();
            if (items.Count == 0) return 0;

            var moving = new HashSet<Collider>(items.SelectMany(it => it.GetComponentsInChildren<Collider>(true)));
            List<Vector3> spots = FindSpotsAtShelves();
            Physics.SyncTransforms();

            var taken = new List<Vector3>();
            int moved = 0;
            foreach (PickupItem item in items)
            {
                bool isBox = item.Definition != null && item.Definition.Id == "cardboard_box";
                float half = isBox ? 0.28f : 0.12f;
                bool placed = false;
                foreach (Vector3 spot in spots)
                {
                    if (taken.Any(t => (t - spot).sqrMagnitude < 0.5f * 0.5f)) continue;
                    if (IsBlocked(spot, half, moving)) continue;

                    // Lift by the distance from the pivot to the bottom (boxes have their pivot in the center).
                    float lift = 0f;
                    var col = item.GetComponent<Collider>();
                    if (col != null) lift = Mathf.Max(0f, item.transform.position.y - col.bounds.min.y);
                    Undo.RecordObject(item.transform, "Move loose items");
                    item.transform.position = spot + Vector3.up * (lift + 0.02f);
                    taken.Add(spot);
                    moved++;
                    placed = true;
                    break;
                }
                if (!placed) notMoved++;
            }

            if (moved > 0) EditorSceneManager.MarkSceneDirty(items[0].gameObject.scene);
            return moved;
        }

        private static bool StartsOnShelf(PickupItem item)
        {
            var so = new SerializedObject(item);
            SerializedProperty p = so.FindProperty("snapToSlotOnStart");
            return p != null && p.boolValue;
        }

        /// <summary>Spots on the floor right in front of every ground-floor shelf (3 per shelf).</summary>
        private static List<Vector3> FindSpotsAtShelves()
        {
            var spots = new List<Vector3>();
            foreach (ShelfDepartment shelf in Object.FindObjectsByType<ShelfDepartment>(FindObjectsSortMode.None)
                         .OrderBy(s => s.transform.position.x).ThenBy(s => s.transform.position.z))
            {
                Transform t = shelf.transform;
                if (t.position.y > 0.5f) continue; // only the ground floor
                float depth = 0.5f;
                var board = t.GetComponentsInChildren<Transform>(true).FirstOrDefault(c => c.name.StartsWith("Board_"));
                if (board != null) depth = board.localPosition.z + board.localScale.z / 2f;

                foreach (float x in new[] { -0.6f, 0f, 0.6f })
                {
                    // Shelf origin is its back; +Z points out of the shelf.
                    Vector3 p = t.position + t.rotation * new Vector3(x, 0f, depth + 0.3f);
                    p.y = t.position.y;
                    spots.Add(p);
                }
            }
            return spots;
        }

        private static bool IsBlocked(Vector3 floorPoint, float half, HashSet<Collider> ignore)
        {
            Vector3 center = floorPoint + Vector3.up * (half + 0.05f);
            foreach (Collider c in Physics.OverlapBox(center, new Vector3(half, half, half), Quaternion.identity,
                         Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                if (ignore.Contains(c)) continue;
                return true; // wall, furniture, table, player...
            }
            return false;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
