#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers (--smoke-rematch). Two matches in one room: after each result the host presses the lobby button and
    /// every peer must be back in the same lobby with the same slots and characters, no result, winner or player
    /// left over. The second match must start with four living players, one tagger and a fresh fuse. At the end the
    /// fourth player leaves and joins the same room again.
    /// Optional --smoke-rematch-shot &lt;dir&gt; (rendering mode) saves game window screenshots.
    /// </summary>
    public sealed class RematchSmokeProbe : MonoBehaviour
    {
        private const int Matches = 2;

        private NetworkManager network;
        private SessionManager session;
        private SessionNetworkState state;
        private MatchResultStore results;

        public void Initialize(SessionManager manager, NetworkManager networkManager)
        {
            session = manager;
            network = networkManager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            state = FindFirstObjectByType<SessionNetworkState>();
            results = FindFirstObjectByType<MatchResultStore>();
            string room = session.State.JoinCode;
            string slots = Slots();
            long previousResult = 0;

            for (int match = 1; match <= Matches; match++)
            {
                yield return Wait($"match {match}", 60f, () => state.Status == SessionStatus.Playing &&
                    network.LocalClient?.PlayerObject != null && Players().Length == LobbySettings.PlayerCount);
                yield return new WaitForSeconds(1f);
                var living = Players().Count(player => !player.GetComponent<CharacterStateMachine>().IsEliminated);
                var taggers = Players().Count(player => player.GetComponent<SkillCaster>().IsTagger);
                if (living != LobbySettings.PlayerCount || taggers != 1 || state.Winner.IsActive || results.IsReady ||
                    Slots() != slots)
                {
                    Fail($"match {match} did not start clean: living={living} taggers={taggers} " +
                         $"winner={state.Winner.IsActive} result={results.IsReady} slots={Slots()}.");
                    yield break;
                }
                // The runner checks the start positions of the first match only.
                if (match > 1)
                    gameObject.AddComponent<SpawnPositionSmokeProbe>().Initialize(network);
                if (network.IsServer)
                {
                    yield return new WaitForSeconds(3f); // the guests check the fresh match first
                    var fuse = FindFirstObjectByType<MushroomMatchRoundController>();
                    // The runner stops the fuse of the first match; every later match brings its own.
                    if (match > 1)
                    {
                        double left = fuse.ExplodesAt - network.ServerTime.Time;
                        if (!fuse.isActiveAndEnabled || left > fuse.FuseSeconds + 0.5d || left < fuse.FuseSeconds - 5d)
                        {
                            Fail($"match {match}: the fuse is not fresh, {left:F1}s of {fuse.FuseSeconds}s left.");
                            yield break;
                        }
                        Debug.Log($"MUSHROOM_REMATCH_STEP match {match}: fresh fuse, {left:F1}s left");
                        fuse.enabled = false;
                    }
                    var judge = FindFirstObjectByType<MatchPlayerStateManager>();
                    var runner = Players().First(player => !player.GetComponent<SkillCaster>().IsTagger);
                    if (!judge.Eliminate(runner))
                    {
                        Fail($"match {match}: could not eliminate a runner.");
                        yield break;
                    }
                    yield return new WaitForSeconds(1f);
                    if (!judge.EndMatchByExplosion())
                    {
                        Fail($"match {match}: could not end the match.");
                        yield break;
                    }
                }

                ResultSceneController result = null;
                yield return Wait($"result {match}", 30f, () =>
                {
                    result = FindFirstObjectByType<ResultSceneController>();
                    return result != null && result.RankLabels.IsRevealed && results.IsReady &&
                        results.Entries.Count == LobbySettings.PlayerCount && session.State.Status == SessionStatus.Result &&
                        !IsLoaded(InGameSceneLoader.SceneName);
                });
                yield return null;
                var button = result.LobbyButton;
                string label = button.GetComponentInChildren<Text>().text;
                if (results.ResultId == previousResult || result.Payout.PayCount != 1 ||
                    button.interactable != network.IsServer || label != (network.IsServer ? "로비로" : "방장 대기 중"))
                {
                    Fail($"result {match}: id={results.ResultId} previous={previousResult} paid={result.Payout.PayCount} " +
                         $"lobby button '{label}' enabled={button.interactable}.");
                    yield break;
                }
                previousResult = results.ResultId;
                yield return Capture($"result{match}");
                if (network.IsServer)
                {
                    yield return new WaitForSeconds(4f); // the guests verify the result first
                    button.onClick.Invoke();
                }
                else
                {
                    _ = session.ReturnToLobbyAsync(); // a guest cannot move the room
                    yield return null;
                    if (state.Status != SessionStatus.Result || !IsLoaded(ResultSceneLoader.SceneName))
                    {
                        Fail($"result {match}: a guest left the result on their own.");
                        yield break;
                    }
                }

                yield return Wait($"the lobby after match {match}", 30f, () =>
                    session.State.Status == SessionStatus.Lobby && !IsLoaded(ResultSceneLoader.SceneName) &&
                    !IsLoaded(InGameSceneLoader.SceneName));
                yield return new WaitForSeconds(1.5f);
                var lobby = session.State;
                var start = GameObject.Find("Button_Start");
                var play = GameObject.Find("Label_Start");
                if (lobby.JoinCode != room || lobby.PlayerCount != LobbySettings.PlayerCount ||
                    lobby.LocalIsHost != network.IsServer || Slots() != slots || results.IsReady ||
                    results.Entries.Count != 0 || state.Winner.IsActive || Players().Length != 0 ||
                    SceneManager.GetActiveScene() != session.gameObject.scene || start == null || play == null ||
                    start.GetComponent<Button>().interactable != network.IsServer ||
                    play.GetComponent<Text>().text != $"play ({LobbySettings.PlayerCount}/{LobbySettings.PlayerCount})")
                {
                    Fail($"lobby after match {match}: code={lobby.JoinCode} (was {room}) players={lobby.PlayerCount} " +
                         $"slots={Slots()} (were {slots}) entries={results.Entries.Count} winner={state.Winner.IsActive} " +
                         $"objects={Players().Length} active={SceneManager.GetActiveScene().name} " +
                         $"play='{(play != null ? play.GetComponent<Text>().text : "none")}'.");
                    yield break;
                }
                Debug.Log($"MUSHROOM_REMATCH_STEP peer={network.LocalClientId} back in room {room} after match {match}; " +
                          $"slots={slots}");
                var loading = LoadingScreenSmokeProbe.CheckAsync($"lobby after match {match}", (int)network.LocalClientId, 3 * match);
                while (!loading.IsCompleted)
                    yield return null;
                if (loading.Result != null)
                {
                    Fail(loading.Result);
                    yield break;
                }
                yield return Capture($"lobby{match}");
                if (network.IsServer && match < Matches)
                {
                    yield return new WaitForSeconds(3f);
                    session.StartMatch();
                }
            }

            // The room takes players again: one guest leaves it and comes back with the same code.
            yield return new WaitForSeconds(3f);
            if (network.LocalClientId == LobbySettings.PlayerCount - 1)
            {
                var leave = session.LeaveAsync();
                yield return Wait("leaving the room", 30f, () => leave.IsCompleted);
                var rejoin = session.JoinAsync(room);
                yield return Wait("rejoining the room", 45f, () => rejoin.IsCompleted);
                yield return Wait("the full room again", 15f, () => session.State.Status == SessionStatus.Lobby &&
                    !session.State.LocalIsHost && session.State.JoinCode == room &&
                    session.State.PlayerCount == LobbySettings.PlayerCount);
                Debug.Log("MUSHROOM_REMATCH_STEP rejoined room " + room);
            }
            else
            {
                yield return Wait("a guest leaving", 40f, () => session.State.PlayerCount == LobbySettings.PlayerCount - 1);
                yield return Wait("the guest coming back", 60f, () => session.State.PlayerCount == LobbySettings.PlayerCount);
            }

            Debug.Log($"MUSHROOM_REMATCH_PASSED peer={network.LocalClientId} matches={Matches} room={room}");
            yield return new WaitForSeconds(network.IsServer ? 6f : 2f); // the host stays until the guests are done
            Application.Quit(0);
        }

        private string Slots() => string.Join(",", state.GetSlots()
            .Select(slot => slot.Occupied ? $"{slot.ClientId}:{(RunnerCharacter)slot.CharacterId}" : "-"));

        private NetworkObject[] Players() =>
            network.SpawnManager.SpawnedObjectsList.Where(item => item != null && item.IsPlayerObject).ToArray();

        private static bool IsLoaded(string scene) => SceneManager.GetSceneByName(scene).isLoaded;

        private IEnumerator Capture(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--smoke-rematch-shot");
            if (at < 0 || at + 1 >= arguments.Length)
                yield break;
            Directory.CreateDirectory(arguments[at + 1]);
            string path = Path.Combine(arguments[at + 1], $"{name}_peer{network.LocalClientId}.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSeconds(0.5f);
            Debug.Log("MUSHROOM_REMATCH_SHOT " + path);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("timed out waiting for " + what + "; status=" + session.State.Status);
                    StopAllCoroutines();
                    yield break;
                }
                yield return null;
            }
        }

        private void Fail(string message)
        {
            Debug.LogError("MUSHROOM_SMOKE_FAILED rematch peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
