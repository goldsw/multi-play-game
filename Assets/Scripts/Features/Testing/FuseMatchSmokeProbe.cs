#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers (--smoke-fuse-match). The host drives only its own player and lets the real fuse run:
    /// 1) the host passes the bomb to guest A by touch: the fuse keeps its time, A is stunned, no pass back; A explodes.
    /// 2) the host's fuse is made due in the same tick as it touches guest B: the host explodes, the touch does not count.
    /// 3) the two guests are left alone: one explodes, the other wins, and every peer reaches the Result scene.
    /// </summary>
    public sealed class FuseMatchSmokeProbe : MonoBehaviour
    {
        private static readonly Vector3 Corner = new(-7f, 0f, -5.5f);

        private NetworkManager network;
        private SessionNetworkState state;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            state = FindFirstObjectByType<SessionNetworkState>();
            if (network.IsServer)
                yield return DriveHost();

            var results = FindFirstObjectByType<MatchResultStore>();
            bool announced = false;
            yield return Wait("the Result scene", 80f, () =>
            {
                announced |= state.Winner.IsActive;
                return results.IsReady && results.Entries.Count == LobbySettings.PlayerCount &&
                    SceneManager.GetSceneByName(ResultSceneLoader.SceneName).isLoaded &&
                    !SceneManager.GetSceneByName(InGameSceneLoader.SceneName).isLoaded;
            });
            string entries = string.Join(",", results.Entries.Select(e => $"{e.ClientId}/{e.CharacterId}/{e.Rank}"));
            if (!announced || !results.Entries.Select(e => e.Rank).SequenceEqual(new[] { 1, 2, 3, 4 }) ||
                results.Entries[2].ClientId != NetworkManager.ServerClientId)
            {
                Fail($"unexpected result {entries}; winner announced={announced}.");
                yield break;
            }
            Debug.Log($"MUSHROOM_FUSE_PASSED peer={network.LocalClientId} entries={entries}");
            yield return new WaitForSeconds(network.IsServer ? 6f : 1f); // the host stays until clients have verified
            Application.Quit(0);
        }

        private IEnumerator DriveHost()
        {
            var match = FindFirstObjectByType<MatchPlayerStateManager>();
            var fuse = FindFirstObjectByType<MushroomMatchRoundController>();
            if (fuse == null || !fuse.isActiveAndEnabled)
            {
                Fail("the InGame scene has no active fuse.");
                yield break;
            }
            var host = network.LocalClient.PlayerObject;
            var guests = network.ConnectedClientsList.Where(client => client.ClientId != NetworkManager.ServerClientId)
                .OrderBy(client => client.ClientId).Select(client => client.PlayerObject).ToArray();
            double started = network.ServerTime.Time;
            double firstFuse = fuse.ExplodesAt;
            if (Taggers().Length != 1 || Math.Abs(firstFuse - started - fuse.FuseSeconds) > 1.5d)
            {
                Fail($"start: taggers={Taggers().Length}, fuse ends in {firstFuse - started:F2}s.");
                yield break;
            }
            Debug.Log($"MUSHROOM_FUSE_STEP start: tagger={Taggers()[0].OwnerClientId} fuse ends in {firstFuse - started:F2}s");

            // 1) pass by touch
            yield return new WaitForSeconds(1f);
            Teleport(host, Corner);
            yield return new WaitForSeconds(1f);
            var first = guests[0];
            match.SetTagger(host);
            yield return new WaitForSeconds(0.5f);
            Teleport(host, Beside(first));
            yield return Wait("the pass to guest A", 2f, () => IsTagger(first));
            double passedAt = network.ServerTime.Time;
            yield return new WaitForSeconds(0.5f);
            if (!IsStunned(first) || IsStunned(host) || fuse.ExplodesAt != firstFuse)
            {
                Fail($"pass: stunned A={IsStunned(first)} host={IsStunned(host)}, fuse moved {fuse.ExplodesAt - firstFuse:F2}s.");
                yield break;
            }
            while (network.ServerTime.Time < passedAt + fuse.TransferStunSeconds + 1d)
            {
                Teleport(host, Beside(first)); // keep touching through and past the stun
                yield return null;
            }
            if (!IsTagger(first) || IsStunned(first))
            {
                Fail($"after the stun: A tagger={IsTagger(first)} stunned={IsStunned(first)}.");
                yield break;
            }
            Debug.Log("MUSHROOM_FUSE_STEP pass: A stunned, fuse kept, held touch did not pass back");
            Teleport(host, Corner);
            yield return Wait("guest A exploding", fuse.FuseSeconds, () => IsOut(first));
            double exploded = network.ServerTime.Time;
            if (!VerifyExplosion("first explosion", first, 4, exploded - firstFuse, fuse))
                yield break;

            // 2) explosion and touch in the same tick
            yield return new WaitForSeconds(1f);
            var second = guests[1];
            match.SetTagger(host);
            yield return new WaitForSeconds(1f);
            fuse.Light(network.ServerTime.Time - fuse.FuseSeconds);
            Teleport(host, Beside(second));
            bool touching = host.GetComponent<Collider>().bounds.Intersects(second.GetComponent<Collider>().bounds);
            yield return new WaitForFixedUpdate();
            yield return null;
            if (!touching || !IsOut(host) || IsOut(second))
            {
                Fail($"same tick: touching={touching}, host out={IsOut(host)}, B out={IsOut(second)}.");
                yield break;
            }
            exploded = network.ServerTime.Time;
            if (!VerifyExplosion("same-tick explosion", host, 3, 0d, fuse))
                yield break;

            // 3) the last two on their own
            double lastFuse = fuse.ExplodesAt;
            yield return Wait("the last explosion", fuse.FuseSeconds + 2f, () => state.Winner.IsActive);
            double late = network.ServerTime.Time - lastFuse;
            var survivors = guests.Where(player => !IsOut(player)).ToArray();
            if (Math.Abs(late) > 0.5d || survivors.Length != 1 || state.Winner.ClientId != survivors[0].OwnerClientId ||
                state.Status != SessionStatus.Playing)
            {
                Fail($"last explosion {late:F2}s off, survivors={survivors.Length}, winner={state.Winner.ClientId}.");
                yield break;
            }
            Debug.Log($"MUSHROOM_FUSE_STEP last explosion on time ({late:F2}s); winner={state.Winner.ClientId}");
        }

        private bool VerifyExplosion(string step, NetworkObject victim, int rank, double late,
            MushroomMatchRoundController fuse)
        {
            var taggers = Taggers();
            double remaining = fuse.ExplodesAt - network.ServerTime.Time;
            int actual = victim.GetComponent<CharacterStateMachine>().Elimination.Rank;
            if (Math.Abs(late) > 0.5d || actual != rank || state.Status != SessionStatus.Playing ||
                state.Winner.IsActive || taggers.Length != 1 || IsStunned(taggers[0]) ||
                Math.Abs(remaining - fuse.FuseSeconds) > 0.5d)
            {
                Fail($"{step}: {late:F2}s off, rank={actual}, taggers={taggers.Length}, new fuse {remaining:F2}s.");
                return false;
            }
            Debug.Log($"MUSHROOM_FUSE_STEP {step}: client {victim.OwnerClientId} out with rank {rank} ({late:F2}s off); " +
                      $"new tagger={taggers[0].OwnerClientId}, new fuse {remaining:F2}s");
            return true;
        }

        private NetworkObject[] Taggers() => network.ConnectedClientsList.Select(client => client.PlayerObject)
            .Where(player => IsTagger(player) && !IsOut(player)).ToArray();

        private static bool IsTagger(NetworkObject player) => player.GetComponent<SkillCaster>().IsTagger;
        private static bool IsOut(NetworkObject player) => player.GetComponent<CharacterStateMachine>().IsEliminated;
        private static bool IsStunned(NetworkObject player) =>
            (player.GetComponent<CharacterStateMachine>().Effects & CharacterEffects.Stunned) != 0;

        private static Vector3 Beside(NetworkObject other) => other.transform.position +
            new Vector3(other.transform.position.x > 0f ? -0.95f : 0.95f, 0f, 0f);

        private static void Teleport(NetworkObject player, Vector3 target)
        {
            target.y = player.transform.position.y;
            var body = player.GetComponent<Rigidbody>();
            body.linearVelocity = Vector3.zero;
            body.position = target;
            player.GetComponent<OwnerNetworkTransform>()
                .Teleport(target, player.transform.rotation, player.transform.localScale);
            Physics.SyncTransforms();
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("timed out waiting for " + what);
                    StopAllCoroutines();
                    yield break;
                }
                yield return null;
            }
        }

        private void Fail(string message)
        {
            Debug.LogError("MUSHROOM_SMOKE_FAILED fuse peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
