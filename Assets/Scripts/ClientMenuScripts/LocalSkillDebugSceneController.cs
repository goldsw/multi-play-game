using System;
using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MushroomSurvival
{
    /// <summary>
    /// Starts one local NGO host and spawns the project's real player prefab so SkillCaster,
    /// EffectManager, EffectObject and the client VFX presenter run through their normal code paths.
    /// This scene does not connect to Relay or start a second client.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LocalSkillDebugSceneController : MonoBehaviour
    {
        [Header("Play controls: F1 Fish, F2 Duck Egg, F3 Dog, F4 Rabbit, F5 Tagger, F6 Cast")]
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private SessionNetworkState sessionState;
        [SerializeField] private EffectObjectManager effectObjects;
        [SerializeField] private NetworkObject playerPrefab;
        [SerializeField] private Transform spawnPoint;
        [SerializeField] private NetworkObject targetPrefab;
        [SerializeField] private Transform targetSpawnPoint;

        private SkillCaster caster;
        private bool ready;

        public void Configure(
            NetworkManager manager,
            SessionNetworkState state,
            EffectObjectManager objectManager,
            NetworkObject player,
            Transform startPoint,
            NetworkObject trainingTarget,
            Transform targetPoint)
        {
            networkManager = manager;
            sessionState = state;
            effectObjects = objectManager;
            playerPrefab = player;
            spawnPoint = startPoint;
            targetPrefab = trainingTarget;
            targetSpawnPoint = targetPoint;
        }

        private void Awake()
        {
            if (sessionState != null)
                sessionState.Initialize(new SlotManager());
        }

        private void Start()
        {
            if (networkManager == null || sessionState == null || effectObjects == null ||
                playerPrefab == null || spawnPoint == null || targetPrefab == null || targetSpawnPoint == null)
            {
                Debug.LogError("Local skill debug scene has missing Inspector references.", this);
                enabled = false;
                return;
            }

            if (!networkManager.StartHost())
            {
                Debug.LogError("Could not start the local skill debug host. Check the Console for NGO setup errors.", this);
                enabled = false;
                return;
            }

            StartCoroutine(SpawnLocalPlayer());
        }

        private IEnumerator SpawnLocalPlayer()
        {
            float deadline = Time.realtimeSinceStartup + 10f;
            while (networkManager != null && networkManager.IsListening &&
                   (!networkManager.IsHost || !sessionState.IsSpawned))
            {
                if (Time.realtimeSinceStartup >= deadline)
                {
                    Debug.LogError("Timed out waiting for the local SessionNetworkState to spawn.", this);
                    yield break;
                }
                yield return null;
            }

            if (networkManager == null || !networkManager.IsHost || !sessionState.IsSpawned)
                yield break;

            sessionState.PublishStatus(SessionStatus.Playing);

            var player = Instantiate(playerPrefab, spawnPoint.position, spawnPoint.rotation);
            player.name = "Local Skill Debug Player";
            caster = player.GetComponent<SkillCaster>();
            if (caster == null)
            {
                Destroy(player.gameObject);
                Debug.LogError("CubePlayer prefab is missing SkillCaster.", this);
                yield break;
            }

            caster.Initialize(effectObjects, sessionState, 0);
            NetworkObject target = null;
            try
            {
                // Keep the real caster owned by the local client, but leave the sole PlayerObject slot
                // for the practice cube so EffectObject.IsEligibleTarget accepts it without a second client.
                player.SpawnWithOwnership(networkManager.LocalClientId, destroyWithScene: true);

                target = Instantiate(targetPrefab, targetSpawnPoint.position, targetSpawnPoint.rotation);
                target.name = "Effect Target Cube";
                PrepareTargetCube(target);
                target.SpawnAsPlayerObject(networkManager.LocalClientId, destroyWithScene: true);
            }
            catch (Exception exception)
            {
                DespawnOrDestroy(target);
                DespawnOrDestroy(player);
                Debug.LogException(exception, this);
                yield break;
            }

            yield return null;
            SelectRunnerSkill("SK002");
            ready = true;
            Debug.Log("Local skill debug ready. F1 Fish, F2 Duck Egg, F3 Dog, F4 Rabbit, F5 Tagger, F6 Cast. Aim at the orange cube.", this);
        }

        private void Update()
        {
            if (!ready || caster == null || !caster.IsSpawned || Keyboard.current == null)
                return;

            var keyboard = Keyboard.current;
            if (keyboard.f1Key.wasPressedThisFrame) SelectRunnerSkill("SK002");
            else if (keyboard.f2Key.wasPressedThisFrame) SelectRunnerSkill("SK004");
            else if (keyboard.f3Key.wasPressedThisFrame) SelectRunnerSkill("SK001");
            else if (keyboard.f4Key.wasPressedThisFrame) SelectRunnerSkill("SK003");
            else if (keyboard.f5Key.wasPressedThisFrame)
            {
                caster.SetTagger(true);
                Debug.Log("Local skill debug selected SK006 (Tagger Trap). Press F6 to cast.", this);
            }
            else if (keyboard.f6Key.wasPressedThisFrame)
            {
                caster.RequestCast();
                Debug.Log($"Local skill debug cast requested: {caster.Skill?.SkillId ?? "none"}.", this);
            }
        }

        private void SelectRunnerSkill(string skillId)
        {
            caster.SetTagger(false);
            if (caster.SetRunnerSkill(skillId))
                Debug.Log($"Local skill debug selected {skillId}. Press F6 to cast.", this);
            else
                Debug.LogError($"CubePlayer does not have runner skill {skillId} configured.", this);
        }

        private static void PrepareTargetCube(NetworkObject target)
        {
            Disable<SkillCaster>(target);
            Disable<SkillInput>(target);
            Disable<SkillRangePreview>(target);
            Disable<RigidbodyMovement>(target);
            Disable<ItemInput>(target);
            Disable<PlayerItemInventory>(target);
            Disable<CharacterModelView>(target);
            Disable<CharacterAnimator>(target);
            Disable<MushroomTaggerVisual>(target);
            Disable<Test_eliminated>(target);

            var body = target.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.useGravity = false;
                body.constraints = RigidbodyConstraints.FreezeAll;
                body.isKinematic = true;
            }

            var renderer = target.GetComponent<Renderer>();
            if (renderer != null)
            {
                var color = new Color(1f, 0.28f, 0.035f, 1f);
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                renderer.SetPropertyBlock(block);
            }
        }

        private static void Disable<T>(NetworkObject target) where T : Behaviour
        {
            var component = target.GetComponent<T>();
            if (component != null)
                component.enabled = false;
        }

        private static void DespawnOrDestroy(NetworkObject item)
        {
            if (item == null)
                return;

            if (item.IsSpawned)
                item.Despawn();
            else
                Destroy(item.gameObject);
        }

        private void OnDrawGizmos()
        {
            if (targetSpawnPoint == null)
                return;

            Gizmos.color = new Color(1f, 0.28f, 0.035f, 1f);
            Gizmos.DrawWireCube(targetSpawnPoint.position, Vector3.one);
            if (spawnPoint != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawLine(spawnPoint.position, targetSpawnPoint.position);
            }
        }

        private void OnDestroy()
        {
            if (networkManager != null && networkManager.IsListening && networkManager.IsHost)
                networkManager.Shutdown();
        }
    }
}
