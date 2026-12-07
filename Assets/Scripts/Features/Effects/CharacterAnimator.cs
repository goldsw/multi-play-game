using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    // Drives the shared character Animator Controller from state every peer already has:
    // CharacterStateMachine (action, effects, elimination), SkillCaster (current skill) and
    // SessionNetworkState (winner). Nothing new is synchronized.
    //
    // Each instance wraps the character's AnimatorOverrideController in a private runtime copy so the Skill
    // slot can be swapped per cast without touching other players. Empty clips are tolerated everywhere.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterStateMachine))]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        public const string IdleSlot = "Anim_Idle";
        public const string MoveSlot = "Anim_Move";
        public const string SkillSlot = "Anim_Skill";
        public const string StatusEffectSlot = "Anim_StatusEffect";
        public const string EliminatedSlot = "Anim_Eliminated";
        public const string VictorySlot = "Anim_Victory";
        public const string ThrowSlot = "Anim_Throw";

        public static readonly int SpeedParameter = Animator.StringToHash("Speed");
        public static readonly int SkillParameter = Animator.StringToHash("Skill");
        public static readonly int ThrowParameter = Animator.StringToHash("Throw");
        public static readonly int StunnedParameter = Animator.StringToHash("Stunned");
        public static readonly int EliminatedParameter = Animator.StringToHash("Eliminated");
        public static readonly int VictoryParameter = Animator.StringToHash("Victory");
        private static readonly int ActionParameter = Animator.StringToHash("CharacterAction");
        private static readonly int EffectsParameter = Animator.StringToHash("CharacterEffects");

        private const float SpeedUpDamp = 0.08f;
        // Slowing down follows almost at once so Move ends with the walk. Not zero: a remote character can stall for
        // a frame between network updates, which must not drop it to Idle.
        private const float SpeedDownDamp = 0.02f;

        [SerializeField] private Animator animator;
        [Tooltip("The character's AnimatorOverrideController. Assigned to the Animator when set.")]
        [SerializeField] private RuntimeAnimatorController controller;

        private CharacterStateMachine state;
        private SkillCaster skills;
        private SessionNetworkState session;
        private AnimatorOverrideController runtimeController;
        private readonly List<KeyValuePair<AnimationClip, AnimationClip>> overrides = new();
        private readonly HashSet<int> parameters = new();
        private Vector3 previousPosition;
        private bool hasPreviousPosition;

        public Animator Animator => animator;
        public float Speed { get; private set; }

        // The Victory clip (Dancing) a character's override controller plays, or false when the slot is empty.
        public static bool TryGetVictoryClip(RuntimeAnimatorController controller, out AnimationClip clip)
        {
            clip = null;
            if (controller is AnimatorOverrideController overrideController)
            {
                var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
                overrideController.GetOverrides(pairs);
                foreach (var pair in pairs)
                    if (pair.Key != null && pair.Key.name == VictorySlot && pair.Value != null && !pair.Value.empty)
                        clip = pair.Value;
            }
            return clip != null;
        }

        private void Awake()
        {
            state = GetComponent<CharacterStateMachine>();
            skills = GetComponent<SkillCaster>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
            Bind(animator, controller);
        }

        // Called by whoever attaches the character model (which owns the Animator) once it exists.
        public void Bind(Animator target, RuntimeAnimatorController source)
        {
            animator = target;
            controller = source;
            runtimeController = null;
            parameters.Clear();
            overrides.Clear();
            if (animator == null)
                return;

            if (source is AnimatorOverrideController asset && asset.runtimeAnimatorController != null)
            {
                runtimeController = new AnimatorOverrideController(asset.runtimeAnimatorController)
                {
                    name = asset.name + " (runtime)"
                };
                asset.GetOverrides(overrides);
                runtimeController.ApplyOverrides(overrides);
                animator.runtimeAnimatorController = runtimeController;
            }
            else if (source != null)
            {
                animator.runtimeAnimatorController = source;
            }

            if (animator.runtimeAnimatorController == null)
                return;
            foreach (var parameter in animator.parameters)
                parameters.Add(parameter.nameHash);
            ApplyStatusEffectFallback();
            hasPreviousPosition = false;
            // A model attached after the state changed (late join, eliminated or stunned already) still shows it.
            if (isActiveAndEnabled && state != null)
                ApplyCurrentState();
        }

        private void OnEnable()
        {
            state.ActionChanged += OnActionChanged;
            state.EffectsChanged += OnEffectsChanged;
            state.EliminatedChanged += OnEliminatedChanged;
            session = FindFirstObjectByType<SessionNetworkState>();
            if (session != null)
                session.WinnerChanged += OnWinnerChanged;
            hasPreviousPosition = false;
            ApplyCurrentState();
        }

        private void ApplyCurrentState()
        {
            OnEffectsChanged(state.Effects, state.Effects);
            OnEliminatedChanged(state.IsEliminated);
            OnWinnerChanged();
        }

        private void OnDisable()
        {
            state.ActionChanged -= OnActionChanged;
            state.EffectsChanged -= OnEffectsChanged;
            state.EliminatedChanged -= OnEliminatedChanged;
            if (session != null)
                session.WinnerChanged -= OnWinnerChanged;
            session = null;
        }

        private void LateUpdate()
        {
            var position = transform.position;
            if (hasPreviousPosition && Time.deltaTime > 0f)
            {
                var delta = position - previousPosition;
                delta.y = 0f;
                Speed = delta.magnitude / Time.deltaTime;
            }
            previousPosition = position;
            hasPreviousPosition = true;
            SetSpeed(Speed);
        }

        // Public so tests and the model-attach step can drive the machine without a network session.
        public void SetSpeed(float speed) => SetSpeed(speed, Time.deltaTime);

        public void SetSpeed(float speed, float deltaTime)
        {
            Speed = speed;
            if (Has(SpeedParameter))
            {
                if (deltaTime > 0f)
                    animator.SetFloat(SpeedParameter, speed,
                        speed < animator.GetFloat(SpeedParameter) ? SpeedDownDamp : SpeedUpDamp, deltaTime);
                else
                    animator.SetFloat(SpeedParameter, speed);
            }
        }

        public void SetStunned(bool stunned)
        {
            if (!Has(StunnedParameter))
                return;
            animator.SetBool(StunnedParameter, stunned);
            if (stunned)
                animator.ResetTrigger(SkillParameter);
        }

        public void SetEliminated(bool eliminated)
        {
            if (Has(EliminatedParameter))
                animator.SetBool(EliminatedParameter, eliminated);
        }

        public void SetVictory(bool victory)
        {
            if (Has(VictoryParameter))
                animator.SetBool(VictoryParameter, victory);
        }

        // Swaps the Skill slot to the skill's clip and fires the trigger. An empty clip skips the Skill state.
        public bool PlaySkill(AnimationClip clip)
        {
            if (clip == null || clip.empty || !Has(SkillParameter) || !SetSlot(SkillSlot, clip))
                return false;
            animator.SetTrigger(SkillParameter);
            return true;
        }

        // Plays the shared throw clip (Throw slot) for a thrown item. An empty slot skips the Throw state.
        public bool PlayThrow()
        {
            var clip = GetSlot(ThrowSlot);
            if (clip == null || clip.empty || !Has(ThrowParameter))
                return false;
            animator.SetTrigger(ThrowParameter);
            return true;
        }

        private void OnActionChanged(CharacterAction previous, CharacterAction current)
        {
            if (current == CharacterAction.Casting)
            {
                if (state.CastIsItem)
                    PlayThrow();
                else
                    PlaySkill(skills != null ? skills.Skill?.AnimationClip : null);
            }
            if (Has(ActionParameter))
                animator.SetInteger(ActionParameter, (int)current);
        }

        private void OnEffectsChanged(CharacterEffects previous, CharacterEffects current)
        {
            SetStunned((current & CharacterEffects.Stunned) != 0);
            if (Has(EffectsParameter))
                animator.SetInteger(EffectsParameter, (int)current);
        }

        private void OnEliminatedChanged(bool eliminated) => SetEliminated(eliminated);

        private void OnWinnerChanged()
        {
            var winner = session != null ? session.Winner : default;
            var owner = state != null && state.IsSpawned ? state.OwnerClientId : ulong.MaxValue;
            SetVictory(winner.IsActive && winner.ClientId == owner);
        }

        private bool Has(int hash) => animator != null && animator.runtimeAnimatorController != null && parameters.Contains(hash);

        // A StatusEffect or Eliminated slot with no clip shows the Idle clip.
        private void ApplyStatusEffectFallback()
        {
            var idle = GetSlot(IdleSlot);
            if (idle == null)
                return;
            foreach (var slot in new[] { StatusEffectSlot, EliminatedSlot })
            {
                var clip = GetSlot(slot);
                if (clip == null || clip.empty)
                    SetSlot(slot, idle);
            }
        }

        private AnimationClip GetSlot(string slot)
        {
            if (runtimeController == null)
                return null;
            foreach (var pair in overrides)
            {
                if (pair.Key != null && pair.Key.name == slot)
                    return pair.Value != null ? pair.Value : pair.Key;
            }
            return null;
        }

        private bool SetSlot(string slot, AnimationClip clip)
        {
            if (runtimeController == null)
                return false;
            for (int index = 0; index < overrides.Count; index++)
            {
                if (overrides[index].Key == null || overrides[index].Key.name != slot)
                    continue;
                overrides[index] = new KeyValuePair<AnimationClip, AnimationClip>(overrides[index].Key, clip);
                runtimeController[overrides[index].Key] = clip;
                return true;
            }
            return false;
        }
    }
}
