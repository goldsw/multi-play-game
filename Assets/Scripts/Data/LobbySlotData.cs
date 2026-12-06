using System;
using Unity.Collections;
using Unity.Netcode;

namespace MushroomSurvival
{
    public struct LobbySlotData : INetworkSerializable, IEquatable<LobbySlotData>
    {
        public bool Occupied;
        public ulong ClientId;
        public int CharacterId;
        // Catalog ID of the skin this player equipped (ClientMenuCatalog). Empty means the character's default skin.
        public FixedString64Bytes SkinId;

        public LobbySlotData(ulong clientId, int characterId, FixedString64Bytes skinId = default)
        {
            Occupied = true;
            ClientId = clientId;
            CharacterId = characterId;
            SkinId = skinId;
        }

        // Skin IDs longer than the fixed string are cut off; catalog IDs are short.
        public static FixedString64Bytes ToSkinId(string skinId)
        {
            var value = new FixedString64Bytes();
            if (!string.IsNullOrEmpty(skinId))
                value.CopyFromTruncated(skinId);
            return value;
        }

        public bool Equals(LobbySlotData other) =>
            Occupied == other.Occupied && ClientId == other.ClientId && CharacterId == other.CharacterId &&
            SkinId.Equals(other.SkinId);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Occupied);
            serializer.SerializeValue(ref ClientId);
            serializer.SerializeValue(ref CharacterId);
            serializer.SerializeValue(ref SkinId);
        }
    }
}
