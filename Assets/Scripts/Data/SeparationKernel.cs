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

        /// <summary>
        /// Where the other body probably is now: its replicated centre led towards me by its approach velocity over the
        /// replication delay. It is never led away from me, and the lead stops at my centre along the line between us,
        /// so a prediction alone neither lets me walk deeper nor puts the other behind me.
        /// </summary>
        public static Vector2 Predict(Vector2 myCenter, Vector2 replica, Vector2 velocity, float delay)
        {
            var lead = velocity * delay;
            var toMe = myCenter - replica;
            float gap = toMe.magnitude;
            if (gap <= MinDistance)
                return replica;
            toMe /= gap;
            float approach = Vector2.Dot(lead, toMe);
            float excess = approach < 0f ? approach : Mathf.Max(0f, approach - gap);
            if (excess != 0f)
                lead -= toMe * excess;
            return replica + lead;
        }

        /// <summary>
        /// Direction of an ongoing contact. A shallow overlap may turn freely; deeper than <paramref name="holdDistance"/>,
        /// or when the other appears behind me, the previous side is kept so the push never leads through its centre.
        /// <paramref name="distance"/> becomes the remaining distance on that side (0 once the centres have crossed).
        /// </summary>
        public static Vector2 HoldSide(Vector2 current, Vector2 held, ref float distance, float holdDistance,
            Vector2 fromOther)
        {
            bool behind = Vector2.Dot(current, held) <= 0f;
            if (behind)
                distance = Mathf.Max(0f, Vector2.Dot(fromOther, held));
            return behind || distance < holdDistance ? held : current;
        }

        /// <summary>
        /// Share of the force a contact seen <paramref name="delay"/> seconds late may use. The push is a stiff loop;
        /// with a later replica it overshoots unless it is weakened, about with the square of the delay.
        /// </summary>
        public static float DelayGain(float delay, float stableDelay)
        {
            if (delay <= stableDelay)
                return 1f;
            float ratio = stableDelay / delay;
            return ratio * ratio;
        }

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
