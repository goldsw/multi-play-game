using System;
using System.Threading.Tasks;
using MushroomSurvival.ClientUI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    // Owns what the persistent lobby scene shows: it renders the lobby UI from the session state, turns the
    // UI's requests into session calls, and is the only place that hides the lobby while another scene is
    // active. The canvases are referenced; no script is added to them.
    [DisallowMultipleComponent]
    public sealed class LobbySceneController : MonoBehaviour
    {
        [SerializeField] private LobbyView view;
        [SerializeField] private LobbyPreviewView preview;
        [SerializeField] private GameObject presentation;
        [SerializeField] private GameObject lobbyCanvas;
        [SerializeField, Tooltip("Optional: the scene-authored client menu.")] private ClientMenuController menu;

        private SessionManager session;

        public void Configure(LobbyView lobbyView, LobbyPreviewView lobbyPreview, GameObject lobbyPresentation,
            GameObject canvas, ClientMenuController clientMenu)
        {
            view = lobbyView;
            preview = lobbyPreview;
            presentation = lobbyPresentation;
            lobbyCanvas = canvas;
            menu = clientMenu;
        }

        public void Initialize(SessionManager sessionManager, SessionNetworkState networkState)
        {
            if (sessionManager == null)
                throw new ArgumentNullException(nameof(sessionManager));
            if (view == null || preview == null || presentation == null || lobbyCanvas == null)
                throw new InvalidOperationException(
                    "LobbySceneController is missing a lobby reference. Run Tools/Mushroom Survival/Create Multiplayer Lobby.");

            Unsubscribe();
            session = sessionManager;
            session.StateChanged += OnStateChanged;
            view.HostRequested += OnHostRequested;
            view.JoinRequested += OnJoinRequested;
            view.LeaveRequested += OnLeaveRequested;
            view.StartRequested += OnStartRequested;
            view.ConfigureCharacterSelection(networkState);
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
            view.Show(state);
            preview.Show(state);
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            bool lobbyActive = SceneManager.GetActiveScene() == gameObject.scene;
            if (presentation != null)
                presentation.SetActive(lobbyActive);
            if (lobbyCanvas != null)
                lobbyCanvas.SetActive(lobbyActive);
            if (menu != null)
            {
                // The client menu already leaves the screen while the match is still loading.
                bool matchStarting = session != null && session.State.Status is
                    SessionStatus.LoadingInGame or SessionStatus.Starting or SessionStatus.Playing;
                menu.SetLobbyUiVisible(lobbyActive && !matchStarting);
            }
        }

        private void OnHostRequested() => RunRequest(() => session.HostAsync());
        private void OnJoinRequested(string code) => RunRequest(() => session.JoinAsync(code.Trim()));
        private void OnLeaveRequested() => RunRequest(() => session.LeaveAsync());

        private void OnStartRequested()
        {
            try
            {
                session.StartMatch();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private async void RunRequest(Func<Task> request)
        {
            try
            {
                await request();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void OnDestroy() => Unsubscribe();

        private void Unsubscribe()
        {
            if (session != null)
                session.StateChanged -= OnStateChanged;
            if (view != null)
            {
                view.HostRequested -= OnHostRequested;
                view.JoinRequested -= OnJoinRequested;
                view.LeaveRequested -= OnLeaveRequested;
                view.StartRequested -= OnStartRequested;
            }
            session = null;
        }
    }
}
