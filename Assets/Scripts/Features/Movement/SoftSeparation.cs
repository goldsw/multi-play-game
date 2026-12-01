using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Owner side soft separation. Every owner pushes only its own body (the other peer runs the same calculation on
    /// its side, so action and reaction both hold) using the replicated positions of the others. The result is a
    /// planar velocity that <see cref="RigidbodyMovement"/> adds to its own motion instead of cancelling it.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody), typeof(SeparationCircle))]
    public sealed class SoftSeparation : NetworkBehaviour
    {
        [SerializeField] private SoftSeparationSettings settings;

        private Rigidbody body;
        private SeparationCircle circle;

        public SoftSeparationSettings Settings => settings;
        /// <summary>Planar (x, z) velocity currently granted by the separation.</summary>
        public Vector2 Velocity { get; private set; }

        public void Configure(SoftSeparationSettings value) => settings = value;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            circle = GetComponent<SeparationCircle>();
        }

        public override void OnNetworkDespawn() => Velocity = Vector2.zero;
        public override void OnLostOwnership() => Velocity = Vector2.zero;

        private void FixedUpdate()
        {
            if (settings == null || !IsSpawned || !IsOwner || body.isKinematic || !circle.IsActive)
            {
                Velocity = Vector2.zero;
                return;
            }

            float dt = Time.fixedDeltaTime;
            var bodyVelocity = new Vector2(body.linearVelocity.x, body.linearVelocity.z);
            var force = Vector2.zero;
            var damp = Vector2.zero;
            var center = circle.Center;
            ulong myId = circle.StableId;
            foreach (var other in SeparationCircle.All)
            {
                if (other == circle || !other.IsActive)
                    continue;

                float radius = circle.Radius + other.Radius;
                var fromOther = center - other.Center;
                float distance = fromOther.magnitude;
                if (distance >= radius)
                    continue;

                var direction = SeparationKernel.Direction(fromOther, myId, other.StableId, bodyVelocity);
                force += direction * SeparationKernel.Force(settings, distance, radius);

                // Relative speed along the normal, weighted like the kernel: brakes the push so it settles.
                float separating = Vector2.Dot(bodyVelocity - other.Velocity, direction);
                float along = Vector2.Dot(Velocity, direction);
                if (separating > 0f && along > 0f)
                {
                    float weight = (radius - distance) / radius;
                    damp -= direction * Mathf.Min(settings.Damping * weight * separating, along / dt);
                }
            }

            if (force.sqrMagnitude > settings.MaxForce * settings.MaxForce)
                force = force.normalized * settings.MaxForce;

            Velocity += (force / body.mass + damp) * dt;
            Velocity *= Mathf.Exp(-settings.Drag * dt);
            Velocity = Vector2.ClampMagnitude(Velocity, settings.MaxSpeed);
        }
    }
}
