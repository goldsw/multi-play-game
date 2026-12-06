#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers, the ground layer of the walking body (--smoke-bridge). Each bridge is found from the pair of ramps in
    /// the "BridgeRamps" group. Players 0 and 1 (slot 0) cross bridge A and B from west to east and back; players 2 and
    /// 3 (slot 1) do the same from east to west, so every bridge is crossed in both directions through both ramps. The
    /// owner of each body measures its own crossing: it has to get over without standing still on a ramp, without
    /// being thrown up at the crest (height of the body over the floor under it, highest upward speed), and without
    /// leaving the map. Afterwards every player walks into four test obstacles built on its own stretch of the river bank: a ledge
    /// at the step height (climbed), a ledge above it (a wall), a slope inside the maximum angle (climbed) and one
    /// steeper than it (a wall).
    /// </summary>
    public sealed class BridgeSmokeProbe : MonoBehaviour
    {
        private const float MaxStallSeconds = 0.7f;      // standing still this long on the way is a stop
        private const float StallSpeed = 0.5f;           // below this speed (m/s) along the way counts as standing still
        private const float MaxBounce = 0.12f;           // body centre over its resting height (m)
        private const float MaxRiseSpeed = 1.6f;         // upward speed; the ramps are 0.8, so twice that is a throw
        private const float LegTimeout = 12f;
        private const float RestingHeight = 0.5f;        // body centre over the floor when standing (capsule half height)
        private const float SlotGap = 24f;               // seconds between the two groups of walkers

        private struct Bridge
        {
            public float West;     // outer foot of the west ramp (x)
            public float East;     // outer foot of the east ramp (x)
            public float Z;
            public float Width;    // of the ramps, and so of the bridge (z)
            public float Top;      // highest point of the ramps (y)
        }

        private NetworkManager network;
        private Transform[] players = Array.Empty<Transform>();
        private Keyboard keyboard;
        private Bounds map;
        private bool failed;
        private readonly List<string> problems = new();
        private readonly RaycastHit[] hits = new RaycastHit[16];

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(4f); // after the start position probe has looked
            float until = Time.realtimeSinceStartup + 10f;
            var bridges = new List<Bridge>();
            Collider ground = null;
            while (true)
            {
                ground ??= GameObject.Find("MAP")?.transform.Find("Ground")?.GetComponent<Collider>();
                if (ground != null && Find() && FindBridges(bridges))
                    break;
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("expected the MAP ground, the bridge ramps and 4 players.");
                    yield break;
                }
                yield return null;
            }
            map = ground.bounds;
            ulong[] ids = network.ConnectedClientsIds.OrderBy(id => id).ToArray();
            int mine = Array.IndexOf(ids, network.LocalClientId);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            var player = network.LocalClient.PlayerObject;
            var body = player.GetComponent<Rigidbody>();
            Debug.Log("MUSHROOM_BRIDGE_FOUND peer=" + mine + " bridges=" + string.Join(" | ",
                bridges.Select(b => $"x {b.West:F2}..{b.East:F2} z {b.Z:F2} top {b.Top:F2}")));

            // Everyone waits on the north bank, far from the bridges and from each other.
            float parkZ = map.max.z - 7f;
            var park = new Vector3(-12f + mine * 8f, players[0].position.y, parkZ);
            Teleport(park, body);
            yield return new WaitForSeconds(2f);

            int slot = mine / 2;
            var bridge = bridges[mine % 2 % bridges.Count];
            bridge.Z = FreeLane(bridge);
            if (slot == 1)
                yield return new WaitForSeconds(SlotGap);
            bool eastward = slot == 0;
            for (int leg = 0; leg < 2 && !failed; leg++, eastward = !eastward)
                yield return Cross(bridge, eastward, mine, leg, body);

            if (!failed)
                yield return Obstacles(mine, body);

            Teleport(park, body);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            if (problems.Count > 0)
            {
                Fail(string.Join("; ", problems));
                yield break;
            }
            Debug.Log($"MUSHROOM_BRIDGE_PASSED peer={network.LocalClientId} bridges, ledges and slopes all behaved");
            // Keep the host up until the other group has finished and verified too.
            yield return new WaitForSeconds(slot == 0 ? SlotGap + 12f : 8f);
            Application.Quit(0);
        }

        private IEnumerator Cross(Bridge bridge, bool eastward, int mine, int leg, Rigidbody body)
        {
            float margin = 2.5f;
            float startX = eastward ? bridge.West - margin : bridge.East + margin;
            float endX = eastward ? bridge.East + 1.5f : bridge.West - 1.5f;
            float sign = eastward ? 1f : -1f;
            string name = $"bridge z={bridge.Z:F1} {(eastward ? "W->E" : "E->W")}";
            // The floor level where the walk starts: the body centre stands this far over it.
            float land = FloorUnder(new Vector3(startX, 10f, bridge.Z));
            var start = new Vector3(startX, land + RestingHeight + 0.05f, bridge.Z);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Teleport(start, body);
            yield return new WaitForSeconds(1.2f);

            float crossingBegin = Time.realtimeSinceStartup;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(eastward ? Key.D : Key.A));
            float maxVy = 0f, maxBounce = -1f, maxStall = 0f, stall = 0f, lastTrace = 0f;
            float stallAtX = float.NaN, stallAtY = float.NaN, deckY = float.NaN;
            float previousX = body.position.x;
            bool done = false;
            while (Time.realtimeSinceStartup - crossingBegin < LegTimeout)
            {
                yield return new WaitForFixedUpdate();
                var position = body.position;
                float now = Time.realtimeSinceStartup;
                float along = (position.x - previousX) * sign / Time.fixedDeltaTime;
                previousX = position.x;
                if (along < StallSpeed)
                {
                    stall += Time.fixedDeltaTime;
                    if (stall > maxStall)
                    {
                        maxStall = stall;
                        stallAtX = position.x;
                        stallAtY = position.y;
                    }
                }
                else
                    stall = 0f;

                maxVy = Mathf.Max(maxVy, body.linearVelocity.y);
                float gap = position.y - FloorUnder(position) - RestingHeight;
                maxBounce = Mathf.Max(maxBounce, gap);
                if (Mathf.Abs(position.x - (bridge.West + bridge.East) * 0.5f) < 1f)
                    deckY = position.y;
                if (now - lastTrace > 0.5f)
                {
                    lastTrace = now;
                    Debug.Log($"MUSHROOM_BRIDGE_TRACE peer={mine} leg={leg} x={position.x:F2} y={position.y:F3} " +
                        $"vx={body.linearVelocity.x:F2} vy={body.linearVelocity.y:F2} gap={gap:F3}");
                }
                if (position.x < map.min.x || position.x > map.max.x || position.z < map.min.z ||
                    position.z > map.max.z || position.y < map.min.y - 0.5f)
                {
                    problems.Add($"{name}: left the map at {position:F2}");
                    break;
                }
                if ((position.x - endX) * sign >= 0f)
                {
                    done = true;
                    break;
                }
            }
            float took = Time.realtimeSinceStartup - crossingBegin;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Debug.Log(string.Format(CultureInfo.InvariantCulture,
                "MUSHROOM_BRIDGE_LEG peer={0} {1} crossed={2} time={3:F2}s maxStall={4:F2}s (at x={5:F2} y={6:F2}) " +
                "maxRiseSpeed={7:F2} maxBounce={8:F3} deckY={9:F3} bridgeTop={10:F3} land={11:F3}",
                mine, name, done, took, maxStall, stallAtX, stallAtY, maxVy, maxBounce, deckY, bridge.Top, land));
            if (!done)
                problems.Add($"{name}: did not get across (stall at x={stallAtX:F2}, y={stallAtY:F2})");
            if (maxStall > MaxStallSeconds)
                problems.Add($"{name}: stood still {maxStall:F2}s at x={stallAtX:F2}");
            if (maxVy > MaxRiseSpeed)
                problems.Add($"{name}: thrown up at {maxVy:F2} m/s");
            if (maxBounce > MaxBounce)
                problems.Add($"{name}: body left the floor by {maxBounce:F3} m");
        }

        // Obstacles on flat land of the river banks: (name, height or angle, expected to be climbed).
        private IEnumerator Obstacles(int mine, Rigidbody body)
        {
            var settings = body.GetComponent<GroundMovement>().Settings;
            // Each peer builds on its own stretch of the river banks, so no one's test blocks overlap another's walk (the host
            // checks every body against the walls it has itself).
            var lane = new Vector3(mine < 2 ? -20f : 10f, 10f, mine % 2 == 0 ? 12f : -12f);
            float land = FloorUnder(lane);
            float step = settings.MaxStepHeight;
            float slope = settings.MaxSlopeAngle;
            var cases = new (string Name, float Size, bool Ledge, bool Climbs)[]
            {
                ($"ledge {step - 0.05f:F2} m", step - 0.05f, true, true),
                ($"ledge {step + 0.15f:F2} m", step + 0.15f, true, false),
                ($"slope {slope - 10f:F0} deg", slope - 10f, false, true),
                ($"slope {slope + 15f:F0} deg", slope + 15f, false, false),
            };
            foreach (var test in cases)
            {
                var origin = new Vector3(lane.x, land, lane.z);
                var obstacle = test.Ledge ? Ledge(origin + Vector3.right * 2f, test.Size)
                    : Slope(origin + Vector3.right * 2f, test.Size);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                Teleport(origin + Vector3.up * (RestingHeight + 0.05f), body);
                yield return new WaitForSeconds(1f);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D));
                float highest = 0f, farthest = 0f;
                for (float time = 0f; time < 2.2f; time += Time.fixedDeltaTime)
                {
                    yield return new WaitForFixedUpdate();
                    highest = Mathf.Max(highest, body.position.y - RestingHeight - land);
                    farthest = Mathf.Max(farthest, body.position.x - origin.x);
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                // A ledge is climbed when the body stands on top of it, a slope when it gets up past the step height.
                float needed = test.Ledge ? test.Size - 0.03f : step + 0.15f;
                bool climbed = highest >= needed;
                Debug.Log(string.Format(CultureInfo.InvariantCulture,
                    "MUSHROOM_BRIDGE_OBSTACLE peer={0} {1} climbed={2} expected={3} highest={4:F3} farthest={5:F2}",
                    mine, test.Name, climbed, test.Climbs, highest, farthest));
                if (climbed != test.Climbs)
                    problems.Add($"{test.Name}: climbed={climbed}, expected {test.Climbs} (highest {highest:F3} m)");
                Destroy(obstacle);
                yield return null;
            }
        }

        // A block of the given height, 3 m wide, whose near face stands at the origin.
        private static GameObject Ledge(Vector3 origin, float height)
        {
            var block = new GameObject("TestLedge");
            block.transform.position = origin + new Vector3(2f, height * 0.5f, 0f);
            block.AddComponent<BoxCollider>().size = new Vector3(4f, height, 3f);
            Physics.SyncTransforms();
            return block;
        }

        // A plank rising at the given angle, 3 m wide, its low edge at the origin, with a flat block at its top.
        private static GameObject Slope(Vector3 origin, float angle)
        {
            const float length = 4f, thickness = 0.4f;
            float radians = angle * Mathf.Deg2Rad;
            var root = new GameObject("TestSlope");
            var plank = new GameObject("Plank");
            plank.transform.SetParent(root.transform, false);
            var up = new Vector3(-Mathf.Sin(radians), Mathf.Cos(radians), 0f);
            var topCentre = origin + new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f) * (length * 0.5f);
            plank.transform.SetPositionAndRotation(topCentre - up * (thickness * 0.5f), Quaternion.Euler(0f, 0f, angle));
            plank.AddComponent<BoxCollider>().size = new Vector3(length, thickness, 3f);
            // A flat top, level with the plank's upper edge, so the climb ends on something.
            float rise = length * Mathf.Sin(radians);
            var top = new GameObject("Top");
            top.transform.SetParent(root.transform, false);
            top.transform.position = origin + new Vector3(length * Mathf.Cos(radians) + 2f, rise * 0.5f, 0f);
            top.AddComponent<BoxCollider>().size = new Vector3(4f, rise, 3f);
            Physics.SyncTransforms();
            return root;
        }

        // The item boxes stand on the bridges and push players away like anyone else: walk beside them.
        private static float FreeLane(Bridge bridge)
        {
            var boxes = FindObjectsByType<ItemBox>(FindObjectsSortMode.None);
            float best = bridge.Z, bestClearance = -1f;
            float reach = Mathf.Max(0f, bridge.Width * 0.5f - 1f);
            for (float offset = -reach; offset <= reach + 0.001f; offset += 0.25f)
            {
                float clearance = float.PositiveInfinity;
                foreach (var box in boxes)
                {
                    var position = box.transform.position;
                    if (position.x > bridge.West && position.x < bridge.East)
                        clearance = Mathf.Min(clearance, Mathf.Abs(position.z - (bridge.Z + offset)));
                }
                clearance = Mathf.Min(clearance, 1f); // far enough is far enough: stay near the middle
                if (clearance > bestClearance + 0.01f ||
                    (Mathf.Abs(clearance - bestClearance) <= 0.01f && Mathf.Abs(offset) < Mathf.Abs(best - bridge.Z)))
                {
                    bestClearance = clearance;
                    best = bridge.Z + offset;
                }
            }
            return best;
        }

        // Height of the first floor below a point, not counting the walking body itself.
        private float FloorUnder(Vector3 from)
        {
            var body = network.LocalClient.PlayerObject.GetComponent<Rigidbody>();
            int count = Physics.RaycastNonAlloc(from, Vector3.down, hits, 20f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity;
            float y = from.y - 20f;
            for (int index = 0; index < count; index++)
            {
                if (hits[index].collider.attachedRigidbody == body || hits[index].distance >= best ||
                    hits[index].collider.attachedRigidbody != null)
                    continue;
                best = hits[index].distance;
                y = hits[index].point.y;
            }
            return y;
        }

        private static bool FindBridges(List<Bridge> result)
        {
            result.Clear();
            var root = GameObject.Find("BridgeRamps");
            if (root == null)
                return false;
            var west = new List<Collider>();
            var east = new List<Collider>();
            foreach (var collider in root.GetComponentsInChildren<Collider>())
                (collider.name.Contains("West") ? west : east).Add(collider);
            foreach (var w in west.OrderBy(item => item.bounds.center.z))
            {
                var e = east.OrderBy(item => Mathf.Abs(item.bounds.center.z - w.bounds.center.z)).FirstOrDefault();
                if (e == null)
                    continue;
                result.Add(new Bridge
                {
                    West = w.bounds.min.x,
                    East = e.bounds.max.x,
                    Z = w.bounds.center.z,
                    Width = w.bounds.size.z,
                    Top = Mathf.Max(w.bounds.max.y, e.bounds.max.y)
                });
            }
            return result.Count >= 1;
        }

        private bool Find()
        {
            ulong[] ids = network.ConnectedClientsIds.OrderBy(id => id).ToArray();
            if (ids.Length != 4)
                return false;
            var objects = ids.Select(id => network.ConnectedClients[id].PlayerObject).ToArray();
            if (objects.Any(item => item == null))
                return false;
            players = objects.Select(item => item.transform).ToArray();
            return true;
        }

        private void Teleport(Vector3 target, Rigidbody body)
        {
            var player = network.LocalClient.PlayerObject;
            body.linearVelocity = Vector3.zero;
            body.position = target;
            player.GetComponent<OwnerNetworkTransform>()
                .Teleport(target, player.transform.rotation, player.transform.localScale);
        }

        private void OnDestroy()
        {
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
        }

        private void Fail(string message)
        {
            failed = true;
            Debug.LogError("MUSHROOM_SMOKE_FAILED bridge peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
