using System.Collections.Generic;
using MushroomSurvival.ClientUI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival
{
    // Owns the result scene UI and the order of its presentation: the camera moves onto the podium, then the
    // rank labels appear. The podium itself is built by ResultSceneDirector.
    [DisallowMultipleComponent]
    public sealed class ResultSceneController : ActiveSceneController
    {
        // The match scene still covers the screen until every peer has the result scene. This only guards
        // against it never being unloaded.
        private const float MatchSceneWaitSeconds = 5f;

        [SerializeField] private GameObject canvas;
        [SerializeField] private Button leaveButton;
        [SerializeField] private ResultSceneDirector director;
        [SerializeField] private ResultCameraIntro cameraIntro;
        [SerializeField] private ResultRankLabels rankLabels;
        [SerializeField] private ResultCoinPayout payout;
        [SerializeField] private ClientMenuCatalog menuCatalog;

        private float waited;
        private Transform labelled;

        public ResultCameraIntro CameraIntro => cameraIntro;
        public ResultRankLabels RankLabels => rankLabels;
        public ResultSceneDirector Director => director;
        public ResultCoinPayout Payout => payout;

        public void Configure(GameObject resultCanvas, Button leave)
        {
            canvas = resultCanvas;
            leaveButton = leave;
        }

        public void ConfigurePresentation(ResultSceneDirector podiumDirector, ResultCameraIntro intro,
            ResultRankLabels labels, ResultCoinPayout coinPayout, ClientMenuCatalog catalog)
        {
            director = podiumDirector;
            cameraIntro = intro;
            rankLabels = labels;
            payout = coinPayout;
            menuCatalog = catalog;
        }

        private void Start()
        {
            rankLabels.Hide();
            var session = FindFirstObjectByType<SessionManager>();
            if (session == null)
            {
                Debug.LogWarning("ResultSceneController: SessionManager not found.");
                leaveButton.interactable = false;
                return;
            }

            ApplyKoreanFont(canvas);
            leaveButton.onClick.AddListener(() => RequestLeave(session));
        }

        private void Update()
        {
            var placements = director.Placements;
            if (placements.Count == 0)
                return;

            if (!cameraIntro.IsComplete)
            {
                waited += Time.unscaledDeltaTime;
                if (!SceneManager.GetSceneByName(InGameSceneLoader.SceneName).isLoaded || waited >= MatchSceneWaitSeconds)
                    cameraIntro.Play();
                return;
            }

            // A rebuilt podium has new models, so the labels are shown again for them.
            if (labelled == placements[0].Model)
                return;
            labelled = placements[0].Model;
            ShowLabels(placements);
        }

        private void ShowLabels(IReadOnlyList<(MatchResultEntry Entry, Transform Model)> placements)
        {
            var rows = new List<(int Rank, Transform Character, string Title, string Reward)>();
            foreach (var (entry, model) in placements)
            {
                int coins = payout.Rewards != null ? payout.Rewards.CoinsForRank(entry.Rank) : 0;
                rows.Add((entry.Rank, model, $"{CharacterName(entry.CharacterId)} #{entry.Rank}", $"+{coins:N0} 코인"));
            }
            rankLabels.Show(cameraIntro.GetComponent<Camera>(), rows);
        }

        private string CharacterName(int characterId)
        {
            var character = menuCatalog != null
                ? menuCatalog.FindCharacter(ClientMenuController.ToMenuCharacterId(characterId))
                : null;
            return character != null && !string.IsNullOrWhiteSpace(character.displayName)
                ? character.displayName
                : ((RunnerCharacter)characterId).ToString();
        }
    }
}
