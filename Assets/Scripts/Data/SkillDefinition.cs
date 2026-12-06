using UnityEngine;

namespace MushroomSurvival
{
    public enum SkillRangeEnum
    {
        None,
        TargetCircle,
        DirectionLine,
        SelfCircle
    }

    [CreateAssetMenu(menuName = "Mushroom Survival/Skills/Skill Definition")]
    public sealed class SkillDefinition : ScriptableObject
    {
        [SerializeField] private string skillId;
        [SerializeField] private Sprite skillIcon;
        [SerializeField] private SkillRangeEnum skillRangeEnum;
        [SerializeField, Min(0f)] private float skillRange;
        [SerializeField, Min(0f)] private float targetCircleRadius = 0.75f;
        [SerializeField, Min(0f)] private float cooldownSeconds;
        [SerializeField, Min(1)] private int charges = 1;
        [SerializeField] private EffectDefinition effect;
        [SerializeField] private EffectObject spawnPrefab;
        [SerializeField, Min(0)] private int objectLimit;
        [SerializeField, Min(0f)] private float armDelay;
        [SerializeField, Min(0f)] private float objectLifetime;
        [SerializeField, Min(0f)] private float projectileSpeed;
        [SerializeField] private bool cooldownAfterEffect;
        [SerializeField] private SkillIconSet iconSet;
        [Tooltip("Played in the Skill state of the caster's Animator. Empty: the Skill state is skipped.")]
        [SerializeField] private AnimationClip animationClip;
        [Tooltip("How long the button shows the in-use art for a cast that neither lasts nor flies.")]
        [SerializeField, Min(0f)] private float instantUsingSeconds = 0.3f;

        public string SkillId => skillId;
        public Sprite SkillIcon => skillIcon;
        public SkillRangeEnum RangeDisplay => skillRangeEnum;
        public float SkillRange => skillRange;
        public float TargetCircleRadius => targetCircleRadius;
        public float CooldownSeconds => cooldownSeconds;
        public int Charges => charges;
        public EffectDefinition Effect => effect;
        public EffectObject SpawnPrefab => spawnPrefab;
        public int ObjectLimit => objectLimit;
        public float ArmDelay => armDelay;
        public float ObjectLifetime => objectLifetime;
        public float ProjectileSpeed => projectileSpeed;
        public bool CooldownAfterEffect => cooldownAfterEffect;
        public SkillIconSet Icons => iconSet;
        public AnimationClip AnimationClip => animationClip;
        /// <summary>The lasting effect that delays the cooldown, else a projectile's full flight, else the fixed time.</summary>
        public float UsingSeconds => cooldownAfterEffect && effect != null ? effect.DurationSeconds
            : projectileSpeed > 0f ? skillRange / projectileSpeed
            : instantUsingSeconds;
    }
}
