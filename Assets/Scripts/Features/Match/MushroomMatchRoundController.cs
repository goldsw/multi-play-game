using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Owns the server-side mushroom fuse, transfer stun, elimination order, and match result.
    /// Kept separate from the existing player contact/state manager.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MushroomMatchRoundController : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float fuseDurationSeconds = 15f;
        [SerializeField, Min(0.01f)] private float transferStunSeconds = 2f;
        [SerializeField] private MovementEffectDefinition transferStunEffect;

        private readonly HashSet<ulong> aliveClientIds = new();
        private readonly List<ulong> eliminationOrder = new();

        private NetworkManager networkManager;
        private SessionNetworkState lobbyState;
        private MatchPlayerStateManager playerStateManager;
        private double fuseEndsAt;
        private ulong lastTaggerClientId;
        private bool hasObservedTagger;
        private bool suppressNextTransferStun;
        private bool initialized;
        private bool finished;

        private void Awake()
        {
            networkManager = FindFirstObjectByType<NetworkManager>();
            lobbyState = FindFirstObjectByType<SessionNetworkState>();
            playerStateManager = GetComponent<MatchPlayerStateManager>();
        }

        private void Update()
        {
            if (finished)
                return;

            if (networkManager == null)
                networkManager = FindFirstObjectByType<NetworkManager>();
            if (lobbyState == null)
                lobbyState = FindFirstObjectByType<SessionNetworkState>();
            if (playerStateManager == null)
                playerStateManager = GetComponent<MatchPlayerStateManager>();

            if (networkManager == null || !networkManager.IsServer || networkManager.ShutdownInProgress ||
                lobbyState == null || !lobbyState.IsSpawned || lobbyState.Status != SessionStatus.Playing ||
                playerStateManager == null)
                return;

            if (!initialized && !InitializeRound())
                return;

            PruneInactivePlayers();
            if (finished)
                return;

            if (aliveClientIds.Count <= 1)
            {
                PublishFinalRanking();
                return;
            }

            var tagger = FindCurrentTagger();
            if (tagger == null)
            {
                AssignTaggerToAlivePlayer();
                return;
            }

            double now = networkManager.ServerTime.Time;
            ObserveTagger(tagger, now);
            if (now >= fuseEndsAt)
                Explode(tagger, now);
        }

        private bool InitializeRound()
        {
            aliveClientIds.Clear();
            foreach (var client in networkManager.ConnectedClients.Values)
            {
                var player = client.PlayerObject;
                if (player == null || !player.IsSpawned || player.gameObject.scene != gameObject.scene)
                    continue;
                if (player.TryGetComponent<CharacterStateMachine>(out var state) && state.IsEliminated)
                    continue;
                aliveClientIds.Add(client.ClientId);
            }

            if (aliveClientIds.Count == 0)
                return false;

            initialized = true;
            if (aliveClientIds.Count == 1)
            {
                PublishFinalRanking();
                return true;
            }

            var tagger = FindCurrentTagger();
            if (tagger != null)
                ObserveTagger(tagger, networkManager.ServerTime.Time);
            return true;
        }

        private void PruneInactivePlayers()
        {
            var removed = new List<ulong>();
            foreach (ulong clientId in aliveClientIds)
            {
                if (!networkManager.ConnectedClients.TryGetValue(clientId, out var client) ||
                    client.PlayerObject == null || !client.PlayerObject.IsSpawned)
                {
                    removed.Add(clientId);
                    continue;
                }

                if (client.PlayerObject.TryGetComponent<CharacterStateMachine>(out var state) && state.IsEliminated)
                    removed.Add(clientId);
            }

            foreach (ulong clientId in removed)
                RecordElimination(clientId);
        }

        private NetworkObject FindCurrentTagger()
        {
            foreach (ulong clientId in aliveClientIds)
            {
                if (!networkManager.ConnectedClients.TryGetValue(clientId, out var client))
                    continue;
                var player = client.PlayerObject;
                if (player != null && player.IsSpawned && player.TryGetComponent<SkillCaster>(out var caster) &&
                    caster.IsTagger)
                    return player;
            }

            return null;
        }

        private void ObserveTagger(NetworkObject tagger, double now)
        {
            ulong currentClientId = tagger.OwnerClientId;
            if (hasObservedTagger && lastTaggerClientId == currentClientId)
                return;

            bool applyStun = hasObservedTagger && !suppressNextTransferStun;
            hasObservedTagger = true;
            lastTaggerClientId = currentClientId;
            suppressNextTransferStun = false;
            fuseEndsAt = now + Mathf.Max(0.1f, fuseDurationSeconds);

            if (applyStun)
                ApplyTransferStun(tagger);
        }

        private void ApplyTransferStun(NetworkObject player)
        {
            if (transferStunEffect == null || player == null ||
                !player.TryGetComponent<EffectManager>(out var effects))
            {
                Debug.LogWarning("Mushroom transfer stun needs an EffectManager and a MovementEffectDefinition in the scene.", this);
                return;
            }

            var request = new EffectRequest(
                transferStunEffect,
                sourcePlayerId: player.NetworkObjectId,
                durationSeconds: Mathf.Max(0.01f, transferStunSeconds));
            if (!effects.TryEnqueue(request))
                Debug.LogWarning("The mushroom transfer stun effect could not be applied.", player);
        }

        private void Explode(NetworkObject tagger, double now)
        {
            if (tagger == null || !tagger.IsSpawned || !playerStateManager.Eliminate(tagger))
                return;

            RecordElimination(tagger.OwnerClientId);
            hasObservedTagger = false;

            if (aliveClientIds.Count <= 1)
            {
                PublishFinalRanking();
                return;
            }

            var nextTagger = PickAlivePlayer();
            if (nextTagger == null || !playerStateManager.SetTagger(nextTagger))
                return;

            suppressNextTransferStun = true;
            ObserveTagger(nextTagger, now);
        }

        private void AssignTaggerToAlivePlayer()
        {
            var nextTagger = PickAlivePlayer();
            if (nextTagger == null || !playerStateManager.SetTagger(nextTagger))
                return;

            suppressNextTransferStun = true;
            ObserveTagger(nextTagger, networkManager.ServerTime.Time);
        }

        private NetworkObject PickAlivePlayer()
        {
            if (aliveClientIds.Count == 0)
                return null;

            var candidates = new List<NetworkObject>(aliveClientIds.Count);
            foreach (ulong clientId in aliveClientIds)
            {
                if (!networkManager.ConnectedClients.TryGetValue(clientId, out var client))
                    continue;
                var player = client.PlayerObject;
                if (player != null && player.IsSpawned)
                    candidates.Add(player);
            }

            return candidates.Count > 0 ? candidates[Random.Range(0, candidates.Count)] : null;
        }

        private void RecordElimination(ulong clientId)
        {
            if (!aliveClientIds.Remove(clientId))
                return;
            eliminationOrder.Add(clientId);
        }

        private void PublishFinalRanking()
        {
            if (finished)
                return;

            finished = true;
            var orderedClientIds = new List<ulong>(aliveClientIds.Count + eliminationOrder.Count);
            foreach (ulong winnerId in aliveClientIds)
                orderedClientIds.Add(winnerId);
            for (int index = eliminationOrder.Count - 1; index >= 0; index--)
            {
                ulong eliminatedId = eliminationOrder[index];
                if (!orderedClientIds.Contains(eliminatedId))
                    orderedClientIds.Add(eliminatedId);
            }

            if (orderedClientIds.Count == 0)
            {
                Debug.LogWarning("The mushroom match ended without a connected player to receive a result.", this);
                return;
            }

            var broadcasters = FindObjectsByType<MushroomMatchResultBroadcaster>(FindObjectsSortMode.None);
            foreach (var broadcaster in broadcasters)
            {
                if (broadcaster != null && broadcaster.IsSpawned && broadcaster.IsServer &&
                    broadcaster.PublishFinalRanking(orderedClientIds.ToArray()))
                    return;
            }

            Debug.LogError("No spawned MushroomMatchResultBroadcaster was found on a player object.", this);
        }
    }
}
