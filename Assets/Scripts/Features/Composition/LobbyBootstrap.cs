using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class LobbyBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private LobbyNetworkState networkState;
        [SerializeField] private SessionManager sessionManager;
        [SerializeField] private LobbyPresenter presenter;
        [SerializeField] private LobbyView view;
        [SerializeField] private LobbyPreviewView preview;
        [SerializeField] private bool openRoomOnStart = true;

        public void ConfigurePreview(LobbyPreviewView lobbyPreview) => preview = lobbyPreview;

        public void Configure(
            NetworkManager network,
            LobbyNetworkState state,
            SessionManager manager,
            LobbyPresenter lobbyPresenter,
            LobbyView lobbyView)
        {
            networkManager = network;
            networkState = state;
            sessionManager = manager;
            presenter = lobbyPresenter;
            view = lobbyView;
        }

        private void Awake()
        {
            var slots = new SlotManager();
            networkState.Initialize(slots);
            gameObject.AddComponent<LobbyConnectionGate>().Initialize(networkManager, networkState, slots);
            ISessionConnector connector = new RelaySessionConnector();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var smokeTest = LobbySmokeRunner.TryGetRole(out var smokeHost, out var smokeRelay, out var smokeCode);
            if (smokeTest)
            {
                openRoomOnStart = false;
                connector = smokeRelay
                    ? new RelaySessionConnector("smoke_" + System.Guid.NewGuid().ToString("N").Substring(0, 12))
                    : new DirectSessionConnector(networkManager);
            }
#endif
            sessionManager.Initialize(networkManager, networkState, new InGameSceneLoader(networkManager), connector, slots);
            presenter.Initialize(sessionManager, view, preview);
            view.ConfigureCharacterSelection(networkState);
            gameObject.AddComponent<InGameCooldownHud>().Configure(networkManager, networkState);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (smokeTest)
                gameObject.AddComponent<LobbySmokeRunner>().Initialize(
                    sessionManager, networkManager, smokeHost, smokeCode);
#endif
        }

        private async void Start()
        {
            if (openRoomOnStart)
                await sessionManager.HostAsync();
        }
    }
}
