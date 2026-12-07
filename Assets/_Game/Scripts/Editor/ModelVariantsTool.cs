using System.Collections.Generic;
using System.IO;
using System.Linq;
using TidyUp.Items;
using UnityEditor;
using UnityEngine;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// Turns Daniel's reindeer mug (one FBX + one color texture per recolor + shared normal and
    /// metallic/roughness maps) into ready items: one material and one ItemDefinition per color,
    /// all using the same model.
    ///
    /// Folder Assets/_Game/Art/Models/ReindeerMug:
    ///   SM_Mug_Reindeer.fbx
    ///   Mug_Reindeer_Chocolate / _Christmas / _Frost / ... (color, one per variant)
    ///   Mug_Reindeer_Normal              (shared normal map)
    ///   Mug_Reindeer_MetallicRoughness   (shared, glTF style: G = roughness, B = metallic)
    /// Menu: Tidy Up > Items > Create Reindeer Mug Variants. Running it again updates everything
    /// (names you changed in the item assets are kept).
    /// </summary>
    public static class ModelVariantsTool
    {
        public const string MugModelFolder = "Assets/_Game/Art/Models/ReindeerMug";
        public const string MugItemsFolder = "Assets/_Game/Data/Items/Mugs";
        private const string MugMaterialsFolder = MugModelFolder + "/Materials";
        private const string TexturePrefix = "Mug_Reindeer_";
        private const string NormalSuffix = "Normal";
        private const string MetallicRoughnessSuffix = "MetallicRoughness";
        private const string MetallicSmoothnessName = "Mug_Reindeer_MetallicSmoothness_URP";
        private const string TablewareDeptPath = "Assets/_Game/Data/Departments/Dept_tableware.asset";

        /// <summary>Texture suffix -> Russian name for the player. Unknown suffixes still work.</summary>
        private static readonly Dictionary<string, string> ColorNames = new Dictionary<string, string>
        {
            { "Original", "Классическая кружка с оленем" },
            { "Chocolate", "Шоколадная кружка с оленем" },
            { "Christmas", "Рождественская кружка с оленем" },
            { "Frost", "Морозная кружка с оленем" },
            { "Lavender", "Лавандовая кружка с оленем" },
            { "Mint", "Мятная кружка с оленем" },
            { "Pistachio", "Фисташковая кружка с оленем" },
            { "Strawberry", "Клубничная кружка с оленем" },
        };

        [MenuItem("Tidy Up/Items/Create Reindeer Mug Variants", priority = 0)]
        public static void CreateReindeerMugVariants()
        {
            if (!AssetDatabase.IsValidFolder(MugModelFolder))
            {
                Fail($"Folder not found:\n{MugModelFolder}");
                return;
            }

            GameObject model = FindAssets<GameObject>(MugModelFolder, "t:Model")
                .OrderByDescending(m => m.name.Contains("Mug_Reindeer"))
                .FirstOrDefault();
            if (model == null)
            {
                Fail($"No FBX model found in {MugModelFolder} (expected SM_Mug_Reindeer.fbx).");
                return;
            }

            var department = AssetDatabase.LoadAssetAtPath<DepartmentDefinition>(TablewareDeptPath);
            if (department == null)
            {
                Fail($"Department not found: {TablewareDeptPath}\nRun Tidy Up > Greybox > Build Test Shop Scene once first.");
                return;
            }

            // Sort textures by their suffix after "Mug_Reindeer_".
            Texture2D normal = null, metallicRoughness = null;
            var colors = new List<(string suffix, Texture2D tex)>();
            foreach (Texture2D tex in FindAssets<Texture2D>(MugModelFolder, "t:Texture2D"))
            {
                if (!tex.name.StartsWith(TexturePrefix)) continue;
                string suffix = tex.name.Substring(TexturePrefix.Length);
                if (suffix == NormalSuffix) normal = tex;
                else if (suffix == MetallicRoughnessSuffix) metallicRoughness = tex;
                else if (tex.name != MetallicSmoothnessName) colors.Add((suffix, tex));
            }
            if (colors.Count == 0)
            {
                Fail($"No color textures named {TexturePrefix}<Color> found in {MugModelFolder}.");
                return;
            }
            colors.Sort((a, b) =>
            {
                // Original first, then alphabetical.
                if (a.suffix == b.suffix) return 0;
                if (a.suffix == "Original") return -1;
                if (b.suffix == "Original") return 1;
                return string.CompareOrdinal(a.suffix, b.suffix);
            });

            if (normal != null) MakeNormalMap(normal);
            Texture2D metallicSmoothness = metallicRoughness != null ? ConvertMetallicRoughness(metallicRoughness) : null;

            EnsureFolder(MugMaterialsFolder);
            EnsureFolder(MugItemsFolder);

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            foreach (var (suffix, tex) in colors)
            {
                string key = suffix.ToLowerInvariant();

                string matPath = $"{MugMaterialsFolder}/M_Mug_Reindeer_{suffix}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null)
                {
                    mat = new Material(shader);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                SetupMaterial(mat, tex, normal, metallicSmoothness);

                string itemPath = $"{MugItemsFolder}/Item_reindeer_mug_{key}.asset";
                var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(itemPath);
                if (item == null)
                {
                    string displayName = ColorNames.TryGetValue(suffix, out string ru) ? ru : $"Кружка с оленем ({suffix})";
                    item = ScriptableObject.CreateInstance<ItemDefinition>();
                    item.EditorInit($"reindeer_mug_{key}", displayName, department, PlaceholderShape.Cylinder,
                        new Vector3(0.12f, 0.14f, 0.12f), mat, 0.35f);
                    AssetDatabase.CreateAsset(item, itemPath);
                }
                item.EditorSetModel(model, mat);
                EditorUtility.SetDirty(item);
            }

            AssetDatabase.SaveAssets();
            string maps = (normal != null ? "normal map: yes" : "normal map: NOT FOUND") + ", " +
                          (metallicSmoothness != null ? "metallic/roughness: yes" : "metallic/roughness: NOT FOUND");
            Debug.Log($"[Mugs] {colors.Count} reindeer mugs ready in {MugItemsFolder} ({maps}).");
            EditorUtility.DisplayDialog("Reindeer mugs",
                $"{colors.Count} mug variants are ready ({maps}).\n\nNow run Tidy Up > Greybox > Build Test Shop Scene.", "OK");
        }

        private static void SetupMaterial(Material mat, Texture2D color, Texture2D normal, Texture2D metallicSmoothness)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", color);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", color);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            if (normal != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", normal);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1f);
                mat.EnableKeyword("_NORMALMAP");
            }

            if (metallicSmoothness != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", metallicSmoothness);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f); // multiplier for the map's alpha
                if (mat.HasProperty("_SmoothnessTextureChannel")) mat.SetFloat("_SmoothnessTextureChannel", 0f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            else
            {
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.4f);
            }
            EditorUtility.SetDirty(mat);
        }

        /// <summary>Marks the texture as a Normal Map in its import settings.</summary>
        private static void MakeNormalMap(Texture2D tex)
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex)) as TextureImporter;
            if (importer == null || importer.textureType == TextureImporterType.NormalMap) return;
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }

        /// <summary>
        /// Blender/glTF metallic-roughness (G = roughness, B = metallic) -> URP metallic-smoothness
        /// (R = metallic, A = smoothness = 1 - roughness). Writes a new PNG next to the original.
        /// </summary>
        private static Texture2D ConvertMetallicRoughness(Texture2D source)
        {
            string srcPath = AssetDatabase.GetAssetPath(source);
            string dstPath = $"{Path.GetDirectoryName(srcPath)?.Replace('\\', '/')}/{MetallicSmoothnessName}.png";

            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            try
            {
                if (!src.LoadImage(File.ReadAllBytes(srcPath)))
                {
                    Debug.LogWarning($"[Mugs] Can't read {srcPath} (save it as PNG). Metallic/roughness skipped.");
                    return null;
                }

                Color32[] px = src.GetPixels32();
                for (int i = 0; i < px.Length; i++)
                {
                    byte metallic = px[i].b, roughness = px[i].g;
                    px[i] = new Color32(metallic, metallic, metallic, (byte)(255 - roughness));
                }
                var dst = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false, true);
                dst.SetPixels32(px);
                File.WriteAllBytes(dstPath, dst.EncodeToPNG());
                Object.DestroyImmediate(dst);
            }
            finally
            {
                Object.DestroyImmediate(src);
            }

            AssetDatabase.ImportAsset(dstPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(dstPath) is TextureImporter importer)
            {
                importer.sRGBTexture = false; // data, not color
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(dstPath);
        }

        private static void Fail(string message) => EditorUtility.DisplayDialog("Reindeer mugs", message, "OK");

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
