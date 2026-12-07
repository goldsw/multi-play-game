using System;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(EffectManager))]
    public sealed class CharacterStateMachine : NetworkBehaviour
    {
        private readonly NetworkVariable<CharacterEffects> effectFlags = new();
        private readonly NetworkVariable<EliminationResult> elimination = new();
        private readonly NetworkVariable<double> castEndsAt = new();
        private readonly NetworkVariable<bool> castIsItem = new();
        private EffectManager effects;
        private Vector3 previousPosition;
        private double lastMovedAt = double.NegativeInfinity;

        public CharacterAction Action { get; private set; }
        public CharacterEffects Effects => effectFlags.Value;
        // True while the current cast is a thrown item (plays the shared throw clip) rather than a skill.
        public bool CastIsItem => castIsItem.Value;
        public EliminationResult Elimination => elimination.Value;
        public bool IsEliminated => Elimination.Rank > 0;
        public bool StopsMovement => IsEliminated || (Effects & CharacterEffects.Stunned) != 0;
        public bool AllowsPlayerActions => IsSpawned && !IsEliminated &&
            (Effects & (CharacterEffects.Stunned | CharacterEffects.ForcedMovement)) == 0;
        public bool AllowsItemUse => AllowsPlayerActions;

        public event Action<CharacterAction, CharacterAction> ActionChanged;
        public event Action<CharacterEffects, CharacterEffects> EffectsChanged;
        public event Action<bool> EliminatedChanged;

        private void Awake() => effects = GetComponent<EffectManager>();

        public override void OnNetworkSpawn()
        {
            previousPosition = transform.position;
            lastMovedAt = double.NegativeInfinity;
            effectFlags.OnValueChanged += OnEffectsChanged;
            elimination.OnValueChanged += OnEliminatedChanged;
            if (IsServer)
            {
                effects.ActiveEffectsChanged += RefreshEffects;
                RefreshEffects();
            }
            EffectsChanged?.Invoke(CharacterEffects.None, Effects);
            if (IsEliminated)
                EliminatedChanged?.Invoke(true);
        }

        public override void OnNetworkDespawn()
        {
            effectFlags.OnValueChanged -= OnEffectsChanged;
            elimination.OnValueChanged -= OnEliminatedChanged;
            effects.ActiveEffectsChanged -= RefreshEffects;
            TransitionTo(CharacterAction.Idle);
        }

        internal void SetEliminated(EliminationResult result)
        {
            if (!IsSpawned || !IsServer || IsEliminated)
                return;

            elimination.Value = result;
            effects.ClearEffects();
        }

        internal void PlayCast(bool item = false)
        {
            if (!IsServer)
                return;
            castIsItem.Value = item;
            castEndsAt.Value = NetworkManager.ServerTime.Time + 0.25d;
        }

        private void LateUpdate()
        {
            if (!IsSpawned)
                return;

            var delta = transform.position - previousPosition;
            previousPosition = transform.position;
            delta.y = 0f;
            TransitionTo(ResolveAction(delta));
        }

        private CharacterAction ResolveAction(Vector3 planarDelta)
        {
            if (IsEliminated)
                return CharacterAction.Eliminated;
            if ((Effects & CharacterEffects.Stunned) != 0)
                return CharacterAction.Stunned;
            if ((Effects & CharacterEffects.ForcedMovement) != 0)
                return CharacterAction.ForcedMovement;
            if (castEndsAt.Value > NetworkManager.ServerTime.Time)
                return CharacterAction.Casting;
            if (planarDelta.sqrMagnitude > 0.000001f)
                lastMovedAt = Time.unscaledTimeAsDouble;
            return Time.unscaledTimeAsDouble - lastMovedAt < 0.12d ? CharacterAction.Walking : CharacterAction.Idle;
        }

        private void TransitionTo(CharacterAction next)
        {
            if (next == Action)
                return;

            var previous = Action;
            Action = next;
            ActionChanged?.Invoke(previous, next);
        }

        private void RefreshEffects()
        {
            CharacterEffects next = CharacterEffects.None;
            foreach (var active in effects.ActiveEffects)
                next |= active.Request.Definition.CharacterFlags;
            effectFlags.Value = next;
        }

        private void OnEffectsChanged(CharacterEffects previous, CharacterEffects current) =>
            EffectsChanged?.Invoke(previous, current);

        private void OnEliminatedChanged(EliminationResult previous, EliminationResult current) =>
            EliminatedChanged?.Invoke(current.Rank > 0);
    }
}
