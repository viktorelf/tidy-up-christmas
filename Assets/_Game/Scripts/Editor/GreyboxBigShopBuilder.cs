using System.Collections.Generic;
using System.IO;
using TidyUp.Game;
using TidyUp.Player;
using TidyUp.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TidyUp.EditorTools
{
    /// <summary>
    /// The bigger two-floor shop, in a scene of its own (the old Greybox_Shop.unity is never touched).
    /// Menu: Tidy Up > Greybox > Build Big Shop (2 floors).
    ///
    /// Layout (meters, Y up, +Z goes from the entrance to the back wall):
    ///   interior X [-12, 12], Z [0, 24]. Second floor at 3.6 m, ceiling at 7 m.
    ///   In the middle there is an open atrium X [-6, 6], Z [6, 18], with no floor upstairs.
    ///   The big Christmas tree stands on the ground floor in the center of the atrium (0, 12)
    ///   and is about 7 m tall, so it is seen from both floors. Above the atrium the roof is raised
    ///   (a "lantern" with clerestory windows), so the tree has room.
    ///   Four staircases run along the four edges of the atrium, like a pinwheel around the tree.
    ///   Each one starts near the middle of an edge and climbs to the next corner, where it lands
    ///   on the gallery. The upstairs is a ring-shaped gallery with a railing around the atrium.
    ///
    ///   Ground floor: candles/decor (left wall, front), ornaments (left wall, back + back wall left),
    ///   gifts (back wall right + right wall back), tableware (right wall, front; the first shelf is
    ///   the 8-slot mug shelf). Gondolas fill the space under the gallery.
    ///   Second floor: toys (left wing), textiles (back wing), garlands and lights (right wing),
    ///   the front wing is shared by toys and garlands. The entrance and grandma's letters stay
    ///   at the front center.
    /// </summary>
    public static partial class GreyboxShopBuilder
    {
        private const string BigScenePath = Root + "/Scenes/Greybox_Shop_Big.unity";

        // Building.
        private const float BigHalfW = 12f;        // X from -12 to 12
        private const float BigDepth = 24f;        // Z from 0 to 24
        private const float FloorY = 3.6f;         // second floor level (18 steps of 0.2 m)
        private const float SlabT = 0.2f;          // floor slab thickness (top of the slab = FloorY)
        private const float BigCeilingY = 7.0f;    // ceiling over the gallery
        private const float LanternTopY = 8.8f;    // raised roof over the atrium

        // Atrium (open in the middle, no second floor there).
        private const float AtriumHalf = 6f;       // X [-6, 6]
        private const float AtriumZ0 = 6f, AtriumZ1 = 18f;
        private static readonly Vector3 AtriumCenter = new Vector3(0f, 0f, 12f);

        // Stairs.
        private const int BigStairSteps = 18;      // 18 * 0.2 m = 3.6 m
        private const float BigStairRun = 0.3f;    // 18 * 0.3 m = 5.4 m
        private const float BigStairWidth = 1.4f;

        private const int BigCopiesPerItem = 3;    // a bigger shop gets a bigger mess

        // ----------------------------------------------------------------- menu

        [MenuItem("Tidy Up/Greybox/Build Big Shop (2 floors)", priority = 3)]
        public static void BuildBigShop()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Greybox", "Stop Play mode first.", "OK");
                return;
            }

            if (File.Exists(BigScenePath) && !EditorUtility.DisplayDialog("Greybox",
                    $"{BigScenePath} already exists and will be overwritten. Continue?", "Overwrite", "Cancel"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(Root + "/Scenes");
            EnsureFolder(MaterialsFolder);
            EnsureFolder(PrefabsFolder);
            EnsureFolder(Root + "/Prefabs/Player");
            EnsureFolder(DepartmentsFolder);
            EnsureFolder(ItemsFolder);

            // Existing materials, prefabs and data are reused as they are (nothing is overwritten).
            CreateMaterials(false);
            CreateData(false);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject playerPrefab = GetOrCreatePrefab(PlayerPrefabPath, false, CreatePlayer);
            playerPrefab = UpgradePlayerPrefab(PlayerPrefabPath);
            GameObject tallShelf = GetOrCreatePrefab(TallShelfPrefabPath, false, CreateTallShelf);
            GameObject lowShelf = GetOrCreatePrefab(LowShelfPrefabPath, false, CreateLowShelf);
            GameObject mugShelf = GetOrCreatePrefab(MugShelfPrefabPath, false, CreateMugShelf);

            SetupLighting();

            var env = new GameObject("--- Environment ---").transform;
            BuildBigShell(env);
            BuildGallery(env);
            for (int k = 0; k < 4; k++) BuildAtriumStair(env, k);
            BuildEntrance(env);
            BuildBigOutside(env);

            var furniture = new GameObject("--- Shelves ---").transform;
            BuildBigGroundShelves(furniture, tallShelf, lowShelf, mugShelf);
            BuildBigUpstairsShelves(furniture, tallShelf, lowShelf);

            var decor = new GameObject("--- Decor ---").transform;
            BuildBigTree(decor);

            var lights = new GameObject("--- Lights ---").transform;
            BuildBigLights(lights);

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
            ScatterItems(items, BigMessAreas, BigCopiesPerItem);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.SetPositionAndRotation(SpawnPosition, Quaternion.identity);
            SetFloat(player.GetComponent<FirstPersonController>(), "startPitch", 8f); // look up at the tree a bit
            SetRef(letterUI, "player", player.GetComponent<FirstPersonController>());
            SetRef(letterUI, "input", player.GetComponent<PlayerInputReader>());

            EditorSceneManager.SaveScene(scene, BigScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Greybox] Big shop built: {BigScenePath}.");
            EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<SceneAsset>(BigScenePath));
        }

        [MenuItem("Tidy Up/Greybox/Open Big Shop Scene", priority = 21)]
        public static void OpenBigShop()
        {
            if (!File.Exists(BigScenePath))
            {
                EditorUtility.DisplayDialog("Greybox", "Scene not found. Use 'Build Big Shop (2 floors)' first.", "OK");
                return;
            }
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(BigScenePath);
        }

        // ----------------------------------------------------------------- shell

        private static void BuildBigShell(Transform parent)
        {
            var shell = Group("Shell", parent);
            float t = WallThickness;
            float outerW = BigHalfW * 2 + 2 * t;

            Box("Floor", shell, new Vector3(0f, -0.1f, BigDepth / 2), new Vector3(outerW, 0.2f, BigDepth + 2 * t),
                Mats["Floor_Wood"]);

            // Ceiling over the gallery: a ring of four slabs around the atrium.
            float cy = BigCeilingY + 0.1f;
            RingSlabs(shell, "Ceiling", cy, 0.2f, Mats["Ceiling"], extra: t);

            // Raised roof over the atrium: low walls with a band of windows, then a flat top.
            var lantern = Group("Atrium_Lantern", shell);
            float a = AtriumHalf, z0 = AtriumZ0, z1 = AtriumZ1, zc = (z0 + z1) / 2, len = AtriumZ1 - AtriumZ0;
            float wallTop = BigCeilingY + 0.2f;
            const float winBottom = 7.5f, winTop = 8.4f;
            Material cream = Mats["Wall_Cream"];
            foreach (var (name, pos, size) in new[]
            {
                ("Front", new Vector3(0f, 0f, z0), new Vector3(2 * a + 0.2f, 0f, 0.2f)),
                ("Back", new Vector3(0f, 0f, z1), new Vector3(2 * a + 0.2f, 0f, 0.2f)),
                ("Left", new Vector3(-a, 0f, zc), new Vector3(0.2f, 0f, len)),
                ("Right", new Vector3(a, 0f, zc), new Vector3(0.2f, 0f, len)),
            })
            {
                // Below the windows, above the windows. The window band itself is open (just sky).
                Box($"{name}_Low", lantern, new Vector3(pos.x, (wallTop + winBottom) / 2, pos.z),
                    new Vector3(size.x, winBottom - wallTop, size.z), cream, false);
                Box($"{name}_High", lantern, new Vector3(pos.x, (winTop + LanternTopY) / 2, pos.z),
                    new Vector3(size.x, LanternTopY - winTop, size.z), cream, false);
            }
            Box("Lantern_Roof", lantern, new Vector3(0f, LanternTopY + 0.1f, zc),
                new Vector3(2 * a + 0.2f, 0.2f, len + 0.2f), Mats["Ceiling"], false);

            // Outer walls in two bands (ground floor, second floor), each with its own openings.
            var groundFront = new List<Opening>
            {
                new Opening(-0.7f, 0.7f, 0f, 2.3f, "Door"),
                new Opening(-10f, -2f, 0.8f, 2.8f, "Window_L"),
                new Opening(2f, 10f, 0.8f, 2.8f, "Window_R"),
            };
            var upperFront = new List<Opening>
            {
                new Opening(-10f, -7f, 4.4f, 6.2f, "Window_U1"),
                new Opening(-5f, -2f, 4.4f, 6.2f, "Window_U2"),
                new Opening(2f, 5f, 4.4f, 6.2f, "Window_U3"),
                new Opening(7f, 10f, 4.4f, 6.2f, "Window_U4"),
            };
            float x0 = -BigHalfW - t, x1 = BigHalfW + t;
            WallBand("Wall_Front_Ground", shell, true, -t / 2, x0, x1, 0f, FloorY, groundFront);
            WallBand("Wall_Front_Upper", shell, true, -t / 2, x0, x1, FloorY, BigCeilingY + 0.2f, upperFront);
            foreach (var (name, alongX, fixedCoord, from, to) in new[]
            {
                ("Wall_Back", true, BigDepth + t / 2, x0, x1),
                ("Wall_Left", false, -BigHalfW - t / 2, 0f, BigDepth),
                ("Wall_Right", false, BigHalfW + t / 2, 0f, BigDepth),
            })
            {
                WallBand(name + "_Ground", shell, alongX, fixedCoord, from, to, 0f, FloorY, new List<Opening>());
                WallBand(name + "_Upper", shell, alongX, fixedCoord, from, to, FloorY, BigCeilingY + 0.2f,
                    new List<Opening>());
            }

            // Green skirting along the walls, on both floors.
            Material trim = Mats["Wall_Trim_Green"];
            foreach (float y in new[] { 0f, FloorY })
            {
                Box("Trim_Left", shell, new Vector3(-BigHalfW + 0.01f, y + 0.08f, BigDepth / 2),
                    new Vector3(0.02f, 0.16f, BigDepth), trim, false);
                Box("Trim_Right", shell, new Vector3(BigHalfW - 0.01f, y + 0.08f, BigDepth / 2),
                    new Vector3(0.02f, 0.16f, BigDepth), trim, false);
                Box("Trim_Back", shell, new Vector3(0f, y + 0.08f, BigDepth - 0.01f),
                    new Vector3(BigHalfW * 2, 0.16f, 0.02f), trim, false);
            }
        }

        /// <summary>
        /// Four slabs that cover the building except the atrium. y is the slab center.
        /// extra: how far the outer slabs reach into the walls.
        /// </summary>
        private static void RingSlabs(Transform parent, string name, float y, float thickness, Material mat, float extra = 0f)
        {
            float w = BigHalfW + extra;
            float frontD = AtriumZ0 + extra, backD = BigDepth - AtriumZ1 + extra;
            float sideW = BigHalfW - AtriumHalf + extra, sideD = AtriumZ1 - AtriumZ0;
            Box($"{name}_Front", parent, new Vector3(0f, y, (AtriumZ0 - extra) / 2), new Vector3(2 * w, thickness, frontD), mat);
            Box($"{name}_Back", parent, new Vector3(0f, y, (AtriumZ1 + BigDepth + extra) / 2), new Vector3(2 * w, thickness, backD), mat);
            Box($"{name}_Left", parent, new Vector3(-(AtriumHalf + BigHalfW + extra) / 2, y, (AtriumZ0 + AtriumZ1) / 2),
                new Vector3(sideW, thickness, sideD), mat);
            Box($"{name}_Right", parent, new Vector3((AtriumHalf + BigHalfW + extra) / 2, y, (AtriumZ0 + AtriumZ1) / 2),
                new Vector3(sideW, thickness, sideD), mat);
        }

        /// <summary>Like WallWithOpenings, but only for the height band [y0, y1].</summary>
        private static void WallBand(string name, Transform parent, bool alongX, float fixedCoord,
            float from, float to, float y0, float y1, List<Opening> openings)
        {
            var wall = Group(name, parent);
            openings.Sort((p, q) => p.Min.CompareTo(q.Min));
            Material mat = Mats["Wall_Cream"];
            float t = WallThickness;
            int i = 0;

            void Piece(string n, float a, float b, float lo, float hi, Material m, bool visible = true)
            {
                if (b - a < 0.001f || hi - lo < 0.001f) return;
                float c = (a + b) / 2, l = b - a, yc = (lo + hi) / 2, h = hi - lo;
                Vector3 pos = alongX ? new Vector3(c, yc, fixedCoord) : new Vector3(fixedCoord, yc, c);
                Vector3 size = alongX ? new Vector3(l, h, t) : new Vector3(t, h, l);
                var go = Box(n, wall, pos, size, m);
                if (!visible) Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            }

            float cursor = from;
            foreach (var o in openings)
            {
                Piece($"Segment_{i++}", cursor, o.Min, y0, y1, mat);
                Piece($"{o.Name}_Below", o.Min, o.Max, y0, o.Bottom, mat);
                Piece($"{o.Name}_Above", o.Min, o.Max, o.Top, y1, mat);
                if (o.Bottom > y0)
                {
                    Piece($"{o.Name}_Blocker", o.Min, o.Max, o.Bottom, o.Top, null, false);
                    Piece($"{o.Name}_Sill", o.Min - 0.05f, o.Max + 0.05f, o.Bottom - 0.06f, o.Bottom,
                        Mats["Wall_Trim_Green"]);
                }
                cursor = o.Max;
            }
            Piece($"Segment_{i}", cursor, to, y0, y1, mat);
        }

        // --------------------------------------------------------------- gallery

        private static void BuildGallery(Transform parent)
        {
            var gallery = Group("SecondFloor", parent);
            RingSlabs(gallery, "Floor", FloorY - SlabT / 2, SlabT, Mats["Floor_Wood"]);

            Material wood = Mats["Shelf_Wood"];
            float a = AtriumHalf;

            // Wooden beams along the atrium edges (under the slab), so the opening reads clearly.
            float beamY = FloorY - SlabT - 0.15f;
            Box("Beam_Front", gallery, new Vector3(0f, beamY, AtriumZ0 - 0.1f), new Vector3(2 * a + 0.4f, 0.3f, 0.2f), wood, false);
            Box("Beam_Back", gallery, new Vector3(0f, beamY, AtriumZ1 + 0.1f), new Vector3(2 * a + 0.4f, 0.3f, 0.2f), wood, false);
            Box("Beam_Left", gallery, new Vector3(-a - 0.1f, beamY, 12f), new Vector3(0.2f, 0.3f, AtriumZ1 - AtriumZ0), wood, false);
            Box("Beam_Right", gallery, new Vector3(a + 0.1f, beamY, 12f), new Vector3(0.2f, 0.3f, AtriumZ1 - AtriumZ0), wood, false);

            // Posts under the gallery edge: corners and the middle of each edge, just outside the atrium
            // (so they never stand on the stairs).
            float postH = FloorY - SlabT;
            const float o = 0.15f;
            var posts = new[]
            {
                new Vector2(-a - o, AtriumZ0 - o), new Vector2(0f, AtriumZ0 - o), new Vector2(a + o, AtriumZ0 - o),
                new Vector2(-a - o, 12f), new Vector2(a + o, 12f),
                new Vector2(-a - o, AtriumZ1 + o), new Vector2(0f, AtriumZ1 + o), new Vector2(a + o, AtriumZ1 + o),
            };
            for (int i = 0; i < posts.Length; i++)
                Box($"Post_{i}", gallery, new Vector3(posts[i].x, postH / 2, posts[i].y), new Vector3(0.24f, postH, 0.24f), wood);

            // Railings around the atrium: one per edge, in the same rotated frame as that edge's stair,
            // with a gap where the stair arrives.
            for (int k = 0; k < 4; k++)
            {
                Transform frame = AtriumFrame(gallery, $"Railing_Frame_{k}", k);
                Railing(frame, "Atrium", new Vector3(a, FloorY, -a + BigStairWidth), new Vector3(a, FloorY, a),
                    Mats["Wall_Trim_Green"]);
            }
        }

        /// <summary>
        /// A group at the atrium center, rotated by -90 * k degrees. In this frame the atrium is the
        /// square X [-6, 6], Z [-6, 6]; stair k runs along the front edge (local Z from -6 to -4.6),
        /// from local X 0.6 up to X 6, and lands on the right-hand gallery (local X > 6).
        /// k = 0: front edge, lands right; 1: right edge, lands back; 2: back edge, lands left; 3: left edge, lands front.
        /// </summary>
        private static Transform AtriumFrame(Transform parent, string name, int k)
        {
            var g = Group(name, parent);
            g.localPosition = AtriumCenter;
            g.localRotation = Quaternion.Euler(0f, -90f * k, 0f);
            return g;
        }

        private static void BuildAtriumStair(Transform parent, int k)
        {
            Transform stair = AtriumFrame(parent, $"Stairs_{k}", k);
            float rise = FloorY / BigStairSteps;
            float run = BigStairSteps * BigStairRun;
            float a = AtriumHalf;
            float xStart = a - run;                         // 0.6
            float zc = -a + BigStairWidth / 2;              // center line of the stair
            Material wood = Mats["Shelf_Wood"];
            Material trim = Mats["Wall_Trim_Green"];

            for (int i = 0; i < BigStairSteps; i++)
            {
                float top = (i + 1) * rise;
                float x = xStart + (i + 0.5f) * BigStairRun;
                Box($"Step_{i:00}", stair, new Vector3(x, top / 2, zc), new Vector3(BigStairRun, top, BigStairWidth), wood);
            }

            // Railing on the open side (towards the tree), following the slope.
            float length = Mathf.Sqrt(run * run + FloorY * FloorY);
            float angle = Mathf.Atan2(FloorY, run) * Mathf.Rad2Deg;
            float innerZ = -a + BigStairWidth;
            Vector3 slopeMid = new Vector3(xStart + run / 2, FloorY / 2, innerZ);

            var rail = Box("Handrail", stair, slopeMid + Vector3.up * 1.0f, new Vector3(length, 0.06f, 0.06f), trim, false);
            rail.transform.localRotation = Quaternion.Euler(0f, 0f, angle);

            // Invisible blocker, a bit shorter than the slope so it never sticks out onto the landing.
            var blocker = Box("Railing_Blocker", stair, slopeMid + Vector3.up * 0.8f,
                new Vector3(length - 0.8f, 1.6f, 0.06f), null);
            blocker.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());

            int balusters = Mathf.FloorToInt(run / 0.6f);
            for (int i = 0; i <= balusters; i++)
            {
                float x = xStart + run * i / balusters;
                float y = Mathf.Min(FloorY, Mathf.Ceil((x - xStart) / BigStairRun) * rise);
                Box("Baluster", stair, new Vector3(x, y + 0.5f, innerZ), new Vector3(0.05f, 1f, 0.05f), trim, false);
            }

            // Newel post at the bottom: a little landmark where each staircase starts.
            Box("Newel", stair, new Vector3(xStart - 0.05f, 0.6f, innerZ), new Vector3(0.14f, 1.2f, 0.14f), wood, false);
        }

        // --------------------------------------------------------------- outside

        private static void BuildBigOutside(Transform parent)
        {
            var outside = Group("Outside", parent);
            Box("Street_Snow", outside, new Vector3(0f, -0.15f, -12f), new Vector3(80f, 0.1f, 24f), Mats["Snow"]);
            Box("Sidewalk", outside, new Vector3(0f, -0.05f, -1.5f), new Vector3(30f, 0.1f, 3f), Mats["Metal_Dark"]);
            Box("Building_Across_A", outside, new Vector3(-12f, 5f, -20f), new Vector3(14f, 10f, 6f), Mats["Building_Outside"]);
            Box("Building_Across_B", outside, new Vector3(8f, 6f, -21f), new Vector3(12f, 12f, 6f), Mats["Building_Outside"]);
            // Shop sign between the ground and the upper windows.
            Box("Shop_Sign", outside, new Vector3(0f, 3.4f, -0.3f), new Vector3(6f, 1.0f, 0.2f), Mats["Counter_Red"]);
            // Small canopy over the door.
            Box("Door_Canopy", outside, new Vector3(0f, 2.6f, -0.6f), new Vector3(2.4f, 0.1f, 1.0f), Mats["Wall_Trim_Green"], false);
        }

        // --------------------------------------------------------------- shelves

        private const float WallShelfStep = 2.1f;
        private const int WallShelfCount = 11;     // per wall: 1.2, 3.3 ... 22.2 (side) / -10.5 ... 10.5 (back)

        private static float SideZ(int i) => 1.2f + WallShelfStep * i;
        private static float BackX(int i) => -10.5f + WallShelfStep * i;

        private static void BuildBigGroundShelves(Transform parent, GameObject tall, GameObject low, GameObject mugs)
        {
            var root = Group("GroundFloor", parent);
            var candles = Group("Dept_CandlesDecor", root);
            var ornaments = Group("Dept_Ornaments", root);
            var gifts = Group("Dept_Gifts", root);
            var tableware = Group("Dept_Tableware", root);
            const float y = 0f;

            // Left wall: candles in the front half, ornaments in the back half.
            for (int i = 0; i < WallShelfCount; i++)
            {
                bool front = i < 5;
                PlaceShelf(tall, front ? candles : ornaments, "Shelf_Left", new Vector3(-BigHalfW, y, SideZ(i)), 90f,
                    front ? Candles : Ornaments, TallH);
            }
            Sign(candles, Candles, new Vector3(-BigHalfW, 2.55f, 5.4f), 90f, 5f);
            Sign(ornaments, Ornaments, new Vector3(-BigHalfW, 2.55f, 17.7f), 90f, 5f);

            // Right wall: tableware in the front half (the first shelf is the mug shelf), gifts in the back half.
            for (int i = 0; i < WallShelfCount; i++)
            {
                bool front = i < 5;
                GameObject prefab = i == 0 ? mugs : tall;
                PlaceShelf(prefab, front ? tableware : gifts, i == 0 ? "Shelf_Mugs" : "Shelf_Right",
                    new Vector3(BigHalfW, y, SideZ(i)), -90f, front ? Tableware : Gifts, TallH);
            }
            Sign(tableware, Tableware, new Vector3(BigHalfW, 2.55f, 5.4f), -90f, 5f);
            Sign(gifts, Gifts, new Vector3(BigHalfW, 2.55f, 17.7f), -90f, 5f);

            // Back wall: ornaments on the left, gifts on the right.
            for (int i = 0; i < WallShelfCount; i++)
            {
                bool left = i < 5;
                PlaceShelf(tall, left ? ornaments : gifts, "Shelf_Back", new Vector3(BackX(i), y, BigDepth), 180f,
                    left ? Ornaments : Gifts, TallH);
            }
            Sign(ornaments, Ornaments, new Vector3(-6.3f, 2.55f, BigDepth), 180f, 5f);
            Sign(gifts, Gifts, new Vector3(6.3f, 2.55f, BigDepth), 180f, 5f);

            // Gondolas under the gallery.
            foreach (float z in new[] { 8f, 10.1f })
                Gondola(low, candles, new Vector3(-8.8f, y, z), 90f, Candles);
            foreach (float z in new[] { 13.9f, 16f })
                Gondola(low, ornaments, new Vector3(-8.8f, y, z), 90f, Ornaments);
            foreach (float z in new[] { 8f, 10.1f })
                Gondola(low, tableware, new Vector3(8.8f, y, z), 90f, Tableware);
            foreach (float z in new[] { 13.9f, 16f })
                Gondola(low, gifts, new Vector3(8.8f, y, z), 90f, Gifts);

            foreach (float x in new[] { -9f, -6.9f })
                Gondola(low, ornaments, new Vector3(x, y, 20.8f), 0f, Ornaments);
            foreach (float x in new[] { 6.9f, 9f })
                Gondola(low, gifts, new Vector3(x, y, 20.8f), 0f, Gifts);

            // Front zone, either side of the letters table.
            foreach (float x in new[] { -9f, -6.9f })
                Gondola(low, candles, new Vector3(x, y, 3.6f), 0f, Candles);
            foreach (float x in new[] { 6.9f, 9f })
                Gondola(low, tableware, new Vector3(x, y, 3.6f), 0f, Tableware);
        }

        private static void BuildBigUpstairsShelves(Transform parent, GameObject tall, GameObject low)
        {
            var root = Group("SecondFloor", parent);
            var toys = Group("Dept_Toys", root);
            var textiles = Group("Dept_Textiles", root);
            var lights = Group("Dept_GarlandsLights", root);
            float y = FloorY;
            float signY = y + 2.55f;

            for (int i = 0; i < WallShelfCount; i++)
            {
                PlaceShelf(tall, toys, "Shelf_Left", new Vector3(-BigHalfW, y, SideZ(i)), 90f, Toys, TallH);
                PlaceShelf(tall, lights, "Shelf_Right", new Vector3(BigHalfW, y, SideZ(i)), -90f, Lights, TallH);
                PlaceShelf(tall, textiles, "Shelf_Back", new Vector3(BackX(i), y, BigDepth), 180f, Textiles, TallH);
            }
            Sign(toys, Toys, new Vector3(-BigHalfW, signY, 12f), 90f, 6f);
            Sign(lights, Lights, new Vector3(BigHalfW, signY, 12f), -90f, 6f);
            Sign(textiles, Textiles, new Vector3(0f, signY, BigDepth), 180f, 6f);

            // Wings around the atrium.
            foreach (float z in new[] { 8f, 10.1f, 12.2f, 14.3f })
            {
                Gondola(low, toys, new Vector3(-8.8f, y, z), 90f, Toys);
                Gondola(low, lights, new Vector3(8.8f, y, z), 90f, Lights);
            }
            foreach (float x in new[] { -8.4f, -6.3f, -2.1f, 0f, 2.1f, 8.4f })
                Gondola(low, textiles, new Vector3(x, y, 20.8f), 0f, Textiles);

            // Front wing, under the big windows: toys on the left, garlands on the right.
            // The left stair lands at X -6..-4.6, so that spot stays free.
            foreach (float x in new[] { -9.5f, -2.5f })
                Gondola(low, toys, new Vector3(x, y, 2.8f), 0f, Toys);
            foreach (float x in new[] { 2.5f, 6.5f, 8.6f })
                Gondola(low, lights, new Vector3(x, y, 2.8f), 0f, Lights);
        }

        // ----------------------------------------------------------------- decor

        private static void BuildBigTree(Transform parent)
        {
            var tree = Group("ChristmasTree_Atrium", parent);
            tree.position = AtriumCenter;

            Cylinder("Tree_Skirt", tree, new Vector3(0f, 0.05f, 0f), new Vector3(5.2f, 0.05f, 5.2f), Mats["Counter_Red"]);
            Cylinder("Trunk", tree, new Vector3(0f, 0.6f, 0f), new Vector3(0.5f, 0.6f, 0.5f), Mats["Door"]);
            const int tiers = 7;
            for (int i = 0; i < tiers; i++)
            {
                float d = 4.6f - i * 0.62f;
                Cylinder($"Tier_{i}", tree, new Vector3(0f, 1.3f + i * 0.85f, 0f), new Vector3(d, 0.45f, d),
                    Mats["Tree_Green"]);
            }
            Box("Star", tree, new Vector3(0f, 7.35f, 0f), new Vector3(0.5f, 0.5f, 0.5f), Mats["Gift_Gold"], false)
                .transform.localRotation = Quaternion.Euler(0f, 45f, 45f);

            // Cylinder primitives come with capsule colliders that don't fit: one box blocks the whole tree.
            foreach (Transform child in tree)
            {
                var c = child.GetComponent<Collider>();
                if (c != null) Object.DestroyImmediate(c);
            }
            var blocker = Box("Tree_Blocker", tree, new Vector3(0f, 2.5f, 0f), new Vector3(4.2f, 5f, 4.2f), null);
            Object.DestroyImmediate(blocker.GetComponent<MeshRenderer>());

            // Decorative gifts under the tree (not pickable).
            var gifts = new[]
            {
                (new Vector3(1.7f, 0.2f, -1.3f), new Vector3(0.5f, 0.4f, 0.4f), "Gift_Red"),
                (new Vector3(-1.5f, 0.15f, -1.6f), new Vector3(0.6f, 0.3f, 0.4f), "Gift_Gold"),
                (new Vector3(-1.9f, 0.18f, 1.1f), new Vector3(0.4f, 0.36f, 0.4f), "Gift_Red"),
                (new Vector3(1.4f, 0.12f, 1.8f), new Vector3(0.5f, 0.24f, 0.5f), "Gift_Gold"),
                (new Vector3(0.2f, 0.25f, -2.0f), new Vector3(0.4f, 0.5f, 0.4f), "Dept_" + Toys),
            };
            int n = 0;
            foreach (var (pos, size, mat) in gifts)
                Box($"TreeGift_{n++}", tree, pos, size, Mats[mat], false);
        }

        // ---------------------------------------------------------------- lights

        private static void BuildBigLights(Transform parent)
        {
            var sunGo = new GameObject("Sun (winter)");
            sunGo.transform.SetParent(parent, false);
            sunGo.transform.rotation = Quaternion.Euler(50f, 20f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.80f, 0.86f, 1f);
            sun.intensity = 0.8f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            Color warm = new Color(1f, 0.78f, 0.52f);
            int n = 0;

            // Ground floor, under the gallery (ceiling 3.4 m).
            var ground = new[]
            {
                new Vector2(-9f, 2.5f), new Vector2(0f, 3f), new Vector2(9f, 2.5f),
                new Vector2(-9f, 9f), new Vector2(-9f, 15f), new Vector2(9f, 9f), new Vector2(9f, 15f),
                new Vector2(-9f, 21f), new Vector2(0f, 21f), new Vector2(9f, 21f),
            };
            foreach (var p in ground)
                PointLight($"Ground_Lamp_{n++}", parent, new Vector3(p.x, FloorY - SlabT - 0.3f, p.y), warm, 2f, 7f);

            // Second floor (ceiling 7 m).
            n = 0;
            var upper = new[]
            {
                new Vector2(-9f, 3f), new Vector2(0f, 3f), new Vector2(9f, 3f),
                new Vector2(-9f, 12f), new Vector2(9f, 12f),
                new Vector2(-9f, 21f), new Vector2(0f, 21f), new Vector2(9f, 21f),
            };
            foreach (var p in upper)
                PointLight($"Upper_Lamp_{n++}", parent, new Vector3(p.x, BigCeilingY - 0.4f, p.y), warm, 2.2f, 8f);

            // The atrium: soft light from the lantern, and the tree's own glow.
            PointLight("Atrium_Lantern_Light", parent, AtriumCenter + new Vector3(0f, 8.2f, 0f), warm, 3f, 12f);
            n = 0;
            foreach (var p in new[] { new Vector3(3.2f, 2f, -3.2f), new Vector3(-3.2f, 2f, -3.2f),
                         new Vector3(3.2f, 2f, 3.2f), new Vector3(-3.2f, 2f, 3.2f), new Vector3(0f, 5f, 0f) })
                PointLight($"Tree_Glow_{n++}", parent, AtriumCenter + p, new Color(1f, 0.6f, 0.3f), 1.5f, 5f);
        }

        // ----------------------------------------------------------------- items

        /// <summary>Free floor areas in the big shop (away from shelves, stairs, landings and the tree).</summary>
        private static readonly Area[] BigMessAreas =
        {
            // Ground floor.
            new Area(-5.0f, -1.5f, 0.8f, 2.2f, 0f),     // front, left of the letters
            new Area(1.5f, 5.0f, 0.8f, 2.2f, 0f),       // front, right of the letters
            new Area(-5.5f, 5.5f, 4.4f, 5.5f, 0f),      // front aisle before the atrium
            new Area(-4.2f, 0.2f, 7.7f, 9.2f, 0f),      // atrium, in front of the tree
            new Area(2.6f, 4.2f, 7.8f, 12.2f, 0f),      // atrium, right of the tree
            new Area(-4.2f, -2.6f, 11.8f, 16.2f, 0f),   // atrium, left of the tree
            new Area(-0.2f, 4.2f, 14.6f, 16.2f, 0f),    // atrium, behind the tree
            new Area(-11.1f, -9.6f, 6.5f, 17.5f, 0f),   // left wing, wall aisle
            new Area(9.6f, 11.1f, 6.5f, 17.5f, 0f),     // right wing, wall aisle
            new Area(-7.9f, -6.6f, 6.8f, 17.2f, 0f),    // left wing, atrium side
            new Area(6.6f, 7.9f, 6.8f, 17.2f, 0f),      // right wing, atrium side
            new Area(-11f, 11f, 18.6f, 19.9f, 0f),      // back wing, front aisle
            new Area(-5.5f, 5.5f, 21.5f, 23.0f, 0f),    // back wing, wall aisle
            // Second floor.
            new Area(-11.1f, -9.6f, 6.5f, 17.5f, FloorY),
            new Area(-7.9f, -6.6f, 6.8f, 15.6f, FloorY),
            new Area(9.6f, 11.1f, 6.5f, 17.5f, FloorY),
            new Area(6.6f, 7.9f, 8.6f, 17.2f, FloorY),
            new Area(-10.0f, 3.5f, 18.6f, 19.9f, FloorY),
            new Area(-3.5f, 10.0f, 4.0f, 5.5f, FloorY),
            new Area(-9.0f, 9.0f, 0.6f, 1.9f, FloorY),
        };
    }
}
