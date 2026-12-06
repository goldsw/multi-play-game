#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers, the map's boundary must hold. Round 1: every player walks straight at one of the four edges; round 2:
    /// diagonally into the four corners. Held input for several seconds, then every peer checks that all players are
    /// still on the map (inside the ground's footprint, not fallen below it) and that they did get to the edge.
    /// </summary>
    public sealed class BoundarySmokeProbe : MonoBehaviour
    {
        private const float WalkSeconds = 5f;
        private const float LandMargin = 7f; // starts this far from the edge: on the banks, clear of the river

        private NetworkManager network;
        private Transform[] players = Array.Empty<Transform>();
        private Keyboard keyboard;
        private Bounds map;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(4f); // after the start position probe has looked
            float until = Time.realtimeSinceStartup + 10f;
            var ground = GameObject.Find("MAP")?.transform.Find("Ground")?.GetComponent<Collider>();
            while (ground == null || !Find())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("expected the MAP ground and 4 players.");
                    yield break;
                }
                ground ??= GameObject.Find("MAP")?.transform.Find("Ground")?.GetComponent<Collider>();
                yield return null;
            }
            map = ground.bounds;
            ulong[] ids = network.ConnectedClientsIds.OrderBy(id => id).ToArray();
            int mine = Array.IndexOf(ids, network.LocalClientId);
            // Rendering test windows share one desktop; without this the unfocused ones drop the simulated key presses.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            keyboard = InputSystem.AddDevice<Keyboard>();
            float y = players[0].position.y;
            float east = map.max.x - LandMargin, west = map.min.x + LandMargin;
            float north = map.max.z - 4f, south = map.min.z + 4f;

            // Each start is on a river bank, so the walk to the edge is free of the river blockers.
            var straight = new (Vector3 Start, Key[] Keys, Vector3 Edge)[]
            {
                (new Vector3(-15f, y, north - 3f), new[] { Key.W }, new Vector3(-15f, 0f, map.max.z)),
                (new Vector3(15f, y, south + 3f), new[] { Key.S }, new Vector3(15f, 0f, map.min.z)),
                (new Vector3(east, y, 0f), new[] { Key.D }, new Vector3(map.max.x, 0f, 0f)),
                (new Vector3(west, y, 0f), new[] { Key.A }, new Vector3(map.min.x, 0f, 0f)),
            };
            var corners = new (Vector3 Start, Key[] Keys, Vector3 Edge)[]
            {
                (new Vector3(east, y, north - 3f), new[] { Key.W, Key.D }, new Vector3(map.max.x, 0f, map.max.z)),
                (new Vector3(west, y, south + 3f), new[] { Key.S, Key.A }, new Vector3(map.min.x, 0f, map.min.z)),
                (new Vector3(west, y, north - 3f), new[] { Key.W, Key.A }, new Vector3(map.min.x, 0f, map.max.z)),
                (new Vector3(east, y, south + 3f), new[] { Key.S, Key.D }, new Vector3(map.max.x, 0f, map.min.z)),
            };
            foreach (var round in new[] { straight, corners })
            {
                yield return Walk(round, mine, round == straight ? "edge" : "corner");
                if (failedAlready)
                    yield break;
            }

            Debug.Log($"MUSHROOM_BOUNDARY_PASSED peer={network.LocalClientId} edges and corners held");
            yield return new WaitForSeconds(6f); // keep the host up until the clients verified too
            Application.Quit(0);
        }

        private bool failedAlready;

        private IEnumerator Walk((Vector3 Start, Key[] Keys, Vector3 Edge)[] round, int mine, string roundName)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Teleport(round[mine].Start);
            float until = Time.realtimeSinceStartup + 20f;
            while (round.Select((item, index) => Planar(players[index].position - item.Start).magnitude).Any(d => d > 0.4f))
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("players never reached their start spots.");
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(round[mine].Keys));
            yield return new WaitForSeconds(WalkSeconds);
            yield return Shoot(roundName, mine);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(1f);

            for (int index = 0; index < round.Length; index++)
            {
                Vector3 position = players[index].position;
                if (position.x < map.min.x || position.x > map.max.x || position.z < map.min.z || position.z > map.max.z ||
                    position.y < map.min.y - 0.5f)
                {
                    Fail($"player {index} left the map at {position:F2} (map x {map.min.x:F1}..{map.max.x:F1}, " +
                        $"z {map.min.z:F1}..{map.max.z:F1}).");
                    yield break;
                }
                // Walking for five seconds covers 20 m, far more than the start distance: the player must stand at the
                // wall now, not somewhere short of it.
                var edge = round[index].Edge;
                float reach = round[index].Keys.Contains(Key.W) || round[index].Keys.Contains(Key.S)
                    ? Mathf.Abs(position.z - edge.z) : Mathf.Abs(position.x - edge.x);
                if (reach > 3f)
                {
                    Fail($"player {index} stopped {reach:F2} short of the edge at {position:F2}.");
                    yield break;
                }
            }
        }

        // Optional --smoke-boundary-shot <dir> (rendering mode): every peer saves its view while pressed against the wall.
        private static IEnumerator Shoot(string roundName, int mine)
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--smoke-boundary-shot");
            if (at < 0 || at + 1 >= arguments.Length)
                yield break;
            Directory.CreateDirectory(arguments[at + 1]);
            ScreenCapture.CaptureScreenshot(Path.Combine(arguments[at + 1], $"boundary_{roundName}_{mine}.png"));
            yield return null;
            yield return null;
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

        private static Vector3 Planar(Vector3 value) => new(value.x, 0f, value.z);

        private void Teleport(Vector3 target)
        {
            var player = network.LocalClient.PlayerObject;
            var body = player.GetComponent<Rigidbody>();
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
            failedAlready = true;
            Debug.LogError("MUSHROOM_SMOKE_FAILED boundary peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
