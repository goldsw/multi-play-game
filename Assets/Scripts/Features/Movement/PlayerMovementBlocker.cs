using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Keeps a walking body from stepping into another player along its planar velocity. The walking collisions are the
    /// movement capsule's; the player's box collider is only a trigger for the tag, impulse and item checks.
    /// </summary>
    [RequireComponent(typeof(CapsuleCollider))]
    public sealed class PlayerMovementBlocker : NetworkBehaviour
    {
        private const float ContactSkin = 0.002f;
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private CapsuleCollider capsule;
        private Rigidbody body;
        private SoftSeparation separation;

        private void Awake()
        {
            capsule = GetComponent<CapsuleCollider>();
            body = GetComponent<Rigidbody>();
            separation = GetComponent<SoftSeparation>();
        }

        public override void OnNetworkSpawn()
        {
            foreach (var other in NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (other != NetworkObject && other.IsPlayerObject &&
                    other.TryGetComponent(out PlayerMovementBlocker blocker))
                    Physics.IgnoreCollision(capsule, blocker.capsule);
            }
        }

        public Vector3 LimitHorizontalVelocity(Vector3 velocity)
        {
            // Player against player is handled by the soft separation circles, which let the OBBs touch first.
            if (separation != null)
                return velocity;

            var planar = new Vector3(velocity.x, 0f, velocity.z);
            float distance = planar.magnitude * Time.fixedDeltaTime;
            if (distance <= 0f)
                return velocity;

            Vector3 scale = transform.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float half = Mathf.Max(capsule.height * Mathf.Abs(scale.y), radius * 2f) * 0.5f - radius;
            Vector3 center = body.position + body.rotation * Vector3.Scale(capsule.center, scale);
            int count = Physics.CapsuleCastNonAlloc(center + Vector3.up * half, center + Vector3.down * half, radius,
                planar.normalized, hits, distance + ContactSkin, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float nearest = distance + ContactSkin;
            Vector3 normal = Vector3.zero;
            for (int index = 0; index < count; index++)
            {
                var hit = hits[index];
                if (hit.collider == capsule || hit.distance >= nearest ||
                    !hit.collider.TryGetComponent<PlayerMovementBlocker>(out _))
                    continue;

                var horizontalNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
                if (Vector3.Dot(planar, horizontalNormal) >= 0f)
                    continue;
                nearest = hit.distance;
                normal = horizontalNormal;
            }

            float fraction = Mathf.Clamp01((nearest - ContactSkin) / distance);
            return velocity - Vector3.Dot(planar, normal) * (1f - fraction) * normal;
        }
    }
}
