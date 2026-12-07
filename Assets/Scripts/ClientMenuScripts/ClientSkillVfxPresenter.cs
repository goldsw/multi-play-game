using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace MushroomSurvival.ClientUI
{
    /// <summary>
    /// Client-only VFX observer. It listens to existing replicated effect events and skill objects;
    /// it does not write gameplay or network state.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public sealed class ClientSkillVfxPresenter : MonoBehaviour
    {
        private const string CatalogResourcePath = "SkillVfxCatalog";
        private const float ScanInterval = 0.1f;

        private sealed class BroadcastSubscription
        {
            public EffectBroadcast source;
            public Action<EffectApplied> handler;
        }

        private sealed class ObjectVisual
        {
            public EffectObject source;
            public ClientSkillVfxInstance visual;
        }

        private sealed class ActionSubscription
        {
            public CharacterStateMachine source;
            public Action<CharacterAction, CharacterAction> handler;
        }

        public static ClientSkillVfxPresenter Instance { get; private set; }

        private readonly List<BroadcastSubscription> subscriptions = new List<BroadcastSubscription>();
        private readonly List<ObjectVisual> objectVisuals = new List<ObjectVisual>();
        private readonly List<ActionSubscription> actionSubscriptions = new List<ActionSubscription>();
        private readonly Dictionary<ItemBox, ItemKind> observedItemResults = new Dictionary<ItemBox, ItemKind>();
        private ClientSkillVfxCatalog catalog;
        private float nextScanAt;
        private float noTaggerSince = -1f;
        private bool hasTaggerSnapshot;
        private bool hasPlayedWinnerCelebration;
        private ulong previousTaggerOwnerId;
        private long lastWinnerResultId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureInstance()
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || Instance != null)
                return;

            var managerObject = new GameObject(nameof(ClientSkillVfxPresenter));
            managerObject.AddComponent<ClientSkillVfxPresenter>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            catalog = Resources.Load<ClientSkillVfxCatalog>(CatalogResourcePath);
            if (catalog == null)
                Debug.LogError($"Client skill VFX catalog was not found at Resources/{CatalogResourcePath}.", this);
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            for (int index = subscriptions.Count - 1; index >= 0; index--)
            {
                var subscription = subscriptions[index];
                if (subscription.source != null)
                    subscription.source.Received -= subscription.handler;
            }

            for (int index = actionSubscriptions.Count - 1; index >= 0; index--)
            {
                var subscription = actionSubscriptions[index];
                if (subscription.source != null)
                    subscription.source.ActionChanged -= subscription.handler;
            }

            subscriptions.Clear();
            actionSubscriptions.Clear();
            Instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextScanAt)
            {
                nextScanAt = Time.unscaledTime + ScanInterval;
                ObserveEffectBroadcasts();
                ObserveSkillObjects();
                ObserveCharacterActions();
                ObserveItemPickups();
                ObserveMushroomTransfers();
                ObserveWinnerCelebration();
            }

            ReleaseDespawnedObjects();
        }

        private void ObserveEffectBroadcasts()
        {
            var broadcasts = FindObjectsByType<EffectBroadcast>(FindObjectsSortMode.None);
            var current = new HashSet<EffectBroadcast>(broadcasts);

            for (int index = 0; index < broadcasts.Length; index++)
            {
                var source = broadcasts[index];
                if (source == null || !source.IsSpawned || HasSubscription(source))
                    continue;

                EffectBroadcast capturedSource = source;
                Action<EffectApplied> handler = applied => OnEffectApplied(capturedSource, applied);
                source.Received += handler;
                subscriptions.Add(new BroadcastSubscription { source = source, handler = handler });
            }

            for (int index = subscriptions.Count - 1; index >= 0; index--)
            {
                var subscription = subscriptions[index];
                if (subscription.source != null &&
                    subscription.source.IsSpawned &&
                    current.Contains(subscription.source))
                    continue;

                if (subscription.source != null)
                    subscription.source.Received -= subscription.handler;
                subscriptions.RemoveAt(index);
            }
        }

        private bool HasSubscription(EffectBroadcast source)
        {
            for (int index = 0; index < subscriptions.Count; index++)
                if (subscriptions[index].source == source)
                    return true;
            return false;
        }

        private void ObserveCharacterActions()
        {
            var characters = FindObjectsByType<CharacterStateMachine>(FindObjectsSortMode.None);
            var current = new HashSet<CharacterStateMachine>(characters);

            for (int index = 0; index < characters.Length; index++)
            {
                var source = characters[index];
                if (source == null || !source.IsSpawned || HasActionSubscription(source))
                    continue;

                CharacterStateMachine capturedSource = source;
                Action<CharacterAction, CharacterAction> handler =
                    (previous, next) => OnCharacterActionChanged(capturedSource, previous, next);
                source.ActionChanged += handler;
                actionSubscriptions.Add(new ActionSubscription { source = source, handler = handler });

                if (source.Action == CharacterAction.Casting)
                    OnCharacterActionChanged(source, CharacterAction.Idle, source.Action);
            }

            for (int index = actionSubscriptions.Count - 1; index >= 0; index--)
            {
                var subscription = actionSubscriptions[index];
                if (subscription.source != null && subscription.source.IsSpawned && current.Contains(subscription.source))
                    continue;

                if (subscription.source != null)
                    subscription.source.ActionChanged -= subscription.handler;
                actionSubscriptions.RemoveAt(index);
            }
        }

        private bool HasActionSubscription(CharacterStateMachine source)
        {
            for (int index = 0; index < actionSubscriptions.Count; index++)
                if (actionSubscriptions[index].source == source)
                    return true;
            return false;
        }

        private void OnCharacterActionChanged(
            CharacterStateMachine source,
            CharacterAction previous,
            CharacterAction current)
        {
            if (current != CharacterAction.Casting || catalog?.skillActivation == null || source == null)
                return;

            Spawn(catalog.skillActivation, source.transform, false, 0f, catalog.actionFadeOutSeconds, true);
        }

        private void ObserveItemPickups()
        {
            if (catalog?.itemPickup == null)
                return;

            var boxes = FindObjectsByType<ItemBox>(FindObjectsSortMode.None);
            var current = new HashSet<ItemBox>(boxes);

            for (int index = 0; index < boxes.Length; index++)
            {
                var box = boxes[index];
                if (box == null || !box.IsSpawned)
                    continue;

                ItemKind previous;
                if (!observedItemResults.TryGetValue(box, out previous))
                {
                    observedItemResults.Add(box, box.Result);
                    continue;
                }

                var result = box.Result;
                if (previous != ItemKind.None && result == ItemKind.None)
                    Spawn(catalog.itemPickup, box.transform, false, 0f, catalog.actionFadeOutSeconds, true);

                observedItemResults[box] = result;
            }

            var stale = new List<ItemBox>();
            foreach (var item in observedItemResults)
                if (item.Key == null || !item.Key.IsSpawned || !current.Contains(item.Key))
                    stale.Add(item.Key);
            for (int index = 0; index < stale.Count; index++)
                observedItemResults.Remove(stale[index]);
        }

        private void ObserveMushroomTransfers()
        {
            if (catalog?.mushroomTransfer == null)
                return;

            var casters = FindObjectsByType<SkillCaster>(FindObjectsSortMode.None);
            SkillCaster currentTagger = null;
            int taggerCount = 0;

            for (int index = 0; index < casters.Length; index++)
            {
                var caster = casters[index];
                if (caster == null || !caster.IsSpawned || !caster.IsTagger)
                    continue;

                currentTagger = caster;
                taggerCount++;
            }

            if (!hasTaggerSnapshot)
            {
                if (taggerCount == 1)
                {
                    previousTaggerOwnerId = currentTagger.OwnerClientId;
                    hasTaggerSnapshot = true;
                    noTaggerSince = -1f;
                }
                return;
            }

            if (taggerCount == 0)
            {
                if (noTaggerSince < 0f)
                    noTaggerSince = Time.unscaledTime;
                else if (Time.unscaledTime - noTaggerSince >= 1.5f)
                {
                    hasTaggerSnapshot = false;
                    noTaggerSince = -1f;
                }
                return;
            }

            // Wait for replicated role changes to settle so a brief overlap does not play twice.
            if (taggerCount != 1)
                return;

            noTaggerSince = -1f;
            if (currentTagger.OwnerClientId == previousTaggerOwnerId)
                return;

            previousTaggerOwnerId = currentTagger.OwnerClientId;
            Spawn(catalog.mushroomTransfer, currentTagger.transform, false, 0f, catalog.actionFadeOutSeconds, true);
        }

        private void ObserveWinnerCelebration()
        {
            if (catalog?.winnerCelebration == null)
                return;

            var cameraIntro = FindFirstObjectByType<ResultCameraIntro>();
            if (cameraIntro != null && cameraIntro.isActiveAndEnabled && !cameraIntro.IsComplete)
                return;

            var resultStore = FindFirstObjectByType<MatchResultStore>();
            if (resultStore == null || !resultStore.IsReady ||
                (hasPlayedWinnerCelebration && resultStore.ResultId == lastWinnerResultId))
                return;

            var directors = FindObjectsByType<ResultSceneDirector>(FindObjectsSortMode.None);
            for (int directorIndex = 0; directorIndex < directors.Length; directorIndex++)
            {
                var director = directors[directorIndex];
                if (director == null)
                    continue;

                var placements = director.Placements;
                for (int placementIndex = 0; placementIndex < placements.Count; placementIndex++)
                {
                    var placement = placements[placementIndex];
                    if (placement.Entry.Rank != 1 || placement.Model == null)
                        continue;

                    if (Spawn(catalog.winnerCelebration, placement.Model, false, 0f,
                        catalog.actionFadeOutSeconds, true) == null)
                        return;
                    lastWinnerResultId = resultStore.ResultId;
                    hasPlayedWinnerCelebration = true;
                    return;
                }
            }
        }

        private void OnEffectApplied(EffectBroadcast source, EffectApplied applied)
        {
            if (catalog == null || source == null)
                return;

            var entry = catalog.FindEffect(applied.EffectId);
            if (entry == null)
                return;

            float remaining = Mathf.Max(0f, (float)(applied.EndsAtServerTime - source.ServerTime));
            if (remaining <= 0f)
                return;

            if (entry.impact != null && entry.impact.prefab != null)
                Spawn(entry.impact, source.transform, false, 0f, entry.fadeOutSeconds, true);

            if (entry.duration != null && entry.duration.prefab != null)
                Spawn(entry.duration, source.transform, true, remaining, entry.fadeOutSeconds, false);
        }

        private void ObserveSkillObjects()
        {
            if (catalog == null)
                return;

            var skillObjects = FindObjectsByType<EffectObject>(FindObjectsSortMode.None);
            for (int index = 0; index < skillObjects.Length; index++)
            {
                var source = skillObjects[index];
                if (source == null || !source.IsSpawned || HasObjectVisual(source))
                    continue;

                var entry = catalog.FindObject(source.SkillId);
                if (entry == null || entry.active == null || entry.active.prefab == null)
                    continue;

                var visual = Spawn(entry.active, source.transform, true, 0f, entry.fadeOutSeconds, false);
                objectVisuals.Add(new ObjectVisual { source = source, visual = visual });
            }
        }

        private void ReleaseDespawnedObjects()
        {
            for (int index = objectVisuals.Count - 1; index >= 0; index--)
            {
                var tracked = objectVisuals[index];
                if (tracked.source != null && tracked.source.IsSpawned)
                    continue;

                if (tracked.visual != null)
                    tracked.visual.FadeNow();
                objectVisuals.RemoveAt(index);
            }
        }

        private bool HasObjectVisual(EffectObject source)
        {
            for (int index = 0; index < objectVisuals.Count; index++)
                if (objectVisuals[index].source == source)
                    return true;
            return false;
        }

        private static ClientSkillVfxInstance Spawn(
            SkillVfxPrefabReference settings,
            Transform target,
            bool followTarget,
            float duration,
            float fadeSeconds,
            bool destroyWhenParticlesStop)
        {
            if (settings == null || settings.prefab == null)
                return null;

            var prefab = settings.prefab;
            if (prefab == null)
                return null;

            Vector3 position = target != null
                ? target.TransformPoint(settings.localOffset)
                : settings.localOffset;
            Quaternion localRotation = Quaternion.Euler(settings.localEulerAngles);
            Quaternion rotation = target != null ? target.rotation * localRotation : localRotation;

            var visualObject = Instantiate(prefab, position, rotation);
            // Restore the prefab-authored root scale explicitly before applying the per-entry multiplier.
            // This keeps imported effects (for example Lana FX authored at 0.33) from spawning at unit scale.
            visualObject.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, settings.scale);

            var lifetime = visualObject.GetComponent<ClientSkillVfxInstance>();
            if (lifetime == null)
                lifetime = visualObject.AddComponent<ClientSkillVfxInstance>();

            lifetime.Initialize(
                followTarget ? target : null,
                settings.localOffset,
                localRotation,
                duration,
                fadeSeconds,
                destroyWhenParticlesStop);
            return lifetime;
        }
    }
}
