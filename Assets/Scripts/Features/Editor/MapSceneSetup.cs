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
    // gets invisible blockers over the river and small ramps up to the bridges. The prefab itself stays untouched.
    internal static class MapSceneSetup
    {
        public const string PrefabPath = "Assets/Prefabs/MAP/MAP.prefab";
        public const string RootName = "MAP";
        public const string BlockerRootName = "MapRiverBlockers";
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

        // Places (or re-places) the map: its land at ground.y, its ground centred on ground.x / ground.z.
        public static GameObject Place(Scene scene, Vector3 ground, bool matchRules = true)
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

            var old = scene.GetRootGameObjects().FirstOrDefault(root => root.name == BlockerRootName);
            if (old != null)
                Object.DestroyImmediate(old);
            if (matchRules)
            {
                MarkSurfaces(map);
                BuildRiverRules(scene, map);
            }
            EditorUtility.SetDirty(map);
            return map;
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
                AddRamp(rampRoot.transform, min.x, (min.z + max.z) * 0.5f, max.z - min.z, land, rise, west: true);
                AddRamp(rampRoot.transform, max.x, (min.z + max.z) * 0.5f, max.z - min.z, land, rise, west: false);
            }
            Physics.SyncTransforms();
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
