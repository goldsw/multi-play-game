using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Owner side soft separation. Every owner pushes only its own body (the other peer runs the same calculation on
    /// its side, so action and reaction both hold) using the replicated positions of the others. Another player's
    /// replica is late, so it is led by its approach velocity over that delay; the later it is, the weaker the push and
    /// the slower I may walk deeper, which keeps the delayed loop from swinging. While two circles overlap each body
    /// remembers the side it was on, so a late or overshooting replica can never turn the push around and carry it
    /// through the other. The result is a planar velocity that <see cref="RigidbodyMovement"/> adds to its own motion
    /// instead of cancelling it.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Rigidbody), typeof(SeparationCircle))]
    public sealed class SoftSeparation : NetworkBehaviour
    {
        // A larger step in one physics tick is a teleport: the remembered sides no longer mean anything.
        private const float TeleportStep = 1f;

        private struct Contact
        {
            public Vector2 Side;
            public Vector2 OtherCenter;
            public uint Seen;
        }

        private struct ApproachLimit
        {
            public Vector2 Away;
            public float Speed;
        }

        [SerializeField] private SoftSeparationSettings settings;

        private readonly Dictionary<ulong, Contact> contacts = new();
        private readonly List<ulong> ended = new();
        private readonly List<ApproachLimit> limits = new();
        private Rigidbody body;
        private SeparationCircle circle;
        private float weakenedUntil;
        private Vector2 lastCenter;
        private uint step;

        public SoftSeparationSettings Settings => settings;
        /// <summary>Planar (x, z) velocity currently granted by the separation.</summary>
        public Vector2 Velocity { get; private set; }
        /// <summary>The value of <see cref="Velocity"/> before this step; it is what the body velocity already contains.</summary>
        public Vector2 PreviousVelocity { get; private set; }

        public void Configure(SoftSeparationSettings value) => settings = value;

        /// <summary>Scales the circle force down for a short time after a contact impulse, so the two are not counted twice.</summary>
        public void Weaken()
        {
            if (settings != null)
                weakenedUntil = Time.time + settings.WeakenSeconds;
        }

        /// <summary>Slows the part of my own walking velocity that leads further into an overlapped player.</summary>
        public Vector2 LimitApproach(Vector2 velocity)
        {
            foreach (var limit in limits)
            {
                float excess = -Vector2.Dot(velocity, limit.Away) - limit.Speed;
                if (excess > 0f)
                    velocity += limit.Away * excess;
            }
            return velocity;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            circle = GetComponent<SeparationCircle>();
        }

        public override void OnNetworkDespawn() => Reset();
        public override void OnLostOwnership() => Reset();

        private void Reset()
        {
            Velocity = PreviousVelocity = Vector2.zero;
            contacts.Clear();
            limits.Clear();
        }

        private void FixedUpdate()
        {
            if (settings == null || !IsSpawned || !IsOwner || body.isKinematic || !circle.IsActive)
            {
                Reset();
                return;
            }

            float dt = Time.fixedDeltaTime;
            PreviousVelocity = Velocity;
            var bodyVelocity = new Vector2(body.linearVelocity.x, body.linearVelocity.z);
            var force = Vector2.zero;
            var damp = Vector2.zero;
            var center = circle.Center;
            if ((center - lastCenter).sqrMagnitude > TeleportStep * TeleportStep)
                contacts.Clear();
            lastCenter = center;
            step++;
            limits.Clear();
            ulong myId = circle.StableId;
            foreach (var other in SeparationCircle.All)
            {
                if (other == circle || !other.IsActive)
                    continue;

                float radius = circle.Radius + other.Radius;
                ulong otherId = other.StableId;
                var otherCenter = other.Center;
                bool touching = contacts.TryGetValue(otherId, out var contact) &&
                    (otherCenter - contact.OtherCenter).sqrMagnitude <= TeleportStep * TeleportStep;
                float delay = ReplicationDelay(other);
                float lead = delay > 0f ? Mathf.Min(delay + SeparationCircle.VelocityLag, settings.MaxPrediction) : 0f;
                var predicted = SeparationKernel.Predict(center, otherCenter, other.Velocity, lead);
                var fromOther = center - predicted;
                float distance = fromOther.magnitude;
                // A contact ends only when both the replica and its prediction are clear of me.
                if (distance >= radius && (!touching || (center - otherCenter).magnitude >= radius))
                    continue;

                var direction = SeparationKernel.Direction(fromOther, myId, otherId, bodyVelocity);
                if (touching)
                    direction = SeparationKernel.HoldSide(direction, contact.Side, ref distance,
                        radius * settings.HoldDepth, fromOther);
                contacts[otherId] = new Contact { Side = direction, OtherCenter = otherCenter, Seen = step };
                if (distance >= radius)
                    continue;

                float push = SeparationKernel.Force(settings, distance, radius);
                if (delay > 0f)
                {
                    push *= SeparationKernel.DelayGain(delay, settings.StableDelay);
                    // I may follow a body that retreats, and close the rest of the allowed depth within the delay.
                    float retreat = Mathf.Max(0f, -Vector2.Dot(other.Velocity, direction));
                    float room = Mathf.Max(0f, distance - radius * settings.HoldDepth);
                    limits.Add(new ApproachLimit { Away = direction, Speed = retreat + room / delay });
                }
                force += direction * push;

                // Relative speed along the normal: brakes the push inside the circle so it settles at R.
                float separating = Vector2.Dot(bodyVelocity - other.Velocity, direction);
                float along = Vector2.Dot(Velocity, direction);
                if (separating > 0f && along > 0f)
                {
                    damp -= direction * Mathf.Min(settings.Damping * separating, along / dt);
                }
            }
            ForgetEndedContacts();

            if (Time.time < weakenedUntil)
                force *= settings.WeakenScale;
            if (force.sqrMagnitude > settings.MaxForce * settings.MaxForce)
                force = force.normalized * settings.MaxForce;

            Velocity += (force / body.mass + damp) * dt;
            Velocity *= Mathf.Exp(-settings.Drag * dt);
            Velocity = Vector2.ClampMagnitude(Velocity, settings.MaxSpeed);
        }

        private void ForgetEndedContacts()
        {
            ended.Clear();
            foreach (var pair in contacts)
            {
                if (pair.Value.Seen != step)
                    ended.Add(pair.Key);
            }
            foreach (var id in ended)
                contacts.Remove(id);
        }

        /// <summary>
        /// Estimated age in seconds of another player's replicated position on this peer: the network way from its
        /// owner to me plus the interpolation buffer. 0 for a body this peer simulates and for fixed bodies.
        /// </summary>
        private float ReplicationDelay(SeparationCircle other)
        {
            var remote = other.NetworkObject;
            if (remote == null || !remote.IsSpawned || remote.IsOwner || !remote.IsPlayerObject)
                return 0f;

            var transport = NetworkManager.NetworkConfig.NetworkTransport;
            // Round trips in ms. A guest's state travels half its round trip to the host and half of mine on to me.
            if (IsServer)
                return transport.GetCurrentRtt(remote.OwnerClientId) * 0.0005f + settings.InterpolationDelay;

            float mine = transport.GetCurrentRtt(NetworkManager.ServerClientId) * 0.0005f;
            if (remote.OwnerClientId == NetworkManager.ServerClientId)
                return mine + settings.HostViewDelay;
            return mine * 2f + settings.InterpolationDelay; // the other guest's link is assumed to be like mine
        }
    }
}
