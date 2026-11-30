using Unity.Netcode;

namespace MushroomSurvival
{
    /// <summary>Relays the host-computed final ranking to every connected client.</summary>
    public sealed class MushroomMatchResultBroadcaster : NetworkBehaviour
    {
        public bool PublishFinalRanking(ulong[] orderedClientIds)
        {
            if (!IsServer || !IsSpawned || orderedClientIds == null || orderedClientIds.Length == 0)
                return false;

            PublishFinalRankingRpc(orderedClientIds);
            return true;
        }

        [Rpc(SendTo.ClientsAndHost, InvokePermission = RpcInvokePermission.Server)]
        private void PublishFinalRankingRpc(ulong[] orderedClientIds)
        {
            MushroomMatchResultSignal.Publish(orderedClientIds);
        }
    }
}
