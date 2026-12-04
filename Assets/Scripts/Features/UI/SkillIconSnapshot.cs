using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>What the skill button shows at one moment of host time, derived from the synchronized charge ends.</summary>
    public readonly struct SkillIconSnapshot
    {
        public SkillIconSnapshot(int readyCharges, int capacity, bool inUse, float cooldownProgress, float effectRemaining)
        {
            ReadyCharges = readyCharges;
            Capacity = capacity;
            InUse = inUse;
            CooldownProgress = cooldownProgress;
            EffectRemaining = effectRemaining;
        }

        public int ReadyCharges { get; }
        public int Capacity { get; }
        public bool InUse { get; }
        /// <summary>0 to 1 toward the next charge; 1 when nothing is recharging.</summary>
        public float CooldownProgress { get; }
        /// <summary>1 to 0 over a lasting effect that delays the cooldown; 0 for every other skill.</summary>
        public float EffectRemaining { get; }

        public static SkillIconSnapshot From(SkillCaster caster, SkillDefinition skill, double now)
        {
            double nextEnd = double.PositiveInfinity;
            double lastEnd = 0d;
            for (int charge = 0; charge < skill.Charges; charge++)
            {
                double end = caster.GetRechargeEnd(charge);
                if (end > now && end < nextEnd)
                    nextEnd = end;
                if (end > lastEnd)
                    lastEnd = end;
            }

            double usingEndsAt = 0d;
            if (skill.CooldownAfterEffect)
                usingEndsAt = caster.ActiveEndsAt;
            else if (lastEnd > 0d)
                usingEndsAt = lastEnd - skill.CooldownSeconds + skill.UsingSeconds; // the latest cast started that charge
            bool inUse = usingEndsAt > now;

            float progress = double.IsPositiveInfinity(nextEnd) || skill.CooldownSeconds <= 0f
                ? 1f
                : 1f - Mathf.Clamp01((float)((nextEnd - now) / skill.CooldownSeconds));
            float effectRemaining = inUse && skill.CooldownAfterEffect
                ? Mathf.Clamp01((float)((usingEndsAt - now) / skill.UsingSeconds))
                : 0f;
            return new SkillIconSnapshot(caster.GetReadyChargeCount(now), skill.Charges, inUse, progress, effectRemaining);
        }
    }
}
