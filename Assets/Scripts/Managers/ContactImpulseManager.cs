using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Host side judge of the contact impulse. It watches OBB contacts between players and between a player and a
    /// fixed box and, on the first fixed step of a contact, sends each player owner the speed change of
    /// <see cref="ContactImpulseMath"/>. The same pair cannot fire again until its cooldown has passed.
    /// </summary>
    public sealed class ContactImpulseManager : MonoBehaviour
    {
        private struct Body
        {
            public ulong Id;
            public SeparationCircle Circle;
            public Collider Collider;
            public ContactImpulseReceiver Receiver; // null for a fixed box
            public Rigidbody Rigidbody;
        }

        private readonly List<Body> bodies = new();
        private readonly HashSet<(ulong, ulong)> touching = new();
        private readonly HashSet<(ulong, ulong)> touchingNow = new();
        private readonly Dictionary<(ulong, ulong), float> cooldownUntil = new();
        private NetworkManager networkManager;
        private SessionNetworkState sessionState;

        /// <summary>Host only: raised for every impulse sent, with both player ids (box side is 0 NetworkObjectId when fixed).</summary>
        public event System.Action<ulong, ulong, Vector2, Vector2> ImpulseSent;
        public int ImpulseCount { get; private set; }

        public void Configure(NetworkManager manager, SessionNetworkState state)
        {
            networkManager = manager;
            sessionState = state;
            touching.Clear();
            cooldownUntil.Clear();
        }

        private void FixedUpdate()
        {
            if (networkManager == null || !networkManager.IsHost || sessionState == null
                || sessionState.Status != SessionStatus.Playing)
            {
                touching.Clear();
                return;
            }

            Gather();
            touchingNow.Clear();
            float now = Time.fixedTime;
            for (int i = 0; i < bodies.Count; i++)
            {
                for (int j = i + 1; j < bodies.Count; j++)
                {
                    Body first = bodies[i];
                    Body second = bodies[j];
                    if (first.Receiver == null && second.Receiver == null)
                        continue;
                    // Keep a player in `first` so the box (if any) is always `second`.
                    if (first.Receiver == null)
                        (first, second) = (second, first);

                    if (!first.Collider.bounds.Intersects(second.Collider.bounds))
                        continue;

                    var key = first.Id < second.Id ? (first.Id, second.Id) : (second.Id, first.Id);
                    touchingNow.Add(key);
                    if (touching.Contains(key))
                        continue; // not a contact start
                    if (cooldownUntil.TryGetValue(key, out float until) && now < until)
                        continue;

                    Apply(first, second, key, now);
                }
            }

            touching.Clear();
            foreach (var key in touchingNow)
                touching.Add(key);
        }

        private void Gather()
        {
            bodies.Clear();
            foreach (var circle in SeparationCircle.All)
            {
                if (!circle.IsActive || !circle.TryGetComponent(out BoxCollider collider))
                    continue;

                circle.TryGetComponent(out ContactImpulseReceiver receiver);
                circle.TryGetComponent(out Rigidbody rigidbody);
                var networkObject = circle.GetComponent<NetworkObject>();
                bodies.Add(new Body
                {
                    Id = networkObject != null ? networkObject.NetworkObjectId : (ulong)circle.GetInstanceID(),
                    Circle = circle,
                    Collider = collider,
                    Receiver = receiver != null && receiver.IsSpawned ? receiver : null,
                    Rigidbody = rigidbody
                });
            }
        }

        private void Apply(Body player, Body other, (ulong, ulong) key, float now)
        {
            var settings = player.Receiver.GetComponent<SoftSeparation>().Settings;
            if (settings == null)
                return;

            Bounds a = player.Collider.bounds;
            Bounds b = other.Collider.bounds;
            float overlapX = Mathf.Min(a.max.x, b.max.x) - Mathf.Max(a.min.x, b.min.x);
            float overlapZ = Mathf.Min(a.max.z, b.max.z) - Mathf.Max(a.min.z, b.min.z);
            Vector3 difference = a.center - b.center;
            bool alongX = overlapX < overlapZ;
            float component = alongX ? difference.x : difference.z;
            float sign = component != 0f ? Mathf.Sign(component) : (player.Id < other.Id ? 1f : -1f);
            Vector2 normal = alongX ? new Vector2(sign, 0f) : new Vector2(0f, sign);

            bool otherIsPlayer = other.Receiver != null;
            float mass1 = player.Rigidbody != null ? player.Rigidbody.mass : 1f;
            float mass2 = otherIsPlayer && other.Rigidbody != null ? other.Rigidbody.mass : float.PositiveInfinity;
            Vector2 velocity2 = otherIsPlayer ? other.Circle.TrailVelocity : Vector2.zero;
            if (!ContactImpulseMath.TryCompute(settings, player.Circle.TrailVelocity, mass1, velocity2, mass2, normal,
                    out Vector2 delta1, out Vector2 delta2))
                return;

            cooldownUntil[key] = now + settings.PairCooldown;
            player.Receiver.Send(delta1);
            if (otherIsPlayer)
                other.Receiver.Send(delta2);
            ImpulseCount++;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"MUSHROOM_CONTACT_IMPULSE_HOST t={now:F2} a={player.Id} b={other.Id} n={normal} v1={player.Circle.TrailVelocity} now1={player.Circle.Velocity} v2={velocity2} d1={delta1} d2={delta2}");
#endif
            ImpulseSent?.Invoke(player.Id, other.Id, delta1, delta2);
        }
    }
}
