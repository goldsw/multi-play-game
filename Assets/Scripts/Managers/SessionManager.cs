using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class SessionManager : MonoBehaviour
    {
        // Shown to players; technical details only go to the log.
        private const string CreateFailedMessage = "방을 만들지 못했습니다. 네트워크를 확인하고 다시 시도해 주세요.";
        private const string JoinFailedMessage =
            "방에 참가하지 못했습니다. 방 번호를 확인해 주세요. 이미 경기 중이거나 가득 찬 방일 수 있습니다.";
        private const string StartFailedMessage = "경기를 시작하지 못했습니다.";
        private const string LoadFailedMessage = "경기 화면을 불러오지 못했습니다.";
        private const string ReturnFailedMessage = "로비로 돌아가지 못해 새 방을 열었습니다.";

        [SerializeField, Min(0f), Tooltip("Seconds the winner is shown in the match scene before the Result scene loads.")]
        private float winnerCelebrationSeconds = 3f;

        private NetworkManager networkManager;
        private SessionNetworkState networkState;
        private IMatchArena arena;
        private IMatchSceneLoader sceneLoader;
        private IResultSceneLoader resultLoader;
        private MatchResultStore matchResults;
        private MatchPlayerStateManager matchState;
        private ISessionConnector connector;
        private SlotManager slotManager;
        // The host's own shutdown waits up to 5 s for its guests.
        private const float ShutdownTimeoutSeconds = 10f;
        private bool busy;
        private bool destroyed;
        private bool failing;
        private Task cleanup;
        private string joinCode = "";
        private ulong[] matchParticipants = Array.Empty<ulong>();
        private float startDeadline;
        private bool inGameLoaded;
        private IReadOnlyList<MatchResultEntry> pendingResults;
        private double pendingResultAt;
        private bool returningToLobby;
        // Grows with every new connection, so work that awaits can tell that its room is gone.
        private int connection;
        private Task roomAccess = Task.CompletedTask;

        public SessionData State { get; private set; } = new(SessionStatus.Offline);
        public event Action<SessionData> StateChanged;
        // Why the host refused the last join, for the player to read. "" when it was not refused for a known reason.
        public string JoinRejection { get; private set; } = "";
        // Host only: the result is shown and the whole room can go back to its lobby.
        public bool CanReturnToLobby => !busy && !failing && !returningToLobby && networkManager != null &&
            networkManager.IsHost && networkState.IsSpawned && networkState.Status == SessionStatus.Result;

        public void Initialize(
            NetworkManager network,
            SessionNetworkState state,
            IMatchSceneLoader loader,
            IResultSceneLoader resultSceneLoader,
            MatchResultStore resultStore,
            ISessionConnector sessionConnector,
            SlotManager slots)
        {
            networkManager = network;
            networkState = state;
            sceneLoader = loader;
            resultLoader = resultSceneLoader;
            matchResults = resultStore;
            connector = sessionConnector;
            slotManager = slots;
            sceneLoader.LoadCompleted += OnInGameLoaded;
            networkState.Changed += RefreshState;
            networkManager.OnClientConnectedCallback += OnClientConnected;
            networkManager.OnClientDisconnectCallback += OnClientDisconnected;
            networkManager.OnTransportFailure += OnTransportFailure;
        }

        public Task HostAsync() => networkManager.IsListening ? Task.CompletedTask : ConnectAsync(true, "");

        public Task JoinAsync(string code)
        {
            if (busy)
                return Task.CompletedTask;
            JoinRejection = "";
            if (string.IsNullOrWhiteSpace(code))
            {
                SetState(State.Status, "방 번호를 입력해 주세요.");
                return Task.CompletedTask;
            }
            var targetCode = code.Trim().ToUpperInvariant();
            if (targetCode == joinCode)
            {
                SetState(State.Status, "이미 이 방에 있습니다.");
                return Task.CompletedTask;
            }
            return ConnectAsync(false, targetCode);
        }

        private async Task ConnectAsync(bool host, string code, string notice = "")
        {
            if (busy || destroyed)
                return;
            busy = true;
            connection++;
            if (!host)
                JoinRejection = "";
            SetState(SessionStatus.Connecting);
            try
            {
                await CleanUpAsync();
                await OpenRoomAsync(host, code, notice);
            }
            catch (Exception exception)
            {
                if (!destroyed)
                    Debug.LogWarning("Session connection: " + exception);
                if (!host)
                    JoinRejection = ReadRejection(exception);
                await CleanUpAsync();
                if (host)
                    SetState(SessionStatus.Failed, CreateFailedMessage);
                else
                    await RestoreOwnRoomAsync(JoinRejection.Length > 0 ? JoinRejection : JoinFailedMessage);
            }
            finally
            {
                busy = false;
            }
        }

        private async Task OpenRoomAsync(bool host, string code, string notice)
        {
            if (destroyed)
                return;
            if (host)
                joinCode = await connector.CreateAsync();
            else
            {
                await connector.JoinAsync(code);
                joinCode = code;
            }
            if (destroyed)
            {
                await CleanUpAsync();
                return;
            }
            if (!networkManager.IsListening || !networkManager.IsConnectedClient)
                throw new InvalidOperationException("The session did not start networking.");
            sceneLoader.Observe();
            SetState(networkState.IsSpawned ? networkState.Status : SessionStatus.Connecting, notice);
        }

        // The reason comes from the connector or, when the host itself refused the connection, from Netcode.
        private string ReadRejection(Exception exception)
        {
            if (exception is JoinRejectedException rejected)
                return rejected.Reason;
            if (JoinRejection.Length > 0 || networkManager == null)
                return JoinRejection;
            return ConnectionRejection.Known(networkManager.DisconnectReason);
        }

        private async Task RestoreOwnRoomAsync(string joinError)
        {
            try
            {
                await OpenRoomAsync(true, "", joinError);
            }
            catch (Exception exception)
            {
                if (!destroyed)
                    Debug.LogWarning("Session recovery: " + exception);
                await CleanUpAsync();
                SetState(SessionStatus.Failed, joinError + "\n" + CreateFailedMessage);
            }
        }

        public Task LeaveAsync() => ConnectAsync(true, "");

        public void StartMatch()
        {
            if (busy || !networkManager.IsHost || !networkState.IsSpawned ||
                networkState.Status != SessionStatus.Lobby ||
                networkState.PlayerCount < LobbySettings.MinimumPlayersToStart)
                return;
            SetRoomJoinable(false);
            matchParticipants = networkState.GetSlots().Where(slot => slot.Occupied)
                .Select(slot => slot.ClientId).ToArray();
            inGameLoaded = false;
            startDeadline = Time.realtimeSinceStartup + 45f;
            networkState.PublishStatus(SessionStatus.LoadingInGame);
            if (!sceneLoader.TryLoad(out var error))
                FailSession(LoadFailedMessage, error);
        }

        private void OnInGameLoaded(SceneEvent sceneEvent)
        {
            if (busy || networkState.Status != SessionStatus.LoadingInGame)
                return;
            var completed = sceneEvent.ClientsThatCompleted;
            inGameLoaded = completed != null && matchParticipants.All(completed.Contains);
            if (!inGameLoaded)
                startDeadline = Time.realtimeSinceStartup;
        }

        private void SpawnInGamePlayers()
        {
            networkState.PublishStatus(SessionStatus.Starting);
            startDeadline = Time.realtimeSinceStartup + 15f;
            try
            {
                arena = sceneLoader.FindArena();
                arena.SpawnPlayers(networkManager, networkState, matchParticipants);
            }
            catch (Exception exception)
            {
                FailSession(StartFailedMessage, exception.ToString());
            }
        }

        private void Update()
        {
            if (busy || failing || networkManager == null || !networkManager.IsHost || !networkState.IsSpawned)
                return;
            if (pendingResults != null)
            {
                if (networkManager.ServerTime.Time >= pendingResultAt)
                    ShowResult(pendingResults);
                return;
            }
            if (networkState.Status == SessionStatus.LoadingInGame)
            {
                if (inGameLoaded)
                    SpawnInGamePlayers();
                else if (Time.realtimeSinceStartup >= startDeadline)
                    FailSession("경기장 로딩을 마치지 못한 참가자가 있어 경기를 취소했습니다.");
                return;
            }
            if (networkState.Status != SessionStatus.Starting)
                return;
            if (arena != null && arena.AllPlayersReady(networkManager, matchParticipants))
            {
                matchResults.Clear();
                networkState.PublishWinner(default);
                pendingResults = null;
                matchState = arena.MatchState;
                if (matchState != null)
                {
                    matchState.Begin(networkManager, matchParticipants, networkState);
                    matchState.MatchEnded += OnMatchEnded;
                }
                networkState.PublishStatus(SessionStatus.Playing);
            }
            else if (Time.realtimeSinceStartup >= startDeadline)
                FailSession("플레이어 준비 시간이 초과되어 경기를 취소했습니다.");
        }

        // Host: announce the winner (Rank 1) to every peer, then move all of them to the Result scene
        // once the celebration time (host clock) has passed.
        private void OnMatchEnded(IReadOnlyList<MatchResultEntry> results)
        {
            if (busy || !networkManager.IsHost || networkState.Status != SessionStatus.Playing || pendingResults != null)
                return;
            var winner = results.FirstOrDefault(entry => entry.Rank == 1);
            if (winnerCelebrationSeconds <= 0f || !results.Any(entry => entry.Rank == 1))
            {
                ShowResult(results);
                return;
            }
            pendingResults = results;
            pendingResultAt = networkManager.ServerTime.Time + winnerCelebrationSeconds;
            networkState.PublishWinner(new WinnerAnnouncement(winner.ClientId, pendingResultAt));
        }

        private void ShowResult(IReadOnlyList<MatchResultEntry> results)
        {
            pendingResults = null;
            matchResults.Publish(results);
            networkState.PublishStatus(SessionStatus.Result);
            if (!resultLoader.TryLoad(out var error))
                FailSession(LoadFailedMessage, error);
        }

        // Host only. Takes everyone in the room from the result back to its lobby. The session, the slots and the
        // picked characters stay; the match scene takes its fuse and eliminations with it.
        public async Task ReturnToLobbyAsync()
        {
            if (!CanReturnToLobby)
                return;
            returningToLobby = true;
            int room = connection;
            try
            {
                DetachMatchState();
                // The match scene is normally gone already; it is only left over if the result has just appeared.
                bool unloaded = await sceneLoader.UnloadForAllAsync() && await resultLoader.UnloadForAllAsync();
                if (destroyed || room != connection)
                    return;
                if (!unloaded)
                {
                    FailSession(ReturnFailedMessage, "A scene could not be unloaded for every player.");
                    return;
                }
                SetRoomJoinable(true);
                await roomAccess;
                // A failure reported meanwhile is about to replace this room.
                if (destroyed || failing || room != connection || !networkState.IsSpawned)
                    return;
                matchResults.Clear();
                networkState.PublishWinner(default);
                matchParticipants = Array.Empty<ulong>();
                pendingResults = null;
                arena = null;
                inGameLoaded = false;
                networkState.PublishStatus(SessionStatus.Lobby);
            }
            catch (Exception exception)
            {
                if (!destroyed && room == connection)
                    FailSession(ReturnFailedMessage, exception.ToString());
            }
            finally
            {
                returningToLobby = false;
            }
        }

        // Changes are applied one after another, so a slow "closed" cannot overtake the following "open".
        private void SetRoomJoinable(bool joinable) => roomAccess = ApplyRoomJoinableAsync(roomAccess, joinable);

        private async Task ApplyRoomJoinableAsync(Task previous, bool joinable)
        {
            await previous;
            try
            {
                await connector.SetJoinableAsync(joinable);
            }
            catch (Exception exception)
            {
                // The host still refuses connections during a match.
                if (!destroyed)
                    Debug.LogWarning("Session access: " + exception.Message);
            }
        }

        private void DetachMatchState()
        {
            if (matchState != null)
                matchState.MatchEnded -= OnMatchEnded;
            matchState = null;
        }

        private void OnClientConnected(ulong clientId)
        {
            if (clientId == networkManager.LocalClientId)
                sceneLoader.Observe();
            if (networkManager.IsHost)
            {
                if (!networkState.IsSpawned || networkState.Status == SessionStatus.Lobby)
                {
                    if (!slotManager.TryReserveSlot(clientId, out int index))
                    {
                        networkManager.DisconnectClient(clientId, ConnectionRejection.RoomFull);
                        return;
                    }
                    var slot = slotManager.InitSlot(index, clientId, slotManager.PickFreeCharacter(index, clientId));
                    if (networkState.IsSpawned)
                        networkState.PublishSlot(index, slot);
                }
                else if (Array.IndexOf(matchParticipants, clientId) < 0)
                    networkManager.DisconnectClient(clientId, ConnectionRejection.MatchInProgress);
            }
            RefreshState();
        }

        private void OnClientDisconnected(ulong clientId)
        {
            if (destroyed)
                return;
            if (!networkManager.IsHost || clientId == networkManager.LocalClientId)
            {
                var rejection = networkManager.IsHost ? "" : ConnectionRejection.Known(networkManager.DisconnectReason);
                // While joining, the running connection attempt reports the failure.
                if (busy && rejection.Length > 0)
                    JoinRejection = rejection;
                FailSession(rejection.Length > 0 ? rejection : "방장과의 연결이 끊어졌습니다.");
                return;
            }
            int index = slotManager.ReleaseSlot(clientId);
            // While the host is tearing the session down there is nothing left to update.
            if (busy || networkManager.ShutdownInProgress)
                return;
            if (networkState.Status == SessionStatus.LoadingInGame || networkState.Status == SessionStatus.Starting)
            {
                if (Array.IndexOf(matchParticipants, clientId) >= 0)
                    FailSession("경기 시작 전에 참가자가 나가 방을 닫았습니다.");
                return;
            }
            // A running match goes on without the player.
            if (networkState.Status == SessionStatus.Playing && matchState != null)
                matchState.Withdraw(clientId);
            if (networkState.IsSpawned && index >= 0)
                networkState.PublishSlot(index, default);
        }

        private void OnTransportFailure() => FailSession("네트워크 연결에 실패했습니다.");

        // Often called from inside a NetworkManager callback, possibly in the middle of its shutdown. A new session
        // opened right there is torn apart by the rest of that shutdown, so it waits a frame. When the shutdown comes
        // from quitting there is no next frame, and only OnDestroy cleans up.
        private async void FailSession(string message, string detail = null)
        {
            if (detail != null)
                Debug.LogWarning("Session failed: " + detail);
            if (busy || failing || destroyed)
                return;
            failing = true;
            await Task.Yield();
            failing = false;
            if (!destroyed)
                await ConnectAsync(true, "", message);
        }

        // One cleanup at a time: a second request (OnDestroy during a running one) shares it.
        private Task CleanUpAsync()
        {
            if (cleanup == null || cleanup.IsCompleted)
                cleanup = RunCleanUpAsync();
            return cleanup;
        }

        private async Task RunCleanUpAsync()
        {
            try
            {
                await connector.LeaveAsync();
            }
            catch (Exception exception)
            {
                if (!destroyed)
                    Debug.LogWarning("Session cleanup: " + exception.Message);
            }
            finally
            {
                if (networkManager != null && networkManager.IsListening && !networkManager.ShutdownInProgress)
                    networkManager.Shutdown();
                var shutdownDeadline = Time.realtimeSinceStartup + ShutdownTimeoutSeconds;
                while (!destroyed && networkManager != null && networkManager.ShutdownInProgress)
                {
                    if (Time.realtimeSinceStartup >= shutdownDeadline)
                    {
                        Debug.LogWarning("Session cleanup: networking did not finish shutting down.");
                        break;
                    }
                    await Task.Yield();
                }
                DetachMatchState();
                if (!destroyed)
                {
                    await resultLoader.UnloadAsync();
                    await sceneLoader.UnloadAsync();
                }
                joinCode = "";
                matchParticipants = Array.Empty<ulong>();
                pendingResults = null;
                arena = null;
                inGameLoaded = false;
                slotManager.Clear();
            }
        }

        private void RefreshState()
        {
            if (destroyed || busy || !networkManager.IsListening)
                return;
            var phase = networkState.IsSpawned ? networkState.Status : SessionStatus.Connecting;
            SetState(phase);
        }

        private void SetState(SessionStatus status, string message = "")
        {
            if (destroyed)
                return;
            bool hasLobby = networkState != null && networkState.IsSpawned;
            State = new SessionData(status, joinCode, hasLobby ? networkState.PlayerCount : 0,
                networkManager != null && networkManager.IsHost, message,
                hasLobby ? networkState.GetSlots() : null);
            StateChanged?.Invoke(State);
        }

        private void OnDestroy()
        {
            destroyed = true;
            DetachMatchState();
            resultLoader?.Dispose();
            if (networkState != null)
                networkState.Changed -= RefreshState;
            if (sceneLoader != null)
            {
                sceneLoader.LoadCompleted -= OnInGameLoaded;
                sceneLoader.Dispose();
            }
            if (networkManager != null)
            {
                networkManager.OnClientConnectedCallback -= OnClientConnected;
                networkManager.OnClientDisconnectCallback -= OnClientDisconnected;
                networkManager.OnTransportFailure -= OnTransportFailure;
            }
            if (connector != null)
                _ = CleanUpAsync();
        }
    }
}
