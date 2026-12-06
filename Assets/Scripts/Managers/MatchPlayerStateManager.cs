using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class MatchPlayerStateManager : MonoBehaviour
    {
        private const double EliminationPresentationSeconds = 2d;
        private SkillCaster tagger;
        private readonly List<NetworkObject> participants = new();
        // Outlives the player objects, so someone who left keeps a place in the ranking. Rank 0 = still in.
        private readonly List<MatchResultEntry> roster = new();
        private readonly HashSet<ulong> contacts = new();
        private NetworkManager network;
        private SessionNetworkState sessionState;
        private MushroomMatchRoundController fuse;
        private bool matchEnded;

        // Host only. Raised once with the final ranking when the match is ended.
        public event Action<IReadOnlyList<MatchResultEntry>> MatchEnded;

        public void Begin(NetworkManager manager, IReadOnlyList<ulong> playerIds, SessionNetworkState state = null)
        {
            if (!manager.IsServer)
                return;

            network = manager;
            sessionState = state;
            fuse = GetComponent<MushroomMatchRoundController>();
            matchEnded = false;
            participants.Clear();
            roster.Clear();
            var lobbySlots = sessionState != null && sessionState.IsSpawned ? sessionState.GetSlots() : Array.Empty<LobbySlotData>();
            foreach (ulong clientId in playerIds)
            {
                if (!manager.ConnectedClients.TryGetValue(clientId, out var client) || client.PlayerObject == null)
                    continue;
                participants.Add(client.PlayerObject);
                int slot = Array.FindIndex(lobbySlots, entry => entry.Occupied && entry.ClientId == clientId);
                int characterId = slot >= 0 ? lobbySlots[slot].CharacterId : LobbySettings.DefaultCharacterId;
                var skinId = slot >= 0 ? lobbySlots[slot].SkinId : default;
                roster.Add(new MatchResultEntry(clientId, characterId, 0, skinId));
            }
            if (participants.Count > 1)
                AssignCarrier(participants);
        }

        public bool SetTagger(NetworkObject player)
        {
            if (player == null || !player.IsSpawned || !player.IsPlayerObject ||
                player.gameObject.scene != gameObject.scene ||
                !player.TryGetComponent<SkillCaster>(out var next) ||
                !player.TryGetComponent<CharacterStateMachine>(out var state) || !state.IsServer || state.IsEliminated)
                return false;

            if (next == tagger)
                return true;

            ClearTagger();
            tagger = next;
            tagger.SetTagger(true);
            RecordContacts(tagger.NetworkObject);
            return true;
        }

        public void ClearTagger()
        {
            if (tagger != null && tagger.IsServer && tagger.IsSpawned)
                tagger.SetTagger(false);
            tagger = null;
            contacts.Clear();
        }

        // Host only. Puts a player out and carries the match on: the last survivor wins, and if the tagger went
        // out, one of the others takes over with a new fuse.
        public bool Eliminate(NetworkObject player)
        {
            bool carriedTag = tagger != null && player != null && tagger.NetworkObject == player;
            if (!TakeOut(player))
                return false;
            ContinueMatch(carriedTag);
            return true;
        }

        private bool TakeOut(NetworkObject player)
        {
            if (network == null || !network.IsServer || matchEnded || player == null || !participants.Contains(player) ||
                !player.IsSpawned || !player.IsPlayerObject ||
                player.gameObject.scene != gameObject.scene ||
                !player.TryGetComponent<CharacterStateMachine>(out var state) || !state.IsServer || state.IsEliminated)
                return false;

            if (tagger != null && tagger.NetworkObject == player)
                ClearTagger();

            int rank = AlivePlayers().Count;
            RecordRank(player.OwnerClientId, rank);
            state.SetEliminated(new EliminationResult(rank, network.ServerTime.Time + EliminationPresentationSeconds));
            GetComponent<EffectObjectManager>()?.DespawnOwned(player.OwnerClientId);
            return true;
        }

        // Host only. A participant who disconnected is out at once and the others play on. Netcode has already
        // despawned that player object, so this works from the client id.
        public bool Withdraw(ulong clientId)
        {
            if (network == null || !network.IsServer || network.ShutdownInProgress || matchEnded)
                return false;

            int index = roster.FindIndex(entry => entry.ClientId == clientId);
            if (index < 0)
                return false;

            bool carriedTag = !ReferenceEquals(tagger, null) &&
                (tagger == null || !tagger.IsSpawned || tagger.OwnerClientId == clientId);
            participants.RemoveAll(player => player == null || !player.IsSpawned || player.OwnerClientId == clientId);
            var alive = AlivePlayers();
            if (roster[index].Rank == 0)
                RecordRank(clientId, alive.Count + 1);
            if (carriedTag)
                ClearTagger();
            GetComponent<EffectObjectManager>()?.DespawnOwned(clientId);
            ContinueMatch(carriedTag);
            return true;
        }

        private void ContinueMatch(bool carriedTag)
        {
            var alive = AlivePlayers();
            if (alive.Count == 1)
                EndMatchByExplosion();
            else if (alive.Count == 0)
                PublishResults();
            else if (carriedTag)
                AssignCarrier(alive);
        }

        // The match picks the tagger itself (not by touch), so the fuse starts over.
        private void AssignCarrier(List<NetworkObject> candidates)
        {
            if (SetTagger(candidates[UnityEngine.Random.Range(0, candidates.Count)]) && fuse != null)
                fuse.Light(network.ServerTime.Time);
        }

        // Ends the match now (host only): the last survivor, the F9 test key. The bomb carrier loses, the rest are
        // ranked in participant order, and the final ranking is published through MatchEnded.
        public bool EndMatchByExplosion()
        {
            if (network == null || !network.IsServer || network.ShutdownInProgress || matchEnded)
                return false;

            var alive = AlivePlayers();
            if (alive.Count == 0)
                return false;

            // Worst rank first: the carrier, then the others from the back of the participant order.
            var losers = new List<NetworkObject>();
            if (alive.Count > 1 && tagger != null && alive.Contains(tagger.NetworkObject))
            {
                losers.Add(tagger.NetworkObject);
                alive.Remove(tagger.NetworkObject);
            }
            for (int index = alive.Count - 1; index > 0; index--)
                losers.Add(alive[index]);
            foreach (var loser in losers)
                TakeOut(loser);

            PublishResults();
            return true;
        }

        private void PublishResults()
        {
            var results = new List<MatchResultEntry>();
            foreach (var entry in roster)
                results.Add(new MatchResultEntry(entry.ClientId, entry.CharacterId, entry.Rank > 0 ? entry.Rank : 1, entry.SkinId));
            results.Sort((left, right) => left.Rank.CompareTo(right.Rank));

            matchEnded = true;
            ClearTagger();
            MatchEnded?.Invoke(results);
        }

        private void RecordRank(ulong clientId, int rank)
        {
            int index = roster.FindIndex(entry => entry.ClientId == clientId);
            if (index >= 0)
                roster[index] = new MatchResultEntry(clientId, roster[index].CharacterId, rank, roster[index].SkinId);
        }

        private List<NetworkObject> AlivePlayers() => participants.FindAll(IsAlive);

        private static bool IsAlive(NetworkObject player) =>
            player != null && player.IsSpawned && player.TryGetComponent<CharacterStateMachine>(out var state) &&
            !state.IsEliminated;

        private void FixedUpdate()
        {
            if (network == null || !network.IsServer || network.ShutdownInProgress || matchEnded ||
                tagger == null || !tagger.IsSpawned)
                return;

            var carrier = tagger.NetworkObject;
            double now = network.ServerTime.Time;
            bool fused = fuse != null && fuse.isActiveAndEnabled;
            // The explosion is judged first: a touch in the same tick does not save the carrier.
            if (fused && fuse.IsDue(now))
            {
                Eliminate(carrier);
                return;
            }
            // Touches held through the stun are recorded, so passing back needs a new touch.
            if (fused && fuse.IsPassBlocked(now))
            {
                RecordContacts(carrier);
                return;
            }

            NetworkObject target = null;
            float nearestDistance = float.PositiveInfinity;
            foreach (var player in participants)
            {
                if (!Touches(carrier, player))
                    continue;
                if (contacts.Contains(player.NetworkObjectId))
                    continue;

                float distance = (player.transform.position - carrier.transform.position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    target = player;
                }
            }

            if (target != null)
            {
                if (SetTagger(target) && fused)
                    fuse.Pass(target, now);
            }
            else
                RecordContacts(carrier);
        }

        private void RecordContacts(NetworkObject carrier)
        {
            contacts.Clear();
            foreach (var player in participants)
            {
                if (Touches(carrier, player))
                    contacts.Add(player.NetworkObjectId);
            }
        }

        private static bool Touches(NetworkObject carrier, NetworkObject candidate)
        {
            if (candidate == null || candidate == carrier || !candidate.IsSpawned ||
                !carrier.TryGetComponent<Collider>(out var carrierCollider) ||
                !candidate.TryGetComponent<Collider>(out var candidateCollider) ||
                !candidate.TryGetComponent<CharacterStateMachine>(out var state) || state.IsEliminated)
                return false;

            var contactBounds = carrierCollider.bounds;
            contactBounds.Expand(new Vector3(0.16f, 0f, 0.16f));
            return contactBounds.Intersects(candidateCollider.bounds);
        }
    }
}
