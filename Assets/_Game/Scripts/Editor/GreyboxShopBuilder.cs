using System.Collections.Generic;
using System.IO;
using TidyUp.Interaction;
using TidyUp.Player;
using TidyUp.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// Generates the greybox test shop scene, its materials and the basic prefabs
    /// (Player, ShelfUnit, StorageBox) from Unity primitives, so no extra packages are needed.
    /// Menu: Tidy Up > Greybox > ...
    ///
    /// Layout (meters, Y up, +Z goes from the entrance to the back wall):
    ///   interior X [-6, 6], Z [0, 10], ceiling 6 m.
    ///   Front wall (Z = 0): entrance door + two shop windows.
    ///   Mezzanine along the back wall: Z [6.5, 10] at 3 m, stairs on the right side.
    /// </summary>
    public static class GreyboxShopBuilder
    {
        private const string Root = "Assets/_Game";
        private const string ScenePath = Root + "/Scenes/Greybox_Shop.unity";
        private const string MaterialsFolder = Root + "/Art/Materials/Greybox";
        private const string PrefabsFolder = Root + "/Prefabs/Greybox";
        private const string PlayerPrefabPath = Root + "/Prefabs/Player/Player.prefab";
        private const string ShelfPrefabPath = PrefabsFolder + "/ShelfUnit.prefab";
        private const string BoxPrefabPath = PrefabsFolder + "/StorageBox.prefab";

        // Room dimensions.
        private const float HalfWidth = 6f;     // X from -6 to 6
        private const float Depth = 10f;        // Z from 0 to 10
        private const float Height = 6f;
        private const float WallThickness = 0.2f;
        private const float MezzanineY = 3f;
        private const float MezzanineFrontZ = 6.5f;
        private const float StairsXMin = 4.6f;
        private const float StairsXMax = 5.8f;
        private const int StairSteps = 15;      // 15 * 0.2 m = 3 m
        private const float StairRun = 0.3f;

        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();

        // ------------------------------------------------------------------ menu

        [MenuItem("Tidy Up/Greybox/Build Test Shop Scene", priority = 0)]
        public static void BuildScene() => Build(false);

        [MenuItem("Tidy Up/Greybox/Rebuild Prefabs and Materials + Scene", priority = 1)]
        public static void RebuildEverything()
        {
            if (!EditorUtility.DisplayDialog("Rebuild greybox prefabs",
                    "Player, ShelfUnit and StorageBox prefabs and greybox materials will be overwritten. " +
                    "Any manual changes to them will be lost. Continue?", "Rebuild", "Cancel"))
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

            CreateMaterials(rebuildAssets);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject playerPrefab = GetOrCreatePrefab(PlayerPrefabPath, rebuildAssets, CreatePlayer);
            GameObject shelfPrefab = GetOrCreatePrefab(ShelfPrefabPath, rebuildAssets, CreateShelfUnit);
            GameObject boxPrefab = GetOrCreatePrefab(BoxPrefabPath, rebuildAssets, CreateStorageBox);

            SetupLighting();

            var env = new GameObject("--- Environment ---").transform;
            BuildShell(env);
            BuildMezzanine(env);
            BuildStairs(env);
            BuildEntranceDoor(env);
            BuildOutside(env);

            var furniture = new GameObject("--- Furniture ---").transform;
            BuildFurniture(furniture, shelfPrefab);

            var props = new GameObject("--- Props ---").transform;
            BuildProps(props, boxPrefab);

            var lights = new GameObject("--- Lights ---").transform;
            BuildLights(lights);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 1.6f), Quaternion.identity);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Greybox] Test shop scene built: {ScenePath}. Press Play to walk around.");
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
            MakeMat("Cardboard", new Color(0.70f, 0.54f, 0.35f), overwrite);
            MakeMat("Door", new Color(0.36f, 0.22f, 0.14f), overwrite);
            MakeMat("Snow", new Color(0.93f, 0.95f, 1.00f), overwrite);
            MakeMat("Tree_Green", new Color(0.15f, 0.38f, 0.22f), overwrite);
            MakeMat("Building_Outside", new Color(0.42f, 0.40f, 0.45f), overwrite);
            MakeMat("Gift_Red", new Color(0.75f, 0.12f, 0.12f), overwrite);
            MakeMat("Gift_Gold", new Color(0.86f, 0.68f, 0.25f), overwrite);
        }

        private static void MakeMat(string name, Color color, bool overwrite)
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
            EditorUtility.SetDirty(mat);
            Mats[name] = mat;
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

            var input = player.AddComponent<PlayerInputReader>();

            var cameraRoot = new GameObject("PlayerCamera");
            cameraRoot.tag = "MainCamera";
            cameraRoot.transform.SetParent(player.transform, false);
            cameraRoot.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            var cam = cameraRoot.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 200f;
            cam.fieldOfView = 70f;
            cameraRoot.AddComponent<AudioListener>();

            var controller = player.AddComponent<FirstPersonController>();
            SetRef(controller, "cameraRoot", cameraRoot.transform);

            var raycaster = player.AddComponent<InteractionRaycaster>();
            SetRef(raycaster, "rayOrigin", cameraRoot.transform);
            SetRef(raycaster, "input", input);

            var hud = player.AddComponent<CrosshairHUD>();
            SetRef(hud, "raycaster", raycaster);

            return player;
        }

        /// <summary>2 m wide, 0.5 m deep, 2.2 m tall wall shelf with 4 boards. Origin at bottom-center-back.</summary>
        private static GameObject CreateShelfUnit()
        {
            var root = new GameObject("ShelfUnit");
            const float w = 2f, d = 0.5f, h = 2.2f, t = 0.04f;
            Material wood = Mats["Shelf_Wood"];

            Box("Side_L", root.transform, new Vector3(-w / 2 + t / 2, h / 2, d / 2), new Vector3(t, h, d), wood);
            Box("Side_R", root.transform, new Vector3(w / 2 - t / 2, h / 2, d / 2), new Vector3(t, h, d), wood);
            Box("Back", root.transform, new Vector3(0f, h / 2, t / 2), new Vector3(w, h, t), wood);
            Box("Top", root.transform, new Vector3(0f, h - t / 2, d / 2), new Vector3(w, t, d), wood);

            float[] boardHeights = { 0.12f, 0.65f, 1.15f, 1.65f };
            for (int i = 0; i < boardHeights.Length; i++)
            {
                // Named boards: future placement slots will be attached to these.
                Box($"Board_{i}", root.transform, new Vector3(0f, boardHeights[i], d / 2),
                    new Vector3(w - 2 * t, t, d - t), wood);
            }
            return root;
        }

        private static GameObject CreateStorageBox()
        {
            var root = Box("StorageBox", null, Vector3.zero, new Vector3(0.45f, 0.35f, 0.35f), Mats["Cardboard"]);
            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var interactable = root.AddComponent<DebugInteractable>();
            SetString(interactable, "prompt", "Inspect box");
            return root;
        }

        // ------------------------------------------------------------------ room

        private static void BuildShell(Transform parent)
        {
            var shell = Group("Shell", parent);
            float t = WallThickness;

            // Floor and ceiling (slightly larger than the interior so walls sit on them).
            Box("Floor", shell, new Vector3(0f, -0.1f, Depth / 2), new Vector3(HalfWidth * 2 + 2 * t, 0.2f, Depth + 2 * t),
                Mats["Floor_Wood"]);
            Box("Ceiling", shell, new Vector3(0f, Height + 0.1f, Depth / 2),
                new Vector3(HalfWidth * 2 + 2 * t, 0.2f, Depth + 2 * t), Mats["Ceiling"]);

            // Front wall with the entrance and two shop windows.
            var front = new List<Opening>
            {
                new Opening(-0.6f, 0.6f, 0f, 2.3f, "Door"),
                new Opening(-4.8f, -1.6f, 0.8f, 2.8f, "Window_L"),
                new Opening(1.6f, 4.8f, 0.8f, 2.8f, "Window_R"),
            };
            WallWithOpenings("Wall_Front", shell, true, -t / 2, -HalfWidth - t, HalfWidth + t, front);

            // Back wall (solid), left wall with one side window, right wall solid.
            WallWithOpenings("Wall_Back", shell, true, Depth + t / 2, -HalfWidth - t, HalfWidth + t,
                new List<Opening>());
            WallWithOpenings("Wall_Left", shell, false, -HalfWidth - t / 2, 0f, Depth,
                new List<Opening> { new Opening(1.5f, 3.5f, 1.0f, 2.6f, "Window_Side") });
            WallWithOpenings("Wall_Right", shell, false, HalfWidth + t / 2, 0f, Depth, new List<Opening>());

            // Green baseboard trim for a bit of readability.
            Box("Trim_Back", shell, new Vector3(0f, 0.08f, Depth - 0.01f), new Vector3(HalfWidth * 2, 0.16f, 0.02f),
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
                    // Window: sill trim + invisible blocker (no glass yet).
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
            Box("Mezzanine_Floor", mez, new Vector3(0f, MezzanineY - 0.1f, MezzanineFrontZ + depth / 2),
                new Vector3(HalfWidth * 2, 0.2f, depth), Mats["Floor_Wood"]);
            Box("Mezzanine_Beam", mez, new Vector3(0f, MezzanineY - 0.3f, MezzanineFrontZ + 0.1f),
                new Vector3(HalfWidth * 2, 0.2f, 0.2f), Mats["Shelf_Wood"]);

            // Support posts.
            foreach (float x in new[] { -4f, 0f, 3.8f })
                Box($"Post_{x:0}", mez, new Vector3(x, (MezzanineY - 0.4f) / 2, MezzanineFrontZ + 0.1f),
                    new Vector3(0.18f, MezzanineY - 0.4f, 0.18f), Mats["Shelf_Wood"]);

            // Railing along the front edge, with a gap where the stairs arrive.
            float railLen = StairsXMin - (-HalfWidth);
            Box("Railing_Top", mez, new Vector3(-HalfWidth + railLen / 2, MezzanineY + 1.0f, MezzanineFrontZ + 0.05f),
                new Vector3(railLen, 0.06f, 0.06f), Mats["Wall_Trim_Green"]);
            Box("Railing_Mid", mez, new Vector3(-HalfWidth + railLen / 2, MezzanineY + 0.5f, MezzanineFrontZ + 0.05f),
                new Vector3(railLen, 0.04f, 0.04f), Mats["Wall_Trim_Green"]);
            // Invisible full-height blocker so the player can't fall/jump over the railing.
            var blocker = Box("Railing_Blocker", mez,
                new Vector3(-HalfWidth + railLen / 2, MezzanineY + 0.75f, MezzanineFrontZ + 0.05f),
                new Vector3(railLen, 1.5f, 0.06f), null);
            Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());
            for (float x = -HalfWidth + 0.5f; x < StairsXMin; x += 1f)
                Box("Baluster", mez, new Vector3(x, MezzanineY + 0.5f, MezzanineFrontZ + 0.05f),
                    new Vector3(0.05f, 1f, 0.05f), Mats["Wall_Trim_Green"], false);
        }

        private static void BuildStairs(Transform parent)
        {
            var stairs = Group("Stairs", parent);
            float rise = MezzanineY / StairSteps;
            float startZ = MezzanineFrontZ - StairSteps * StairRun;
            float width = StairsXMax - StairsXMin;
            float cx = (StairsXMin + StairsXMax) / 2;

            for (int i = 0; i < StairSteps; i++)
            {
                float top = (i + 1) * rise;
                float z = startZ + (i + 0.5f) * StairRun;
                Box($"Step_{i:00}", stairs, new Vector3(cx, top / 2, z), new Vector3(width, top, StairRun),
                    Mats["Shelf_Wood"]);
            }

            // Fill the gap between the stairs and the right wall.
            Box("Stairs_WallFill", stairs, new Vector3((StairsXMax + HalfWidth) / 2, MezzanineY / 2, MezzanineFrontZ - StairSteps * StairRun / 2),
                new Vector3(HalfWidth - StairsXMax, MezzanineY, StairSteps * StairRun), Mats["Shelf_Wood"]);

            // Handrail on the open (left) side, following the slope.
            float length = Mathf.Sqrt(Mathf.Pow(StairSteps * StairRun, 2) + Mathf.Pow(MezzanineY, 2));
            float angle = Mathf.Atan2(MezzanineY, StairSteps * StairRun) * Mathf.Rad2Deg;
            var rail = Box("Handrail", stairs,
                new Vector3(StairsXMin + 0.03f, MezzanineY / 2 + 0.9f, startZ + StairSteps * StairRun / 2),
                new Vector3(0.06f, 0.06f, length), Mats["Wall_Trim_Green"], false);
            rail.transform.rotation = Quaternion.Euler(-angle, 0f, 0f);
        }

        private static void BuildEntranceDoor(Transform parent)
        {
            // Hinge at the left edge of the door opening; panel is a child so it rotates around the hinge.
            var hinge = new GameObject("EntranceDoor_Hinge");
            hinge.transform.SetParent(parent, false);
            hinge.transform.position = new Vector3(-0.6f, 0f, -WallThickness / 2);
            Box("Door_Panel", hinge.transform, new Vector3(0.6f, 1.15f, 0f), new Vector3(1.18f, 2.28f, 0.06f),
                Mats["Door"]);
            Box("Door_Handle", hinge.transform, new Vector3(1.05f, 1.0f, 0.06f), new Vector3(0.04f, 0.04f, 0.1f),
                Mats["Gift_Gold"], false);
            // The door moves at runtime, so it must not be static (static batching would freeze it).
            foreach (Transform child in hinge.transform) child.gameObject.isStatic = false;
            var door = hinge.AddComponent<SimpleDoor>();
            SetFloat(door, "openAngle", -100f); // opens inward (towards +Z)
        }

        private static void BuildOutside(Transform parent)
        {
            var outside = Group("Outside", parent);
            Box("Street_Snow", outside, new Vector3(0f, -0.15f, -10f), new Vector3(60f, 0.1f, 20f), Mats["Snow"]);
            Box("Sidewalk", outside, new Vector3(0f, -0.05f, -1.5f), new Vector3(16f, 0.1f, 3f), Mats["Metal_Dark"]);
            Box("Building_Across_A", outside, new Vector3(-8f, 4f, -16f), new Vector3(10f, 8f, 6f),
                Mats["Building_Outside"], true);
            Box("Building_Across_B", outside, new Vector3(5f, 5f, -17f), new Vector3(9f, 10f, 6f),
                Mats["Building_Outside"], true);
            // Shop facade sign.
            Box("Shop_Sign", outside, new Vector3(0f, 3.6f, -0.3f), new Vector3(4f, 0.8f, 0.2f), Mats["Counter_Red"]);
        }

        // ------------------------------------------------------------- furniture

        private static void BuildFurniture(Transform parent, GameObject shelfPrefab)
        {
            // Left wall shelves, facing +X (into the room).
            for (int i = 0; i < 2; i++)
                PlaceShelf(shelfPrefab, parent, $"Shelf_LeftWall_{i}", new Vector3(-HalfWidth, 0f, 4.6f + i * 2f), 90f);

            // Back wall under the mezzanine, facing -Z.
            for (int i = 0; i < 4; i++)
                PlaceShelf(shelfPrefab, parent, $"Shelf_BackWall_{i}", new Vector3(-4.5f + i * 2.1f, 0f, Depth), 180f);

            // Mezzanine shelves on the back wall upstairs.
            for (int i = 0; i < 3; i++)
                PlaceShelf(shelfPrefab, parent, $"Shelf_Mezzanine_{i}",
                    new Vector3(-4.5f + i * 2.1f, MezzanineY, Depth), 180f);

            // Central double-sided gondola (two units back to back).
            PlaceShelf(shelfPrefab, parent, "Gondola_A", new Vector3(-1.5f, 0f, 4.2f), 0f, 0.7f);
            PlaceShelf(shelfPrefab, parent, "Gondola_B", new Vector3(-1.5f, 0f, 4.2f), 180f, 0.7f);

            // Counter near the entrance, on the right.
            var counter = Group("Counter", parent);
            Box("Counter_Front", counter, new Vector3(2.6f, 0.5f, 2.6f), new Vector3(2.2f, 1f, 0.6f), Mats["Counter_Red"]);
            Box("Counter_Side", counter, new Vector3(3.4f, 0.5f, 3.5f), new Vector3(0.6f, 1f, 1.2f), Mats["Counter_Red"]);
            Box("Counter_Top", counter, new Vector3(2.6f, 1.02f, 2.6f), new Vector3(2.3f, 0.04f, 0.7f), Mats["Shelf_Wood"]);
            Box("CashRegister", counter, new Vector3(2.9f, 1.17f, 2.65f), new Vector3(0.4f, 0.26f, 0.35f), Mats["Metal_Dark"]);

            // Display table by the right window.
            var table = Group("DisplayTable", parent);
            Box("Table_Top", table, new Vector3(3.2f, 0.75f, 1.0f), new Vector3(1.6f, 0.06f, 0.8f), Mats["Shelf_Wood"]);
            foreach (var p in new[] { new Vector2(2.5f, 0.7f), new Vector2(3.9f, 0.7f), new Vector2(2.5f, 1.3f), new Vector2(3.9f, 1.3f) })
                Box("Table_Leg", table, new Vector3(p.x, 0.36f, p.y), new Vector3(0.06f, 0.72f, 0.06f), Mats["Shelf_Wood"]);

            // Placeholder Christmas tree in the front-left corner (stacked cylinders).
            var tree = Group("ChristmasTree_Placeholder", parent);
            tree.position = new Vector3(-4.5f, 0f, 1.2f);
            Cylinder("Trunk", tree, new Vector3(0f, 0.25f, 0f), new Vector3(0.2f, 0.25f, 0.2f), Mats["Door"]);
            for (int i = 0; i < 4; i++)
            {
                float r = 1.5f - i * 0.33f;
                Cylinder($"Tier_{i}", tree, new Vector3(0f, 0.7f + i * 0.55f, 0f), new Vector3(r, 0.3f, r),
                    Mats["Tree_Green"]);
            }
            Box("Star", tree, new Vector3(0f, 2.75f, 0f), new Vector3(0.2f, 0.2f, 0.2f), Mats["Gift_Gold"], false);
        }

        /// <param name="heightScale">Shorter units for the central gondola so the room stays readable.</param>
        private static void PlaceShelf(GameObject prefab, Transform parent, string name, Vector3 pos, float yaw,
            float heightScale = 1f)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            // Shelf origin is its back face. Nudge forward a little so back panels don't z-fight
            // with walls or with the other half of a gondola.
            go.transform.SetPositionAndRotation(pos + rot * Vector3.forward * 0.02f, rot);
            if (!Mathf.Approximately(heightScale, 1f)) go.transform.localScale = new Vector3(1f, heightScale, 1f);
        }

        private static void BuildProps(Transform parent, GameObject boxPrefab)
        {
            // A few messy boxes on the floor to test the interaction raycast and physics.
            var spots = new[]
            {
                new Vector3(-0.8f, 0.2f, 2.8f), new Vector3(-0.3f, 0.2f, 3.1f), new Vector3(-0.55f, 0.55f, 2.95f),
                new Vector3(1.2f, 0.2f, 5.5f), new Vector3(-3.6f, 0.2f, 6.2f), new Vector3(-2.0f, 3.2f, 8.0f),
                new Vector3(0.5f, 3.2f, 7.5f),
            };
            for (int i = 0; i < spots.Length; i++)
            {
                var box = (GameObject)PrefabUtility.InstantiatePrefab(boxPrefab, parent);
                box.name = $"StorageBox_{i:00}";
                box.transform.SetPositionAndRotation(spots[i], Quaternion.Euler(0f, i * 23f, 0f));
            }

            // Gift placeholders on the display table.
            Box("Gift_A", parent, new Vector3(2.9f, 0.9f, 1.0f), new Vector3(0.25f, 0.25f, 0.25f), Mats["Gift_Red"]);
            Box("Gift_B", parent, new Vector3(3.4f, 0.86f, 1.1f), new Vector3(0.3f, 0.16f, 0.2f), Mats["Gift_Gold"]);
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
            Vector3[] main = { new Vector3(-3f, 5.4f, 3f), new Vector3(2f, 5.4f, 3f), new Vector3(0f, 5.4f, 8.2f) };
            for (int i = 0; i < main.Length; i++) PointLight($"Ceiling_Lamp_{i}", parent, main[i], warm, 2.5f, 9f);

            Vector3[] under = { new Vector3(-3f, 2.5f, 8.2f), new Vector3(2f, 2.5f, 8.2f) };
            for (int i = 0; i < under.Length; i++) PointLight($"Under_Mezz_Lamp_{i}", parent, under[i], warm, 1.5f, 5f);

            PointLight("Tree_Glow", parent, new Vector3(-4.5f, 1.5f, 1.2f), new Color(1f, 0.6f, 0.3f), 1.2f, 3f);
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
            go.isStatic = parent != null && go.GetComponent<Rigidbody>() == null;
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
            go.isStatic = true;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
