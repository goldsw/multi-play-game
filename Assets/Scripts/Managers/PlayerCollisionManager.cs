using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class PlayerCollisionManager : MonoBehaviour
    {
        private const int MaxPlayers = LobbySettings.PlayerCount;
        private const float ContactSkin = 0.002f;
        private const float TeleportStep = 1f;
        private const float StaticPenetrationTolerance = 0.01f;
        private const float CorrectionToleranceSquared = 0.000001f;
        private const float CorrectionRetryInterval = 0.15f;

        private sealed class PlayerState
        {
            public NetworkObject Player;
            public Rigidbody Body;
            public CapsuleCollider Collider; // the movement body: what the walls are checked against
            public Vector3 StaticOffset;
            public Vector3 StaticHalfExtents;
            public float WalkableNormalY; // an overlap pushed out at least this far upwards is floor, not wall
            public PlayerPositionCorrection Correction;
            public Vector3 Accepted;
            public Vector3 Observed;
            public Vector3 CenterOffset;
            public Vector3 HalfExtents;
            public Vector3 PairHalfExtents;
            public bool Soft;
            public Vector3 Delta;
            public Vector3 Normal;
            public Vector3 LastCorrection;
            public Vector3 LastNormal;
            public float NextCorrectionTime;
        }

        private readonly PlayerState[] tracked = new PlayerState[MaxPlayers];
        private readonly PlayerState[] active = new PlayerState[MaxPlayers];
        private readonly Collider[] staticHits = new Collider[32];
        [SerializeField] private NetworkManager networkManager;
        [SerializeField, UnityEngine.Serialization.FormerlySerializedAs("lobbyState")] private SessionNetworkState sessionState;
        private int activeCount;
        private uint sequence;

        public void Configure(NetworkManager manager, SessionNetworkState state)
        {
            networkManager = manager;
            sessionState = state;
            System.Array.Clear(tracked, 0, tracked.Length);
            System.Array.Clear(active, 0, active.Length);
            activeCount = 0;
        }

        private void FixedUpdate()
        {
            if (networkManager == null || !networkManager.IsHost || sessionState == null
                || sessionState.Status != SessionStatus.Playing)
            {
                System.Array.Clear(tracked, 0, tracked.Length);
                System.Array.Clear(active, 0, active.Length);
                activeCount = 0;
                return;
            }

            GatherPlayers();
            ResolvePlayerContacts();
            SeparateSoftPairs();
            bool accept = CanAcceptPositions();
            float now = Time.fixedTime;
            sequence++;
            for (int i = 0; i < activeCount; i++)
            {
                PlayerState player = active[i];
                if (accept)
                    player.Accepted += player.Delta;

                if ((player.Observed - player.Accepted).sqrMagnitude <= CorrectionToleranceSquared)
                {
                    player.NextCorrectionTime = 0f;
                    continue;
                }

                bool sameCorrection = (player.LastCorrection - player.Accepted).sqrMagnitude
                    <= CorrectionToleranceSquared && player.LastNormal == player.Normal;
                if (sameCorrection && now < player.NextCorrectionTime)
                    continue;

                player.LastCorrection = player.Accepted;
                player.LastNormal = player.Normal;
                player.NextCorrectionTime = now + CorrectionRetryInterval;
                player.Correction.SendCorrection(player.Accepted, player.Normal, sequence);
            }
        }

        private void GatherPlayers()
        {
            for (int i = 0; i < tracked.Length; i++)
            {
                NetworkObject player = tracked[i]?.Player;
                if (player == null || !player.IsSpawned
                    || !networkManager.ConnectedClients.TryGetValue(player.OwnerClientId, out NetworkClient client)
                    || client.PlayerObject != player)
                    tracked[i] = null;
            }

            System.Array.Clear(active, 0, active.Length);
            activeCount = 0;
            foreach (ulong clientId in networkManager.ConnectedClientsIds)
            {
                if (activeCount == MaxPlayers)
                    break;

                NetworkObject player = networkManager.ConnectedClients[clientId].PlayerObject;
                // An eliminated body no longer blocks or moves anyone.
                if (player == null || !player.IsSpawned
                    || (player.TryGetComponent(out CharacterStateMachine character) && character.IsEliminated))
                    continue;

                PlayerState state = GetOrTrack(player);
                if (state == null)
                    continue;

                state.Observed = state.Body.position;
                state.Delta = state.Observed - state.Accepted;
                state.Normal = Vector3.zero;
                if (!IsClearOfStatics(state, state.Observed, out Vector3 staticNormal))
                {
                    state.Delta = Vector3.zero;
                    state.Normal = staticNormal;
                }
                active[activeCount++] = state;
            }
        }

        private PlayerState GetOrTrack(NetworkObject player)
        {
            int freeSlot = -1;
            for (int i = 0; i < tracked.Length; i++)
            {
                if (tracked[i]?.Player == player)
                    return tracked[i];
                if (tracked[i] == null && freeSlot < 0)
                    freeSlot = i;
            }

            if (freeSlot < 0 || !player.TryGetComponent(out Rigidbody body)
                || !player.TryGetComponent(out BoxCollider box)
                || !player.TryGetComponent(out CapsuleCollider capsule)
                || !player.TryGetComponent(out PlayerPositionCorrection correction))
                return null;

            Vector3 scale = box.transform.lossyScale;
            PlayerState state = new PlayerState
            {
                Player = player,
                Body = body,
                Collider = capsule,
                WalkableNormalY = player.TryGetComponent(out GroundMovement ground) && ground.Settings != null
                    ? ground.Settings.WalkableNormalY : float.PositiveInfinity,
                Correction = correction,
                Accepted = body.position,
                StaticOffset = Vector3.Scale(capsule.center, scale),
                StaticHalfExtents = CapsuleHalfExtents(capsule, scale),
                CenterOffset = Vector3.Scale(box.center, scale),
                HalfExtents = Vector3.Scale(box.size * 0.5f,
                    new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z)))
            };
            state.PairHalfExtents = state.HalfExtents;
            if (player.TryGetComponent(out SoftSeparation separation) && separation.Settings != null
                && player.TryGetComponent(out SeparationCircle circle))
            {
                // Soft separation owns shallow overlaps; the host only steps in below a fraction of the circle.
                float half = circle.Radius * separation.Settings.SafetyDepth;
                state.PairHalfExtents = new Vector3(half, state.HalfExtents.y, half);
                state.Soft = true;
            }
            tracked[freeSlot] = state;
            return state;
        }

        private void ResolvePlayerContacts()
        {
            // Clipping a path can introduce a contact with a third player. Recheck all pairs.
            for (int pass = 0; pass < MaxPlayers * MaxPlayers; pass++)
            {
                float earliest = float.PositiveInfinity;
                PlayerState firstHit = null;
                PlayerState secondHit = null;
                Vector3 hitNormal = Vector3.zero;
                for (int i = 0; i < activeCount; i++)
                {
                    PlayerState first = active[i];
                    for (int j = i + 1; j < activeCount; j++)
                    {
                        PlayerState second = active[j];
                        if (first.Soft && second.Soft)
                            continue; // resolved by SeparateSoftPairs, without clipping the motion
                        if (PlayerCollisionSweep.TryHit(
                            first.Accepted + first.CenterOffset, first.Delta,
                            second.Accepted + second.CenterOffset, second.Delta,
                            first.PairHalfExtents + second.PairHalfExtents, out float time, out Vector3 normal)
                            && time < earliest)
                        {
                            earliest = time;
                            firstHit = first;
                            secondHit = second;
                            hitNormal = normal;
                        }
                    }
                }

                if (firstHit == null)
                    return;

                float approach = -Vector3.Dot(firstHit.Delta - secondHit.Delta, hitNormal);
                float stopTime = Mathf.Max(0f, earliest - ContactSkin / approach);
                ClipInwardMotion(firstHit, hitNormal, stopTime);
                ClipInwardMotion(secondHit, -hitNormal, stopTime);
            }

            // Keep the accepted baseline if a set of contacts does not settle within the pass limit.
            for (int i = 0; i < activeCount; i++)
                active[i].Delta = Vector3.zero;
        }

        // Soft separation keeps shallow overlaps. A pair that still overlaps beyond the safety squares, or that walked
        // through them, is moved apart on the side it came from (the axis of least penetration if it had none);
        // nobody is rewound to the last accepted position, so pushing never freezes.
        private void SeparateSoftPairs()
        {
            for (int pass = 0; pass < MaxPlayers; pass++)
            {
                bool moved = false;
                for (int i = 0; i < activeCount; i++)
                {
                    PlayerState first = active[i];
                    for (int j = i + 1; j < activeCount; j++)
                    {
                        PlayerState second = active[j];
                        if (!first.Soft || !second.Soft)
                            continue;

                        Vector3 before = first.Accepted + first.CenterOffset - (second.Accepted + second.CenterOffset);
                        Vector3 difference = before + first.Delta - second.Delta;
                        Vector3 extent = first.PairHalfExtents + second.PairHalfExtents;
                        if (Mathf.Abs(difference.y) >= extent.y)
                            continue;

                        float overlapX = extent.x - Mathf.Abs(difference.x);
                        float overlapZ = extent.z - Mathf.Abs(difference.z);
                        bool overlapping = overlapX > 0f && overlapZ > 0f;
                        // The axis the accepted baseline was clear on tells which side each body came from.
                        float clearX = Mathf.Abs(before.x) - extent.x;
                        float clearZ = Mathf.Abs(before.z) - extent.z;
                        bool hadSide = Mathf.Max(clearX, clearZ) >= -ContactSkin;
                        bool alongX = hadSide ? clearX >= clearZ : overlapX < overlapZ;
                        float component = alongX ? difference.x : difference.z;
                        float origin = hadSide ? (alongX ? before.x : before.z) : component;
                        float sign = origin != 0f ? Mathf.Sign(origin) : (i < j ? 1f : -1f);
                        // Walked clean through within one step: on the far side now, level on the other axis.
                        bool crossed = hadSide && component * sign < 0f && (alongX ? overlapZ : overlapX) > 0f &&
                            (first.Delta - second.Delta).sqrMagnitude < TeleportStep * TeleportStep;
                        if (!overlapping && !crossed)
                            continue;

                        Vector3 normal = alongX ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign);
                        float depth = (alongX ? extent.x : extent.z) - component * sign;
                        float push = depth * 0.5f + ContactSkin;
                        first.Delta += normal * push;
                        first.Normal = normal;
                        second.Delta -= normal * push;
                        second.Normal = -normal;
                        moved = true;
                    }
                }
                if (!moved)
                    return;
            }
        }

        private static void ClipInwardMotion(PlayerState player, Vector3 normal, float time)
        {
            if (Vector3.Dot(player.Delta, normal) >= 0f)
                return;

            player.Delta *= time;
            player.Normal = normal;
        }

        private bool CanAcceptPositions()
        {
            for (int i = 0; i < activeCount; i++)
            {
                PlayerState first = active[i];
                Vector3 position = first.Accepted + first.Delta;
                if (!IsClearOfStatics(first, position, out Vector3 normal))
                {
                    first.Normal = normal;
                    return false;
                }

                for (int j = i + 1; j < activeCount; j++)
                {
                    PlayerState second = active[j];
                    if (first.Soft && second.Soft)
                        continue;
                    if (PlayerCollisionSweep.Overlaps(
                        position + first.CenterOffset,
                        second.Accepted + second.Delta + second.CenterOffset,
                        first.PairHalfExtents + second.PairHalfExtents))
                        return false;
                }
            }
            return true;
        }

        private static Vector3 CapsuleHalfExtents(CapsuleCollider capsule, Vector3 scale)
        {
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float height = Mathf.Max(capsule.height * Mathf.Abs(scale.y), radius * 2f);
            return new Vector3(radius, height * 0.5f, radius);
        }

        private bool IsClearOfStatics(PlayerState state, Vector3 position, out Vector3 normal)
        {
            normal = Vector3.zero;
            int count = Physics.OverlapBoxNonAlloc(position + state.StaticOffset, state.StaticHalfExtents,
                staticHits, Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider other = staticHits[i];
                if (other.attachedRigidbody != null
                    || Physics.GetIgnoreLayerCollision(state.Collider.gameObject.layer, other.gameObject.layer))
                    continue;

                if (Physics.ComputePenetration(state.Collider, position, Quaternion.identity,
                    other, other.transform.position, other.transform.rotation, out Vector3 direction,
                    out float depth) && depth > StaticPenetrationTolerance
                    // Floors and ramps are walked on: a late replica cutting a crest must not be rolled back.
                    && direction.y < state.WalkableNormalY)
                {
                    normal = direction;
                    return false;
                }
            }
            return count < staticHits.Length;
        }
    }
}
