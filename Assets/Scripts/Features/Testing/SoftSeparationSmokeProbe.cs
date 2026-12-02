#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers. Anchored on the replicated box timer so every peer shares one schedule:
    /// A) players 0 and 1 are dropped 0.5 apart in the arena centre (circles overlap, outside the host safety net) and must push apart to
    ///    the circle sum without oscillating or running away;
    /// B) player 2 is dropped on top of box 1 and must be pushed out while the box stays put;
    /// C) player 3 walks into box 2 and must be held at the circle instead of passing through.
    /// Every peer verifies the replicated result.
    /// </summary>
    public sealed class SoftSeparationSmokeProbe : MonoBehaviour
    {
        private const float Settle = 3.5f;
        private const float Window = 1.5f;
        private const float Tolerance = 0.97f;

        private NetworkManager network;
        private ItemBox[] boxes = Array.Empty<ItemBox>();
        private Transform[] players = Array.Empty<Transform>();
        private Vector3[] start = Array.Empty<Vector3>();
        private Vector3[] windowMin = Array.Empty<Vector3>();
        private Vector3[] windowMax = Array.Empty<Vector3>();
        private float maxTravel;
        private Keyboard keyboard;
        private bool failed;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!Find())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("expected 4 players and 4 boxes.");
                    yield break;
                }
                yield return null;
            }
            while (boxes.Any(box => box.OpenAt <= 0d))
                yield return null;

            ulong[] ids = network.ConnectedClientsIds.OrderBy(id => id).ToArray();
            ulong me = network.LocalClientId;
            double t0 = boxes.Max(box => box.OpenAt) - 6d;
            while (network.ServerTime.Time < t0)
                yield return null;

            var boxPositions = boxes.Select(box => box.transform.position).ToArray();
            float y = players[0].position.y;
            // Stage everyone far apart first, so no peer pushes against another one's stale (spawn) position.
            var staging = new[]
            {
                new Vector3(-7f, y, -5.5f), new Vector3(7f, y, -5.5f), new Vector3(7f, y, 5.5f), new Vector3(-7f, y, 5.5f)
            };
            for (int index = 0; index < 4; index++)
            {
                if (me == ids[index])
                    Teleport(staging[index]);
            }
            // Replicated positions, not clocks, line the peers up: go on once everyone is seen at their staging spot.
            until = Time.realtimeSinceStartup + 20f;
            var seen = new bool[4];
            while (seen.Any(done => !done))
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("players never reached their staging spots.");
                    yield break;
                }
                for (int index = 0; index < 4; index++)
                    seen[index] |= Planar(players[index].position - staging[index]).magnitude < 0.3f;
                yield return null;
            }

            yield return new WaitForSeconds(1f); // lets slower peers see this one staged before it moves on

            var targets = new[]
            {
                new Vector3(-0.25f, y, -1f), new Vector3(0.25f, y, -1f),
                new Vector3(boxPositions[0].x, y, boxPositions[0].z + 0.3f), new Vector3(2.5f, y, 0f)
            };
            for (int index = 0; index < 4; index++)
            {
                if (me == ids[index])
                    Teleport(targets[index]);
            }
            if (me == ids[3])
            {
                keyboard = InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.D)); // toward box 2 at x = +5.5
            }
            yield return null;
            start = (Vector3[])targets.Clone(); // replicated positions lag the teleport by a few frames
            windowMin = (Vector3[])start.Clone();
            windowMax = (Vector3[])start.Clone();

            float began = Time.realtimeSinceStartup;
            int lastLogged = -1;
            Debug.Log("MUSHROOM_SOFT_SEPARATION_TRACE before " + string.Join(" ", players.Select(p => p.position.ToString("F2"))));
            while (Time.realtimeSinceStartup - began < Settle + Window)
            {
                float elapsed = Time.realtimeSinceStartup - began;
                if (me == ids[0] && Mathf.FloorToInt(elapsed * 4f) != lastLogged)
                {
                    lastLogged = Mathf.FloorToInt(elapsed * 4f);
                    Debug.Log("MUSHROOM_SOFT_SEPARATION_TRACE " + elapsed.ToString("F2") + " " + string.Join(" ", players.Select(p => p.position.ToString("F2"))));
                }
                for (int index = 0; index < 4; index++)
                {
                    Vector3 position = players[index].position;
                    if (elapsed > 0.6f) // replicated teleports land within a few frames
                        maxTravel = Mathf.Max(maxTravel, Planar(position - start[index]).magnitude);
                    if (elapsed < Settle)
                        continue;
                    if (elapsed - Time.deltaTime < Settle)
                        windowMin[index] = windowMax[index] = position;
                    windowMin[index] = Vector3.Min(windowMin[index], position);
                    windowMax[index] = Vector3.Max(windowMax[index], position);
                }
                yield return null;
            }

            Vector3[] end = players.Select(player => player.position).ToArray();
            Debug.Log("MUSHROOM_SOFT_SEPARATION_ENDS peer=" + me + " " + string.Join(" ", end.Select(p => p.ToString("F2"))));
            float playerSum = 0.8f;
            float boxSum = 0.85f;
            float pairDistance = Planar(end[0] - end[1]).magnitude;
            float startPair = Planar(start[0] - start[1]).magnitude;
            if (pairDistance < playerSum * Tolerance)
            {
                Fail($"A: pair ended {pairDistance:F3} apart, needs {playerSum * Tolerance:F3} (started {startPair:F2}).");
                yield break;
            }
            if (Vector3.Dot(end[0] - start[0], start[0] - start[1]) <= 0f ||
                Vector3.Dot(end[1] - start[1], start[1] - start[0]) <= 0f)
            {
                Fail("A: players did not move in opposite directions.");
                yield break;
            }
            float boxDistance = Planar(end[2] - boxPositions[0]).magnitude;
            if (boxDistance < boxSum * Tolerance)
            {
                Fail($"B: player 2 ended {boxDistance:F3} from the box, needs {boxSum * Tolerance:F3}.");
                yield break;
            }
            float walkerDistance = Planar(end[3] - boxPositions[1]).magnitude;
            if (walkerDistance < 0.55f || walkerDistance > boxSum + 0.1f)
            {
                Fail($"C: walker is {walkerDistance:F3} from the box, expected 0.55..{boxSum + 0.1f:F2}.");
                yield break;
            }
            for (int index = 0; index < boxes.Length; index++)
            {
                if ((boxes[index].transform.position - boxPositions[index]).sqrMagnitude > 1e-6f)
                {
                    Fail(boxes[index].name + " moved.");
                    yield break;
                }
            }
            for (int index = 0; index < 4; index++)
            {
                Vector3 range = windowMax[index] - windowMin[index];
                if (Planar(range).magnitude > 0.08f)
                {
                    Fail($"player {index} still moving at the end: range {Planar(range).magnitude:F3} over {Window}s (oscillation).");
                    yield break;
                }
            }
            if (maxTravel > 3f)
            {
                Fail($"a body travelled {maxTravel:F2} (runaway).");
                yield break;
            }

            Debug.Log($"MUSHROOM_SOFT_SEPARATION_PASSED peer={me} pair={pairDistance:F3} box={boxDistance:F3} " +
                $"walker={walkerDistance:F3} maxTravel={maxTravel:F2}");
            if (keyboard != null)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return DriveIntoEachOther(ids, me);
            if (failed)
                yield break;
            Debug.Log("MUSHROOM_SOFT_SEPARATION_DRIVE_PASSED peer=" + me);
            yield return new WaitForSeconds(6f); // keep the host up until clients verified too
            Application.Quit(0);
        }


        // D) players 0 and 1 hold input straight at each other. The old host sweep froze both at the first contact;
        // now the circles must hold them apart while they keep answering input, and the host must not rewind anyone.
        private IEnumerator DriveIntoEachOther(ulong[] ids, ulong me)
        {
            yield return new WaitForSeconds(10f); // slower peers are still inside their own A-C windows
            float y = players[0].position.y;
            var spots = new[] { new Vector3(-2f, y, 3f), new Vector3(2f, y, 3f) };
            uint sequenceBefore = 0;
            bool driver = me == ids[0] || me == ids[1];
            if (driver)
            {
                int index = me == ids[0] ? 0 : 1;
                Teleport(spots[index]);
                keyboard ??= InputSystem.AddDevice<Keyboard>();
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(index == 0 ? Key.D : Key.A));
            }

            float until = Time.realtimeSinceStartup + 15f;
            while (Planar(players[0].position - spots[0]).magnitude > 0.5f ||
                   Planar(players[1].position - spots[1]).magnitude > 0.5f)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("D: drivers never reached their start spots.");
                    yield break;
                }
                yield return null;
            }

            float began = Time.realtimeSinceStartup;
            if (driver)
                sequenceBefore = players[me == ids[0] ? 0 : 1].GetComponent<PlayerPositionCorrection>().LastAppliedSequence;
            float minDistance = float.MaxValue;
            while (Time.realtimeSinceStartup - began < 3f)
            {
                minDistance = Mathf.Min(minDistance, Planar(players[0].position - players[1].position).magnitude);
                yield return null;
            }
            Vector3 heldA = players[0].position;
            Vector3 heldB = players[1].position;
            float heldDistance = Planar(heldA - heldB).magnitude;
            if (driver)
            {
                int index = me == ids[0] ? 0 : 1;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(index == 0 ? Key.A : Key.D));
                uint sequence = players[index].GetComponent<PlayerPositionCorrection>().LastAppliedSequence;
                if (sequence != sequenceBefore)
                    Debug.LogWarning($"MUSHROOM_SOFT_SEPARATION_CORRECTED peer={me} min={minDistance:F3} held={heldDistance:F3}");
            }
            yield return new WaitForSeconds(1.5f);
            float opened = Planar(players[0].position - players[1].position).magnitude;
            if (driver)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Debug.Log($"MUSHROOM_SOFT_SEPARATION_DRIVE peer={me} min={minDistance:F3} held={heldDistance:F3} opened={opened:F3}");
            if (minDistance < 0.3f)
                Fail($"D: pushing into each other reached depth {minDistance:F3} (< 0.3).");
            else if (heldDistance < 0.55f || heldDistance > 1.0f)
                Fail($"D: held distance {heldDistance:F3} outside 0.55..1.0.");
            else if (opened < heldDistance + 2.5f)
                Fail($"D: players did not answer the reversed input (distance {heldDistance:F2} -> {opened:F2}).");
        }
        private bool Find()
        {
            boxes = FindObjectsByType<ItemBox>(FindObjectsSortMode.None)
                .OrderBy(box => box.name, StringComparer.Ordinal).ToArray();
            ulong[] ids = network.ConnectedClientsIds.OrderBy(id => id).ToArray();
            if (boxes.Length < 4 || !boxes.All(box => box.IsSpawned) || ids.Length != 4)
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
            failed = true;
            Debug.LogError("MUSHROOM_SMOKE_FAILED soft-separation peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
