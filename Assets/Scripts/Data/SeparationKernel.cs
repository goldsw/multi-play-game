using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Smoothing kernel of the soft separation. W(d) = (R - d)^2 for d &lt; R (peak at the centre, zero at R), and the
    /// force follows its slope, -dW/dd = 2 (R - d).
    /// </summary>
    internal static class SeparationKernel
    {
        private const float MinDistance = 1e-4f;

        public static float Weight(float distance, float radius)
        {
            float depth = radius - distance;
            return depth > 0f ? depth * depth : 0f;
        }

        public static float Slope(float distance, float radius) =>
            distance < radius ? 2f * (radius - distance) : 0f;

        public static float Force(SoftSeparationSettings settings, float distance, float radius) =>
            Mathf.Min(settings.Strength * Slope(distance, radius), settings.MaxForce);

        /// <summary>Unit direction from the other body to me; a deterministic one when the centres coincide.</summary>
        public static Vector2 Direction(Vector2 fromOther, ulong myId, ulong otherId, Vector2 myVelocity)
        {
            float distance = fromOther.magnitude;
            if (distance > MinDistance)
                return fromOther / distance;
            if (myVelocity.sqrMagnitude > 0.01f)
                return -myVelocity.normalized; // I walked into it: back out the way I came
            ulong low = myId < otherId ? myId : otherId;
            ulong high = myId < otherId ? otherId : myId;
            float angle = (low * 31u + high) * 2.399963f; // both sides derive the same axis from the pair
            var axis = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            return myId < otherId ? axis : -axis;
        }
    }
}
