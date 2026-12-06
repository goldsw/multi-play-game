using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Tuning of the ground layer that sits on top of the physics body: slopes, steps and sticking to the floor.
    /// Every distance is in metres, measured from the lowest point of the movement capsule.
    /// </summary>
    [CreateAssetMenu(fileName = "GroundMovementSettings", menuName = "Mushroom Survival/Ground Movement Settings")]
    public sealed class GroundMovementSettings : ScriptableObject
    {
        [Tooltip("Steepest floor, in degrees, that is walked on. A steeper face is treated like a wall.")]
        [SerializeField, Range(0f, 80f)] private float maxSlopeAngle = 40f;
        [Tooltip("Highest ledge that is stepped up onto without a ramp.")]
        [SerializeField, Min(0f)] private float maxStepHeight = 0.35f;
        [Tooltip("How far under the feet a floor still counts as being stood on.")]
        [SerializeField, Min(0f)] private float groundProbeDistance = 0.12f;
        [Tooltip("How far under the feet the body is pulled down to the floor again (crest of a slope, end of a bridge). Further down is a fall.")]
        [SerializeField, Min(0f)] private float snapDistance = 0.3f;
        [Tooltip("Fastest downward speed (m/s) of that pull.")]
        [SerializeField, Min(0f)] private float snapSpeed = 6f;
        [Tooltip("How far ahead of the feet, beyond one step of walking, a ledge is looked for.")]
        [SerializeField, Min(0f)] private float stepLookAhead = 0.15f;
        [Tooltip("Upward speed (m/s) used to lift the body over a ledge.")]
        [SerializeField, Min(0f)] private float stepRiseSpeed = 3.5f;

        public float MaxSlopeAngle => maxSlopeAngle;
        public float MaxStepHeight => maxStepHeight;
        public float GroundProbeDistance => groundProbeDistance;
        public float SnapDistance => snapDistance;
        public float SnapSpeed => snapSpeed;
        public float StepLookAhead => stepLookAhead;
        public float StepRiseSpeed => stepRiseSpeed;

        /// <summary>The smallest upward component of a floor normal that is still walked on.</summary>
        public float WalkableNormalY => Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
    }
}
