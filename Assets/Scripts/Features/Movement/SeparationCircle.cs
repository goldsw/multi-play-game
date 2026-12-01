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

        public static IReadOnlyList<SeparationCircle> All => Registry;
        public float Radius => radius;
        public Vector2 Center => new Vector2(transform.position.x, transform.position.z) + offset;
        public Vector2 Velocity { get; private set; }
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

        // Replicated transforms move in Update; the velocity is only needed for damping, so a smoothed estimate does.
        private void Update()
        {
            var position = transform.position;
            if (hasLast && Time.deltaTime > 0f)
            {
                var instant = new Vector2(position.x - lastPosition.x, position.z - lastPosition.z) / Time.deltaTime;
                Velocity = Vector2.Lerp(Velocity, instant, 1f - Mathf.Exp(-20f * Time.deltaTime));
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
