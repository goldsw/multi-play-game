using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.Editor
{
    internal static class LocalSkillDebugSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/SkillDebug.unity";
        private const string PlayerPrefabPath = "Assets/Prefabs/CubePlayer.prefab";
        private const string PrefabRegistryPath = "Assets/Prefabs/NetworkPrefabs.asset";

        [MenuItem("Tools/Mushroom Survival/Create Local Skill Debug Scene")]
        public static void CreateScene()
        {
            if (!File.Exists(InGameSceneSetup.ScenePath))
                throw new System.InvalidOperationException("Create the InGame scene before creating the skill debug scene.");

            if (!File.Exists(ScenePath) && !AssetDatabase.CopyAsset(InGameSceneSetup.ScenePath, ScenePath))
                throw new System.InvalidOperationException("Could not copy the InGame scene to the skill debug scene path.");

            var playerAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            var registry = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabRegistryPath);
            if (playerAsset == null || !playerAsset.TryGetComponent<NetworkObject>(out var playerPrefab))
                throw new System.InvalidOperationException("CubePlayer network prefab is missing.");
            if (registry == null)
                throw new System.InvalidOperationException("NetworkPrefabs.asset is missing.");

            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            var roots = scene.GetRootGameObjects();
            var spawner = roots.SelectMany(root => root.GetComponentsInChildren<NetworkPlayerSpawner>(true)).FirstOrDefault();
            if (spawner == null || spawner.SpawnPoints == null || spawner.SpawnPoints.Count == 0)
                throw new System.InvalidOperationException("The copied InGame scene has no player spawn point.");

            var effectObjects = spawner.GetComponent<EffectObjectManager>();
            if (effectObjects == null)
                throw new System.InvalidOperationException("InGameComposition is missing EffectObjectManager.");

            var targetSpawnObject = roots.FirstOrDefault(root => root.name == "SkillDebugTargetSpawn");
            if (targetSpawnObject == null)
            {
                targetSpawnObject = new GameObject("SkillDebugTargetSpawn");
                SceneManager.MoveGameObjectToScene(targetSpawnObject, scene);
            }
            var playerSpawnPoint = spawner.SpawnPoints[0];
            targetSpawnObject.transform.SetPositionAndRotation(
                playerSpawnPoint.position + playerSpawnPoint.forward * 1.35f,
                playerSpawnPoint.rotation);

            var network = roots.SelectMany(root => root.GetComponentsInChildren<NetworkManager>(true)).FirstOrDefault();
            if (network == null)
            {
                var networkObject = new GameObject("LocalSkillDebugNetworkManager");
                SceneManager.MoveGameObjectToScene(networkObject, scene);
                network = networkObject.AddComponent<NetworkManager>();
                networkObject.AddComponent<UnityTransport>();
            }

            var transport = network.GetComponent<UnityTransport>();
            if (transport == null)
                transport = network.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 17778);
            network.NetworkConfig.NetworkTransport = transport;
            network.NetworkConfig.ConnectionApproval = false;
            network.NetworkConfig.TickRate = 30;
            network.NetworkConfig.PlayerPrefab = null;
            network.NetworkConfig.Prefabs.NetworkPrefabsLists.Clear();
            network.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(registry);

            var state = roots.SelectMany(root => root.GetComponentsInChildren<SessionNetworkState>(true)).FirstOrDefault();
            if (state == null)
            {
                var stateObject = new GameObject("SessionNetworkState");
                SceneManager.MoveGameObjectToScene(stateObject, scene);
                stateObject.AddComponent<NetworkObject>();
                state = stateObject.AddComponent<SessionNetworkState>();
            }

            foreach (var controller in roots.SelectMany(root => root.GetComponentsInChildren<InGameSceneController>(true)))
                controller.enabled = false;

            var driverObject = roots.FirstOrDefault(root => root.name == "LocalSkillDebugController");
            if (driverObject == null)
            {
                driverObject = new GameObject("LocalSkillDebugController");
                SceneManager.MoveGameObjectToScene(driverObject, scene);
            }
            var driver = driverObject.GetComponent<LocalSkillDebugSceneController>();
            if (driver == null)
                driver = driverObject.AddComponent<LocalSkillDebugSceneController>();
            driver.Configure(network, state, effectObjects, playerPrefab, playerSpawnPoint,
                playerPrefab, targetSpawnObject.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorUtility.SetDirty(network);
            AssetDatabase.SaveAssets();

            if (previous.IsValid() && previous.isLoaded && previous != scene)
                SceneManager.SetActiveScene(scene);
            Debug.Log("Local skill debug scene ready: " + ScenePath);
        }
    }
}
