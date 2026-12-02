using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// The mushroom bomb's fuse and the stun a carrier gets when the bomb is passed to it. Host only.
    /// MatchPlayerStateManager asks this each physics tick and owns elimination, ranking and the match end.
    /// The remaining time is deliberately not shown to players. A disabled component turns the rule off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MushroomMatchRoundController : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float fuseDurationSeconds = 15f;
        [SerializeField, Min(0.01f)] private float transferStunSeconds = 2f;
        [SerializeField] private MovementEffectDefinition transferStunEffect;

        private double explodesAt;
        private double stunEndsAt;

        public float FuseSeconds => Mathf.Max(0.1f, fuseDurationSeconds);
        public float TransferStunSeconds => Mathf.Max(0.01f, transferStunSeconds);
        public double ExplodesAt => explodesAt;

        public void Configure(MovementEffectDefinition stunEffect) => transferStunEffect = stunEffect;

        // A new fuse with no stun: the first carrier, and the one picked after an explosion or a departure.
        public void Light(double now)
        {
            explodesAt = now + FuseSeconds;
            stunEndsAt = 0d;
        }

        public bool IsDue(double now) => now >= explodesAt;

        // While the new carrier is stunned it cannot pass the bomb on.
        public bool IsPassBlocked(double now) => now < stunEndsAt;

        // The bomb was passed by touch: the fuse keeps burning and the new carrier is stunned.
        public void Pass(NetworkObject carrier, double now)
        {
            stunEndsAt = now + TransferStunSeconds;
            if (transferStunEffect == null || !carrier.TryGetComponent<EffectManager>(out var effects) ||
                !effects.TryEnqueue(new EffectRequest(transferStunEffect,
                    sourcePlayerId: carrier.NetworkObjectId, durationSeconds: TransferStunSeconds)))
                Debug.LogWarning("The mushroom transfer stun effect could not be applied.", this);
        }
    }
}
