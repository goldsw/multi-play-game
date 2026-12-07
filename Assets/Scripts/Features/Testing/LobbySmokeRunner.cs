#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    public sealed class LobbySmokeRunner : MonoBehaviour
    {
        private SessionManager session;
        private NetworkManager network;
        private bool host;
        private string joinCode;
        private int expectedPlayers;
        private bool succeeded;
        private bool verifyingReturn;
        private bool lateJoinChecked;
        private float deadline;
        private float quitAt;
        private SessionRulesSmokeProbe rules;
        private ModelSyncSmokeProbe models;
        private SkinBroadcastSmokeProbe skins;

        public static bool TryGetRole(out bool isHost, out bool useRelay, out string joinCode)
        {
            var arguments = Environment.GetCommandLineArgs();
            var relayClient = Array.IndexOf(arguments, "--smoke-relay-client");
            useRelay = relayClient >= 0 || Array.IndexOf(arguments, "--smoke-relay-host") >= 0;
            isHost = Array.IndexOf(arguments, "--smoke-host") >= 0 ||
                Array.IndexOf(arguments, "--smoke-relay-host") >= 0;
            joinCode = relayClient >= 0 && relayClient + 1 < arguments.Length
                ? arguments[relayClient + 1] : "LOCAL";
            return isHost || useRelay || Array.IndexOf(arguments, "--smoke-client") >= 0;
        }

        public void Initialize(
            SessionManager manager, NetworkManager networkManager, bool isHost, string joinCode)
        {
            session = manager;
            network = networkManager;
            host = isHost;
            this.joinCode = joinCode;
            // Several test players share one desktop; the unfocused ones must keep running.
            Application.runInBackground = true;
            if (LoadingScreenSmokeProbe.ShotRequested)
                gameObject.AddComponent<LoadingScreenSmokeProbe>();
            expectedPlayers = Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-solo") >= 0
                ? 1 : LobbySettings.PlayerCount;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-skin-broadcast") >= 0)
                expectedPlayers = 2;
        }

        private async void Start()
        {
            deadline = Time.realtimeSinceStartup + 90f;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-session-rules") >= 0)
            {
                rules = gameObject.AddComponent<SessionRulesSmokeProbe>();
                rules.Initialize(session, network);
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-model-sync") >= 0)
            {
                models = gameObject.AddComponent<ModelSyncSmokeProbe>();
                models.Initialize(session, network);
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-skin-broadcast") >= 0)
            {
                skins = gameObject.AddComponent<SkinBroadcastSmokeProbe>();
                skins.Initialize(session, network);
                // The client dresses before it joins, so it enters the room already wearing the skin.
                if (!host)
                    await skins.WearBeforeJoinAsync();
            }
            if (!host && LateJoinSmokeProbe.IsRequested)
            {
                gameObject.AddComponent<LateJoinSmokeProbe>().Initialize(session, joinCode);
                return;
            }
            try
            {
                if (host)
                {
                    await session.HostAsync();
                    if (session.State.Status == SessionStatus.Lobby)
                        Debug.Log("MUSHROOM_JOIN_CODE " + session.State.JoinCode);
                }
                else if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-room-switch") >= 0)
                    await VerifyRoomSwitchAsync();
                else
                    await session.JoinAsync(joinCode);
            }
            catch (Exception exception)
            {
                Debug.LogError("MUSHROOM_SMOKE_FAILED " + exception.Message);
                Application.Quit(1);
            }
        }

        private async Task VerifyRoomSwitchAsync()
        {
            await session.HostAsync();
            if (await WaitForOwnSlotAsync(true) != 0)
                throw new InvalidOperationException("The owner must occupy slot 0 in their own room.");

            await session.JoinAsync(joinCode);
            int firstSlot = await WaitForOwnSlotAsync(false);
            await session.LeaveAsync();
            if (await WaitForOwnSlotAsync(true) != 0)
                throw new InvalidOperationException("Leaving must open a new own room.");

            await session.JoinAsync(joinCode);
            if (await WaitForOwnSlotAsync(false) != firstSlot)
                throw new InvalidOperationException("The freed slot was not reused.");
            Debug.Log("MUSHROOM_ROOM_SWITCH_PASSED own room, join, leave, and reuse");
        }

        private async Task<int> WaitForOwnSlotAsync(bool expectHost)
        {
            float until = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < until && session.State.Status != SessionStatus.Failed)
            {
                var state = session.State;
                if (state.Status == SessionStatus.Lobby && state.LocalIsHost == expectHost)
                {
                    for (int index = 0; index < state.Slots.Count; index++)
                    {
                        var slot = state.Slots[index];
                        if (slot.Occupied && slot.ClientId == network.LocalClientId)
                            return index;
                    }
                }
                await Task.Yield();
            }
            throw new InvalidOperationException("No confirmed slot for the local player. " + session.State.Message);
        }

        private void Update()
        {
            if (session == null)
                return;
            if (!succeeded && host && !ClientUiSmokeProbe.IsRequested && session.State.Status == SessionStatus.Lobby &&
                session.State.PlayerCount == expectedPlayers && (rules == null || rules.LobbyVerified) &&
                (models == null || models.LobbyVerified) && (skins == null || skins.LobbyVerified))
                session.StartMatch();

            if (!succeeded && session.State.Status == SessionStatus.Playing &&
                session.State.PlayerCount == expectedPlayers &&
                network.LocalClient.PlayerObject != null &&
                network.LocalClient.PlayerObject.gameObject.scene.name == InGameSceneLoader.SceneName &&
                network.SpawnManager.SpawnedObjectsList.Count >= expectedPlayers + 1)
            {
                succeeded = true;
                quitAt = Time.realtimeSinceStartup + 8f;
                Debug.Log($"MUSHROOM_SMOKE_PASSED players={expectedPlayers}; scene=InGame; phase=Playing; owner={network.LocalClientId}");
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-fuse-match") >= 0)
                {
                    gameObject.AddComponent<FuseMatchSmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 100f;
                }
                else if (network.IsServer)
                {
                    // Explosions at their own time would break the other scenarios.
                    var fuse = FindFirstObjectByType<MushroomMatchRoundController>();
                    if (fuse != null)
                        fuse.enabled = false;
                }
                // The movement, model sync, contact, fuse and skill icon probes relocate or move players at once and the return run empties the
                // match, so those skip the start position check.
                if (expectedPlayers == LobbySettings.PlayerCount &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-move") < 0 &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-contact-impulse") < 0 &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-bridge") < 0 &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-fuse-match") < 0 &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-ingame-return") < 0 &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-model-sync") < 0 &&
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-skill-icons") < 0)
                    gameObject.AddComponent<SpawnPositionSmokeProbe>().Initialize(network);
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-move") >= 0)
                    gameObject.AddComponent<MovementSmokeProbe>().Initialize(network);
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-spectator-cycle") >= 0)
                {
                    quitAt = Time.realtimeSinceStartup + 40f;
                    gameObject.AddComponent<SpectatorCycleSmokeProbe>().Initialize(network);
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-end-match") >= 0)
                {
                    gameObject.AddComponent<WinnerFocusSmokeProbe>().Initialize(network);
                    var presentation = gameObject.AddComponent<ResultPresentationSmokeProbe>();
                    presentation.Initialize(network);
                    verifyingReturn = true;
                    quitAt = Time.realtimeSinceStartup + 45f;
                    _ = VerifyResultAsync(presentation.Completion);
                }
                if (skins != null)
                {
                    skins.BeginMatch();
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 60f;
                }
                // With --smoke-end-match the probe only dresses the lobby; the result scene checks the podium.
                if (models != null && Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-end-match") < 0)
                {
                    models.BeginMatch();
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 60f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-reel-shot") >= 0)
                {
                    gameObject.AddComponent<ReelShotProbe>().Initialize(network);
                    quitAt = Time.realtimeSinceStartup + 90f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-placed-box") >= 0)
                {
                    gameObject.AddComponent<PlacedBoxSmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 60f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-soft-separation") >= 0)
                {
                    gameObject.AddComponent<SoftSeparationSmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 120f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-boundary") >= 0)
                {
                    gameObject.AddComponent<BoundarySmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 90f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-bridge") >= 0)
                {
                    gameObject.AddComponent<BridgeSmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 120f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-contact-impulse") >= 0)
                {
                    gameObject.AddComponent<ContactImpulseSmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 90f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-skill-icons") >= 0)
                {
                    gameObject.AddComponent<SkillIconSmokeProbe>().Initialize(network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 90f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-rematch") >= 0)
                {
                    gameObject.AddComponent<RematchSmokeProbe>().Initialize(session, network);
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 200f;
                }
                // The match has to be running still when the late player has been turned away.
                if (LateJoinSmokeProbe.IsAwaited)
                {
                    verifyingReturn = true; // cleared by the check below
                    quitAt = Time.realtimeSinceStartup + 60f;
                }
                if (rules != null)
                {
                    verifyingReturn = true; // the probe quits with 0 itself; reaching quitAt means it never finished
                    quitAt = Time.realtimeSinceStartup + 150f;
                }
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-ingame-return") >= 0)
                {
                    verifyingReturn = true;
                    quitAt = Time.realtimeSinceStartup + 30f;
                    _ = VerifyInGameReturnAsync();
                }
            }
            // Every peer checks the match well before the first one quits, which the others would see as a loss.
            if (succeeded && LateJoinSmokeProbe.IsAwaited && !lateJoinChecked &&
                Time.realtimeSinceStartup >= quitAt - 8f)
            {
                lateJoinChecked = true;
                verifyingReturn = session.State.Status != SessionStatus.Playing ||
                    session.State.PlayerCount != expectedPlayers;
                if (!verifyingReturn)
                    Debug.Log($"MUSHROOM_LATE_JOIN_MATCH_UNHARMED peer={network.LocalClientId}");
            }
            if (succeeded && Time.realtimeSinceStartup >= quitAt)
            {
                if (verifyingReturn)
                    Debug.LogError("MUSHROOM_SMOKE_FAILED InGame return timed out.");
                Application.Quit(verifyingReturn ? 1 : 0);
            }
            else if (!succeeded && Time.realtimeSinceStartup >= deadline && (host || !LateJoinSmokeProbe.IsRequested))
            {
                Debug.LogError("MUSHROOM_SMOKE_FAILED phase=" + session.State.Status +
                    " count=" + session.State.PlayerCount + " message=" + session.State.Message);
                Application.Quit(1);
            }
        }

        private async Task VerifyResultAsync(Task presentation)
        {
            try
            {
                if (network.IsServer)
                {
                    await Task.Delay(1000);
                    if (!FindFirstObjectByType<MatchPlayerStateManager>().EndMatchByExplosion())
                        throw new InvalidOperationException("EndMatchByExplosion was rejected.");
                }
                var store = FindFirstObjectByType<MatchResultStore>();
                float until = Time.realtimeSinceStartup + 20f;
                while (Time.realtimeSinceStartup < until)
                {
                    var result = SceneManager.GetSceneByName(ResultSceneLoader.SceneName);
                    if (result.isLoaded && !SceneManager.GetSceneByName(InGameSceneLoader.SceneName).isLoaded &&
                        store.IsReady && store.Entries.Count == expectedPlayers)
                    {
                        var loadingError = await LoadingScreenSmokeProbe.CheckAsync("result", (int)network.LocalClientId, 2);
                        if (loadingError != null)
                            throw new InvalidOperationException(loadingError);
                        Debug.Log($"MUSHROOM_RESULT_PASSED peer={network.LocalClientId}; status={session.State.Status}; " +
                            "entries=" + string.Join(",", System.Linq.Enumerable.Select(store.Entries,
                                entry => $"{entry.ClientId}/{entry.CharacterId}/{entry.Rank}")));
                        await Task.Delay(1000); // let WinnerFocusSmokeProbe report first
                        await presentation; // camera intro, rank labels and coin payout
                        if (RewardLobbySmokeProbe.IsRequested)
                            await gameObject.AddComponent<RewardLobbySmokeProbe>().Run(session);
                        if (network.IsServer)
                            await Task.Delay(6000); // keep the host up until clients have verified too
                        Application.Quit(0);
                        return;
                    }
                    await Task.Yield();
                }
                throw new InvalidOperationException("Result scene or data did not arrive.");
            }
            catch (Exception exception)
            {
                Debug.LogError("MUSHROOM_SMOKE_FAILED " + exception.Message);
                Application.Quit(1);
            }
        }

        private async Task VerifyInGameReturnAsync()
        {
            try
            {
                await session.LeaveAsync();
                if (session.State.Status != SessionStatus.Lobby || !session.State.LocalIsHost ||
                    SceneManager.GetSceneByName(InGameSceneLoader.SceneName).isLoaded ||
                    network.LocalClient.PlayerObject != null)
                    throw new InvalidOperationException("Returning to the lobby did not unload the match.");
                Debug.Log("MUSHROOM_INGAME_RETURN_PASSED scene unloaded; own room restored");
                Application.Quit(0);
            }
            catch (Exception exception)
            {
                Debug.LogError("MUSHROOM_SMOKE_FAILED " + exception.Message);
                Application.Quit(1);
            }
        }
    }
}
#endif
