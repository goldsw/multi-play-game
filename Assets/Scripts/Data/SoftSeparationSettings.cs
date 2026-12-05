using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Tuning for the circle based soft separation. Per body circle radii live on <see cref="SeparationCircle"/>;
    /// this asset holds what every body shares.
    /// </summary>
    [CreateAssetMenu(fileName = "SoftSeparationSettings", menuName = "Mushroom Survival/Soft Separation Settings")]
    public sealed class SoftSeparationSettings : ScriptableObject
    {
        [Tooltip("Force per unit of -dW/dd, W(d) = (R - d)^2. Force = strength * 2 * (R - d) for d < R.")]
        [SerializeField, Min(0f)] private float strength = 100f;
        [Tooltip("Upper bound of the summed separation force on one body, in newtons.")]
        [SerializeField, Min(0f)] private float maxForce = 120f;
        [Tooltip("Brakes the relative speed along the contact normal while inside a circle, so the push settles at R without overshoot.")]
        [SerializeField, Min(0f)] private float damping = 25f;
        [Tooltip("Exponential decay (1/s) of the separation velocity, so a body that left every circle comes to rest.")]
        [SerializeField, Min(0f)] private float drag = 8f;
        [Tooltip("Cap of the separation speed, so a body pinned against a wall does not wind up.")]
        [SerializeField, Min(0f)] private float maxSpeed = 5f;
        [Tooltip("Host safety net: players only count as overlapping when their circle squares, scaled by this, overlap.")]
        [SerializeField, Range(0.05f, 1f)] private float safetyDepth = 0.5f;

        [Header("Replication delay (other players only)")]
        [Tooltip("Age in seconds, on top of the network, of a replicated position: seen by the host, or by a guest looking at another guest.")]
        [SerializeField, Min(0f)] private float interpolationDelay = 0.1f;
        [Tooltip("The same for a guest looking at the host (measured: about this much, nearly independent of the network).")]
        [SerializeField, Min(0f)] private float hostViewDelay = 0.25f;
        [Tooltip("Upper bound, in seconds, of the delay a replicated body is led by along its approach velocity.")]
        [SerializeField, Min(0f)] private float maxPrediction = 0.4f;
        [Tooltip("Delay up to which the push keeps its full force; beyond it the force falls with the square of the delay.")]
        [SerializeField, Min(0.01f)] private float stableDelay = 0.15f;
        [Tooltip("Overlaps closer than this fraction of the circle sum keep their separation direction, and a late contact stops walking deeper there.")]
        [SerializeField, Range(0f, 1f)] private float holdDepth = 0.65f;

        [Header("Contact impulse (OBB enter)")]
        [Tooltip("Coefficient of restitution e in j = -(1 + e) (v_rel . n) / (1/m1 + 1/m2).")]
        [SerializeField, Range(0f, 1f)] private float restitution = 0.3f;
        [Tooltip("Upper bound of the impulse magnitude j in kg*m/s; the speed change is j / mass.")]
        [SerializeField, Min(0f)] private float maxImpulse = 8f;
        [Tooltip("Approach speed along the contact normal below which an OBB enter gives no impulse.")]
        [SerializeField, Min(0f)] private float minApproachSpeed = 0.3f;
        [Tooltip("Seconds before the same pair can give another impulse.")]
        [SerializeField, Min(0f)] private float pairCooldown = 0.4f;
        [Tooltip("Exponential decay (1/s) of the impulse velocity.")]
        [SerializeField, Min(0f)] private float impulseDrag = 5f;
        [Tooltip("Cap of the impulse speed.")]
        [SerializeField, Min(0f)] private float impulseMaxSpeed = 8f;
        [Tooltip("Seconds after an impulse during which the circle force is weakened, so the two are not counted twice.")]
        [SerializeField, Min(0f)] private float weakenSeconds = 0.2f;
        [Tooltip("Circle force scale while weakened.")]
        [SerializeField, Range(0f, 1f)] private float weakenScale = 0.25f;

        public float Restitution => restitution;
        public float MaxImpulse => maxImpulse;
        public float MinApproachSpeed => minApproachSpeed;
        public float PairCooldown => pairCooldown;
        public float ImpulseDrag => impulseDrag;
        public float ImpulseMaxSpeed => impulseMaxSpeed;
        public float WeakenSeconds => weakenSeconds;
        public float WeakenScale => weakenScale;

        public float Strength => strength;
        public float MaxForce => maxForce;
        public float Damping => damping;
        public float Drag => drag;
        public float MaxSpeed => maxSpeed;
        public float SafetyDepth => safetyDepth;
        public float InterpolationDelay => interpolationDelay;
        public float HostViewDelay => hostViewDelay;
        public float StableDelay => stableDelay;
        public float MaxPrediction => maxPrediction;
        public float HoldDepth => holdDepth;

        public void Configure(float strength, float maxForce, float damping, float drag, float maxSpeed, float safetyDepth)
        {
            this.maxSpeed = maxSpeed;
            this.strength = strength;
            this.maxForce = maxForce;
            this.damping = damping;
            this.drag = drag;
            this.safetyDepth = safetyDepth;
        }
    }
}
