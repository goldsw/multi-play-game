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

        public float Strength => strength;
        public float MaxForce => maxForce;
        public float Damping => damping;
        public float Drag => drag;
        public float MaxSpeed => maxSpeed;
        public float SafetyDepth => safetyDepth;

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
