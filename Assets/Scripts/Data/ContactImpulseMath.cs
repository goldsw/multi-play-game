using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Linear impulse of a contact start. With the normal n pointing from body 2 to body 1,
    /// j = -(1 + e) (v_rel . n) / (1/m1 + 1/m2) and the bodies receive +j n and -j n. A fixed body has infinite mass.
    /// </summary>
    internal static class ContactImpulseMath
    {
        /// <param name="mass2">Mass of body 2; pass <see cref="float.PositiveInfinity"/> for a fixed body.</param>
        /// <returns>The speed change of body 1 and body 2 (zero for a fixed one); false when they are not approaching.</returns>
        public static bool TryCompute(SoftSeparationSettings settings, Vector2 velocity1, float mass1,
            Vector2 velocity2, float mass2, Vector2 normal, out Vector2 delta1, out Vector2 delta2)
        {
            delta1 = delta2 = Vector2.zero;
            float approach = Vector2.Dot(velocity1 - velocity2, normal);
            if (-approach < settings.MinApproachSpeed)
                return false;

            float inverseMass2 = float.IsPositiveInfinity(mass2) ? 0f : 1f / mass2;
            float j = -(1f + settings.Restitution) * approach / (1f / mass1 + inverseMass2);
            j = Mathf.Min(j, settings.MaxImpulse);
            delta1 = normal * (j / mass1);
            delta2 = -normal * (j * inverseMass2);
            return true;
        }
    }
}
