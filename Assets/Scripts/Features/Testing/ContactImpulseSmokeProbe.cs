#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers, every owner verifies the impulse its own body received.
    /// 1) Players 0 and 1 (0 is the tagger) walk head-on at 4 u/s: opposite pushes of about (1+e)·8/2, and the tag passes to 1.
    /// 2) Player 3 walks into the standing player 2: pushes about (1+e)·4/2 (half of 1), and while the input is held
    ///    the receptions of one pair stay at least the cooldown apart.
    /// 3) Player 0 walks into a fixed box: only player 0 is pushed, with about (1+e)·4; the box stays put.
    /// </summary>
    public sealed class ContactImpulseSmokeProbe : MonoBehaviour
    {
        private const float Speed = MovementSettings.Speed;
        private const float Tolerance = 0.4f;

        private NetworkManager network;
        private ItemBox[] boxes = Array.Empty<ItemBox>();
        private Transform[] players = Array.Empty<Transform>();
        private Keyboard keyboard;
        private SoftSeparationSettings settings;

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
            ulong[] ids = network.ConnectedClientsIds.OrderBy(id => id).ToArray();
            ulong me = network.LocalClientId;
            int mine = Array.IndexOf(ids, me);
            var receiver = players[mine].GetComponent<ContactImpulseReceiver>();
            settings = players[mine].GetComponent<SoftSeparation>().Settings;
            float e = settings.Restitution;
            keyboard = InputSystem.AddDevice<Keyboard>();
            float y = players[0].position.y;

            // Stage everyone far apart so nobody pushes against another one's stale spawn position.
            var staging = new[]
            {
                new Vector3(-19f, y, -8f), new Vector3(19f, y, -8f), new Vector3(19f, y, 8f), new Vector3(-19f, y, 8f)
            };
            Teleport(staging[mine]);
            yield return WaitAt(staging);
            yield return new WaitForSeconds(1f);
            if (network.IsServer)
                FindFirstObjectByType<MatchPlayerStateManager>().SetTagger(players[0].GetComponent<NetworkObject>());
            until = Time.realtimeSinceStartup + 5f;
            while (!players[0].GetComponent<SkillCaster>().IsTagger)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("player 0 never became the tagger.");
                    yield break;
                }
                yield return null;
            }

            // 1) + 2) head-on pair on z = -2, walker and standing player on z = 2.
            var start = new[]
            {
                new Vector3(-18.5f, y, -2f), new Vector3(-15.5f, y, -2f), new Vector3(-21f, y, 2f), new Vector3(-18f, y, 2f)
            };
            Teleport(start[mine]);
            yield return WaitAt(start);
            yield return new WaitForSeconds(0.5f);
            Key key = mine switch { 0 => Key.D, 1 => Key.A, 3 => Key.A, _ => Key.None };
            if (key != Key.None)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));

            var stamps = new List<float>();
            int seen = 0;
            float began = Time.realtimeSinceStartup;
            Vector2 firstDelta = Vector2.zero;
            float window = mine >= 2 ? 3f : 4f;
            bool lastT0 = false, lastT1 = false;
            while (Time.realtimeSinceStartup - began < window)
            {
                bool t0 = players[0].GetComponent<SkillCaster>().IsTagger, t1 = players[1].GetComponent<SkillCaster>().IsTagger;
                if (t0 != lastT0 || t1 != lastT1)
                    Debug.Log($"MUSHROOM_CONTACT_TAG peer={me} t={Time.realtimeSinceStartup - began:F2} tag0={t0} tag1={t1} p0={players[0].position} p1={players[1].position}");
                lastT0 = t0; lastT1 = t1;
                if (receiver.ReceivedCount > seen)
                {
                    if (seen == 0)
                        firstDelta = receiver.LastDelta;
                    seen = receiver.ReceivedCount;
                    stamps.Add(Time.realtimeSinceStartup);
                    if (mine < 2)
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState()); // head-on: one bounce is enough
                }
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());

            float headOn = (1f + e) * 2f * Speed / 2f;
            float walk = (1f + e) * Speed / 2f;
            Debug.Log($"MUSHROOM_CONTACT_IMPULSE peer={me} player={mine} receptions={seen} first={firstDelta} headOn={headOn:F2} walk={walk:F2}");
            if (seen == 0)
            {
                Fail($"1/2: player {mine} never received an impulse.");
                yield break;
            }
            float expected = mine < 2 ? headOn : walk;
            float expectedSign = mine is 0 or 2 ? -1f : 1f; // 0 walks +x, 1 walks -x, 2 is hit from +x, 3 walks -x
            if (Mathf.Sign(firstDelta.x) != expectedSign || Mathf.Abs(firstDelta.y) > 0.01f
                || Mathf.Abs(firstDelta.magnitude - expected) > expected * Tolerance)
            {
                Fail($"1/2: player {mine} got {firstDelta}, expected |{expected:F2}| along {expectedSign}x.");
                yield break;
            }
            for (int index = 1; index < stamps.Count; index++)
            {
                if (stamps[index] - stamps[index - 1] < settings.PairCooldown - 0.1f)
                {
                    Fail($"2: receptions only {stamps[index] - stamps[index - 1]:F2}s apart, cooldown {settings.PairCooldown}.");
                    yield break;
                }
            }

            yield return new WaitForSeconds(1f);
            bool tag0 = players[0].GetComponent<SkillCaster>().IsTagger;
            bool tag1 = players[1].GetComponent<SkillCaster>().IsTagger;
            if (tag0 || !tag1)
            {
                Fail($"tag transfer broke: player0 tagger={tag0}, player1 tagger={tag1}.");
                yield break;
            }
            Debug.Log("MUSHROOM_CONTACT_IMPULSE_TAG_PASSED peer=" + me);

            // 3) player 0 into a fixed box.
            ItemBox box = boxes[1];
            Vector3 boxStart = box.transform.position;
            float side = boxStart.x >= 0f ? -1f : 1f;
            int before = receiver.ReceivedCount;
            if (mine == 0)
                Teleport(new Vector3(boxStart.x + side * 3f, y, boxStart.z));
            until = Time.realtimeSinceStartup + 10f;
            while (Vector3.Distance(Planar(players[0].position), new Vector3(boxStart.x + side * 3f, 0f, boxStart.z)) > 0.5f)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("3: player 0 never reached the box start.");
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSeconds(0.5f);
            if (mine == 0)
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(side < 0f ? Key.D : Key.A));
            began = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - began < 3f)
            {
                if (mine == 0 && receiver.ReceivedCount > before)
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            if (mine == 0)
            {
                Vector2 delta = receiver.LastDelta;
                float boxExpected = (1f + e) * Speed;
                Debug.Log($"MUSHROOM_CONTACT_IMPULSE_BOX peer={me} receptions={receiver.ReceivedCount - before} delta={delta} expected={boxExpected:F2}");
                if (receiver.ReceivedCount == before)
                {
                    Fail("3: player 0 was not pushed by the box.");
                    yield break;
                }
                if (Mathf.Sign(delta.x) != side || Mathf.Abs(delta.magnitude - boxExpected) > boxExpected * Tolerance)
                {
                    Fail($"3: box push {delta}, expected |{boxExpected:F2}| along {side}x.");
                    yield break;
                }
            }
            else if (receiver.ReceivedCount != before)
            {
                Fail($"3: player {mine} got an impulse that belongs to the box contact.");
                yield break;
            }
            if ((box.transform.position - boxStart).sqrMagnitude > 1e-6f)
            {
                Fail("3: the box moved.");
                yield break;
            }

            Debug.Log("MUSHROOM_CONTACT_IMPULSE_PASSED peer=" + me);
            yield return new WaitForSeconds(6f); // keep the host up until the clients verified too
            Application.Quit(0);
        }

        // Replicated positions, not clocks, line the peers up.
        private IEnumerator WaitAt(Vector3[] targets)
        {
            float until = Time.realtimeSinceStartup + 20f;
            var done = new bool[targets.Length];
            while (done.Any(item => !item))
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("players never reached their spots.");
                    yield break;
                }
                for (int index = 0; index < targets.Length; index++)
                    done[index] |= Planar(players[index].position - targets[index]).magnitude < 0.3f;
                yield return null;
            }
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
            Debug.LogError("MUSHROOM_SMOKE_FAILED contact-impulse peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
