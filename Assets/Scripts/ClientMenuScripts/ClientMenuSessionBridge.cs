using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.ClientUI
{
    /// <summary>
    /// Connects the scene-authored client menu to the existing lobby session API.
    /// It observes and calls SessionManager without changing the networking objects.
    /// </summary>
    public sealed class ClientMenuSessionBridge : MonoBehaviour
    {
        private const float CharacterSelectionRetrySeconds = 0.5f;

        [SerializeField] private ClientMenuController menu;
        [SerializeField] private MushroomSurvival.SessionManager sessionManager;
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private MushroomSurvival.SessionNetworkState lobbyNetworkState;

        private NetworkSceneManager observedSceneManager;
        private bool unloadingInGameScene;
        private bool hasObservedSessionStatus;
        private MushroomSurvival.SessionStatus previousSessionStatus;
        private string currentMatchId;
        private bool pendingMatchStart;
        private ClientCharacterId pendingStartCharacter;
        private float pendingStartDeadline;
        private float nextCharacterSelectionRetryAt;

        private void Start()
        {
            if (menu == null) menu = GetComponent<ClientMenuController>();
            if (sessionManager == null)
                sessionManager = FindFirstObjectByType<MushroomSurvival.SessionManager>();
            if (networkManager == null)
                networkManager = FindFirstObjectByType<NetworkManager>();
            if (lobbyNetworkState == null)
                lobbyNetworkState = FindFirstObjectByType<MushroomSurvival.SessionNetworkState>();

            if (menu == null || sessionManager == null)
            {
                Debug.LogError("ClientMenuSessionBridge needs a ClientMenuController and an active SessionManager.", this);
                enabled = false;
                return;
            }

            menu.RoomJoinRequested += OnRoomJoinRequested;
            menu.HostRetryRequested += OnHostRetryRequested;
            menu.RoomLeaveRequested += OnRoomLeaveRequested;
            menu.MatchStartRequested += OnMatchStartRequested;
            menu.CharacterSelectionChanged += OnCharacterSelectionChanged;
            sessionManager.StateChanged += OnSessionStateChanged;
            MushroomSurvival.MushroomMatchResultSignal.Received += OnMatchResult;
            OnSessionStateChanged(sessionManager.State);
        }

        private void OnRoomJoinRequested(string code)
        {
            if (sessionManager != null) _ = sessionManager.JoinAsync(code);
        }

        private void OnHostRetryRequested()
        {
            if (sessionManager != null) _ = sessionManager.HostAsync();
        }

        private void OnRoomLeaveRequested()
        {
            if (sessionManager != null) _ = sessionManager.LeaveAsync();
        }

        private void OnMatchStartRequested()
        {
            if (sessionManager == null)
                return;
            if (networkManager == null)
                networkManager = FindFirstObjectByType<NetworkManager>();
            if (menu == null)
                menu = GetComponent<ClientMenuController>();

            if (networkManager == null || !networkManager.IsHost || lobbyNetworkState == null ||
                !lobbyNetworkState.IsSpawned || lobbyNetworkState.Status != MushroomSurvival.SessionStatus.Lobby)
            {
                sessionManager.StartMatch();
                return;
            }

            pendingStartCharacter = menu != null ? menu.SelectedCharacter : ClientCharacterId.Dog;
            SendCharacterSelection(pendingStartCharacter);
            if (IsCharacterSelectionReplicated(pendingStartCharacter))
            {
                pendingMatchStart = false;
                sessionManager.StartMatch();
                return;
            }

            pendingMatchStart = true;
            pendingStartDeadline = Time.realtimeSinceStartup + 5f;
            nextCharacterSelectionRetryAt = Time.realtimeSinceStartup + CharacterSelectionRetrySeconds;
            menu?.PresentCharacterSyncMessage("캐릭터 선택을 방에 반영하고 있습니다...");
        }

        private void Update()
        {
            if (!pendingMatchStart)
                return;

            if (menu != null && menu.SelectedCharacter != pendingStartCharacter)
            {
                pendingStartCharacter = menu.SelectedCharacter;
                pendingStartDeadline = Time.realtimeSinceStartup + 5f;
                nextCharacterSelectionRetryAt = Time.realtimeSinceStartup + CharacterSelectionRetrySeconds;
                SendCharacterSelection(pendingStartCharacter);
            }

            if (sessionManager == null || networkManager == null || !networkManager.IsHost ||
                sessionManager.State == null || sessionManager.State.Status != MushroomSurvival.SessionStatus.Lobby)
            {
                pendingMatchStart = false;
                return;
            }

            if (Time.realtimeSinceStartup >= nextCharacterSelectionRetryAt)
            {
                SendCharacterSelection(pendingStartCharacter);
                nextCharacterSelectionRetryAt = Time.realtimeSinceStartup + CharacterSelectionRetrySeconds;
            }

            if (IsCharacterSelectionReplicated(pendingStartCharacter))
            {
                pendingMatchStart = false;
                sessionManager.StartMatch();
                return;
            }

            if (Time.realtimeSinceStartup >= pendingStartDeadline)
            {
                pendingMatchStart = false;
                menu?.PresentCharacterSyncMessage("캐릭터 선택 동기화에 실패했습니다. 다시 선택한 뒤 시작해주세요.");
                Debug.LogWarning("Match start was cancelled because the selected character was not replicated to the lobby.", this);
            }
        }

        private void OnSessionStateChanged(MushroomSurvival.SessionData state)
        {
            if (menu != null) menu.PresentNetworkState(state);
            PresentTakenCharacters(state);

            if (state != null && state.Status == MushroomSurvival.SessionStatus.LoadingInGame &&
                (!hasObservedSessionStatus || previousSessionStatus != MushroomSurvival.SessionStatus.LoadingInGame))
                currentMatchId = Guid.NewGuid().ToString("N");

            if (state != null && state.Status == MushroomSurvival.SessionStatus.Lobby &&
                (!hasObservedSessionStatus || previousSessionStatus != MushroomSurvival.SessionStatus.Lobby))
                SyncSelectedCharacterToLobby();

            if (pendingMatchStart && state != null && state.Status != MushroomSurvival.SessionStatus.Lobby)
                pendingMatchStart = false;

            if (state != null)
            {
                previousSessionStatus = state.Status;
                hasObservedSessionStatus = true;
            }
        }

        // Tells the menu which characters others already use. If ours is one of them, the host kept the character it
        // assigned to our slot, so the menu follows that one.
        private void PresentTakenCharacters(MushroomSurvival.SessionData state)
        {
            if (menu == null) return;
            var taken = new System.Collections.Generic.List<ClientCharacterId>();
            ClientCharacterId? assigned = null;
            if (state != null && state.Status == MushroomSurvival.SessionStatus.Lobby && networkManager != null &&
                lobbyNetworkState != null && lobbyNetworkState.IsSpawned)
            {
                foreach (ClientCharacterId character in Enum.GetValues(typeof(ClientCharacterId)))
                {
                    if (character != ClientCharacterId.Any &&
                        lobbyNetworkState.IsCharacterTakenByOther(ToRunnerCharacterId(character)))
                        taken.Add(character);
                }

                if (taken.Contains(menu.SelectedCharacter))
                {
                    foreach (var slot in lobbyNetworkState.GetSlots())
                    {
                        if (slot.Occupied && slot.ClientId == networkManager.LocalClientId)
                            assigned = ClientMenuController.ToMenuCharacterId(slot.CharacterId);
                    }
                }
            }
            menu.PresentTakenCharacters(taken, assigned);
        }

        private void OnCharacterSelectionChanged(ClientCharacterId selectedCharacter)
        {
            if (sessionManager == null || sessionManager.State == null ||
                sessionManager.State.Status != MushroomSurvival.SessionStatus.Lobby)
                return;

            if (pendingMatchStart)
            {
                pendingStartCharacter = selectedCharacter;
                pendingStartDeadline = Time.realtimeSinceStartup + 5f;
                nextCharacterSelectionRetryAt = Time.realtimeSinceStartup + CharacterSelectionRetrySeconds;
            }
            SendCharacterSelection(selectedCharacter);
        }

        private void SyncSelectedCharacterToLobby()
        {
            if (menu == null || lobbyNetworkState == null || !lobbyNetworkState.IsSpawned ||
                lobbyNetworkState.Status != MushroomSurvival.SessionStatus.Lobby)
                return;

            SendCharacterSelection(menu.SelectedCharacter);
        }

        private void SendCharacterSelection(ClientCharacterId selectedCharacter)
        {
            if (lobbyNetworkState == null || !lobbyNetworkState.IsSpawned ||
                lobbyNetworkState.Status != MushroomSurvival.SessionStatus.Lobby)
                return;

            if (IsCharacterSelectionReplicated(selectedCharacter))
                return;

            lobbyNetworkState.SelectCharacter(ToRunnerCharacterId(selectedCharacter));
        }

        private bool IsCharacterSelectionReplicated(ClientCharacterId selectedCharacter)
        {
            if (networkManager == null)
                networkManager = FindFirstObjectByType<NetworkManager>();
            if (networkManager == null || !networkManager.IsListening || lobbyNetworkState == null ||
                !lobbyNetworkState.IsSpawned || lobbyNetworkState.Status != MushroomSurvival.SessionStatus.Lobby)
                return false;

            int expectedCharacterId = ToRunnerCharacterId(selectedCharacter);
            var slots = lobbyNetworkState.GetSlots();
            for (int index = 0; index < slots.Length; index++)
            {
                var slot = slots[index];
                if (slot.Occupied && slot.ClientId == networkManager.LocalClientId)
                    return slot.CharacterId == expectedCharacterId;
            }

            return false;
        }

        private static int ToRunnerCharacterId(ClientCharacterId character) => character switch
        {
            ClientCharacterId.Cat => (int)MushroomSurvival.RunnerCharacter.Cat,
            ClientCharacterId.Duck => (int)MushroomSurvival.RunnerCharacter.Duck,
            ClientCharacterId.Dog => (int)MushroomSurvival.RunnerCharacter.Dog,
            ClientCharacterId.Rabbit => (int)MushroomSurvival.RunnerCharacter.Rabbit,
            _ => (int)MushroomSurvival.RunnerCharacter.Cat
        };

        private void OnMatchResult(ulong[] orderedClientIds)
        {
            if (networkManager == null)
                networkManager = FindFirstObjectByType<NetworkManager>();
            if (string.IsNullOrWhiteSpace(currentMatchId))
                currentMatchId = Guid.NewGuid().ToString("N");

            if (menu != null)
            {
                System.Collections.Generic.IReadOnlyList<MushroomSurvival.LobbySlotData> slots =
                    lobbyNetworkState != null && lobbyNetworkState.IsSpawned
                        ? lobbyNetworkState.GetSlots()
                        : sessionManager != null && sessionManager.State != null
                            ? sessionManager.State.Slots
                            : null;
                ulong? localClientId = networkManager != null && networkManager.IsListening
                    ? networkManager.LocalClientId
                    : null;
                menu.PresentMatchResult(
                    orderedClientIds,
                    slots,
                    localClientId,
                    currentMatchId,
                    menu.SelectedCharacter);
            }

            if (lobbyNetworkState == null)
                lobbyNetworkState = FindFirstObjectByType<MushroomSurvival.SessionNetworkState>();
            if (networkManager == null || !networkManager.IsHost || networkManager.SceneManager == null)
                return;

            var inGame = SceneManager.GetSceneByName(MushroomSurvival.InGameSceneLoader.SceneName);
            if (!inGame.IsValid() || !inGame.isLoaded)
            {
                PublishLobbyStatus();
                return;
            }

            observedSceneManager = networkManager.SceneManager;
            observedSceneManager.OnSceneEvent += OnNetworkSceneEvent;
            unloadingInGameScene = true;
            var status = observedSceneManager.UnloadScene(inGame);
            if (status != SceneEventProgressStatus.Started)
            {
                observedSceneManager.OnSceneEvent -= OnNetworkSceneEvent;
                observedSceneManager = null;
                unloadingInGameScene = false;
                Debug.LogWarning($"Could not unload the InGame scene after the match result ({status}).", this);
            }
        }

        private void OnNetworkSceneEvent(SceneEvent sceneEvent)
        {
            if (!unloadingInGameScene || sceneEvent.SceneEventType != SceneEventType.UnloadEventCompleted ||
                sceneEvent.SceneName != MushroomSurvival.InGameSceneLoader.SceneName)
                return;

            if (observedSceneManager != null)
                observedSceneManager.OnSceneEvent -= OnNetworkSceneEvent;
            observedSceneManager = null;
            unloadingInGameScene = false;
            PublishLobbyStatus();
        }

        private void PublishLobbyStatus()
        {
            if (networkManager != null && networkManager.IsHost && lobbyNetworkState != null && lobbyNetworkState.IsSpawned)
                lobbyNetworkState.PublishStatus(MushroomSurvival.SessionStatus.Lobby);
        }

        private void OnDestroy()
        {
            if (menu != null)
            {
                menu.RoomJoinRequested -= OnRoomJoinRequested;
                menu.HostRetryRequested -= OnHostRetryRequested;
                menu.RoomLeaveRequested -= OnRoomLeaveRequested;
                menu.MatchStartRequested -= OnMatchStartRequested;
                menu.CharacterSelectionChanged -= OnCharacterSelectionChanged;
            }
            if (sessionManager != null)
                sessionManager.StateChanged -= OnSessionStateChanged;
            MushroomSurvival.MushroomMatchResultSignal.Received -= OnMatchResult;
            if (observedSceneManager != null)
                observedSceneManager.OnSceneEvent -= OnNetworkSceneEvent;
            observedSceneManager = null;
        }
    }
}
