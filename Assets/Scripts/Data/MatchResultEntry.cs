using System;
using Unity.Collections;
using Unity.Netcode;

namespace MushroomSurvival
{
    [Serializable]
    public struct MatchResultEntry : INetworkSerializable, IEquatable<MatchResultEntry>
    {
        public ulong ClientId;
        public int CharacterId;
        public int Rank;
        // The skin the player wore in the match, so the Result scene dresses the podium the same way.
        public FixedString64Bytes SkinId;

        public MatchResultEntry(ulong clientId, int characterId, int rank, FixedString64Bytes skinId = default)
        {
            ClientId = clientId;
            CharacterId = characterId;
            Rank = rank;
            SkinId = skinId;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref CharacterId);
            serializer.SerializeValue(ref Rank);
            serializer.SerializeValue(ref SkinId);
        }

        public bool Equals(MatchResultEntry other) =>
            ClientId == other.ClientId && CharacterId == other.CharacterId && Rank == other.Rank &&
            SkinId.Equals(other.SkinId);
    }
}
