using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class NetworkPlayerReadiness : NetworkBehaviour
    {
        public bool IsReady { get; private set; }

        public override void OnNetworkSpawn()
        {
            PlaceBodyAtSpawn();
            if (IsOwner)
                ConfirmReadyRpc();
        }

        // A client builds the player at the prefab pose (the origin) and only moves the Transform to the spawn pose the
        // host sent. With Rigidbody interpolation on, a physics step in that same frame writes the body's old pose back
        // over the Transform, and the owner then replicates the origin to everyone. Moving the body too closes that gap.
        private void PlaceBodyAtSpawn()
        {
            if (!TryGetComponent(out Rigidbody body))
                return;
            body.position = transform.position;
            body.rotation = transform.rotation;
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        private void ConfirmReadyRpc()
        {
            IsReady = true;
        }
    }
}
