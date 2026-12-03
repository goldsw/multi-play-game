using System.Linq;
using MushroomSurvival.ClientUI;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.Editor
{
    // Gives each scene its controller and the UI that controller owns. Safe to run again on a configured scene.
    internal static class SceneControllerSetup
    {
        private const string InGameCanvasName = "In Game Canvas";
        private const string ResultCanvasName = "Result Canvas";

        public static void ConfigureLobby(Scene lobby)
        {
            var bootstrap = FindInScene<LobbyBootstrap>(lobby);
            if (bootstrap == null)
                throw new System.InvalidOperationException("LobbyBootstrap was not found in the lobby scene.");
            var composition = bootstrap.gameObject;
            // Drops components of removed scripts, such as the former LobbyPresenter.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(composition);

            var view = composition.GetComponent<LobbyView>();
            var preview = composition.GetComponent<LobbyPreviewView>();
            var presentation = lobby.GetRootGameObjects().FirstOrDefault(root => root.name == "LobbyPresentation");
            var canvas = composition.transform.Find("Lobby Canvas");
            var network = FindInScene<NetworkManager>(lobby);
            var state = FindInScene<SessionNetworkState>(lobby);
            var manager = FindInScene<SessionManager>(lobby);
            if (view == null || preview == null || presentation == null || canvas == null ||
                network == null || state == null || manager == null)
                throw new System.InvalidOperationException("An existing lobby reference is missing from the lobby scene.");

            if (!composition.TryGetComponent<LobbySceneController>(out var controller))
                controller = composition.AddComponent<LobbySceneController>();
            controller.Configure(view, preview, presentation, canvas.gameObject, FindInScene<ClientMenuController>(lobby));
            bootstrap.Configure(network, state, manager, controller);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(bootstrap);
        }

        public static void ConfigureInGame(GameObject composition)
        {
            if (!composition.TryGetComponent<InGameSceneController>(out var controller))
                controller = composition.AddComponent<InGameSceneController>();
            if (composition.transform.Find(InGameCanvasName) != null)
                return;
            LobbyCanvasSetup.CreateInGameCanvas(composition.transform, InGameCanvasName, controller);
            EditorUtility.SetDirty(controller);
        }

        public static void ConfigureResult(GameObject root)
        {
            if (!root.TryGetComponent<ResultSceneController>(out var controller))
                controller = root.AddComponent<ResultSceneController>();
            if (root.transform.Find(ResultCanvasName) != null)
                return;
            LobbyCanvasSetup.CreateResultCanvas(root.transform, ResultCanvasName, controller);
            EditorUtility.SetDirty(controller);
        }

        private static T FindInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true))
                .FirstOrDefault(component => component != null);
    }
}
