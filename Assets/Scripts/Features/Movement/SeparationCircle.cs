using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Bound circle of a body (on the ground plane). The OBB collider stays the contact reference; this circle is
    /// smaller and only drives <see cref="SoftSeparation"/>. Fixed bodies (item boxes) only push, never move.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SeparationCircle : MonoBehaviour
    {
        private static readonly List<SeparationCircle> Registry = new();

        [SerializeField, Min(0.01f)] private float radius = 0.4f;
        [SerializeField] private Vector2 offset;

        private CharacterStateMachine character;
        private NetworkObject networkObject;
        private Vector3 lastPosition;
        private bool hasLast;
        private const float TeleportSpeed = 25f;
        private const float VelocitySmoothing = 20f;
        /// <summary>Seconds <see cref="Velocity"/> runs behind the motion it is estimated from.</summary>
        public const float VelocityLag = 1f / VelocitySmoothing;
        private readonly Vector2[] trail = new Vector2[6];
        private int trailNext;

        public static IReadOnlyList<SeparationCircle> All => Registry;
        public float Radius => radius;
        public Vector2 Center => new Vector2(transform.position.x, transform.position.z) + offset;
        public Vector2 Velocity { get; private set; }
        /// <summary>The network object this body belongs to, if any.</summary>
        public NetworkObject NetworkObject => networkObject;
        /// <summary>Velocity about 0.12 s ago: a contact is seen late on the host, the approach speed is what it was just before.</summary>
        public Vector2 TrailVelocity => trail[trailNext];
        public bool IsActive => isActiveAndEnabled && (character == null || !character.IsEliminated);
        public ulong StableId => networkObject != null && networkObject.IsSpawned
            ? networkObject.NetworkObjectId : (ulong)GetInstanceID();

        public void Configure(float radius, Vector2 offset)
        {
            this.radius = radius;
            this.offset = offset;
        }

        private void Awake()
        {
            character = GetComponent<CharacterStateMachine>();
            networkObject = GetComponent<NetworkObject>();
        }

        private void OnEnable()
        {
            Registry.Add(this);
            hasLast = false;
            Velocity = Vector2.zero;
        }

        private void OnDisable() => Registry.Remove(this);

        private void FixedUpdate()
        {
            trail[trailNext] = Velocity;
            trailNext = (trailNext + 1) % trail.Length;
        }

        // Replicated transforms move in Update; the velocity is only needed for damping, so a smoothed estimate does.
        private void Update()
        {
            var position = transform.position;
            if (hasLast && Time.deltaTime > 0f)
            {
                var instant = new Vector2(position.x - lastPosition.x, position.z - lastPosition.z) / Time.deltaTime;
                if (instant.sqrMagnitude > TeleportSpeed * TeleportSpeed)
                    Velocity = Vector2.zero; // a teleport, not a motion
                else
                    Velocity = Vector2.Lerp(Velocity, instant, 1f - Mathf.Exp(-VelocitySmoothing * Time.deltaTime));
            }
            lastPosition = position;
            hasLast = true;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            var center = Center;
            Gizmos.DrawWireSphere(new Vector3(center.x, transform.position.y, center.y), radius);
        }
#endif
    }
}
