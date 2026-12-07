using System.Collections.Generic;
using System.IO;
using System.Linq;
using TidyUp.Items;
using UnityEditor;
using UnityEngine;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// Turns one Blender model + several color textures into ready item variants:
    /// for every texture it makes a material and an ItemDefinition that uses the same model.
    ///
    /// Reindeer mug: put Mug_Reindeer.fbx and its textures (one PNG per color) into
    /// Assets/_Game/Art/Models/ReindeerMug, then menu Tidy Up > Items > Create Reindeer Mug Variants,
    /// then Tidy Up > Greybox > Build Test Shop Scene. Running it again updates the existing variants.
    /// </summary>
    public static class ModelVariantsTool
    {
        public const string MugModelFolder = "Assets/_Game/Art/Models/ReindeerMug";
        public const string MugItemsFolder = "Assets/_Game/Data/Items/Mugs";
        private const string MugMaterialsFolder = MugModelFolder + "/Materials";
        private const string TablewareDeptPath = "Assets/_Game/Data/Departments/Dept_tableware.asset";

        // Texture names containing these words (as separate parts, e.g. Mug_Normal) are maps, not color variants.
        private static readonly string[] NonColorWords = { "normal", "rough", "metal", "height", "ao", "occlusion", "mask" };

        [MenuItem("Tidy Up/Items/Create Reindeer Mug Variants", priority = 0)]
        public static void CreateReindeerMugVariants()
        {
            CreateVariants(MugModelFolder, MugMaterialsFolder, MugItemsFolder, "reindeer_mug", "Кружка с оленем",
                TablewareDeptPath, PlaceholderShape.Cylinder, new Vector3(0.12f, 0.14f, 0.12f), 0.35f);
        }

        public static void CreateVariants(string modelFolder, string materialsFolder, string itemsFolder,
            string idPrefix, string displayName, string departmentPath, PlaceholderShape shape, Vector3 size, float mass)
        {
            if (!AssetDatabase.IsValidFolder(modelFolder))
            {
                EditorUtility.DisplayDialog("Model variants",
                    $"Folder not found:\n{modelFolder}\n\nCreate it and put the FBX and the color textures inside.", "OK");
                return;
            }

            GameObject model = FindAssets<GameObject>(modelFolder, "t:Model").FirstOrDefault();
            if (model == null)
            {
                EditorUtility.DisplayDialog("Model variants", $"No FBX model found in {modelFolder}.", "OK");
                return;
            }

            List<Texture2D> textures = FindAssets<Texture2D>(modelFolder, "t:Texture2D")
                .Where(t => !t.name.ToLowerInvariant().Split('_', '-', ' ', '.').Any(part => NonColorWords.Contains(part)))
                .OrderBy(t => t.name)
                .ToList();
            if (textures.Count == 0)
            {
                EditorUtility.DisplayDialog("Model variants", $"No color textures (PNG) found in {modelFolder}.", "OK");
                return;
            }

            var department = AssetDatabase.LoadAssetAtPath<DepartmentDefinition>(departmentPath);
            if (department == null)
            {
                EditorUtility.DisplayDialog("Model variants",
                    $"Department not found: {departmentPath}\nRun Tidy Up > Greybox > Build Test Shop Scene once first.", "OK");
                return;
            }

            EnsureFolder(materialsFolder);
            EnsureFolder(itemsFolder);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            for (int i = 0; i < textures.Count; i++)
            {
                Texture2D tex = textures[i];
                int n = i + 1;

                string matPath = $"{materialsFolder}/M_{tex.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.35f);
                EditorUtility.SetDirty(mat);

                string itemPath = $"{itemsFolder}/Item_{idPrefix}_{n:00}.asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(itemPath);
                if (item == null)
                {
                    item = ScriptableObject.CreateInstance<ItemDefinition>();
                    item.EditorInit($"{idPrefix}_{n:00}", $"{displayName} №{n}", department, shape, size, mat, mass);
                    AssetDatabase.CreateAsset(item, itemPath);
                }
                item.EditorSetModel(model, mat); // keeps the name and other fields Daniel may have edited
                EditorUtility.SetDirty(item);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[Model variants] {textures.Count} variants of '{model.name}' ready in {itemsFolder}. " +
                      "Now run Tidy Up > Greybox > Build Test Shop Scene.");
            EditorUtility.DisplayDialog("Model variants",
                $"Created/updated {textures.Count} variants of {model.name}.\n\nNow run Tidy Up > Greybox > Build Test Shop Scene.",
                "OK");
        }

        private static IEnumerable<T> FindAssets<T>(string folder, string filter) where T : Object
        {
            foreach (string guid in AssetDatabase.FindAssets(filter, new[] { folder }))
            {
                var asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));
                if (asset != null) yield return asset;
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
