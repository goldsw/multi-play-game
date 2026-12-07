#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Linq;
using System.Threading.Tasks;
using MushroomSurvival.ClientUI;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// 2 peers (--smoke-skin-broadcast). The client equips the forest skin before joining, then host and client change
    /// skins in turn while in the room. After every step each peer waits until both slots carry the expected skin and
    /// both lobby models are the catalog's prefab for it. In the match each player must wear the last skin.
    /// </summary>
    public sealed class SkinBroadcastSmokeProbe : MonoBehaviour
    {
        private const string Forest = "skin_forest";
        private const string Plain = ClientMenuCatalog.DefaultSkinId;

        // Expected (host skin, client skin). Between two rows exactly one peer changes.
        private static readonly (string host, string client)[] Steps =
        {
            (Plain, Forest), // equipped before joining
            (Forest, Forest), // host changes, client sees it
            (Forest, Plain), // client changes, host sees it
            (Plain, Plain),
            (Plain, Forest),
            (Forest, Forest)
        };

        private NetworkManager network;
        private SessionManager session;
        private SessionNetworkState state;
        private ClientMenuController menu;

        public bool LobbyVerified { get; private set; }

        public void Initialize(SessionManager manager, NetworkManager networkManager)
        {
            session = manager;
            network = networkManager;
        }

        public async Task WearBeforeJoinAsync()
        {
            while ((menu = FindFirstObjectByType<ClientMenuController>()) == null)
                await Task.Yield();
            // A character the host does not use: skins are equipped per character, and a taken one would be replaced.
            int rabbit = menu.Catalog.characters.FindIndex(entry => entry.id == ClientCharacterId.Rabbit);
            menu.GetComponentsInChildren<ClientMenuAction>(true)
                .First(item => item.action == ClientMenuActionType.SelectCharacter && item.index == rabbit)
                .GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            Equip(Forest);
        }

        private void Start() => StartCoroutine(RunLobby());

        public void BeginMatch() => StartCoroutine(RunMatch());

        private IEnumerator RunLobby()
        {
            yield return Wait("two players in the room", 60f, () =>
            {
                state = FindFirstObjectByType<SessionNetworkState>();
                menu = FindFirstObjectByType<ClientMenuController>();
                return state != null && state.IsSpawned && menu != null && session.State.Status == SessionStatus.Lobby &&
                    state.PlayerCount == 2;
            });
            bool host = network.IsServer;
            for (int step = 0; step < Steps.Length; step++)
            {
                var expected = Steps[step];
                if (step > 0)
                {
                    string mine = host ? expected.host : expected.client;
                    if (mine != (host ? Steps[step - 1].host : Steps[step - 1].client))
                    {
                        // The other peer needs time to confirm the previous step before it is replaced.
                        yield return new WaitForSeconds(2f);
                        Equip(mine);
                    }
                }
                yield return Wait($"step {step} host={expected.host} client={expected.client}", 20f,
                    () => Shows(expected.host, expected.client),
                    () => string.Join(",", state.GetSlots().Select(slot => $"{slot.ClientId}/{slot.CharacterId}/{slot.SkinId}")));
                Debug.Log($"MUSHROOM_SKIN_STEP_PASSED peer={network.LocalClientId}; step={step}; host={expected.host}; client={expected.client}");
            }
            yield return new WaitForSeconds(2f);
            LobbyVerified = true;
        }

        private void Equip(string skinId)
        {
            var item = menu.Catalog.FindCosmetic(skinId);
            if (item.price > 0 && !PlayerWallet.Owns(skinId))
                PlayerWallet.TryPurchase(skinId, item.price);
            if (!menu.TryEquipSkin(skinId, out var message))
                Fail($"could not equip {skinId}: {message}");
        }

        // Both slots carry the skins and the lobby shows the matching model on each.
        private bool Shows(string hostSkin, string clientSkin)
        {
            var slots = state.GetSlots();
            var active = FindObjectsByType<Transform>(FindObjectsSortMode.None);
            for (int index = 0; index < slots.Length; index++)
            {
                var slot = slots[index];
                if (!slot.Occupied)
                    continue;
                string skin = slot.ClientId == NetworkManager.ServerClientId ? hostSkin : clientSkin;
                var prefab = menu.Catalog.ResolveModelPrefab(skin, ClientMenuCatalog.ToClientCharacterId(slot.CharacterId));
                string name = prefab.name + "_LobbySlot_" + index;
                if (slot.SkinId.ToString() != skin || !active.Any(item => item.name == name))
                    return false;
            }
            return true;
        }

        private IEnumerator RunMatch()
        {
            var last = Steps[Steps.Length - 1];
            yield return Wait("both players wearing their skins in the match", 20f, () =>
                FindObjectsByType<CharacterModelView>(FindObjectsSortMode.None).Count(view =>
                    view.IsSpawned && view.Model != null &&
                    view.SkinId == (view.OwnerClientId == NetworkManager.ServerClientId ? last.host : last.client) &&
                    view.ModelPrefab == menu.Catalog.ResolveModelPrefab(view.SkinId, view.Character)) == 2);
            Debug.Log($"MUSHROOM_SKIN_BROADCAST_PASSED peer={network.LocalClientId}");
            yield return new WaitForSeconds(network.IsServer ? 8f : 4f);
            Application.Quit(0);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> condition, Func<string> detail = null)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("timed out waiting for " + what + " " + detail?.Invoke());
                    yield break;
                }
                yield return null;
            }
        }

        private void Fail(string message)
        {
            StopAllCoroutines();
            Debug.LogError("MUSHROOM_SMOKE_FAILED skin broadcast: " + message);
            Application.Quit(1);
        }
    }
}
#endif
