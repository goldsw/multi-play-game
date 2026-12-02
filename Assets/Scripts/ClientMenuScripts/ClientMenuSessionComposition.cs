using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    /// <summary>
    /// Initializes the existing lobby services for the scene-authored client menu.
    /// Unlike LobbyBootstrap, this composition waits for the user's create/join action
    /// instead of opening a room automatically when the scene starts.
    /// </summary>
    [DefaultExecutionOrder(1000)]
    public sealed class ClientMenuSessionComposition : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private SessionNetworkState networkState;
        [SerializeField] private SessionManager sessionManager;
        [SerializeField] private LobbyPresenter presenter;
        [SerializeField] private LobbyView view;
        [SerializeField] private LobbyPreviewView preview;

        private void Awake()
        {
            if (networkManager == null || networkState == null || sessionManager == null ||
                presenter == null || view == null || preview == null)
            {
                Debug.LogError("ClientMenuSessionComposition needs the existing lobby services assigned in the Inspector.", this);
                enabled = false;
                return;
            }

            var slots = new SlotManager();
            networkState.Initialize(slots);

            var connectionGate = GetComponent<LobbyConnectionGate>();
            if (connectionGate == null) connectionGate = gameObject.AddComponent<LobbyConnectionGate>();
            connectionGate.Initialize(networkManager, networkState, slots);

            var resultStore = networkState.GetComponent<MatchResultStore>();
            if (resultStore == null)
            {
                Debug.LogError("SessionNetworkState needs a MatchResultStore. Run Tools/Mushroom Survival/Create Multiplayer Lobby.", this);
                enabled = false;
                return;
            }

            sessionManager.Initialize(
                networkManager,
                networkState,
                new InGameSceneLoader(networkManager),
                new ResultSceneLoader(networkManager),
                resultStore,
                new RelaySessionConnector(),
                slots);

            presenter.Initialize(sessionManager, view, preview);
            view.ConfigureCharacterSelection(networkState);
        }
    }
}
