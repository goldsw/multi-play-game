#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MushroomSurvival.ClientUI;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// --smoke-client-ui &lt;dir&gt; (rendering mode only): checks the client menu in the lobby and saves game view screenshots.
    /// With the 4 peer smoke roles the match is not started: every peer checks the host mark, its own mark and the
    /// floor line, and the host also walks through skins, the shop and the victory motions. Give every peer its own
    /// --wallet-profile, and use a fresh one: the walk through expects the starting balance. Without a smoke role it
    /// only checks that the app opened its own room.
    /// </summary>
    public sealed class ClientUiSmokeProbe : MonoBehaviour
    {
        private const string Argument = "--smoke-client-ui";
        private string directory;
        private SessionManager session;
        private NetworkManager network;
        private bool failed;

        public static bool IsRequested => Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (IsRequested)
                DontDestroyOnLoad(new GameObject(nameof(ClientUiSmokeProbe)).AddComponent<ClientUiSmokeProbe>());
        }

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, Argument);
            directory = at + 1 < arguments.Length ? arguments[at + 1] : Application.persistentDataPath;
            Directory.CreateDirectory(directory);
            bool peers = LobbySmokeRunner.TryGetRole(out _, out _, out _);

            yield return Wait("the lobby", 60f, () =>
            {
                session = FindFirstObjectByType<SessionManager>();
                network = NetworkManager.Singleton;
                return session != null && network != null && session.State.Status == SessionStatus.Lobby &&
                    session.State.PlayerCount == (peers ? LobbySettings.PlayerCount : 1);
            });
            if (failed)
                yield break;
            yield return new WaitForSeconds(3f);

            if (!peers)
            {
                Check(session.State.LocalIsHost && Text("Text_RoomNumber").Contains(session.State.JoinCode),
                    "the app did not open its own room on start");
                yield return Shot("lobby-autohost.png");
                Finish($"auto host; code shown={Text("Text_RoomNumber")}");
                yield break;
            }

            ulong id = network.LocalClientId;
            CheckLobby(id);
            yield return Shot($"lobby-peer{id}.png");
            if (id != NetworkManager.ServerClientId)
            {
                yield return new WaitForSeconds(2f);
                Finish("lobby marks and floor line");
                yield break;
            }
            yield return WalkThroughMenu();
            Finish("skins, shop and victory motions");
        }

        private void CheckLobby(ulong id)
        {
            var slots = session.State.Slots;
            for (int index = 0; index < slots.Count; index++)
            {
                var tag = Find("SlotTag_" + index);
                Check(tag.activeInHierarchy, $"slot {index} has no tag");
                Check(tag.transform.Find("HostMark").gameObject.activeSelf ==
                    (slots[index].ClientId == NetworkManager.ServerClientId), $"host mark wrong on slot {index}");
                Check(tag.transform.Find("LocalMark").gameObject.activeSelf == (slots[index].ClientId == id),
                    $"local mark wrong on slot {index}");
            }
            var preview = FindFirstObjectByType<LobbyPreviewView>();
            var feet = new List<float>();
            for (int index = 0; index < slots.Count; index++)
            {
                var slot = preview.transform.Find("Lobby Slot " + index);
                var shown = slot.GetComponentsInChildren<Renderer>().Where(renderer => renderer.enabled).ToArray();
                Check(shown.Length > 0, $"slot {index} shows nothing");
                if (shown.Length > 0)
                    feet.Add(shown.Min(renderer => renderer.bounds.min.y));
            }
            Check(feet.All(y => Mathf.Abs(y) < 0.02f), "feet are not on the floor line");
            Debug.Log($"MUSHROOM_CLIENT_UI_FEET peer={id} " + string.Join(",", feet.Select(y => y.ToString("F3"))));
            Check(TryFind("Lobby Canvas") == null, "the legacy lobby canvas is still there");
            Check(Find("Text_Currency").transform.GetSiblingIndex() >
                Find("CurrencyPanel").transform.GetSiblingIndex(), "the coin panel covers the coin label");
            bool host = id == NetworkManager.ServerClientId;
            Check(Find("Button_Start").activeInHierarchy == host, "start button visibility");
            Check(Find("Icon_Lobby_07").activeInHierarchy == host, "join code input visibility");
            Check(Find("Button_Leave").activeInHierarchy, "leave button missing");
            Check(Text("Text_RoomNumber").Contains(session.State.JoinCode), "room number missing");
            Check(Text("Text_PlayerCount").Contains("4 / 4"), "player count: " + Text("Text_PlayerCount"));
            var buttons = Find("CharacterRow").GetComponentsInChildren<Button>();
            Check(buttons.Length == 4 && buttons.All(button => !button.interactable),
                "with four players every character button is taken or selected");
        }

        private IEnumerator WalkThroughMenu()
        {
            var menu = FindFirstObjectByType<ClientMenuController>();
            Check(PlayerWallet.Balance == PlayerWallet.StartingBalance, "use a fresh --wallet-profile");

            yield return Click("SkinCard_1");
            Check(!PlayerWallet.Owns("skin_forest") && CardState("SkinCard_1").StartsWith("잠김"),
                "a locked skin must stay locked: " + CardState("SkinCard_1"));

            yield return Click("Button_Shop");
            Check(!Find("Page_0_Lobby").activeInHierarchy, "the lobby shows behind the shop");
            Check(!Find("Button_Purchase").GetComponent<Button>().interactable, "nothing selected, but buy is enabled");
            yield return Click("Icon_Shop_12");
            var presenter = FindFirstObjectByType<ClientCharacterPresenter>();
            Check(presenter.ShownModel != null, "no shop preview model");
            CheckBuy(true, "250");
            yield return Shot("shop-preview.png");
            yield return Click("Button_Purchase");
            Check(PlayerWallet.Balance == 750 && PlayerWallet.Owns("skin_forest"), "buying the forest skin");
            CheckBuy(false, "보유중");
            Check(Text("Text_ShopCurrency").Contains("750"), "shop balance: " + Text("Text_ShopCurrency"));
            yield return Shot("shop-bought.png");
            yield return Click("Button_Equip");
            yield return Click("Icon_Shop_13");
            CheckBuy(true, "400");
            yield return Click("Button_Purchase");
            Check(PlayerWallet.Balance == 350, "buying the autumn skin");

            yield return Click("Button_VictoryMotion");
            yield return Click("Icon_Shop_13");
            CheckBuy(false, "코인 부족");
            Check(!Find("Button_Equip").GetComponent<Button>().interactable, "equip enabled for an item not owned");
            yield return Shot("shop-not-enough.png");
            Check(PlayerWallet.Balance == 350, "coins changed without a purchase");

            yield return Click("Button_×");
            Check(presenter.ShownModel == null, "the preview stays on after the shop closed");
            Check(CardState("SkinCard_0") == "보유중" && CardState("SkinCard_1") == "사용 중" &&
                CardState("SkinCard_2") == "보유중", "skin row: " + CardState("SkinCard_0") + "/" +
                CardState("SkinCard_1") + "/" + CardState("SkinCard_2"));
            Check(Text("Text_Currency").Contains("350"), "lobby balance: " + Text("Text_Currency"));
            yield return Shot("skin-row.png");

            yield return Click("Button_OpenVictoryMotion");
            Check(presenter.ShownModel != null, "no victory preview model");
            yield return Click("PoseCard_1");
            yield return new WaitForSeconds(0.5f);
            Debug.Log($"MUSHROOM_CLIENT_UI_POSE index0 playing={presenter.IsPosing}");
            yield return Shot("victory-motion.png");
            yield return Click("PoseCard_2");
            Check(!presenter.IsPosing, "a motion without a clip must keep the default pose");
            yield return Shot("victory-motion-no-clip.png");
            yield return Click("Button_Close");
            Check(presenter.ShownModel == null && menu.isActiveAndEnabled, "closing the victory window");
        }

        private void CheckBuy(bool enabled, string label)
        {
            var button = Find("Button_Purchase").GetComponent<Button>();
            var text = button.GetComponentInChildren<Text>().text;
            Check(button.interactable == enabled && text.Contains(label),
                $"buy button: enabled={button.interactable} '{text}', expected {enabled} '{label}'");
        }

        private static string CardState(string card) => Find(card).transform.Find("State").GetComponent<Text>().text;

        private static string Text(string name) => Find(name).GetComponent<Text>().text;

        private static GameObject TryFind(string name) =>
            FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(item => item.name == name)
                .OrderByDescending(item => item.gameObject.activeInHierarchy)
                .FirstOrDefault()?.gameObject;

        private static GameObject Find(string name) =>
            TryFind(name) ?? throw new InvalidOperationException("MUSHROOM_SMOKE_FAILED client-ui missing " + name);

        // A real pointer click at the control's centre, so anything drawn over it would receive it instead.
        private IEnumerator Click(string name)
        {
            yield return null;
            var rect = (RectTransform)Find(name).transform;
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            var handler = hits.Count > 0
                ? ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject)
                : null;
            Check(handler == rect.gameObject,
                $"{name} cannot be clicked; the pointer hits {(hits.Count > 0 ? hits[0].gameObject.name : "nothing")}");
            if (handler != null)
                ExecuteEvents.Execute(handler, pointer, ExecuteEvents.pointerClickHandler);
            yield return new WaitForSeconds(0.4f);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, name));
            yield return new WaitForSeconds(0.5f);
        }

        private IEnumerator Wait(string what, float seconds, Func<bool> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Check(false, "timed out waiting for " + what);
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }
        }

        private void Check(bool passed, string message)
        {
            if (passed)
                return;
            failed = true;
            Debug.LogError("MUSHROOM_SMOKE_FAILED client-ui " + message);
        }

        private void Finish(string what)
        {
            if (!failed)
                Debug.Log($"MUSHROOM_CLIENT_UI_PASSED peer={network.LocalClientId} {what}");
            Application.Quit(failed ? 1 : 0);
        }
    }
}
#endif
