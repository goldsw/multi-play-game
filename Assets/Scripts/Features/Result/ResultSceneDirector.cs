using System;
using System.Collections.Generic;
using MushroomSurvival.ClientUI;
using UnityEngine;

namespace MushroomSurvival
{
    // Builds the podium locally from MatchResultStore on every peer and plays the rank motions.
    // No network spawn: the result is host-confirmed data and the models are pure presentation.
    // Each rank's model is picked from the character and skin IDs in the result entry, with the same catalog rule the
    // lobby preview and the in-game players use.
    public sealed class ResultSceneDirector : MonoBehaviour
    {
        [SerializeField] private ResultPodium podium;
        [SerializeField] private VictoryPoseCatalog catalog;
        [SerializeField, Tooltip("Menu catalog that maps a character ID and a skin ID to a model prefab.")]
        private ClientMenuCatalog menuCatalog;
        [SerializeField, Tooltip("Shown when the catalog has no model for a character.")]
        private GameObject placeholderModel;
        [SerializeField, Min(0.1f), Tooltip("Height catalog models are scaled to, like the cube they replace.")]
        private float modelHeight = 1f;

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

            var character = ClientMenuCatalog.ToClientCharacterId(entry.CharacterId);
            var catalogModel = menuCatalog != null ? menuCatalog.ResolveModelPrefab(entry.SkinId.ToString(), character) : null;
            var prefab = catalogModel != null ? catalogModel : placeholderModel;
            if (prefab == null)
            {
                Debug.LogWarning($"ResultSceneDirector: no model for character {entry.CharacterId}.");
                return;
            }

            var model = Instantiate(prefab, slot.position, slot.rotation, slot);
            model.name = $"Rank{entry.Rank}_Character{entry.CharacterId}";
            if (catalogModel != null)
            {
                // Pivots differ between models: the feet go on the step, at the cube's height.
                ModelFootAlignment.FitHeight(model.transform, modelHeight);
                ModelFootAlignment.StandOn(model.transform, slot.position.y);
            }
            spawned.Add(model);
            placements.Add((entry, model.transform));

            // The crown is placed from the standing pose, before the motion starts.
            if (entry.Rank == 1)
            {
                var crown = WinnerCrown.PlaceOn(model.transform);
                if (crown != null)
                    spawned.Add(crown.gameObject);
            }

            // Without a clip a rigged model keeps playing the Idle of its own Animator Controller.
            var clip = ResolveClip(entry.Rank, model);
            if (clip != null)
                model.AddComponent<ResultMotionPlayer>().Play(clip);
            else if (entry.Rank == 1)
                Debug.LogWarning("ResultSceneDirector: no victory motion for rank 1; staying idle.");
        }

        // The first place plays the character's own Victory clip (Dancing) from the Animator Controller of the skin it
        // wears; the pose catalog is the fallback. The others use the catalog's death motion.
        private AnimationClip ResolveClip(int rank, GameObject model)
        {
            if (rank != 1)
                return catalog != null ? catalog.DeathMotion : null;
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null && CharacterAnimator.TryGetVictoryClip(animator.runtimeAnimatorController, out var dance))
                return dance;
            return catalog != null && catalog.TryGetVictoryPose(0, out var pose) ? pose : null;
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
