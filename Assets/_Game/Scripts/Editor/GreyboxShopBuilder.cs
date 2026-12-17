using System.Collections.Generic;
using System.IO;
using TidyUp.Common;
using TidyUp.Game;
using TidyUp.Interaction;
using TidyUp.Intro;
using TidyUp.Items;
using TidyUp.Player;
using TidyUp.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// Generates the greybox shop scene, materials, shelf/player prefabs and the item/department
    /// data assets from Unity primitives, so no extra packages are needed.
    /// Menu: Tidy Up > Greybox > ...
    ///
    /// Layout (meters, Y up, +Z goes from the entrance to the back wall), following Daniel's sketch:
    ///   interior X [-7, 7], Z [0, 14], ceiling 6 m. Entrance at the front center (Z = 0).
    ///   Ground floor: candles and decor on the left wall, tableware on the right wall,
    ///   the main tree in the center, ornaments at the back-left, gifts at the back-middle,
    ///   stairs in the back-right corner.
    ///   Mezzanine Z [9.5, 14] at 3 m: toys, textiles, garlands and lights (instead of a storeroom),
    ///   with an open gallery railing that overlooks the tree.
    ///   The player spawns inside, by the entrance, facing a little table with grandma's letters.
    /// </summary>
    public static class GreyboxShopBuilder
    {
        private const string Root = "Assets/_Game";
        private const string ScenePath = Root + "/Scenes/Greybox_Shop.unity";
        private const string MaterialsFolder = Root + "/Art/Materials/Greybox";
        private const string PrefabsFolder = Root + "/Prefabs/Greybox";
        private const string DepartmentsFolder = Root + "/Data/Departments";
        private const string ItemsFolder = Root + "/Data/Items";
        internal const string PlayerPrefabPath = Root + "/Prefabs/Player/Player.prefab";
        private const string TallShelfPrefabPath = PrefabsFolder + "/Shelf_Tall.prefab";
        private const string LowShelfPrefabPath = PrefabsFolder + "/Shelf_Low.prefab";
        private const string MugShelfPrefabPath = PrefabsFolder + "/Shelf_Tall_8Slots.prefab";

        // Room.
        private const float HalfWidth = 7f;      // X from -7 to 7
        private const float Depth = 14f;         // Z from 0 to 14
        private const float Height = 6f;
        private const float WallThickness = 0.2f;

        // Mezzanine along the back wall.
        private const float MezzanineY = 3f;
        private const float MezzanineFrontZ = 9.5f;
        private const float MezzanineEdgeX = 5.65f; // the mezzanine ends here, stairs are to the right

        // Stairs in the back-right corner, climbing towards the back wall.
        private const float StairsXMin = 5.75f;
        private const float StairsXMax = HalfWidth;
        private const int StairSteps = 15;         // 15 * 0.2 m = 3 m
        private const float StairRun = 0.3f;       // 15 * 0.3 m = 4.5 m = mezzanine depth
        private const float StairsTopOpeningZ = 13.1f; // railing gap where the player steps off the stairs

        // Shelves.
        private const float TallW = 2f, TallD = 0.5f, TallH = 2.2f;
        private const float LowW = 2f, LowD = 0.45f, LowH = 1.0f;
        private const float BoardT = 0.04f;

        // Spawn.
        private static readonly Vector3 SpawnPosition = new Vector3(0f, 0.05f, 0.9f);
        private const float SpawnPitch = 18f;
        private static readonly Vector3 IntroTablePosition = new Vector3(0f, 0f, 2.4f);
        private static readonly Vector3 TreePosition = new Vector3(0f, 0f, 5.8f);

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, DepartmentDefinition> Depts =
            new Dictionary<string, DepartmentDefinition>();
        private static readonly List<ItemDefinition> ItemDefs = new List<ItemDefinition>();

        // ----------------------------------------------------------------- data specs

        private readonly struct ItemSpec
        {
            public readonly string Id, Name;
            public readonly PlaceholderShape Shape;
            public readonly Vector3 Size;
            public readonly float Mass;

            public ItemSpec(string id, string name, PlaceholderShape shape, Vector3 size, float mass)
            {
                Id = id; Name = name; Shape = shape; Size = size; Mass = mass;
            }
        }

        private readonly struct DeptSpec
        {
            public readonly string Id, Name;
            public readonly Color Color;
            public readonly ItemSpec[] Items;

            public DeptSpec(string id, string name, Color color, params ItemSpec[] items)
            {
                Id = id; Name = name; Color = color; Items = items;
            }
        }

        // Department ids used by the layout below.
        private const string Ornaments = "ornaments";
        private const string Gifts = "gifts";
        private const string Candles = "candles_decor";
        private const string Tableware = "tableware";
        private const string Toys = "toys";
        private const string Textiles = "textiles";
        private const string Lights = "garlands_lights";

        private static readonly DeptSpec[] DepartmentSpecs =
        {
            new DeptSpec(Ornaments, "Ёлочные игрушки", new Color(0.80f, 0.20f, 0.20f),
                new ItemSpec("glass_ball", "Стеклянный шар", PlaceholderShape.Sphere, new Vector3(0.18f, 0.18f, 0.18f), 0.2f),
                new ItemSpec("pinecone_ornament", "Игрушка-шишка", PlaceholderShape.Capsule, new Vector3(0.1f, 0.22f, 0.1f), 0.15f)),
            new DeptSpec(Gifts, "Подарки", new Color(0.90f, 0.70f, 0.20f),
                new ItemSpec("small_gift", "Маленький подарок", PlaceholderShape.Box, new Vector3(0.2f, 0.2f, 0.2f), 0.4f),
                new ItemSpec("big_gift", "Большой подарок", PlaceholderShape.Box, new Vector3(0.36f, 0.3f, 0.3f), 1.0f)),
            new DeptSpec(Candles, "Свечи и декор", new Color(0.95f, 0.55f, 0.25f),
                new ItemSpec("candle", "Свеча", PlaceholderShape.Cylinder, new Vector3(0.08f, 0.22f, 0.08f), 0.2f),
                new ItemSpec("candle_holder", "Подсвечник", PlaceholderShape.Cylinder, new Vector3(0.18f, 0.12f, 0.18f), 0.5f)),
            new DeptSpec(Tableware, "Посуда", new Color(0.30f, 0.50f, 0.80f),
                // Reindeer mugs come from Daniel's model: Tidy Up > Items > Create Reindeer Mug Variants.
                new ItemSpec("teapot", "Чайник", PlaceholderShape.Sphere, new Vector3(0.22f, 0.2f, 0.22f), 0.8f),
                new ItemSpec("festive_plate", "Праздничная тарелка", PlaceholderShape.Cylinder, new Vector3(0.3f, 0.03f, 0.3f), 0.5f)),
            new DeptSpec(Toys, "Игрушки", new Color(0.30f, 0.70f, 0.35f),
                new ItemSpec("teddy_bear", "Плюшевый мишка", PlaceholderShape.Capsule, new Vector3(0.2f, 0.3f, 0.18f), 0.4f),
                new ItemSpec("wooden_horse", "Деревянная лошадка", PlaceholderShape.Box, new Vector3(0.3f, 0.25f, 0.12f), 0.8f)),
            new DeptSpec(Textiles, "Текстиль", new Color(0.60f, 0.35f, 0.70f),
                new ItemSpec("christmas_stocking", "Рождественский носок", PlaceholderShape.Box, new Vector3(0.18f, 0.3f, 0.06f), 0.2f),
                new ItemSpec("plaid", "Плед", PlaceholderShape.Box, new Vector3(0.36f, 0.12f, 0.3f), 0.8f)),
            new DeptSpec(Lights, "Гирлянды и огоньки", new Color(0.25f, 0.70f, 0.70f),
                new ItemSpec("garland_coil", "Моток гирлянды", PlaceholderShape.Cylinder, new Vector3(0.25f, 0.1f, 0.25f), 0.4f),
                new ItemSpec("lantern", "Фонарик", PlaceholderShape.Box, new Vector3(0.15f, 0.25f, 0.15f), 0.5f)),
        };

        /// <summary>How many copies of each item kind are scattered around the shop.</summary>
        private const int CopiesPerItem = 2;

        // ----------------------------------------------------------------- menu

        [MenuItem("Tidy Up/Greybox/Build Test Shop Scene", priority = 0)]
        public static void BuildScene() => Build(false);

        [MenuItem("Tidy Up/Greybox/Rebuild Prefabs and Materials + Scene", priority = 1)]
        public static void RebuildEverything()
        {
            if (!EditorUtility.DisplayDialog("Rebuild greybox prefabs",
                    "Player, shelf prefabs and greybox materials will be overwritten. " +
                    "Any manual changes to them will be lost. Item and department data assets are kept. Continue?",
                    "Rebuild", "Cancel"))
                return;
            Build(true);
        }

        [MenuItem("Tidy Up/Greybox/Open Test Shop Scene", priority = 20)]
        public static void OpenScene()
        {
            if (!File.Exists(ScenePath))
            {
                EditorUtility.DisplayDialog("Greybox", "Scene not found. Use 'Build Test Shop Scene' first.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }

        // ----------------------------------------------------------------- build

        private static void Build(bool rebuildAssets)
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Greybox", "Stop Play mode first.", "OK");
                return;
            }

            if (File.Exists(ScenePath) && !EditorUtility.DisplayDialog("Greybox",
                    $"{ScenePath} already exists and will be overwritten. Continue?", "Overwrite", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(Root + "/Prefabs/Player");
            EnsureFolder(DepartmentsFolder);
            EnsureFolder(ItemsFolder);

            CreateMaterials(rebuildAssets);
            CreateData(rebuildAssets);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject playerPrefab = GetOrCreatePrefab(PlayerPrefabPath, rebuildAssets, CreatePlayer);
            playerPrefab = UpgradePlayerPrefab(PlayerPrefabPath);
            GameObject tallShelf = GetOrCreatePrefab(TallShelfPrefabPath, rebuildAssets, CreateTallShelf);
            GameObject lowShelf = GetOrCreatePrefab(LowShelfPrefabPath, rebuildAssets, CreateLowShelf);
            GameObject mugShelf = GetOrCreatePrefab(MugShelfPrefabPath, rebuildAssets, CreateMugShelf);

            SetupLighting();

            var env = new GameObject("--- Environment ---").transform;
            BuildShell(env);
            BuildMezzanine(env);
            BuildStairs(env);
            BuildEntrance(env);
            BuildOutside(env);

            var furniture = new GameObject("--- Shelves ---").transform;
            BuildGroundFloorShelves(furniture, tallShelf, lowShelf, mugShelf);
            BuildMezzanineShelves(furniture, tallShelf, lowShelf);

            var decor = new GameObject("--- Decor ---").transform;
            BuildTree(decor);

            var lights = new GameObject("--- Lights ---").transform;
            BuildLights(lights);

            var game = new GameObject("--- Game ---");
            var flow = game.AddComponent<GameFlow>();
            var progress = game.AddComponent<ShopProgress>();
            SetObjectList(progress, "departments", OrderedDepartments());
            var letterUI = game.AddComponent<LetterUI>();
            var hud = game.AddComponent<ShopHUD>();
            SetRef(hud, "flow", flow);
            SetRef(hud, "progress", progress);

            var intro = new GameObject("--- Intro ---").transform;
            BuildIntroTable(intro, letterUI);

            var items = new GameObject("--- Items (mess) ---").transform;
            ScatterItems(items);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(SpawnPosition, Quaternion.identity); // facing +Z, the table
            SetFloat(player.GetComponent<FirstPersonController>(), "startPitch", SpawnPitch);
            SetRef(letterUI, "player", player.GetComponent<FirstPersonController>());
            SetRef(letterUI, "input", player.GetComponent<PlayerInputReader>());

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Greybox] Shop scene built: {ScenePath}. Press Play: read the letter, then tidy up!");
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath));
        }

        // ------------------------------------------------------------- materials

        private static void CreateMaterials(bool overwrite)
        {
            Mats.Clear();
            MakeMat("Floor_Wood", new Color(0.55f, 0.40f, 0.28f), overwrite);
            MakeMat("Wall_Cream", new Color(0.90f, 0.86f, 0.78f), overwrite);
            MakeMat("Wall_Trim_Green", new Color(0.26f, 0.42f, 0.31f), overwrite);
            MakeMat("Ceiling", new Color(0.95f, 0.94f, 0.90f), overwrite);
            MakeMat("Shelf_Wood", new Color(0.72f, 0.56f, 0.38f), overwrite);
            MakeMat("Counter_Red", new Color(0.55f, 0.16f, 0.15f), overwrite);
            MakeMat("Metal_Dark", new Color(0.18f, 0.18f, 0.20f), overwrite);
            MakeMat("Door", new Color(0.36f, 0.22f, 0.14f), overwrite);
            MakeMat("Snow", new Color(0.93f, 0.95f, 1.00f), overwrite);
            MakeMat("Tree_Green", new Color(0.15f, 0.38f, 0.22f), overwrite);
            MakeMat("Building_Outside", new Color(0.42f, 0.40f, 0.45f), overwrite);
            MakeMat("Gift_Red", new Color(0.75f, 0.12f, 0.12f), overwrite);
            MakeMat("Gift_Gold", new Color(0.86f, 0.68f, 0.25f), overwrite);
            MakeMat("Letter_Paper", new Color(0.96f, 0.92f, 0.80f), overwrite, emissive: true);

            foreach (var d in DepartmentSpecs) MakeMat("Dept_" + d.Id, d.Color, overwrite);
        }

        private static void MakeMat(string name, Color color, bool overwrite, bool emissive = false)
        {
            string path = $"{MaterialsFolder}/M_Greybox_{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null && !overwrite)
            {
                Mats[name] = mat;
                return;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.15f);

            if (emissive)
            {
                // Emission must be ON in the material so GlowPulse can drive _EmissionColor.
                // A tiny non-black base value keeps the URP inspector from turning it off.
                mat.EnableKeyword("_EMISSION");
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", new Color(0.03f, 0.025f, 0.015f));
            }

            EditorUtility.SetDirty(mat);
            Mats[name] = mat;
        }

        // ------------------------------------------------------------------ data

        /// <summary>
        /// Department and item ScriptableObjects. Existing assets are never overwritten,
        /// so Blender prefabs that Daniel assigns to items survive a rebuild.
        /// </summary>
        private static void CreateData(bool _)
        {
            Depts.Clear();
            ItemDefs.Clear();

            for (int i = 0; i < DepartmentSpecs.Length; i++)
            {
                DeptSpec spec = DepartmentSpecs[i];
                int order = i;
                var dept = LoadOrCreate<DepartmentDefinition>($"{DepartmentsFolder}/Dept_{spec.Id}.asset",
                    d => d.EditorInit(spec.Id, spec.Name, spec.Color, order));
                Depts[spec.Id] = dept;

                foreach (ItemSpec item in spec.Items)
                {
                    ItemSpec s = item;
                    var def = LoadOrCreate<ItemDefinition>($"{ItemsFolder}/Item_{s.Id}.asset",
                        d => d.EditorInit(s.Id, s.Name, dept, s.Shape, s.Size, Mats["Dept_" + spec.Id], s.Mass));
                    ItemDefs.Add(def);
                }
            }
            AssetDatabase.SaveAssets();
        }

        private static T LoadOrCreate<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, path);
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static List<Object> OrderedDepartments()
        {
            var list = new List<Object>();
            foreach (var d in DepartmentSpecs) list.Add(Depts[d.Id]);
            return list;
        }

        // --------------------------------------------------------------- prefabs

        private static GameObject GetOrCreatePrefab(string path, bool overwrite, System.Func<GameObject> factory)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null && !overwrite) return existing;

            GameObject temp = factory();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp, path);
            Object.DestroyImmediate(temp);
            return prefab;
        }

        private static GameObject CreatePlayer()
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            player.layer = 2; // Ignore Raycast: the player's own capsule never blocks interaction rays

            var cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.3f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;

            player.AddComponent<PlayerInputReader>();

            var cameraRoot = new GameObject("PlayerCamera");
            cameraRoot.tag = "MainCamera";
            cameraRoot.transform.SetParent(player.transform, false);
            cameraRoot.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = cameraRoot.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.fieldOfView = 60f;
            cameraRoot.AddComponent<AudioListener>();

            player.AddComponent<FirstPersonController>();
            player.AddComponent<InteractionRaycaster>();
            player.AddComponent<CrosshairHUD>();
            ConfigurePlayer(player);
            return player;
        }

        /// <summary>Adds components that newer versions need (ItemCarrier...) to an existing Player prefab.</summary>
        internal static GameObject UpgradePlayerPrefab(string path)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                ConfigurePlayer(root);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        private static void ConfigurePlayer(GameObject player)
        {
            var cam = player.GetComponentInChildren<Camera>();
            Transform view = cam != null ? cam.transform : player.transform;

            var input = GetOrAdd<PlayerInputReader>(player);
            var controller = GetOrAdd<FirstPersonController>(player);
            var raycaster = GetOrAdd<InteractionRaycaster>(player);
            var carrier = GetOrAdd<ItemCarrier>(player);
            var hud = GetOrAdd<CrosshairHUD>(player);

            SetRef(controller, "cameraRoot", view);
            SetRef(raycaster, "rayOrigin", view);
            SetRef(raycaster, "input", input);
            SetRef(raycaster, "controller", controller);
            SetRef(carrier, "view", view);
            SetRef(carrier, "input", input);
            SetRef(carrier, "raycaster", raycaster);
            SetRef(carrier, "controller", controller);
            SetRef(hud, "raycaster", raycaster);
            SetRef(hud, "carrier", carrier);
        }

        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>
        /// Tall wall shelf: 2 m wide, 0.5 m deep, 2.2 m tall, 4 boards x 3 slots.
        /// Origin at bottom-center-back, front faces +Z.
        /// </summary>
        private static GameObject CreateTallShelf() => CreateTallShelf("Shelf_Tall", 3);

        /// <summary>Same tall shelf, but 8 narrow slots per board: a row of mugs.</summary>
        private static GameObject CreateMugShelf() => CreateTallShelf("Shelf_Tall_8Slots", 8);

        private static GameObject CreateTallShelf(string name, int slotsPerBoard)
        {
            var root = new GameObject(name);
            root.AddComponent<ShelfDepartment>();
            const float w = TallW, d = TallD, h = TallH, t = BoardT;
            Material wood = Mats["Shelf_Wood"];

            Box("Side_L", root.transform, new Vector3(-w / 2 + t / 2, h / 2, d / 2), new Vector3(t, h, d), wood);
            Box("Side_R", root.transform, new Vector3(w / 2 - t / 2, h / 2, d / 2), new Vector3(t, h, d), wood);
            Box("Back", root.transform, new Vector3(0f, h / 2, t / 2), new Vector3(w, h, t), wood);
            Box("Top", root.transform, new Vector3(0f, h - t / 2, d / 2), new Vector3(w, t, d), wood);

            float[] boards = { 0.12f, 0.65f, 1.15f, 1.65f };
            for (int i = 0; i < boards.Length; i++)
            {
                Box($"Board_{i}", root.transform, new Vector3(0f, boards[i], d / 2), new Vector3(w - 2 * t, t, d - t), wood);
                float surface = boards[i] + t / 2;
                float next = i + 1 < boards.Length ? boards[i + 1] - t / 2 : h - t;
                AddSlots(root.transform, $"Board{i}", surface, next - surface - 0.02f, w - 2 * t, d, t, slotsPerBoard);
            }
            return root;
        }

        /// <summary>
        /// Low shelf for gondolas: 2 m wide, 0.45 m deep, 1 m tall. Two boards + the top, 3 slots each.
        /// Two of them back to back make a double-sided gondola.
        /// </summary>
        private static GameObject CreateLowShelf()
        {
            var root = new GameObject("Shelf_Low");
            root.AddComponent<ShelfDepartment>();
            const float w = LowW, d = LowD, h = LowH, t = BoardT;
            Material wood = Mats["Shelf_Wood"];

            Box("Side_L", root.transform, new Vector3(-w / 2 + t / 2, h / 2, d / 2), new Vector3(t, h, d), wood);
            Box("Side_R", root.transform, new Vector3(w / 2 - t / 2, h / 2, d / 2), new Vector3(t, h, d), wood);
            Box("Back", root.transform, new Vector3(0f, h / 2, t / 2), new Vector3(w, h, t), wood);
            Box("Top", root.transform, new Vector3(0f, h - t / 2, d / 2), new Vector3(w, t, d), wood);

            float[] boards = { 0.10f, 0.52f };
            for (int i = 0; i < boards.Length; i++)
            {
                Box($"Board_{i}", root.transform, new Vector3(0f, boards[i], d / 2), new Vector3(w - 2 * t, t, d - t), wood);
                float surface = boards[i] + t / 2;
                float next = i + 1 < boards.Length ? boards[i + 1] - t / 2 : h - t;
                AddSlots(root.transform, $"Board{i}", surface, next - surface - 0.02f, w - 2 * t, d, t, 3);
            }
            // Items can also stand on the top.
            AddSlots(root.transform, "Top", h, 0.45f, w - 2 * t, d, t, 3);
            return root;
        }

        private static void AddSlots(Transform shelf, string level, float surfaceY, float clearHeight,
            float innerWidth, float depth, float backT, int count)
        {
            float slotW = innerWidth / count;
            float usableDepth = depth - backT;
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject($"Slot_{level}_{i}");
                go.transform.SetParent(shelf, false);
                go.transform.localPosition = new Vector3(-innerWidth / 2 + slotW * (i + 0.5f), surfaceY,
                    backT + usableDepth / 2);
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;
                // A bit deeper than the shelf so the player's aim hits the slot before the board edge.
                box.center = new Vector3(0f, clearHeight / 2, 0.04f);
                box.size = new Vector3(slotW - 0.02f, clearHeight, usableDepth + 0.08f);
                go.AddComponent<PlacementSlot>();
            }
        }

        // ------------------------------------------------------------------ room

        private static void BuildShell(Transform parent)
        {
            var shell = Group("Shell", parent);
            float t = WallThickness;

            Box("Floor", shell, new Vector3(0f, -0.1f, Depth / 2), new Vector3(HalfWidth * 2 + 2 * t, 0.2f, Depth + 2 * t),
                Mats["Floor_Wood"]);
            Box("Ceiling", shell, new Vector3(0f, Height + 0.1f, Depth / 2),
                new Vector3(HalfWidth * 2 + 2 * t, 0.2f, Depth + 2 * t), Mats["Ceiling"]);

            // Front wall: entrance in the center, a shop window on each side.
            var front = new List<Opening>
            {
                new Opening(-0.7f, 0.7f, 0f, 2.3f, "Door"),
                new Opening(-5.4f, -1.8f, 0.8f, 2.8f, "Window_L"),
                new Opening(1.8f, 5.4f, 0.8f, 2.8f, "Window_R"),
            };
            WallWithOpenings("Wall_Front", shell, true, -t / 2, -HalfWidth - t, HalfWidth + t, front);

            // Side and back walls are solid: they are covered with shelves.
            WallWithOpenings("Wall_Back", shell, true, Depth + t / 2, -HalfWidth - t, HalfWidth + t, new List<Opening>());
            WallWithOpenings("Wall_Left", shell, false, -HalfWidth - t / 2, 0f, Depth, new List<Opening>());
            WallWithOpenings("Wall_Right", shell, false, HalfWidth + t / 2, 0f, Depth, new List<Opening>());

            Box("Trim_Front_L", shell, new Vector3(-3.85f, 0.08f, 0.01f), new Vector3(6.3f, 0.16f, 0.02f),
                Mats["Wall_Trim_Green"], false);
            Box("Trim_Front_R", shell, new Vector3(3.85f, 0.08f, 0.01f), new Vector3(6.3f, 0.16f, 0.02f),
                Mats["Wall_Trim_Green"], false);
            Box("Trim_Left", shell, new Vector3(-HalfWidth + 0.01f, 0.08f, Depth / 2), new Vector3(0.02f, 0.16f, Depth),
                Mats["Wall_Trim_Green"], false);
            Box("Trim_Right", shell, new Vector3(HalfWidth - 0.01f, 0.08f, Depth / 2), new Vector3(0.02f, 0.16f, Depth),
                Mats["Wall_Trim_Green"], false);
        }

        private readonly struct Opening
        {
            public readonly float Min, Max, Bottom, Top;
            public readonly string Name;

            public Opening(float min, float max, float bottom, float top, string name)
            {
                Min = min; Max = max; Bottom = bottom; Top = top; Name = name;
            }
        }

        /// <summary>
        /// Builds a wall from boxes, leaving rectangular holes. alongX: the wall runs along X
        /// (front/back), otherwise along Z (sides). fixedCoord is Z (or X) of the wall center line.
        /// Windows get an invisible collider so the player can't climb out.
        /// </summary>
        private static void WallWithOpenings(string name, Transform parent, bool alongX, float fixedCoord,
            float from, float to, List<Opening> openings)
        {
            var wall = Group(name, parent);
            openings.Sort((a, b) => a.Min.CompareTo(b.Min));
            Material mat = Mats["Wall_Cream"];
            float t = WallThickness;
            int i = 0;

            void Piece(string n, float a, float b, float y0, float y1, Material m, bool visible = true)
            {
                if (b - a < 0.001f || y1 - y0 < 0.001f) return;
                float c = (a + b) / 2, len = b - a, yc = (y0 + y1) / 2, hgt = y1 - y0;
                Vector3 pos = alongX ? new Vector3(c, yc, fixedCoord) : new Vector3(fixedCoord, yc, c);
                Vector3 size = alongX ? new Vector3(len, hgt, t) : new Vector3(t, hgt, len);
                var go = Box(n, wall, pos, size, m);
                if (!visible) Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            }

            float cursor = from;
            foreach (var o in openings)
            {
                Piece($"Segment_{i++}", cursor, o.Min, 0f, Height, mat);
                Piece($"{o.Name}_Below", o.Min, o.Max, 0f, o.Bottom, mat);
                Piece($"{o.Name}_Above", o.Min, o.Max, o.Top, Height, mat);
                if (o.Bottom > 0f)
                {
                    Piece($"{o.Name}_Blocker", o.Min, o.Max, o.Bottom, o.Top, null, false);
                    Piece($"{o.Name}_Sill", o.Min - 0.05f, o.Max + 0.05f, o.Bottom - 0.06f, o.Bottom,
                        Mats["Wall_Trim_Green"]);
                }
                cursor = o.Max;
            }
            Piece($"Segment_{i}", cursor, to, 0f, Height, mat);
        }

        private static void BuildMezzanine(Transform parent)
        {
            var mez = Group("Mezzanine", parent);
            float depth = Depth - MezzanineFrontZ;
            float width = MezzanineEdgeX + HalfWidth;           // from the left wall to the stairs
            float centerX = (-HalfWidth + MezzanineEdgeX) / 2;
            Material wood = Mats["Shelf_Wood"];
            Material trim = Mats["Wall_Trim_Green"];

            Box("Mezzanine_Floor", mez, new Vector3(centerX, MezzanineY - 0.1f, MezzanineFrontZ + depth / 2),
                new Vector3(width, 0.2f, depth), Mats["Floor_Wood"]);
            Box("Mezzanine_Beam", mez, new Vector3(centerX, MezzanineY - 0.3f, MezzanineFrontZ + 0.1f),
                new Vector3(width, 0.2f, 0.2f), wood);

            foreach (float x in new[] { -4.5f, -1.5f, 1.5f, 4.5f })
                Box($"Post_{x:0.0}", mez, new Vector3(x, (MezzanineY - 0.4f) / 2, MezzanineFrontZ + 0.1f),
                    new Vector3(0.18f, MezzanineY - 0.4f, 0.18f), wood);

            // Gallery railing along the front edge: open view to the tree.
            Railing(mez, "Gallery", new Vector3(-HalfWidth, MezzanineY, MezzanineFrontZ + 0.05f),
                new Vector3(MezzanineEdgeX, MezzanineY, MezzanineFrontZ + 0.05f), trim);

            // Railing on the stairs side, with a gap at the top where the player steps off.
            Railing(mez, "StairsSide", new Vector3(MezzanineEdgeX + 0.05f, MezzanineY, MezzanineFrontZ),
                new Vector3(MezzanineEdgeX + 0.05f, MezzanineY, StairsTopOpeningZ), trim);
        }

        /// <summary>Visible rail + balusters + an invisible tall blocker between two points (same height).</summary>
        private static void Railing(Transform parent, string name, Vector3 a, Vector3 b, Material mat)
        {
            var g = Group("Railing_" + name, parent);
            Vector3 mid = (a + b) / 2;
            float len = Vector3.Distance(a, b);
            bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
            Vector3 Size(float l, float h, float th) => alongX ? new Vector3(l, h, th) : new Vector3(th, h, l);

            Box("Top", g, mid + Vector3.up * 1.0f, Size(len, 0.06f, 0.06f), mat);
            Box("Mid", g, mid + Vector3.up * 0.5f, Size(len, 0.04f, 0.04f), mat, false);
            var blocker = Box("Blocker", g, mid + Vector3.up * 0.8f, Size(len, 1.6f, 0.06f), null);
            Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());

            int count = Mathf.Max(1, Mathf.FloorToInt(len / 0.8f));
            for (int i = 0; i <= count; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, (float)i / count);
                Box("Baluster", g, p + Vector3.up * 0.5f, new Vector3(0.05f, 1f, 0.05f), mat, false);
            }
        }

        private static void BuildStairs(Transform parent)
        {
            var stairs = Group("Stairs", parent);
            float rise = MezzanineY / StairSteps;
            float width = StairsXMax - StairsXMin;
            float cx = (StairsXMin + StairsXMax) / 2;

            for (int i = 0; i < StairSteps; i++)
            {
                float top = (i + 1) * rise;
                float z = MezzanineFrontZ + (i + 0.5f) * StairRun;
                Box($"Step_{i:00}", stairs, new Vector3(cx, top / 2, z), new Vector3(width, top, StairRun),
                    Mats["Shelf_Wood"]);
            }

            // Wall between the stairs and the space under the mezzanine, so nobody falls off the side.
            Box("Stairs_SideWall", stairs,
                new Vector3(MezzanineEdgeX + 0.05f, (MezzanineY - 0.2f) / 2, MezzanineFrontZ + (Depth - MezzanineFrontZ) / 2),
                new Vector3(0.1f, MezzanineY - 0.2f, Depth - MezzanineFrontZ), Mats["Shelf_Wood"]);

            // Handrail on the wall side, following the slope.
            float run = StairSteps * StairRun;
            float length = Mathf.Sqrt(run * run + MezzanineY * MezzanineY);
            float angle = Mathf.Atan2(MezzanineY, run) * Mathf.Rad2Deg;
            var rail = Box("Handrail", stairs,
                new Vector3(StairsXMax - 0.06f, MezzanineY / 2 + 0.9f, MezzanineFrontZ + run / 2),
                new Vector3(0.06f, 0.06f, length), Mats["Wall_Trim_Green"], false);
            rail.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
        }

        private static void BuildEntrance(Transform parent)
        {
            // The entrance door is closed scenery: the game starts inside the shop.
            var door = Group("EntranceDoor", parent);
            Box("Door_Panel", door, new Vector3(0f, 1.15f, -WallThickness / 2), new Vector3(1.38f, 2.28f, 0.06f),
                Mats["Door"]);
            Box("Door_Handle", door, new Vector3(0.5f, 1.0f, -WallThickness / 2 + 0.05f), new Vector3(0.04f, 0.04f, 0.08f),
                Mats["Gift_Gold"], false);
            Box("Doormat", door, new Vector3(0f, 0.005f, 0.6f), new Vector3(1.2f, 0.01f, 0.7f), Mats["Counter_Red"], false);
        }

        private static void BuildOutside(Transform parent)
        {
            var outside = Group("Outside", parent);
            Box("Street_Snow", outside, new Vector3(0f, -0.15f, -10f), new Vector3(60f, 0.1f, 20f), Mats["Snow"]);
            Box("Sidewalk", outside, new Vector3(0f, -0.05f, -1.5f), new Vector3(18f, 0.1f, 3f), Mats["Metal_Dark"]);
            Box("Building_Across_A", outside, new Vector3(-8f, 4f, -16f), new Vector3(10f, 8f, 6f),
                Mats["Building_Outside"]);
            Box("Building_Across_B", outside, new Vector3(5f, 5f, -17f), new Vector3(9f, 10f, 6f),
                Mats["Building_Outside"]);
            Box("Shop_Sign", outside, new Vector3(0f, 3.6f, -0.3f), new Vector3(4f, 0.8f, 0.2f), Mats["Counter_Red"]);
        }

        // --------------------------------------------------------------- shelves

        private static void BuildGroundFloorShelves(Transform parent, GameObject tall, GameObject low, GameObject mugs)
        {
            var root = Group("GroundFloor", parent);

            // Left wall: candles and decor (faces +X).
            var candles = Group("Dept_CandlesDecor", root);
            float[] wallZ = { 1.2f, 3.3f, 5.4f, 7.5f };
            foreach (float z in wallZ)
                PlaceShelf(tall, candles, "Shelf_Left", new Vector3(-HalfWidth, 0f, z), 90f, Candles, TallH);
            Sign(candles, Candles, new Vector3(-HalfWidth, 2.55f, 4.35f), 90f, 4f);

            // Left gondola next to the tree, also candles and decor.
            Gondola(low, candles, new Vector3(-4f, 0f, 3.1f), 90f, Candles);
            Gondola(low, candles, new Vector3(-4f, 0f, 5.2f), 90f, Candles);

            // Right wall: tableware (faces -X).
            var tableware = Group("Dept_Tableware", root);
            // The first one (closest to the entrance) is the mug shelf: 8 slots per board.
            for (int i = 0; i < wallZ.Length; i++)
                PlaceShelf(i == 0 ? mugs : tall, tableware, i == 0 ? "Shelf_Mugs" : "Shelf_Right",
                    new Vector3(HalfWidth, 0f, wallZ[i]), -90f, Tableware, TallH);
            Sign(tableware, Tableware, new Vector3(HalfWidth, 2.55f, 4.35f), -90f, 4f);
            Gondola(low, tableware, new Vector3(4f, 0f, 3.1f), 90f, Tableware);
            Gondola(low, tableware, new Vector3(4f, 0f, 5.2f), 90f, Tableware);

            // Back wall under the mezzanine: ornaments on the left, gifts in the middle (faces -Z).
            var ornaments = Group("Dept_Ornaments", root);
            foreach (float x in new[] { -5.95f, -3.85f, -1.75f })
                PlaceShelf(tall, ornaments, "Shelf_Back", new Vector3(x, 0f, Depth), 180f, Ornaments, TallH);
            Sign(ornaments, Ornaments, new Vector3(-3.85f, 2.45f, Depth), 180f, 3f);
            Gondola(low, ornaments, new Vector3(-4.9f, 0f, 11.6f), 0f, Ornaments);
            Gondola(low, ornaments, new Vector3(-2.85f, 0f, 11.6f), 0f, Ornaments);

            var gifts = Group("Dept_Gifts", root);
            foreach (float x in new[] { 0.35f, 2.45f, 4.55f })
                PlaceShelf(tall, gifts, "Shelf_Back", new Vector3(x, 0f, Depth), 180f, Gifts, TallH);
            Sign(gifts, Gifts, new Vector3(2.45f, 2.45f, Depth), 180f, 3f);
            Gondola(low, gifts, new Vector3(-0.8f, 0f, 11.6f), 0f, Gifts);
            Gondola(low, gifts, new Vector3(1.25f, 0f, 11.6f), 0f, Gifts);
        }

        private static void BuildMezzanineShelves(Transform parent, GameObject tall, GameObject low)
        {
            var root = Group("Mezzanine", parent);
            float y = MezzanineY;

            // Toys: left wall upstairs + the left part of the back wall.
            var toys = Group("Dept_Toys", root);
            foreach (float z in new[] { 10.6f, 12.65f })
                PlaceShelf(tall, toys, "Shelf_Left", new Vector3(-HalfWidth, y, z), 90f, Toys, TallH);
            foreach (float x in new[] { -5.45f, -3.35f })
                PlaceShelf(tall, toys, "Shelf_Back", new Vector3(x, y, Depth), 180f, Toys, TallH);
            Sign(toys, Toys, new Vector3(-4.4f, y + 2.45f, Depth), 180f, 3f);
            Gondola(low, toys, new Vector3(-3.6f, y, 11.8f), 0f, Toys);

            // Christmas textiles: middle of the back wall.
            var textiles = Group("Dept_Textiles", root);
            foreach (float x in new[] { -1.25f, 0.85f })
                PlaceShelf(tall, textiles, "Shelf_Back", new Vector3(x, y, Depth), 180f, Textiles, TallH);
            Sign(textiles, Textiles, new Vector3(-0.2f, y + 2.45f, Depth), 180f, 3f);
            Gondola(low, textiles, new Vector3(-1.55f, y, 11.8f), 0f, Textiles);

            // Garlands and lights: where the storeroom used to be planned.
            var lights = Group("Dept_GarlandsLights", root);
            PlaceShelf(tall, lights, "Shelf_Back", new Vector3(2.95f, y, Depth), 180f, Lights, TallH);
            Sign(lights, Lights, new Vector3(2.95f, y + 2.45f, Depth), 180f, 2f);
            Gondola(low, lights, new Vector3(0.5f, y, 11.8f), 0f, Lights);
        }

        /// <summary>Two low shelves back to back. yaw 0: faces ±Z, yaw 90: faces ±X.</summary>
        private static void Gondola(GameObject low, Transform parent, Vector3 center, float yaw, string dept)
        {
            PlaceShelf(low, parent, "Gondola_A", center, yaw, dept, LowH);
            PlaceShelf(low, parent, "Gondola_B", center, yaw + 180f, dept, LowH);
        }

        private static GameObject PlaceShelf(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw,
            string deptId, float shelfHeight)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = $"{name}_{parent.childCount:00}";
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            // Shelf origin is its back face. Nudge forward a little so back panels don't z-fight
            // with walls or with the other half of a gondola.
            go.transform.SetPositionAndRotation(pos + rot * Vector3.forward * 0.02f, rot);

            DepartmentDefinition dept = Depts[deptId];
            var sd = go.GetComponent<ShelfDepartment>();
            if (sd != null) SetRef(sd, "department", dept);

            // Colored stripe on the top front edge, so departments read at a glance.
            float depth = prefab.name.Contains("Low") ? LowD : TallD;
            Box("Dept_Stripe", go.transform, new Vector3(0f, shelfHeight - 0.03f, depth + 0.006f),
                new Vector3(2f, 0.05f, 0.01f), Mats["Dept_" + deptId], false);
            return go;
        }

        /// <summary>Colored department board on the wall above a group of shelves.</summary>
        private static void Sign(Transform parent, string deptId, Vector3 wallPoint, float yaw, float width)
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            var sign = new GameObject("Sign_" + deptId).transform;
            sign.SetParent(parent, false);
            sign.SetPositionAndRotation(wallPoint + rot * Vector3.forward * 0.04f, rot);

            Box("Board", sign, Vector3.zero, new Vector3(width, 0.34f, 0.04f), Mats["Dept_" + deptId], false);

            // The department name is shown in the HUD when the player looks at a shelf.
            // (A 3D text label can be added here later with TextMeshPro.)
        }

        // ----------------------------------------------------------------- decor

        private static void BuildTree(Transform parent)
        {
            var tree = Group("ChristmasTree_Main", parent);
            tree.position = TreePosition;
            Cylinder("Trunk", tree, new Vector3(0f, 0.3f, 0f), new Vector3(0.3f, 0.3f, 0.3f), Mats["Door"]);
            for (int i = 0; i < 5; i++)
            {
                float r = 2.8f - i * 0.5f;
                Cylinder($"Tier_{i}", tree, new Vector3(0f, 0.9f + i * 0.8f, 0f), new Vector3(r, 0.4f, r),
                    Mats["Tree_Green"]);
            }
            Box("Star", tree, new Vector3(0f, 4.8f, 0f), new Vector3(0.3f, 0.3f, 0.3f), Mats["Gift_Gold"], false);

            // One simple invisible blocker instead of the round tier colliders.
            var blocker = Box("Tree_Blocker", tree, new Vector3(0f, 2f, 0f), new Vector3(2.2f, 4f, 2.2f), null);
            Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());

            // A few decorative gifts under the tree (not pickable).
            Box("TreeGift_A", tree, new Vector3(1.1f, 0.15f, -0.9f), new Vector3(0.3f, 0.3f, 0.3f), Mats["Gift_Red"], false);
            Box("TreeGift_B", tree, new Vector3(-1.0f, 0.12f, -1.0f), new Vector3(0.4f, 0.24f, 0.3f), Mats["Gift_Gold"], false);
        }

        /// <summary>
        /// Adds grandma's letter table (and the game systems it needs: GameFlow, letter UI, HUD,
        /// progress) to the scene that is open now, 1.5 m in front of the Player.
        /// Nothing existing is changed or removed; Ctrl+Z undoes it.
        /// </summary>
        [MenuItem("Tidy Up/Intro/Add Letter Table To Open Scene", priority = 0)]
        public static void AddIntroToOpenScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Intro", "Stop Play mode first.", "OK");
                return;
            }
            if (Object.FindAnyObjectByType<LetterInteractable>() != null &&
                !EditorUtility.DisplayDialog("Intro", "This scene already has a letter. Add another one?", "Add", "Cancel"))
                return;

            EnsureFolder(MaterialsFolder);
            CreateMaterials(false); // loads existing materials, only creates missing ones

            // Game systems, only the ones that are missing.
            var flow = Object.FindAnyObjectByType<GameFlow>();
            var letterUI = Object.FindAnyObjectByType<LetterUI>();
            var progress = Object.FindAnyObjectByType<ShopProgress>();
            var hud = Object.FindAnyObjectByType<ShopHUD>();
            GameObject game = null;
            if (flow == null || letterUI == null || progress == null || hud == null)
            {
                game = new GameObject("--- Game ---");
                Undo.RegisterCreatedObjectUndo(game, "Add Letter Table");
                if (flow == null) flow = game.AddComponent<GameFlow>();
                if (progress == null) progress = game.AddComponent<ShopProgress>();
                if (letterUI == null) letterUI = game.AddComponent<LetterUI>();
                if (hud == null)
                {
                    hud = game.AddComponent<ShopHUD>();
                    SetRef(hud, "flow", flow);
                    SetRef(hud, "progress", progress);
                }
            }

            var player = Object.FindAnyObjectByType<FirstPersonController>();
            if (player != null)
            {
                SetRef(letterUI, "player", player);
                SetRef(letterUI, "input", player.GetComponent<PlayerInputReader>());
                Undo.RecordObject(player, "Add Letter Table");
                SetFloat(player, "startPitch", SpawnPitch); // look down at the table at start
            }

            var intro = new GameObject("--- Intro ---").transform;
            Undo.RegisterCreatedObjectUndo(intro.gameObject, "Add Letter Table");
            BuildIntroTable(intro, letterUI);
            Transform table = intro.Find("IntroTable");
            if (player != null && table != null)
            {
                Vector3 fwd = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
                if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
                Vector3 pos = player.transform.position + fwd * 1.5f;
                pos.y = player.transform.position.y - 0.05f; // player stands 5 cm above the floor
                table.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up));
            }

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(intro.gameObject.scene);
            Selection.activeTransform = table != null ? table : intro;
            EditorUtility.DisplayDialog("Intro",
                "Letter table added in front of the Player.\n\nMove it with the Move tool if you like, then save with Ctrl+S. " +
                "The letter text can be edited on GrandmaLetters > Letter Interactable. Ctrl+Z removes everything.", "OK");
        }

        private static void BuildIntroTable(Transform parent, LetterUI letterUI)
        {
            var table = Group("IntroTable", parent);
            table.position = IntroTablePosition;
            Material wood = Mats["Shelf_Wood"];
            const float top = 0.76f;
            Box("Table_Top", table, new Vector3(0f, top, 0f), new Vector3(1.0f, 0.05f, 0.6f), wood);
            foreach (var p in new[] { new Vector2(-0.45f, -0.25f), new Vector2(0.45f, -0.25f), new Vector2(-0.45f, 0.25f), new Vector2(0.45f, 0.25f) })
                Box("Table_Leg", table, new Vector3(p.x, top / 2, p.y), new Vector3(0.05f, top, 0.05f), wood, false);
            // Legs have no colliders; one box keeps the player from walking through the table.
            var blocker = Box("Table_Blocker", table, new Vector3(0f, top / 2, 0f), new Vector3(1.0f, top, 0.6f), null);
            Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());

            // The letters: one collider for the whole pile so it's easy to aim at.
            var letters = new GameObject("GrandmaLetters");
            letters.transform.SetParent(table, false);
            letters.transform.localPosition = new Vector3(0f, top + 0.025f, -0.05f);
            var col = letters.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.05f, 0f);
            col.size = new Vector3(0.5f, 0.12f, 0.4f);

            Material paper = Mats["Letter_Paper"];
            var renderers = new List<Renderer>
            {
                Envelope(letters.transform, "Envelope_0", new Vector3(-0.06f, 0.006f, 0.02f), -12f, paper),
                Envelope(letters.transform, "Envelope_1", new Vector3(0.07f, 0.018f, -0.03f), 9f, paper),
                Envelope(letters.transform, "Envelope_2", new Vector3(0.0f, 0.030f, 0.01f), -3f, paper),
            };
            Box("WaxSeal", letters.transform, new Vector3(0.0f, 0.04f, 0.01f), new Vector3(0.035f, 0.01f, 0.035f),
                Mats["Gift_Red"], false);

            var lightGo = new GameObject("Letters_Glow");
            lightGo.transform.SetParent(letters.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.5f);
            light.range = 1.8f;
            light.intensity = 1.2f;
            light.shadows = LightShadows.None;

            var glow = letters.AddComponent<GlowPulse>();
            SetObjectList(glow, "renderers", renderers.ConvertAll(r => (Object)r));
            SetRef(glow, "glowLight", light);

            var letter = letters.AddComponent<LetterInteractable>();
            SetRef(letter, "letterUI", letterUI);
            SetRef(letter, "highlight", glow);
        }

        private static Renderer Envelope(Transform parent, string name, Vector3 pos, float yaw, Material mat)
        {
            var go = Box(name, parent, pos, new Vector3(0.24f, 0.012f, 0.16f), mat, false);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.isStatic = false; // its emission is animated
            return go.GetComponent<Renderer>();
        }

        // ----------------------------------------------------------------- items

        private readonly struct Area
        {
            public readonly float X0, X1, Z0, Z1, Y;

            public Area(float x0, float x1, float z0, float z1, float y)
            {
                X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; Y = y;
            }
        }

        /// <summary>Free floor areas (no shelves, table or tree) where the mess is scattered.</summary>
        private static readonly Area[] MessAreas =
        {
            new Area(-6.2f, -4.9f, 1.0f, 8.0f, 0f),    // left aisle
            new Area(4.9f, 6.2f, 1.0f, 8.0f, 0f),      // right aisle
            new Area(-3.2f, -1.9f, 3.0f, 8.5f, 0f),    // left of the tree
            new Area(1.9f, 3.2f, 3.0f, 8.5f, 0f),      // right of the tree
            new Area(-3.0f, -1.0f, 0.8f, 2.6f, 0f),    // front left
            new Area(1.0f, 3.0f, 0.8f, 2.6f, 0f),      // front right
            new Area(-5.8f, 4.8f, 10.0f, 10.9f, 0f),   // under the mezzanine, front aisle
            new Area(-5.8f, 2.0f, 12.3f, 13.2f, 0f),   // under the mezzanine, back aisle
            new Area(-6.0f, 3.5f, 9.9f, 11.0f, MezzanineY),  // gallery aisle upstairs
            new Area(4.2f, 5.3f, 10.0f, 12.8f, MezzanineY),  // top of the stairs
        };

        private static void ScatterItems(Transform parent)
        {
            var rng = new System.Random(1225);
            var used = new List<Vector3>();
            int index = 0;

            for (int copy = 0; copy < CopiesPerItem; copy++)
            {
                foreach (ItemDefinition def in ItemDefs)
                {
                    Area area = MessAreas[(index * 7 + copy * 3) % MessAreas.Length];
                    Vector3 pos = FindFreeSpot(area, rng, used);
                    used.Add(pos);
                    float yaw = (float)rng.NextDouble() * 360f;
                    CreateItem(parent, def, $"Item_{def.Id}_{copy:00}", pos, Quaternion.Euler(0f, yaw, 0f));
                    index++;
                }
            }

            // Variants made from Daniel's models (e.g. the 8 reindeer mugs): one of each.
            if (!AssetDatabase.IsValidFolder(ModelVariantsTool.MugItemsFolder)) return;
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition", new[] { ModelVariantsTool.MugItemsFolder }))
            {
                var def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (def == null) continue;
                Area area = MessAreas[(index * 7) % MessAreas.Length];
                Vector3 pos = FindFreeSpot(area, rng, used);
                used.Add(pos);
                CreateItem(parent, def, $"Item_{def.Id}", pos, Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                index++;
            }
        }

        private static Vector3 FindFreeSpot(Area a, System.Random rng, List<Vector3> used)
        {
            Vector3 p = default;
            for (int attempt = 0; attempt < 30; attempt++)
            {
                p = new Vector3(Mathf.Lerp(a.X0, a.X1, (float)rng.NextDouble()), a.Y + 0.02f,
                    Mathf.Lerp(a.Z0, a.Z1, (float)rng.NextDouble()));
                bool ok = true;
                foreach (Vector3 u in used)
                    if ((u - p).sqrMagnitude < 0.5f * 0.5f) { ok = false; break; }
                if (ok) break;
            }
            return p;
        }

        private static void CreateItem(Transform parent, ItemDefinition def, string name, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);

            var rb = go.AddComponent<Rigidbody>();
            rb.mass = def.Mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            go.AddComponent<BoxCollider>();

            var item = go.AddComponent<PickupItem>();
            SetRef(item, "definition", def);
            item.RefreshVisual();
        }

        // ---------------------------------------------------------------- lights

        private static void SetupLighting()
        {
            RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.65f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.40f, 0.36f);
            RenderSettings.ambientGroundColor = new Color(0.25f, 0.20f, 0.17f);
        }

        private static void BuildLights(Transform parent)
        {
            var sunGo = new GameObject("Sun (winter)");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(35f, 20f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.80f, 0.86f, 1f);
            sun.intensity = 0.8f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            Color warm = new Color(1f, 0.78f, 0.52f);
            int n = 0;
            foreach (float x in new[] { -4.5f, 0f, 4.5f })
            foreach (float z in new[] { 2.5f, 7f })
                PointLight($"Ceiling_Lamp_{n++}", parent, new Vector3(x, 5.4f, z), warm, 2.5f, 8f);

            n = 0;
            foreach (float x in new[] { -4.5f, -1.5f, 1.5f })
                PointLight($"Under_Mezz_Lamp_{n++}", parent, new Vector3(x, 2.5f, 11.8f), warm, 1.5f, 5f);

            n = 0;
            foreach (float x in new[] { -4.5f, -1f, 3f })
                PointLight($"Mezz_Lamp_{n++}", parent, new Vector3(x, 5.4f, 11.8f), warm, 2f, 7f);

            PointLight("Tree_Glow", parent, TreePosition + new Vector3(0f, 2f, 0f), new Color(1f, 0.6f, 0.3f), 1.5f, 4f);
        }

        private static void PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        // --------------------------------------------------------------- helpers

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Box(string name, Transform parent, Vector3 position, Vector3 size, Material mat,
            bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = parent != null;
            return go;
        }

        private static void Cylinder(string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static SerializedProperty FindOrWarn(SerializedObject so, string field)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null) Debug.LogError($"[Greybox] Field '{field}' not found on {so.targetObject.GetType().Name}");
            return p;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = FindOrWarn(so, field);
            if (p == null) return;
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = FindOrWarn(so, field);
            if (p == null) return;
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectList(Object target, string field, List<Object> values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = FindOrWarn(so, field);
            if (p == null) return;
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
