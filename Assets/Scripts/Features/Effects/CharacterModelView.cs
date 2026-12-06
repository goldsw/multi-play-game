using MushroomSurvival.ClientUI;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    // Shows the rigged character model a player picked in the lobby, as a child of the player object. The model is
    // display only: the player's collider, physics, hit circle and network objects stay exactly as they are, and the
    // cube stays visible if no model can be found.
    //
    // Every peer builds the same model from state they already have: the owner's slot in SessionNetworkState carries
    // the character ID and the equipped skin ID, and ClientMenuCatalog.ResolveModelPrefab turns them into a prefab
    // with the rule the lobby preview uses. Nothing new is synchronized.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterStateMachine))]
    public sealed class CharacterModelView : NetworkBehaviour
    {
        private const string PivotName = "Character Model";
        private const float RetrySeconds = 0.5f;

        [SerializeField, Tooltip("Menu catalog that maps a character ID and a skin ID to a model prefab and its sounds.")]
        private ClientMenuCatalog catalog;
        [SerializeField, Tooltip("The cube's renderer. It is hidden while a model is shown.")]
        private Renderer placeholder;
        [SerializeField, Min(0.1f), Tooltip("Model height as a fraction of the player collider's height.")]
        private float heightFill = 1f;
        [SerializeField, Min(0f), Tooltip("How fast the model turns towards its walking direction.")]
        private float turnDegreesPerSecond = 720f;
        [SerializeField, Min(0f), Tooltip("Walking speed below which the model keeps its facing.")]
        private float turnMinimumSpeed = 0.3f;

        private CharacterStateMachine state;
        private CharacterAnimator driver;
        private CharacterVisibility visibility;
        private Collider body;
        private SessionNetworkState session;
        private Transform pivot;
        private SkinSoundSet sounds;
        private Vector3 previousPosition;
        private float yaw;
        private float nextAttemptAt;

        // The root of the shown model, or null while the cube is shown.
        public GameObject Model { get; private set; }
        // The prefab the model was made from.
        public GameObject ModelPrefab { get; private set; }
        public Animator Animator { get; private set; }
        public ClientCharacterId Character { get; private set; }
        public string SkinId { get; private set; } = string.Empty;
        // What turns with the walking direction. Crowns and other markers follow this, not the unrotated player root.
        public Transform Visual => pivot != null ? pivot : transform;

        public void Configure(ClientMenuCatalog menuCatalog, Renderer cube)
        {
            catalog = menuCatalog;
            placeholder = cube;
        }

        private void Awake()
        {
            state = GetComponent<CharacterStateMachine>();
            driver = GetComponent<CharacterAnimator>();
            visibility = GetComponent<CharacterVisibility>();
            body = GetComponent<Collider>();
            if (placeholder == null)
                placeholder = GetComponent<Renderer>();
        }

        public override void OnNetworkSpawn()
        {
            session = FindFirstObjectByType<SessionNetworkState>();
            state.ActionChanged += OnActionChanged;
            previousPosition = transform.position;
            yaw = transform.eulerAngles.y;
            TryAttach();
        }

        public override void OnNetworkDespawn()
        {
            state.ActionChanged -= OnActionChanged;
            session = null;
        }

        private void LateUpdate()
        {
            if (!IsSpawned)
                return;
            if (Model == null && Time.unscaledTime >= nextAttemptAt)
                TryAttach();
            Face();
        }

        // The slot list can arrive after the player object does, so a missing slot is tried again a bit later.
        private void TryAttach()
        {
            nextAttemptAt = Time.unscaledTime + RetrySeconds;
            if (Model != null || catalog == null)
                return;
            if (session == null)
                session = FindFirstObjectByType<SessionNetworkState>();
            if (session == null || !session.TryGetSlot(OwnerClientId, out var slot))
                return;

            var character = ClientMenuCatalog.ToClientCharacterId(slot.CharacterId);
            var skinId = slot.SkinId.ToString();
            var prefab = catalog.ResolveModelPrefab(skinId, character);
            if (prefab == null)
                return;
            Attach(prefab, character, skinId);
        }

        private void Attach(GameObject prefab, ClientCharacterId character, string skinId)
        {
            pivot = new GameObject(PivotName).transform;
            pivot.SetParent(transform, false);
            pivot.rotation = Quaternion.Euler(0f, yaw, 0f);

            var model = Instantiate(prefab, pivot, false);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;
            model.SetActive(true);
            // Display only: whatever physics the model prefab brings must not touch the player's own.
            foreach (var collider in model.GetComponentsInChildren<Collider>(true))
                Destroy(collider);
            foreach (var rigidbody in model.GetComponentsInChildren<Rigidbody>(true))
                Destroy(rigidbody);
            SetLayerRecursively(model.transform, gameObject.layer);
            Fit(model.transform);

            Model = model;
            ModelPrefab = prefab;
            Character = character;
            SkinId = skinId;
            sounds = catalog.FindSkinSoundSet(
                string.IsNullOrEmpty(skinId) ? ClientMenuCatalog.DefaultSkinId : skinId, character);
            if (placeholder != null)
                placeholder.enabled = false;

            Animator = model.GetComponentInChildren<Animator>(true);
            if (Animator != null)
            {
                Animator.applyRootMotion = false;
                if (driver != null)
                    driver.Bind(Animator, Animator.runtimeAnimatorController);
            }
            if (visibility != null)
                visibility.Refresh();
        }

        // Scales the model to the cube's height and stands its feet on the bottom of the player's collider.
        private void Fit(Transform model)
        {
            float floor = body != null ? body.bounds.min.y : transform.position.y - 0.5f;
            float height = body != null ? body.bounds.size.y : 1f;
            ModelFootAlignment.FitHeight(model, height * heightFill);
            ModelFootAlignment.StandOn(model, floor);
        }

        // Turns the model, not the player, towards where it walks. Every peer reads the movement from the position.
        private void Face()
        {
            var position = transform.position;
            var delta = position - previousPosition;
            previousPosition = position;
            delta.y = 0f;
            if (pivot == null || Time.deltaTime <= 0f)
                return;

            if (delta.magnitude / Time.deltaTime >= turnMinimumSpeed)
            {
                float target = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
                yaw = Mathf.MoveTowardsAngle(yaw, target, turnDegreesPerSecond * Time.deltaTime);
            }
            pivot.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        // Silently does nothing while the skin's sound set or its clip is empty.
        private void OnActionChanged(CharacterAction previous, CharacterAction current)
        {
            if (current == CharacterAction.Casting && SkinSoundSet.TryGetClip(sounds, SkinSoundEvent.SkillUse, out var clip))
                AudioSource.PlayClipAtPoint(clip, transform.position, GameAudioSettings.EffectsVolume);
        }

        private static void SetLayerRecursively(Transform root, int layer)
        {
            root.gameObject.layer = layer;
            for (int index = 0; index < root.childCount; index++)
                SetLayerRecursively(root.GetChild(index), layer);
        }
    }
}
