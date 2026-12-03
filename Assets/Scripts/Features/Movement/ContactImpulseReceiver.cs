using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Owner side end of the host judged contact impulse. The host sends a speed change; it becomes a planar velocity
    /// of its own (next to <see cref="SoftSeparation"/>) that <see cref="RigidbodyMovement"/> adds to the walking motion
    /// and that decays by itself. While it runs the circle force is weakened.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody), typeof(SoftSeparation))]
    public sealed class ContactImpulseReceiver : NetworkBehaviour
    {
        private SoftSeparation separation;
        private Rigidbody body;
        private Vector2 pending;

        /// <summary>Planar (x, z) velocity currently granted by impulses.</summary>
        public Vector2 Velocity { get; private set; }
        /// <summary>The value of <see cref="Velocity"/> before this step; the body velocity already contains it.</summary>
        public Vector2 PreviousVelocity { get; private set; }
        /// <summary>Owner side: how many impulses arrived (for the smoke probe).</summary>
        public int ReceivedCount { get; private set; }
        /// <summary>Owner side: the latest speed change received.</summary>
        public Vector2 LastDelta { get; private set; }

        private void Awake()
        {
            separation = GetComponent<SoftSeparation>();
            body = GetComponent<Rigidbody>();
        }

        /// <summary>Host only: gives this player's owner a speed change.</summary>
        public void Send(Vector2 deltaVelocity)
        {
            if (IsSpawned && IsServer)
                ApplyImpulseRpc(deltaVelocity);
        }

        [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
        private void ApplyImpulseRpc(Vector2 deltaVelocity)
        {
            if (!IsSpawned || !IsOwner)
                return;

            pending += deltaVelocity;
            ReceivedCount++;
            LastDelta = deltaVelocity;
            separation.Weaken();
        }

        public override void OnNetworkDespawn() => Reset();
        public override void OnLostOwnership() => Reset();

        private void Reset() => Velocity = PreviousVelocity = pending = Vector2.zero;

        private void FixedUpdate()
        {
            var settings = separation.Settings;
            if (settings == null || !IsSpawned || !IsOwner || body.isKinematic)
            {
                Reset();
                return;
            }

            PreviousVelocity = Velocity;
            Velocity += pending;
            pending = Vector2.zero;
            Velocity *= Mathf.Exp(-settings.ImpulseDrag * Time.fixedDeltaTime);
            Velocity = Vector2.ClampMagnitude(Velocity, settings.ImpulseMaxSpeed);
        }
    }
}
