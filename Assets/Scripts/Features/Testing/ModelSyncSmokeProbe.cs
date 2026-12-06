#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MushroomSurvival.ClientUI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MushroomSurvival
{
    /// <summary>
    /// 4 peers (--smoke-model-sync). Lobby: every peer equips a skin by its client ID (even IDs keep the default skin,
    /// odd IDs wear the bought forest skin) and the host waits until all four slots carry them. Match: on every peer
    /// each player has the model prefab the catalog gives for that player's synchronized character and skin, the cube
    /// is hidden, the collider is the unchanged 1x1x1 box, and the Animator shows Move while the players walk and Idle
    /// again when they stop.
    /// </summary>
    public sealed class ModelSyncSmokeProbe : MonoBehaviour
    {
        private const string ForestSkinId = "skin_forest";
        private static readonly string[] AnimatorStates = { "Idle", "Move" };

        private NetworkManager network;
        private SessionManager session;
        private SessionNetworkState state;
        private ClientMenuCatalog catalog;
        private Keyboard keyboard;

        public bool LobbyVerified { get; private set; }

        public static string ExpectedSkin(ulong clientId) => clientId % 2 == 1 ? ForestSkinId : ClientMenuCatalog.DefaultSkinId;

        public void Initialize(SessionManager manager, NetworkManager networkManager)
        {
            session = manager;
            network = networkManager;
            StartCoroutine(RunLobby());
        }

        // Called on every peer once the match runs.
        public void BeginMatch() => StartCoroutine(RunMatch());

        private IEnumerator RunLobby()
        {
            ClientMenuController menu = null;
            yield return Wait("four players in the lobby", 60f, () =>
            {
                state = FindFirstObjectByType<SessionNetworkState>();
                menu = FindFirstObjectByType<ClientMenuController>();
                return state != null && state.IsSpawned && menu != null && session.State.Status == SessionStatus.Lobby &&
                    state.PlayerCount == LobbySettings.PlayerCount;
            });
            catalog = menu.Catalog;
            string skinId = ExpectedSkin(network.LocalClientId);
            var item = catalog.FindCosmetic(skinId);
            if (item == null)
            {
                Fail($"the catalog has no skin '{skinId}'.");
                yield break;
            }
            yield return Wait("the menu following its slot", 20f, () =>
                state.TryGetSlot(network.LocalClientId, out var slot) &&
                menu.SelectedCharacter == ClientMenuCatalog.ToClientCharacterId(slot.CharacterId));
            if (item.price > 0 && !PlayerWallet.Owns(skinId) && !PlayerWallet.TryPurchase(skinId, item.price))
            {
                Fail($"could not buy {skinId}.");
                yield break;
            }
            yield return Wait("the equipped skin", 20f, () =>
            {
                if (menu.EquippedSkinId != skinId)
                    menu.TryEquipSkin(skinId, out _);
                return menu.EquippedSkinId == skinId;
            });
            yield return Wait("every slot carrying its skin", 30f, () =>
                Enumerable.Range(0, LobbySettings.PlayerCount).All(id =>
                    state.TryGetSlot((ulong)id, out var slot) && slot.SkinId.ToString() == ExpectedSkin((ulong)id)),
                () => $"menu skin={menu.EquippedSkinId} slots=" + string.Join(",", state.GetSlots().Select(slot => $"{slot.ClientId}/{slot.CharacterId}/{slot.SkinId}")));
            LobbyVerified = true;
            Debug.Log($"MUSHROOM_MODEL_LOBBY_PASSED peer={network.LocalClientId}; slots=" + string.Join(",",
                state.GetSlots().Select(slot => $"{slot.ClientId}/{slot.CharacterId}/{slot.SkinId}")));
        }

        private IEnumerator RunMatch()
        {
            var views = new List<CharacterModelView>();
            yield return Wait("four players with models", 20f, () =>
            {
                views = FindObjectsByType<CharacterModelView>(FindObjectsSortMode.None)
                    .Where(view => view.IsSpawned && view.Model != null).ToList();
                return views.Count == LobbySettings.PlayerCount;
            });

            var seen = new HashSet<(int, string)>();
            var report = new List<string>();
            foreach (var view in views.OrderBy(view => view.OwnerClientId))
            {
                ulong id = view.OwnerClientId;
                if (!state.TryGetSlot(id, out var slot))
                {
                    Fail($"player {id} has no slot.");
                    yield break;
                }
                var character = ClientMenuCatalog.ToClientCharacterId(slot.CharacterId);
                string skin = slot.SkinId.ToString();
                var expected = catalog.ResolveModelPrefab(ExpectedSkin(id), character);
                var cube = view.GetComponent<MeshRenderer>();
                var box = view.GetComponent<BoxCollider>();
                var animator = view.Animator;
                string error =
                    skin != ExpectedSkin(id) ? $"slot skin '{skin}' is not '{ExpectedSkin(id)}'" :
                    expected == null ? "the catalog has no model" :
                    view.ModelPrefab != expected ? $"model is {view.ModelPrefab.name}, expected {expected.name}" :
                    view.Character != character || view.SkinId != skin ? "view character or skin differs from the slot" :
                    cube == null || cube.enabled ? "the cube is still visible" :
                    box == null || box.size != Vector3.one || box.center != Vector3.zero ? "the collider changed" :
                    view.Model.GetComponentsInChildren<Collider>(true).Length != 0 ? "the model carries a collider" :
                    view.Model.GetComponentsInChildren<SkinnedMeshRenderer>(true).All(renderer => !renderer.enabled) ? "the model draws nothing" :
                    animator == null || animator.runtimeAnimatorController == null ? "no animator controller" :
                    !animator.runtimeAnimatorController.name.StartsWith(character + (skin == ForestSkinId ? "_Skin" : "") + " ") ? $"controller is {animator.runtimeAnimatorController.name}" :
                    !seen.Add((slot.CharacterId, skin)) ? "two players look the same" : null;
                if (error != null)
                {
                    Fail($"player {id}: {error}.");
                    yield break;
                }
                report.Add($"{id}={character}/{skin}/{view.ModelPrefab.name}/{animator.runtimeAnimatorController.name}");
            }

            // Everyone walks, left and right, from the same moment.
            yield return new WaitForSeconds(1f);
            var moved = new HashSet<ulong>();
            var local = views.First(view => view.IsOwner);
            keyboard = InputSystem.AddDevice<Keyboard>();
            float until = Time.realtimeSinceStartup + 10f;
            int step = 0;
            float nextStep = 0f;
            while (moved.Count < views.Count)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail($"Animator never showed Move for player(s) {string.Join(",", views.Where(view => !moved.Contains(view.OwnerClientId)).Select(view => view.OwnerClientId))}.");
                    yield break;
                }
                if (Time.realtimeSinceStartup >= nextStep)
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(step++ % 2 == 0 ? Key.D : Key.A));
                    nextStep = Time.realtimeSinceStartup + 0.9f;
                }
                foreach (var view in views)
                    if (view.Animator.GetCurrentAnimatorStateInfo(0).IsName("Move"))
                        moved.Add(view.OwnerClientId);
                yield return null;
            }
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());

            yield return Wait("every Animator back in Idle", 10f, () =>
                views.All(view => view.Animator.GetCurrentAnimatorStateInfo(0).IsName("Idle")));
            Debug.Log($"MUSHROOM_MODEL_SYNC_PASSED peer={network.LocalClientId}; players=" + string.Join(" | ", report) +
                      "; animator=Move while walking, Idle when stopped (" + string.Join(",", AnimatorStates) + ")");
            if (keyboard != null)
                InputSystem.RemoveDevice(keyboard);
            // The others may still be checking; leaving first would look like a disconnect to them.
            yield return new WaitForSeconds(network.IsServer ? 10f : 5f);
            Application.Quit(0);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> condition, Func<string> detail = null)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("timed out waiting for " + what + (detail != null ? " (" + detail() + ")" : "") + ".");
                    yield break;
                }
                yield return null;
            }
        }

        private void Fail(string message)
        {
            StopAllCoroutines();
            Debug.LogError("MUSHROOM_SMOKE_FAILED model sync: " + message);
            Application.Quit(1);
        }
    }
}
#endif
