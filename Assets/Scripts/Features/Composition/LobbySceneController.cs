using System;
using MushroomSurvival.ClientUI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    // Owns what the persistent lobby scene shows: the 3D lineup and the client menu. It is the only place that
    // hides the lobby while another scene is active. The menu's requests reach the session through its bridge.
    [DisallowMultipleComponent]
    public sealed class LobbySceneController : MonoBehaviour
    {
        [SerializeField] private LobbyPreviewView preview;
        [SerializeField] private GameObject presentation;
        [SerializeField] private ClientMenuController menu;

        private SessionManager session;

        public void Configure(LobbyPreviewView lobbyPreview, GameObject lobbyPresentation, ClientMenuController clientMenu)
        {
            preview = lobbyPreview;
            presentation = lobbyPresentation;
            menu = clientMenu;
        }

        public void Initialize(SessionManager sessionManager)
        {
            if (sessionManager == null)
                throw new ArgumentNullException(nameof(sessionManager));
            if (preview == null || presentation == null || menu == null)
                throw new InvalidOperationException(
                    "LobbySceneController is missing a lobby reference. Run Tools/Client UI/Setup Lobby Layout.");

            Unsubscribe();
            session = sessionManager;
            session.StateChanged += OnStateChanged;
            OnStateChanged(session.State);
        }

        private void OnEnable()
        {
            SceneManager.activeSceneChanged += OnActiveSceneChanged;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
        }

        private void OnActiveSceneChanged(Scene previous, Scene current) => ApplyVisibility();

        // The lobby is the active scene again once nothing is shown on top of it.
        private void OnSceneUnloaded(Scene unloaded)
        {
            var lobby = gameObject.scene;
            if (unloaded == lobby || !lobby.isLoaded)
                return;
            for (int index = 0; index < SceneManager.sceneCount; index++)
            {
                var scene = SceneManager.GetSceneAt(index);
                if (scene != lobby && scene != unloaded && scene.isLoaded)
                    return;
            }
            SceneManager.SetActiveScene(lobby);
            ApplyVisibility();
        }

        private void OnStateChanged(SessionData state)
        {
            preview.Show(state);
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            bool lobbyActive = SceneManager.GetActiveScene() == gameObject.scene;
            if (presentation != null)
                presentation.SetActive(lobbyActive);
            if (menu != null)
            {
                // The client menu already leaves the screen while the match is still loading.
                bool matchStarting = session != null && session.State.Status is
                    SessionStatus.LoadingInGame or SessionStatus.Starting or SessionStatus.Playing;
                menu.SetLobbyUiVisible(lobbyActive && !matchStarting);
            }
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (session != null)
                session.StateChanged -= OnStateChanged;
            session = null;
        }
    }
}
