#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using MushroomSurvival.ClientUI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers (--smoke-session-rules). Lobby: everyone holds a different character, the menu follows the slot and a
    /// guest asking for the host's character is refused. Match: the tagger (guest 3) leaves, guest 2 is eliminated and
    /// then its process is killed, guest 1 leaves; the match goes on until the host is alone and ends in Result.
    /// </summary>
    public sealed class SessionRulesSmokeProbe : MonoBehaviour
    {
        // The host tells a guest when to leave. Nothing a guest can see on its own says that the host is ready for it:
        // the match may already have picked guest 3 as the first tagger, and timed waits race the host's.
        private const string LeaveMessage = "MushroomSmoke.Rules.Leave";

        private NetworkManager network;
        private SessionManager session;
        private SessionNetworkState state;
        private bool leaveRequested;

        public bool LobbyVerified { get; private set; }

        public void Initialize(SessionManager manager, NetworkManager networkManager)
        {
            session = manager;
            network = networkManager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return Wait("four players in the lobby", 60f, () =>
            {
                state = FindFirstObjectByType<SessionNetworkState>();
                return state != null && state.IsSpawned && session.State.Status == SessionStatus.Lobby &&
                    state.PlayerCount == LobbySettings.PlayerCount;
            });
            if (!network.IsServer)
                network.CustomMessagingManager.RegisterNamedMessageHandler(LeaveMessage,
                    (sender, reader) => leaveRequested = true);
            yield return new WaitForSeconds(2f);
            if (!VerifyLobby("joined"))
                yield break;
            if (!network.IsServer)
            {
                var slots = state.GetSlots();
                int mine = state.LocalCharacterId;
                int hosts = slots.First(slot => slot.Occupied && slot.ClientId == NetworkManager.ServerClientId).CharacterId;
                if (!state.IsCharacterTakenByOther(hosts) || state.IsCharacterTakenByOther(mine))
                {
                    Fail("IsCharacterTakenByOther is wrong.");
                    yield break;
                }
                state.SelectCharacter(hosts);
                yield return new WaitForSeconds(1.5f);
                if (state.LocalCharacterId != mine || !VerifyLobby("after a refused pick"))
                {
                    Fail($"taken character {hosts} was not refused; now {state.LocalCharacterId}, had {mine}.");
                    yield break;
                }
            }
            else
                yield return new WaitForSeconds(5f);
            Debug.Log($"MUSHROOM_RULES_LOBBY_PASSED peer={network.LocalClientId} {Characters()}");
            LobbyVerified = true;

            yield return Wait("the match", 40f, () => state.Status == SessionStatus.Playing &&
                network.LocalClient?.PlayerObject != null);
            if (network.IsServer)
                yield return RunHost();
            else
                yield return RunGuest(network.LocalClientId);
        }

        private bool VerifyLobby(string step)
        {
            var slots = state.GetSlots();
            if (slots.Select(slot => slot.CharacterId).Distinct().Count() != LobbySettings.PlayerCount)
            {
                Fail($"{step}: characters are not unique: {Characters()}");
                return false;
            }
            var menu = FindFirstObjectByType<ClientMenuController>();
            if (menu == null)
            {
                Fail(step + ": no client menu.");
                return false;
            }
            var expected = ClientMenuController.ToMenuCharacterId(state.LocalCharacterId);
            var buttons = FindObjectsByType<ClientMenuAction>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(action => action.action == ClientMenuActionType.SelectCharacter)
                .Select(action => action.GetComponent<Button>()).ToArray();
            if (menu.SelectedCharacter != expected || buttons.Length != 4 || buttons.Any(button => button.interactable))
            {
                Fail($"{step}: menu shows {menu.SelectedCharacter}, slot is {expected}, " +
                     $"{buttons.Count(button => button.interactable)}/{buttons.Length} character buttons enabled.");
                return false;
            }
            return true;
        }

        private IEnumerator RunHost()
        {
            var match = FindFirstObjectByType<MatchPlayerStateManager>();
            var results = FindFirstObjectByType<MatchResultStore>();
            var characters = state.GetSlots().ToDictionary(slot => slot.ClientId, slot => slot.CharacterId);
            yield return new WaitForSeconds(2f);

            if (!match.SetTagger(network.ConnectedClients[3].PlayerObject))
            {
                Fail("could not make guest 3 the tagger.");
                yield break;
            }
            AskToLeave(3);
            yield return Wait("guest 3 leaving", 20f, () => !network.ConnectedClients.ContainsKey(3));
            yield return new WaitForSeconds(1f);
            if (!VerifyRunning("tagger left", 3))
                yield break;

            // Eliminate a runner, so that the tag stays with the host.
            if (!match.SetTagger(network.ConnectedClients[NetworkManager.ServerClientId].PlayerObject) ||
                !match.Eliminate(network.ConnectedClients[2].PlayerObject))
            {
                Fail("could not eliminate guest 2.");
                yield break;
            }
            // Guest 2 kills its own process, so this waits for the transport timeout.
            yield return Wait("guest 2 dropping", 60f, () => !network.ConnectedClients.ContainsKey(2));
            yield return new WaitForSeconds(1f);
            if (!VerifyRunning("eliminated player dropped", 2))
                yield break;

            AskToLeave(1);
            yield return Wait("guest 1 leaving", 30f, () => !network.ConnectedClients.ContainsKey(1));
            yield return Wait("the winner announcement", 2f, () => state.Winner.IsActive);
            if (state.Winner.ClientId != NetworkManager.ServerClientId || state.Status != SessionStatus.Playing)
            {
                Fail($"winner is {state.Winner.ClientId}, status {state.Status}.");
                yield break;
            }
            Debug.Log("MUSHROOM_RULES_STEP last survivor announced as winner");
            yield return Wait("the Result scene", 20f, () => results.IsReady &&
                SceneManager.GetSceneByName(ResultSceneLoader.SceneName).isLoaded &&
                !SceneManager.GetSceneByName(InGameSceneLoader.SceneName).isLoaded);

            string entries = string.Join(",", results.Entries.Select(e => $"{e.ClientId}/{e.CharacterId}/{e.Rank}"));
            bool ranked = results.Entries.Count == 4 && Enumerable.Range(0, 4).All(i =>
                results.Entries[i].ClientId == (ulong)i && results.Entries[i].Rank == i + 1 &&
                results.Entries[i].CharacterId == characters[(ulong)i]);
            if (!ranked || session.State.Status != SessionStatus.Result || session.State.PlayerCount != 1)
            {
                Fail($"unexpected result {entries}, status {session.State.Status}, players {session.State.PlayerCount}.");
                yield break;
            }
            Debug.Log($"MUSHROOM_RULES_PASSED peer=0 status={session.State.Status} entries={entries}");
            Application.Quit(0);
        }

        private void AskToLeave(ulong clientId)
        {
            using var writer = new FastBufferWriter(sizeof(byte), Allocator.Temp);
            writer.WriteValueSafe((byte)1);
            network.CustomMessagingManager.SendNamedMessage(LeaveMessage, clientId, writer);
        }

        private bool VerifyRunning(string step, int expectedPlayers)
        {
            var players = network.ConnectedClientsList.Select(client => client.PlayerObject).ToArray();
            int taggers = players.Count(player => player.GetComponent<SkillCaster>().IsTagger &&
                !player.GetComponent<CharacterStateMachine>().IsEliminated);
            if (session.State.Status != SessionStatus.Playing || state.PlayerCount != expectedPlayers ||
                state.Winner.IsActive || taggers != 1)
            {
                Fail($"{step}: status={session.State.Status} players={state.PlayerCount} taggers={taggers} " +
                     $"winner={state.Winner.IsActive}.");
                return false;
            }
            Debug.Log($"MUSHROOM_RULES_STEP {step}: playing, players={state.PlayerCount}, living taggers={taggers}");
            return true;
        }

        private IEnumerator RunGuest(ulong id)
        {
            var player = network.LocalClient.PlayerObject;
            if (id == 3)
            {
                yield return Wait("the host asking to leave as the tagger", 30f,
                    () => leaveRequested && player.GetComponent<SkillCaster>().IsTagger);
            }
            else if (id == 2)
            {
                yield return Wait("being eliminated", 40f, () => player.GetComponent<CharacterStateMachine>().IsEliminated);
                var rank = player.GetComponent<CharacterStateMachine>().Elimination.Rank;
                if (rank != 3)
                {
                    Fail("expected rank 3, got " + rank);
                    yield break;
                }
                yield return new WaitForSeconds(2f);
                Debug.Log("MUSHROOM_RULES_PASSED peer=2 eliminated with rank 3; killing the process");
                yield return new WaitForSeconds(0.5f);
                System.Diagnostics.Process.GetCurrentProcess().Kill();
                yield break;
            }
            else
            {
                yield return Wait("the host asking to leave", 90f, () => leaveRequested &&
                    network.SpawnManager.SpawnedObjectsList.Count(item => item.IsPlayerObject) == 2);
                if (state.Status != SessionStatus.Playing || state.Winner.IsActive || state.PlayerCount != 2)
                {
                    Fail($"the match did not go on: status={state.Status} players={state.PlayerCount}.");
                    yield break;
                }
            }
            Debug.Log($"MUSHROOM_RULES_PASSED peer={id} leaving a running match");
            _ = session.LeaveAsync();
            yield return new WaitForSeconds(2f);
            Application.Quit(0);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("timed out waiting for " + what);
                    StopAllCoroutines();
                    yield break;
                }
                yield return null;
            }
        }

        private string Characters() => string.Join(",", state.GetSlots().Select(s => $"{s.ClientId}:{(RunnerCharacter)s.CharacterId}"));

        private void Fail(string message)
        {
            Debug.LogError("MUSHROOM_SMOKE_FAILED session-rules peer=" + network.LocalClientId + " " + message);
            Application.Quit(1);
        }
    }
}
#endif
