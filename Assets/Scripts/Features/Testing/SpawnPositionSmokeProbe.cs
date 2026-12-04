#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Every peer, right after the match starts: all players must stand on a spawn point, each on a different one,
    /// and none at the arena origin.
    /// </summary>
    public sealed class SpawnPositionSmokeProbe : MonoBehaviour
    {
        private const float SettleSeconds = 1.5f; // lets the owners' first transform states reach every peer
        private const float OnPoint = 0.5f;

        private NetworkManager network;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return new WaitForSeconds(SettleSeconds);
            var spawner = FindFirstObjectByType<NetworkPlayerSpawner>();
            var players = network.SpawnManager.SpawnedObjectsList.Where(item => item.IsPlayerObject)
                .OrderBy(item => item.OwnerClientId).ToArray();
            var state = FindFirstObjectByType<SessionNetworkState>();
            if (state != null && state.IsSpawned && state.PlayerCount < LobbySettings.PlayerCount)
            {
                Debug.Log($"MUSHROOM_SPAWN_SKIPPED peer={network.LocalClientId} a player already left the match.");
                yield break;
            }
            if (spawner == null || players.Length != LobbySettings.PlayerCount)
            {
                Fail($"expected a spawner and {LobbySettings.PlayerCount} players, found {players.Length}.");
                yield break;
            }

            var taken = new HashSet<int>();
            var report = string.Join(" ", players.Select(p => p.OwnerClientId + ":" + p.transform.position.ToString("F2")));
            foreach (var player in players)
            {
                Vector2 position = Planar(player.transform.position);
                if (position.magnitude < OnPoint)
                {
                    Fail($"client {player.OwnerClientId} started at the origin. {report}");
                    yield break;
                }
                int point = -1;
                for (int index = 0; index < spawner.SpawnPoints.Count; index++)
                {
                    if (Vector2.Distance(position, Planar(spawner.SpawnPoints[index].position)) < OnPoint)
                        point = index;
                }
                if (point < 0 || !taken.Add(point))
                {
                    Fail($"client {player.OwnerClientId} is not on its own spawn point. {report}");
                    yield break;
                }
            }
            Debug.Log($"MUSHROOM_SPAWN_PASSED peer={network.LocalClientId} {report}");
        }

        private static Vector2 Planar(Vector3 value) => new(value.x, value.z);

        private void Fail(string message)
        {
            Debug.LogError($"MUSHROOM_SMOKE_FAILED spawn-position peer={network.LocalClientId} {message}");
            Application.Quit(1);
        }
    }
}
#endif
