using System;
using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    // Builds the podium locally from MatchResultStore on every peer and plays the rank motions.
    // No network spawn: the result is host-confirmed data and the models are pure presentation.
    public sealed class ResultSceneDirector : MonoBehaviour
    {
        [SerializeField] private ResultPodium podium;
        [SerializeField] private VictoryPoseCatalog catalog;
        // TODO: 임시 CharacterDefinition(테스트용) -> 팀원의 정식 캐릭터 정의로 교체할 지점
        [SerializeField] private CharacterDefinition[] characters;
        [SerializeField] private GameObject placeholderModel;

        private readonly List<GameObject> spawned = new();
        private readonly List<(MatchResultEntry Entry, Transform Model)> placements = new();
        private MatchResultStore store;

        // The models currently on the podium, with the result entry each one stands for.
        public IReadOnlyList<(MatchResultEntry Entry, Transform Model)> Placements => placements;

        private void Start()
        {
            store = FindFirstObjectByType<MatchResultStore>();
            if (store == null)
            {
                Debug.LogWarning("ResultSceneDirector: MatchResultStore not found; podium stays empty.");
                return;
            }
            store.Changed += Refresh;
            Refresh();
        }

        private void OnDestroy()
        {
            if (store != null)
                store.Changed -= Refresh;
            ClearModels();
        }

        private void Refresh()
        {
            if (store == null || !store.IsReady)
                ClearModels();
            else
                Show(store.Entries);
        }

        public void Show(IReadOnlyList<MatchResultEntry> entries)
        {
            ClearModels();
            foreach (var entry in entries)
                Build(entry);
        }

        private void Build(MatchResultEntry entry)
        {
            var slot = podium != null ? podium.GetSlot(entry.Rank) : null;
            if (slot == null)
            {
                Debug.LogWarning($"ResultSceneDirector: no podium slot for rank {entry.Rank}.");
                return;
            }

            var definition = FindDefinition(entry.CharacterId);
            if (definition == null)
                Debug.LogWarning($"ResultSceneDirector: no CharacterDefinition for character {entry.CharacterId}.");

            var prefab = definition != null && definition.ResultModel != null ? definition.ResultModel : placeholderModel;
            if (prefab == null)
            {
                Debug.LogWarning($"ResultSceneDirector: no model for character {entry.CharacterId}.");
                return;
            }

            var model = Instantiate(prefab, slot.position, slot.rotation, slot);
            model.name = $"Rank{entry.Rank}_Character{entry.CharacterId}";
            spawned.Add(model);
            placements.Add((entry, model.transform));

            // The crown is placed from the standing pose, before the motion starts.
            if (entry.Rank == 1)
            {
                var crown = WinnerCrown.PlaceOn(model.transform);
                if (crown != null)
                    spawned.Add(crown.gameObject);
            }

            var clip = ResolveClip(entry.Rank, definition);
            if (!model.AddComponent<ResultMotionPlayer>().Play(clip))
                Debug.LogWarning($"ResultSceneDirector: no motion for rank {entry.Rank}; staying idle.");
        }

        private AnimationClip ResolveClip(int rank, CharacterDefinition definition)
        {
            if (catalog == null)
                return null;
            if (rank != 1)
                return catalog.DeathMotion;
            int index = definition != null ? definition.VictoryPoseIndex : 0;
            if (catalog.TryGetVictoryPose(index, out var pose))
                return pose;
            // No catalog clip: the character's own Victory clip (Dancing). Skin is not known to the result scene yet,
            // so this is the default skin's. It only plays once the podium model has an Animator (it is a cube today).
            return definition != null && CharacterAnimator.TryGetVictoryClip(definition.AnimatorController, out var dance)
                ? dance : null;
        }

        private CharacterDefinition FindDefinition(int characterId)
        {
            if (characters != null)
                foreach (var definition in characters)
                    if (definition != null && definition.CharacterId == characterId)
                        return definition;
            return null;
        }

        private void ClearModels()
        {
            foreach (var model in spawned)
                if (model != null)
                    Destroy(model);
            spawned.Clear();
            placements.Clear();
        }
    }
}
