using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.Editor
{
    // The team's MAP prefab is the world of the InGame and Result scenes. It is placed with its land at y = 0 and its
    // ground centred on x = z = 0 (or where the caller asks), so spawn points, item boxes and the result podium keep
    // using the plain "the floor is y = 0" convention.
    //
    // The map has a river painted into its ground mesh: 0.7 m below the land, with two bridges 0.3 m above it. Nothing
    // in the prefab keeps a player out of the river bed, whose banks they could not climb again, so the match scene
    // gets invisible blockers over the river and small ramps up to the bridges. They, the boundary walls, the rim of trees and
    // stones and the outer grass live in one prefab, MapSurroundings, that both scenes instantiate; the team's prefab
    // stays untouched. The surroundings prefab is generated once and then belongs to whoever edits it: setting up the
    // scenes again only links it, and rebuilding it from code is an explicit menu command.
    internal static class MapSceneSetup
    {
        public const string PrefabPath = "Assets/Prefabs/MAP/MAP.prefab";
        public const string RootName = "MAP";
        public const string BlockerRootName = "MapRiverBlockers";
        public const string BoundaryRootName = "MapBoundary";
        public const string RimRootName = "MapRim";
        public const string OuterGroundName = "MapOuterGround";
        public const string SurroundingsPath = "Assets/Prefabs/MAP/MapSurroundings.prefab";
        public const string SurroundingsName = "MapSurroundings";
        public const string CustomName = "Custom"; // empty group for hand-placed additions in prefab mode
        private const string GroundName = "Ground";
        private const string BorderName = "Boarder"; // sic: the prefab's spelling
        private const float Cell = 1f;
        private const float RampLength = 1.5f;
        private const float RiverDepth = 0.5f; // lower than the land by this much is river
        private const float BridgeRise = 0.15f; // higher than the land by this much is a bridge

        // The decorated rim of the map (trees, stones, grass have no colliders) gets no item drops.
        public static readonly Vector2 ItemEdgeMargin = new(6f, 7f);

        public static GameObject FindIn(Scene scene) =>
            scene.GetRootGameObjects().FirstOrDefault(root => root.name == RootName);

        public static Collider GroundOf(GameObject map)
        {
            var ground = map.transform.Find(GroundName);
            if (ground == null || !ground.TryGetComponent<Collider>(out var collider))
                throw new System.InvalidOperationException("The map prefab has no collider on '" + GroundName + "'.");
            return collider;
        }

        // Places (or re-places) the map: its land at ground.y, its ground centred on ground.x / ground.z, together with
        // its surroundings prefab (created first if it does not exist yet).
        public static GameObject Place(Scene scene, Vector3 ground, bool matchRules = true)
        {
            var map = PlaceMap(scene, ground);
            // Surroundings the scenes used to hold as loose objects.
            foreach (var name in new[] { BlockerRootName, BoundaryRootName, RimRootName, OuterGroundName })
            {
                var old = scene.GetRootGameObjects().FirstOrDefault(root => root.name == name);
                if (old != null)
                    Object.DestroyImmediate(old);
            }
            if (matchRules)
                MarkSurfaces(map);
            LinkSurroundings(scene, ground);
            EditorUtility.SetDirty(map);
            return map;
        }

        private static GameObject PlaceMap(Scene scene, Vector3 ground)
        {
            var map = FindIn(scene);
            if (map == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath)
                    ?? throw new System.InvalidOperationException("The map prefab is missing: " + PrefabPath);
                map = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            }

            map.transform.rotation = Quaternion.identity;
            map.transform.localScale = Vector3.one;
            Physics.SyncTransforms();
            var bounds = GroundOf(map).bounds;
            map.transform.position += new Vector3(ground.x - bounds.center.x, 0f, ground.z - bounds.center.z);
            Physics.SyncTransforms();
            map.transform.position += Vector3.up * (ground.y - LandHeight(map));
            Physics.SyncTransforms();
            return map;
        }

        // The prefab is authored for a map whose ground is centred on the origin with its land at y = 0, so an instance
        // sits wherever the map's ground centre was put. An instance already in the scene is kept, edits and all.
        private static void LinkSurroundings(Scene scene, Vector3 ground)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SurroundingsPath);
            if (prefab == null)
                prefab = RebuildSurroundings();
            var instance = scene.GetRootGameObjects().FirstOrDefault(root => root.name == SurroundingsName);
            if (instance == null)
                instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.transform.SetPositionAndRotation(ground, Quaternion.identity);
            EditorUtility.SetDirty(instance);
        }

        [MenuItem("Tools/Mushroom Survival/Map/Rebuild Surroundings Prefab (overwrites hand edits)")]
        public static GameObject RebuildSurroundings()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(
                UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Additive);
            try
            {
                var map = PlaceMap(scene, Vector3.zero);
                BuildOuterGround(scene, map);
                BuildRim(scene, map);
                BuildRiverRules(scene, map);
                BuildBoundary(scene, map);

                var root = new GameObject(SurroundingsName);
                SceneManager.MoveGameObjectToScene(root, scene);
                var custom = new GameObject(CustomName);
                custom.transform.SetParent(root.transform, false);
                foreach (var name in new[] { OuterGroundName, RimRootName, BoundaryRootName, BlockerRootName })
                {
                    var part = scene.GetRootGameObjects().First(item => item.name == name);
                    part.transform.SetParent(root.transform, true);
                }
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, SurroundingsPath);
                AssetDatabase.SaveAssets();
                return prefab;
            }
            finally
            {
                UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true);
            }
        }

        public static void MarkSurfaces(GameObject map)
        {
            Surface(GroundOf(map).gameObject, ItemSurfaceKind.Ground);
            var border = map.transform.Find(BorderName);
            if (border != null)
                Surface(border.gameObject, ItemSurfaceKind.Border);
        }

        // World height of the walkable top face at x, z (NaN when there is none).
        public static float SurfaceY(GameObject map, float x, float z) => Sample(GroundOf(map), x, z);

        // The most common top height of the ground: the grass everything else is measured against.
        private static float LandHeight(GameObject map)
        {
            var ground = GroundOf(map);
            var bounds = ground.bounds;
            var counts = new Dictionary<int, int>();
            for (float x = bounds.min.x + 3f; x < bounds.max.x - 3f; x += 2f)
            {
                for (float z = bounds.min.z + 3f; z < bounds.max.z - 3f; z += 2f)
                {
                    float y = Sample(ground, x, z);
                    if (float.IsNaN(y))
                        continue;
                    int key = Mathf.RoundToInt(y * 20f);
                    counts[key] = counts.TryGetValue(key, out var count) ? count + 1 : 1;
                }
            }
            return counts.OrderByDescending(item => item.Value).First().Key / 20f;
        }

        private static float Sample(Collider ground, float x, float z)
        {
            float top = ground.bounds.max.y + 1f;
            var ray = new Ray(new Vector3(x, top, z), Vector3.down);
            return ground.Raycast(ray, out var hit, top - ground.bounds.min.y + 2f) ? hit.point.y : float.NaN;
        }

        // Walks inwards (direction +1 from the west, -1 from the east) from around a grid edge and returns where the
        // deck's top surface starts; the grid edge itself when it is not found.
        private static float DeckEdge(Collider ground, float gridEdge, float z, float deckTop, float direction)
        {
            const float step = 0.025f, reach = 0.6f;
            for (float offset = -reach; offset <= reach; offset += step)
            {
                float x = gridEdge + direction * offset;
                float y = Sample(ground, x, z);
                if (!float.IsNaN(y) && y >= deckTop - 0.02f)
                    return x;
            }
            return gridEdge;
        }
        private readonly struct Rect
        {
            public readonly int X0, X1, Z0, Z1; // cell indices, inclusive
            public Rect(int x0, int x1, int z0, int z1) { X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; }
        }

        // Invisible river blockers and bridge ramps, found by sampling the ground's height on a 1 m grid.
        private static void BuildRiverRules(Scene scene, GameObject map)
        {
            var ground = GroundOf(map);
            var bounds = ground.bounds;
            float land = LandHeight(map);
            // The border rim stays out of the scan; its own colliders keep players inside.
            int columns = Mathf.FloorToInt((bounds.size.x - 3f) / Cell);
            int rows = Mathf.FloorToInt((bounds.size.z - 3f) / Cell);
            float originX = bounds.center.x - columns * Cell * 0.5f;
            float originZ = bounds.center.z - rows * Cell * 0.5f;
            var river = new bool[columns, rows];
            var bridge = new bool[columns, rows];
            for (int column = 0; column < columns; column++)
            {
                for (int row = 0; row < rows; row++)
                {
                    float y = Sample(ground, originX + (column + 0.5f) * Cell, originZ + (row + 0.5f) * Cell);
                    river[column, row] = !float.IsNaN(y) && y < land - RiverDepth;
                    bridge[column, row] = !float.IsNaN(y) && y > land + BridgeRise;
                }
            }

            var root = new GameObject(BlockerRootName);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            Surface(root, ItemSurfaceKind.Border);
            foreach (var rect in Merge(river))
            {
                var blocker = new GameObject("RiverBlocker");
                blocker.transform.SetParent(root.transform, false);
                var box = blocker.AddComponent<BoxCollider>();
                Vector3 min = Corner(originX, originZ, rect.X0, rect.Z0);
                Vector3 max = Corner(originX, originZ, rect.X1 + 1, rect.Z1 + 1);
                blocker.transform.position = new Vector3((min.x + max.x) * 0.5f, land, (min.z + max.z) * 0.5f);
                box.size = new Vector3(max.x - min.x, 6f, max.z - min.z);
            }

            var rampRoot = new GameObject("BridgeRamps");
            rampRoot.transform.SetParent(root.transform, false);
            float rise = 0.3f;
            foreach (var rect in Merge(bridge))
            {
                Vector3 min = Corner(originX, originZ, rect.X0, rect.Z0);
                Vector3 max = Corner(originX, originZ, rect.X1 + 1, rect.Z1 + 1);
                float bridgeTop = Sample(ground, (min.x + max.x) * 0.5f, (min.z + max.z) * 0.5f);
                rise = Mathf.Max(0.05f, bridgeTop - land);
                // The grid only says roughly where the deck is. A ramp has to end exactly where the deck's flat top starts,
                // or a lip (or a hole) is left between the two.
                float centerZ = (min.z + max.z) * 0.5f;
                float westEdge = DeckEdge(ground, min.x, centerZ, bridgeTop, 1f);
                float eastEdge = DeckEdge(ground, max.x, centerZ, bridgeTop, -1f);
                AddRamp(rampRoot.transform, westEdge, centerZ, max.z - min.z, land, rise, west: true);
                AddRamp(rampRoot.transform, eastEdge, centerZ, max.z - min.z, land, rise, west: false);
            }
            Physics.SyncTransforms();
        }

        // Grass beyond the map's border, so the camera never sees the empty backdrop at the edge. Four strips around the
        // map rather than one big plane, which would cover the river.
        private static void BuildOuterGround(Scene scene, GameObject map)
        {
            if (!TryBorderFaces(map, out _, out var outer))
                return;
            var root = new GameObject(OuterGroundName);
            SceneManager.MoveGameObjectToScene(root, scene);
            float y = LandHeight(map) - 0.02f;
            const float reach = 60f;
            float west = outer.x - reach, east = outer.y + reach, north = outer.z + reach, south = outer.w - reach;
            Strip(root.transform, "North", west, east, outer.z - 0.5f, north, y);
            Strip(root.transform, "South", west, east, south, outer.w + 0.5f, y);
            Strip(root.transform, "West", west, outer.x + 0.5f, outer.w, outer.z, y);
            Strip(root.transform, "East", outer.y - 0.5f, east, outer.w, outer.z, y);
        }

        private static void Strip(Transform parent, string name, float x0, float x1, float z0, float z1, float y)
        {
            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = name;
            Object.DestroyImmediate(plane.GetComponent<Collider>());
            plane.transform.SetParent(parent, false);
            plane.transform.position = new Vector3((x0 + x1) * 0.5f, y, (z0 + z1) * 0.5f);
            plane.transform.localScale = new Vector3((x1 - x0) / 10f, 1f, (z1 - z0) / 10f);
            plane.GetComponent<Renderer>().sharedMaterial =
                ToonMaterialSetup.LoadOrCreate(ToonMaterialSetup.OuterGroundPath, ToonMaterialSetup.OuterGroundColor);
        }

        // The inner and outer faces of the map's own border pieces (west, east, north, south).
        private static bool TryBorderFaces(GameObject map, out Vector4 inner, out Vector4 outer)
        {
            inner = outer = default;
            var border = map.transform.Find(BorderName);
            if (border == null)
                return false;
            Bounds Part(string name) => border.Find(name).GetComponent<Collider>().bounds;
            var west = Part("Boarder_Left");
            var east = Part("Boarder_Right");
            var north = Part("Boarder_Upper");
            var south = Part("Boarder_Down");
            inner = new Vector4(west.max.x, east.min.x, north.min.z, south.max.z);
            outer = new Vector4(west.min.x, east.max.x, north.max.z, south.min.z);
            return true;
        }

        // Invisible, tall walls just inside the map's own border: nothing walks, flies or rolls out of the map. They are
        // Border surfaces, so projectiles and items that touch them are removed like at any other border.
        private static void BuildBoundary(Scene scene, GameObject map)
        {
            if (!TryBorderFaces(map, out var inner, out _))
                throw new System.InvalidOperationException("The map has no border pieces to build the boundary from.");
            float land = LandHeight(map);
            const float thickness = 2f, height = 10f;
            var root = new GameObject(BoundaryRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            Surface(root, ItemSurfaceKind.Border);
            float width = inner.y - inner.x + 2f * thickness, depth = inner.z - inner.w + 2f * thickness;
            AddWall(root.transform, "West", new Vector3(inner.x - thickness * 0.5f, land + height * 0.5f - 1f, (inner.z + inner.w) * 0.5f),
                new Vector3(thickness, height, depth));
            AddWall(root.transform, "East", new Vector3(inner.y + thickness * 0.5f, land + height * 0.5f - 1f, (inner.z + inner.w) * 0.5f),
                new Vector3(thickness, height, depth));
            AddWall(root.transform, "North", new Vector3((inner.x + inner.y) * 0.5f, land + height * 0.5f - 1f, inner.z + thickness * 0.5f),
                new Vector3(width, height, thickness));
            AddWall(root.transform, "South", new Vector3((inner.x + inner.y) * 0.5f, land + height * 0.5f - 1f, inner.w - thickness * 0.5f),
                new Vector3(width, height, thickness));
            Physics.SyncTransforms();
        }

        private static void AddWall(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var wall = new GameObject(name + "Wall");
            wall.transform.SetParent(parent, false);
            wall.transform.position = center;
            wall.AddComponent<BoxCollider>().size = size;
        }

        private static readonly string[] RimTrees =
            { "Tree001", "Tree002", "Tree003", "Tree004", "Tree005" };
        private static readonly string[] RimStones = { "Stone001", "Stone002", "Stone003" };
        private const float SouthStoneLimit = -6f;
        private const string PropFolder = "Assets/Resources/Models/Maps/";

        // Two rows of trees and stones around the outside of the map's border: scenery only, without colliders, so the
        // invisible walls alone decide where a player can go.
        private static void BuildRim(Scene scene, GameObject map)
        {
            if (!TryBorderFaces(map, out _, out var outer))
                return;
            var root = new GameObject(RimRootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            root.transform.position = new Vector3(0f, 0f, (outer.z + outer.w) * 0.5f); // the rim's own centre line
            var random = new System.Random(20260607);
            float land = LandHeight(map);
            foreach (var (offset, step, sideScale) in new[] { (1.6f, 3.2f, 1f), (5.2f, 4.6f, 1.25f) })
            {
                // Each side runs past the corners so the rows join into a ring.
                for (float x = outer.x - offset; x <= outer.y + offset; x += step)
                {
                    Prop(root.transform, x + Jitter(random), land, outer.z + offset + Jitter(random), random, sideScale);
                    Prop(root.transform, x + Jitter(random), land, outer.w - offset + Jitter(random), random, sideScale);
                }
                for (float z = outer.w - offset + step; z < outer.z + offset; z += step)
                {
                    Prop(root.transform, outer.x - offset + Jitter(random), land, z + Jitter(random), random, sideScale);
                    Prop(root.transform, outer.y + offset + Jitter(random), land, z + Jitter(random), random, sideScale);
                }
            }
        }

        private static float Jitter(System.Random random) => (float)(random.NextDouble() - 0.5) * 1.2f;

        // The camera looks from the south, so tall trees there would stand in front of the players: low stones only.
        private static void Prop(Transform parent, float x, float land, float z, System.Random random, float scale)
        {
            bool nearCamera = z < parent.position.z + SouthStoneLimit;
            bool tree = !nearCamera && random.NextDouble() < 0.6;
            var names = tree ? RimTrees : RimStones;
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(PropFolder + names[random.Next(names.Length)] + ".fbx");
            if (model == null)
                return;
            var item = (GameObject)PrefabUtility.InstantiatePrefab(model, parent.gameObject.scene);
            item.transform.SetParent(parent, false);
            item.transform.position = new Vector3(x, land, z);
            // The models are authored Z-up, like the map's own props (X 270), and turn around the vertical axis.
            item.transform.rotation = Quaternion.Euler(0f, (float)random.NextDouble() * 360f, 0f) * Quaternion.Euler(270f, 0f, 0f);
            float size = (tree ? 1.3f : nearCamera ? 0.9f : 1.2f) * scale * (0.8f + (float)random.NextDouble() * 0.5f);
            item.transform.localScale = Vector3.one * size;
        }

        private static Vector3 Corner(float originX, float originZ, int column, int row) =>
            new(originX + column * Cell, 0f, originZ + row * Cell);

        // A wedge from the land up to the bridge end, so a player can walk onto it.
        private static void AddRamp(Transform parent, float edgeX, float centerZ, float depth, float land, float rise,
            bool west)
        {
            var ramp = new GameObject(west ? "RampWest" : "RampEast");
            ramp.transform.SetParent(parent, false);
            float angle = Mathf.Atan2(rise, RampLength) * Mathf.Rad2Deg;
            const float thickness = 0.2f;
            float run = Mathf.Sqrt(RampLength * RampLength + rise * rise);
            float sign = west ? -1f : 1f;
            // Centre of the top face, then moved half a thickness down along the face normal.
            var top = new Vector3(edgeX + sign * RampLength * 0.5f, land + rise * 0.5f, centerZ);
            var normal = Quaternion.Euler(0f, 0f, west ? angle : -angle) * Vector3.up;
            ramp.transform.SetPositionAndRotation(top - normal * (thickness * 0.5f),
                Quaternion.Euler(0f, 0f, west ? angle : -angle));
            ramp.AddComponent<BoxCollider>().size = new Vector3(run, thickness, depth);
        }

        // Merges the true cells into as few rectangles as possible: runs along x, then equal runs of rows stacked.
        private static List<Rect> Merge(bool[,] cells)
        {
            int columns = cells.GetLength(0), rows = cells.GetLength(1);
            var result = new List<Rect>();
            var open = new Dictionary<(int, int), int>(); // (x0, x1) -> index in result of the rectangle ending at row - 1
            for (int row = 0; row < rows; row++)
            {
                var next = new Dictionary<(int, int), int>();
                int column = 0;
                while (column < columns)
                {
                    if (!cells[column, row])
                    {
                        column++;
                        continue;
                    }
                    int start = column;
                    while (column < columns && cells[column, row])
                        column++;
                    var key = (start, column - 1);
                    if (open.TryGetValue(key, out var index))
                    {
                        var old = result[index];
                        result[index] = new Rect(old.X0, old.X1, old.Z0, row);
                        next[key] = index;
                    }
                    else
                    {
                        result.Add(new Rect(start, column - 1, row, row));
                        next[key] = result.Count - 1;
                    }
                }
                open = next;
            }
            return result;
        }

        private static void Surface(GameObject target, ItemSurfaceKind kind)
        {
            if (!target.TryGetComponent<ItemSurface>(out var surface))
                surface = target.AddComponent<ItemSurface>();
            surface.Configure(kind);
            EditorUtility.SetDirty(surface);
        }
    }
}
