using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomSurvival
{
    [RequireComponent(typeof(Rigidbody), typeof(PlayerMovementBlocker), typeof(WallContactResponse))]
    [RequireComponent(typeof(GroundMovement))]
    [RequireComponent(typeof(MovementEffectSync))]
    public sealed class RigidbodyMovement : NetworkBehaviour
    {
        [SerializeField] private InputActionAsset inputActions;

        private Rigidbody body;
        private PlayerMovementBlocker blocker;
        private WallContactResponse wallResponse;
        private GroundMovement ground;
        private MovementEffectSync effects;
        private SoftSeparation separation;
        private ContactImpulseReceiver impulse;
        private CharacterStateMachine character;
        private InputAction moveAction;

        public Vector2 Facing { get; private set; } = Vector2.up;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            blocker = GetComponent<PlayerMovementBlocker>();
            wallResponse = GetComponent<WallContactResponse>();
            ground = GetComponent<GroundMovement>();
            effects = GetComponent<MovementEffectSync>();
            character = GetComponent<CharacterStateMachine>();
            separation = GetComponent<SoftSeparation>();
            impulse = GetComponent<ContactImpulseReceiver>();
        }

        public void Configure(InputActionAsset actions)
        {
            inputActions = actions;

            if (IsSpawned && IsOwner)
            {
                ReleaseInput();
                EnableInput();
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                EnableInput();
            }
        }

        public override void OnGainedOwnership()
        {
            EnableInput();
        }

        public override void OnLostOwnership()
        {
            ReleaseInput();
            wallResponse.ClearContacts();
        }

        public override void OnNetworkDespawn()
        {
            ReleaseInput();
            wallResponse.ClearContacts();
        }

        private void EnableInput()
        {
            if (moveAction != null || inputActions == null)
            {
                return;
            }

            moveAction = inputActions.FindAction(MovementSettings.MoveActionPath, throwIfNotFound: true).Clone();
            moveAction.Enable();
        }

        private void ReleaseInput()
        {
            moveAction?.Dispose();
            moveAction = null;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner || body.isKinematic || moveAction == null)
            {
                return;
            }

            var effectState = effects != null ? effects.State : MovementEffectState.Neutral;
            var velocity = body.linearVelocity;
            // The separation push is its own velocity: it is kept out of the input-driven part below, so the walking
            // acceleration does not brake a push that is separating overlapping bodies.
            var pushed = separation != null ? separation.Velocity : Vector2.zero;
            var alreadyPushed = separation != null ? separation.PreviousVelocity : Vector2.zero;
            if (impulse != null)
            {
                pushed += impulse.Velocity;
                alreadyPushed += impulse.PreviousVelocity;
            }
            if (effectState.Stunned || character?.IsEliminated == true ||
                (!effectState.HasForcedMovement && character?.StopsMovement == true))
            {
                body.linearVelocity = ground.Drive(new Vector3(pushed.x, 0f, pushed.y), velocity);
                return;
            }

            var desiredVelocity = effectState.ForcedPlanarVelocity;
            if (!effectState.HasForcedMovement)
            {
                var input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);
                if (input.sqrMagnitude > 0.01f)
                    Facing = input.normalized;
                desiredVelocity = input * (MovementSettings.Speed * effectState.SpeedMultiplier);
            }

            var ownVelocity = Vector2.MoveTowards(new Vector2(velocity.x, velocity.z) - alreadyPushed, desiredVelocity,
                MovementSettings.Acceleration * Time.fixedDeltaTime);
            if (separation != null)
                ownVelocity = separation.LimitApproach(ownVelocity);
            var planarVelocity = ownVelocity + pushed;
            // The ground layer turns the planar velocity into the velocity along the floor under the feet (3D: up a
            // ramp, over a ledge, down to the floor at the crest); in the air only gravity changes the vertical part.
            var targetVelocity = blocker.LimitHorizontalVelocity(
                ground.Drive(new Vector3(planarVelocity.x, 0f, planarVelocity.y), velocity));
            var movementForce = (targetVelocity - velocity) * (body.mass / Time.fixedDeltaTime);
            body.AddForce(movementForce, ForceMode.Force);
            // A ledge that is being climbed is not a wall: its contacts must not hold the climb back.
            if (ground.IsStepping)
                wallResponse.ClearContacts();
            else
                wallResponse.ApplyReaction(movementForce);
        }
    }
}
