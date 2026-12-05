using System.Linq;
using MushroomSurvival.ClientUI;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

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
            // Drops components of removed scripts, such as the former LobbyPresenter and LobbyView.
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(composition);
            // The former lobby canvas; the client menu is the only lobby UI.
            var legacyCanvas = composition.transform.Find("Lobby Canvas");
            if (legacyCanvas != null)
                Object.DestroyImmediate(legacyCanvas.gameObject);

            var preview = composition.GetComponent<LobbyPreviewView>();
            var presentation = lobby.GetRootGameObjects().FirstOrDefault(root => root.name == "LobbyPresentation");
            var network = FindInScene<NetworkManager>(lobby);
            var state = FindInScene<SessionNetworkState>(lobby);
            var manager = FindInScene<SessionManager>(lobby);
            if (preview == null || presentation == null || network == null || state == null || manager == null)
                throw new System.InvalidOperationException("An existing lobby reference is missing from the lobby scene.");

            if (!composition.TryGetComponent<LobbySceneController>(out var controller))
                controller = composition.AddComponent<LobbySceneController>();
            controller.Configure(preview, presentation, FindInScene<ClientMenuController>(lobby));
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
            var canvas = root.transform.Find(ResultCanvasName);
            if (canvas == null)
                LobbyCanvasSetup.CreateResultCanvas(root.transform, ResultCanvasName, controller);
            else if (canvas.Find("Lobby Return") == null)
                controller.Configure(canvas.gameObject, canvas.Find("Room Action").GetComponent<UnityEngine.UI.Button>(),
                    LobbyCanvasSetup.CreateLobbyReturnButton(canvas));
            else
                return;
            EditorUtility.SetDirty(controller);
        }

        private static T FindInScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().Select(root => root.GetComponentInChildren<T>(true))
                .FirstOrDefault(component => component != null);
    }
}
