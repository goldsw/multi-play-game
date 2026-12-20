using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>What the ground layer sees under the feet in one physics step.</summary>
    public readonly struct GroundContact
    {
        public readonly bool Found;      // a floor within the snap distance
        public readonly bool Grounded;   // ... and within the probe distance: the body stands on it
        public readonly bool Walkable;   // ... and not steeper than the maximum slope
        public readonly Vector3 Normal;  // the floor's surface normal (up when nothing is found)
        public readonly float Gap;       // distance from the lowest point of the capsule down to the floor

        public GroundContact(bool found, bool grounded, bool walkable, Vector3 normal, float gap)
        {
            Found = found;
            Grounded = grounded;
            Walkable = walkable;
            Normal = normal;
            Gap = gap;
        }
    }

    /// <summary>
    /// The ground layer of the walking body. The Rigidbody, the separation push and the contact impulses are left as
    /// they are; this only turns the planar velocity the player wants into the velocity the body should have on the
    /// floor it is on: the floor under the feet is sensed with a short sphere cast, the planar velocity is projected onto
    /// it (so a slope is walked up and down), a ledge in the way that is not higher than the step height is climbed with
    /// an upward speed, and a body that is only just above the floor is pulled down to it, so it does not hop off the
    /// crest of a slope or the end of a bridge. In the air the velocity is left to gravity.
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class GroundMovement : MonoBehaviour
    {
        // Casts start this far above the lowest point, so a floor that touches the capsule is not an overlap...
        private const float CastLift = 0.05f;
        // ... and are this much narrower than the capsule, so a wall beside the body is not mistaken for floor.
        private const float CastShrink = 0.02f;
        private const float StepProbeLift = 0.04f;
        private const float StepInset = 0.06f;
        private const float StepTopMargin = 0.05f;
        private const float StepClearance = 0.02f;
        private const float StepTopSkin = 0.01f;
        private const float StepMaxSeconds = 0.5f;
        private const float MinStep = 0.02f;
        private const float SnapTolerance = 0.03f;
        private const float MinWalkSpeed = 0.1f;
        // A larger step in one physics tick is a teleport: what was sensed before it no longer means anything.
        private const float TeleportStep = 1f;
        private const float StepRetrySeconds = 0.5f;

        [SerializeField] private GroundMovementSettings settings;

        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly Collider[] overlaps = new Collider[8];
        private Rigidbody body;
        private CapsuleCollider capsule;
        private bool supported;
        private bool stepping;
        private float stepTopY;      // height the feet are lifted to
        private float stepUntil;
        private float stepStartY;    // feet height when the climb began
        private float noStepUntil;   // after a climb that did not get anywhere, wait before trying again
        private Vector3 lastPosition;
        private bool hasLastPosition;

        public GroundMovementSettings Settings => settings;
        public GroundContact Contact { get; private set; }
        /// <summary>True while the body is being lifted over a ledge.</summary>
        public bool IsStepping => stepping;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        /// <summary>Debug only: the planar velocity projected onto the floor of the last <see cref="Drive"/> call (zero in the air).</summary>
        public Vector3 LastSlideVelocity { get; private set; }
#endif

        public void Configure(GroundMovementSettings value) => settings = value;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
        }

        private void OnDisable() => ClearState();

        public void ClearState()
        {
            supported = false;
            stepping = false;
            hasLastPosition = false;
            Contact = default;
        }

        /// <summary>
        /// The velocity the body should have for the planar velocity (x, z) that is wanted, given the current velocity
        /// of the body. Call it once per physics step.
        /// </summary>
        public Vector3 Drive(Vector3 planar, Vector3 velocity)
        {
            planar.y = 0f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            LastSlideVelocity = Vector3.zero;
#endif
            var air = new Vector3(planar.x, velocity.y, planar.z);
            if (settings == null)
                return air;

            float dt = Time.fixedDeltaTime;
            if (hasLastPosition && (body.position - lastPosition).sqrMagnitude > TeleportStep * TeleportStep)
                ClearState();
            lastPosition = body.position;
            hasLastPosition = true;
            if (stepping)
            {
                // Lift the feet to the top of the ledge, slowing down for the last part so the body does not shoot over it.
                GetCapsule(out _, out _, out _, out float feetNow);
                float left = stepTopY - feetNow;
                bool lost = feetNow > stepStartY + settings.MaxStepHeight + 0.1f || feetNow < stepStartY - 0.1f;
                if (left > 0f && !lost && Time.time < stepUntil)
                {
                    supported = true;
                    return new Vector3(planar.x, Mathf.Min(settings.StepRiseSpeed, left / dt), planar.z);
                }
                stepping = false;
                if (left > 0f)
                    noStepUntil = Time.time + StepRetrySeconds;
            }

            var floor = Sense();
            Contact = floor;
            if (!floor.Found || !floor.Walkable || (!floor.Grounded && !supported))
            {
                supported = false;
                return air;
            }
            supported = true;

            // Walk along the floor, at the speed that was asked for.
            float speed = planar.magnitude;
            var target = Vector3.zero;
            if (speed > 1e-4f)
            {
                var along = planar - Vector3.Dot(planar, floor.Normal) * floor.Normal;
                if (along.sqrMagnitude > 1e-8f)
                    target = along.normalized * speed;
            }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            LastSlideVelocity = target;
#endif

            // Closes the gap to the floor in a few steps instead of one, so it cannot be overshot into the floor.
            if (floor.Gap > SnapTolerance)
                target.y -= Mathf.Min(floor.Gap * 0.5f / dt, settings.SnapSpeed);

            if (floor.Grounded && speed > MinWalkSpeed && Time.time >= noStepUntil &&
                TryFindStep(planar / speed, speed * dt, out float top))
            {
                stepping = true;
                stepTopY = top;
                GetCapsule(out _, out _, out _, out stepStartY);
                stepUntil = Time.time + StepMaxSeconds;
                return new Vector3(planar.x, settings.StepRiseSpeed, planar.z);
            }
            return target;
        }

        /// <summary>Looks at the floor under the feet without driving anything.</summary>
        public GroundContact Sense()
        {
            if (settings == null)
                return default;

            GetCapsule(out var bottom, out _, out float radius, out _);
            float castRadius = radius - CastShrink;
            var origin = bottom + Vector3.up * CastLift;
            float reach = settings.SnapDistance + CastLift;
            int count = Physics.SphereCastNonAlloc(origin, castRadius, Vector3.down, hits, reach,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int nearest = -1;
            for (int index = 0; index < count; index++)
            {
                if (IsSolid(hits[index].collider) && (nearest < 0 || hits[index].distance < hits[nearest].distance))
                    nearest = index;
            }
            if (nearest < 0)
                return new GroundContact(false, false, false, Vector3.up, float.PositiveInfinity);

            var hit = hits[nearest];
            var normal = SurfaceNormal(hit, Vector3.up);
            float gap = Mathf.Max(0f, hit.distance - CastLift - CastShrink);
            float angle = Vector3.Angle(normal, Vector3.up);
            return new GroundContact(true, gap <= settings.GroundProbeDistance,
                angle <= settings.MaxSlopeAngle, normal, gap);
        }

        // A sphere that hits an edge reports a normal between the two faces; the face itself is what matters.
        private static Vector3 SurfaceNormal(RaycastHit hit, Vector3 fallback)
        {
            var normal = hit.normal;
            if (normal.sqrMagnitude < 0.5f)
                return fallback;
            if (hit.collider.Raycast(new Ray(hit.point + normal * 0.05f, -normal), out var face, 0.1f))
                return face.normal;
            return normal;
        }

        // A ledge ahead that blocks the feet, is not higher than the step height, and has a floor on top and room above.
        private bool TryFindStep(Vector3 direction, float stepDistance, out float topY)
        {
            topY = 0f;
            GetCapsule(out var bottom, out var top, out float radius, out float feetY);
            float walkable = settings.WalkableNormalY;
            var origin = bottom + Vector3.up * StepProbeLift;
            int count = Physics.SphereCastNonAlloc(origin, radius - CastShrink, direction, hits,
                stepDistance + settings.StepLookAhead, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int blocking = -1;
            for (int index = 0; index < count; index++)
            {
                var hit = hits[index];
                if (hit.distance <= 0f || !IsSolid(hit.collider) || hit.normal.y >= walkable ||
                    (blocking >= 0 && hit.distance >= hits[blocking].distance))
                    continue;
                blocking = index;
            }
            if (blocking < 0)
                return false;

            float reach = settings.MaxStepHeight + StepTopMargin;
            var from = hits[blocking].point + direction * StepInset;
            from.y = feetY + reach;
            count = Physics.RaycastNonAlloc(from, Vector3.down, hits, reach + settings.GroundProbeDistance,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            int ledge = -1;
            for (int index = 0; index < count; index++)
            {
                if (hits[index].distance > 0f && IsSolid(hits[index].collider) &&
                    (ledge < 0 || hits[index].distance < hits[ledge].distance))
                    ledge = index;
            }
            if (ledge < 0)
                return false;

            float height = hits[ledge].point.y - feetY;
            if (height < MinStep || height > settings.MaxStepHeight ||
                Vector3.Angle(hits[ledge].normal, Vector3.up) > settings.MaxSlopeAngle)
                return false;

            // The body has to fit on top of the ledge.
            var lift = Vector3.up * (height + StepClearance);
            count = Physics.OverlapCapsuleNonAlloc(bottom + lift, top + lift, radius * 0.9f, overlaps,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int index = 0; index < count; index++)
            {
                if (IsSolid(overlaps[index]))
                    return false;
            }
            topY = hits[ledge].point.y + StepTopSkin;
            return true;
        }

        // Not the body itself, and not another player: nobody stands on, or climbs, a walking body.
        private bool IsSolid(Collider other)
        {
            var attached = other.attachedRigidbody;
            return attached != body && (attached == null || !attached.TryGetComponent<GroundMovement>(out _));
        }

        private void GetCapsule(out Vector3 bottom, out Vector3 top, out float radius, out float feetY)
        {
            var scale = capsule.transform.lossyScale;
            radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float height = Mathf.Max(capsule.height * Mathf.Abs(scale.y), radius * 2f);
            var center = body.position + Vector3.Scale(capsule.center, scale);
            float half = height * 0.5f - radius;
            bottom = center + Vector3.down * half;
            top = center + Vector3.up * half;
            feetY = center.y - height * 0.5f;
        }
    }
}
