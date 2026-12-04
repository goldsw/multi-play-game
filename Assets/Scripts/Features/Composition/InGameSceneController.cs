using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // Owns the match scene UI: the status panel, the leave button and the cooldown HUD.
    [DisallowMultipleComponent]
    public sealed class InGameSceneController : ActiveSceneController
    {
        [SerializeField] private GameObject canvas;
        [SerializeField] private Text heading;
        [SerializeField] private Text playerCount;
        [SerializeField] private Button leaveButton;

        private SessionNetworkState state;
        private SkillCaster localCaster;
        private CharacterStateMachine localCharacter;
        private int shownSurvivors = -1;

        public void Configure(GameObject statusCanvas, Text statusHeading, Text count, Button leave)
        {
            canvas = statusCanvas;
            heading = statusHeading;
            playerCount = count;
            leaveButton = leave;
        }

        private void Start()
        {
            var network = NetworkManager.Singleton;
            var session = FindFirstObjectByType<SessionManager>();
            var sessionState = FindFirstObjectByType<SessionNetworkState>();
            if (network == null || session == null || sessionState == null)
            {
                Debug.LogWarning("InGameSceneController: the lobby session services were not found.");
                canvas.SetActive(false);
                return;
            }

            state = sessionState;
            ApplyKoreanFont(canvas);
            leaveButton.onClick.AddListener(() => RequestLeave(session));
            gameObject.AddComponent<InGameCooldownHud>().Configure(network, state);
            state.Changed += Render;
            Render();
        }

        private void LateUpdate()
        {
            // The local role, elimination and survivor count change without a session state change.
            if (state != null && state.IsSpawned && state.Status == SessionStatus.Playing)
                RenderMatch();
        }

        private void Render()
        {
            bool shown = state.IsSpawned && state.Status is
                SessionStatus.LoadingInGame or SessionStatus.Starting or SessionStatus.Playing;
            canvas.SetActive(shown);
            if (!shown)
            {
                localCaster = null;
                localCharacter = null;
                return;
            }

            leaveButton.interactable = state.Status == SessionStatus.Playing;
            shownSurvivors = -1;
            if (state.Status == SessionStatus.Playing)
            {
                RenderMatch();
                return;
            }

            heading.text = state.Status == SessionStatus.LoadingInGame ? "경기장 로딩 중" : "플레이어 준비 중";
            playerCount.text = $"인원  {state.PlayerCount} / {LobbySettings.PlayerCount}";
        }

        private void RenderMatch()
        {
            heading.text = MatchHeading();
            int survivors = CountSurvivors();
            if (survivors == shownSurvivors)
                return;

            shownSurvivors = survivors;
            playerCount.text = $"생존  {survivors} / {LobbySettings.PlayerCount}";
        }

        private string MatchHeading()
        {
            if (localCaster == null)
            {
                var player = state.NetworkManager.LocalClient?.PlayerObject;
                if (player != null)
                {
                    localCaster = player.GetComponent<SkillCaster>();
                    localCharacter = player.GetComponent<CharacterStateMachine>();
                }
            }
            if (localCaster == null)
                return "경기 중";
            if (localCharacter != null && localCharacter.IsEliminated)
                return $"탈락 · {localCharacter.Elimination.Rank}위";
            // The tag is cleared when the winner is decided.
            if (state.Winner.IsActive)
                return "경기 종료";
            return localCaster.IsTagger ? "경기 중 · 술래" : "경기 중 · 도망자";
        }

        // Counts the replicated player objects, so every peer reads the same number.
        private int CountSurvivors()
        {
            int count = 0;
            foreach (var player in state.NetworkManager.SpawnManager.SpawnedObjectsList)
            {
                if (player != null && player.IsPlayerObject && player.gameObject.scene == gameObject.scene &&
                    player.TryGetComponent<CharacterStateMachine>(out var character) && !character.IsEliminated)
                    count++;
            }
            return count;
        }

        protected override void OnDestroy()
        {
            if (state != null)
                state.Changed -= Render;
            base.OnDestroy();
        }
    }
}
