using System.Collections.Generic;
using System.Linq;
using TidyUp.Items;
using UnityEditor;
using UnityEngine;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// Adds placement slots to shelf prefabs that don't have them yet (e.g. the first greybox
    /// ShelfUnit), so items can be put on them. It edits the prefab asset, so every copy of that
    /// shelf in every scene gets the slots automatically. Scenes are not rebuilt or overwritten.
    ///
    /// A shelf is any prefab in Assets/_Game/Prefabs/Greybox with children named "Board_0", "Board_1"...
    /// (an optional "Top" child marks the ceiling of the highest board).
    /// Without a department set on the shelf (ShelfDepartment), its slots accept every item.
    /// </summary>
    public static class ShelfSlotsTool
    {
        private const string PrefabsFolder = "Assets/_Game/Prefabs/Greybox";
        private const int SlotsPerBoard = 8; // narrow slots: a row of 8 mugs on each board

        [MenuItem("Tidy Up/Shelves/Add Slots To Old Shelves", priority = 0)]
        public static void AddSlotsToOldShelves()
        {
            int changed = 0, slots = 0;
            var names = new List<string>();

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PrefabsFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || asset.GetComponentInChildren<PlacementSlot>(true) != null) continue;
                if (!asset.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Board_"))) continue;

                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    int added = AddSlots(root);
                    if (added == 0) continue;
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    changed++;
                    slots += added;
                    names.Add(asset.name);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }

            string message = changed == 0
                ? "All shelves already have slots. Nothing to do."
                : $"Added {slots} slots to: {string.Join(", ", names)}.\n\n" +
                  "Every copy of these shelves in your scenes now has them. Press Play and put items on the shelves.\n" +
                  "To limit a shelf to one department: select it in the scene and set Department in its Shelf Department component.";
            Debug.Log("[Shelves] " + message);
            EditorUtility.DisplayDialog("Shelves", message, "OK");
        }

        private static int AddSlots(GameObject root)
        {
            if (root.GetComponent<ShelfDepartment>() == null) root.AddComponent<ShelfDepartment>();

            List<Transform> boards = root.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("Board_") && t.parent == root.transform)
                .OrderBy(t => t.localPosition.y)
                .ToList();
            Transform top = root.transform.Find("Top");

            int count = 0;
            for (int i = 0; i < boards.Count; i++)
            {
                Transform b = boards[i];
                Vector3 p = b.localPosition, s = b.localScale; // greybox boards are scaled cubes
                float surface = p.y + s.y / 2f;
                float ceiling;
                if (i + 1 < boards.Count) ceiling = boards[i + 1].localPosition.y - boards[i + 1].localScale.y / 2f;
                else if (top != null) ceiling = top.localPosition.y - top.localScale.y / 2f;
                else ceiling = surface + 0.45f;
                float clear = Mathf.Max(0.1f, ceiling - surface - 0.02f);

                float width = s.x, depth = s.z;
                float slotW = width / SlotsPerBoard;
                for (int k = 0; k < SlotsPerBoard; k++)
                {
                    var go = new GameObject($"Slot_Board{i}_{k}");
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(p.x - width / 2f + slotW * (k + 0.5f), surface, p.z);
                    var box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.center = new Vector3(0f, clear / 2f, 0.04f);
                    box.size = new Vector3(slotW - 0.02f, clear, depth + 0.08f);
                    go.AddComponent<PlacementSlot>();
                    count++;
                }
            }
            return count;
        }
    }
}
