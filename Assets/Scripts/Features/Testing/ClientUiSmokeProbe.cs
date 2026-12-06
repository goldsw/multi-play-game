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
    /// floor line and the room and play buttons; the host also walks through the room search popup, skins, the shop and
    /// the victory motions, and guest 3 leaves with the room button. Give every peer its own --wallet-profile, and
    /// use a fresh one: the walk through expects the starting balance. Without a smoke role it checks that the app
    /// opened its own room, the empty spots and a room search for an unknown code.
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
                CheckEmptySpots(1);
                CheckButtons("방 찾기", "play (1/4)", LobbySettings.MinimumPlayersToStart <= 1);
                CheckNoOverlap();
                yield return Shot("lobby-autohost.png");
                if (Array.IndexOf(arguments, "--smoke-expect-saved-audio") >= 0)
                    CheckSettingsRestored();
                var shownCode = Text("Text_RoomNumber");
                yield return SearchUnknownRoom();
                Finish($"auto host and room search; code shown={shownCode}");
                yield break;
            }

            ulong id = network.LocalClientId;
            CheckLobby(id);
            yield return Shot($"lobby-peer{id}.png");
            if (id != NetworkManager.ServerClientId)
            {
                yield return new WaitForSeconds(4f);
                if (id != 3)
                {
                    Finish("lobby marks, floor line and buttons");
                    yield break;
                }
                // Leaving another player's room. The local test transport cannot reopen an own room beside the host,
                // so only the departure itself is checked.
                yield return Click("Button_Room");
                yield return Wait("leaving the room", 20f, () => session.State.Status != SessionStatus.Leaving &&
                    (session.State.Status != SessionStatus.Lobby || session.State.LocalIsHost));
                Check(!Find("RoomSearchPopup").activeSelf, "leaving opened the room search");
                Finish("leaving the room with the room button");
                yield break;
            }
            yield return SearchRoomPopup();
            yield return WalkThroughMenu();
            Finish("room search popup, skins, shop, victory motions and settings");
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
            CheckEmptySpots(slots.Count);
            CheckButtons(host ? "방 찾기" : "방 나가기", "play (4/4)", host);
            CheckNoOverlap();
            Check(Text("Text_RoomNumber") == "방 코드 : " + session.State.JoinCode,
                "room code: " + Text("Text_RoomNumber"));
            var buttons = Find("CharacterRow").GetComponentsInChildren<Button>();
            Check(buttons.Length == 4 && buttons.All(button => !button.interactable),
                "with four players every character button is taken or selected");
            var selected = FindFirstObjectByType<ClientMenuController>().SelectedCharacter;
            foreach (var character in new[] { "Dog", "Cat", "Rabbit", "Duck" })
                CheckIcon("Button_" + character, character != selected.ToString(), character == selected.ToString());
        }

        private void CheckEmptySpots(int players)
        {
            for (int index = 0; index < LobbySettings.PlayerCount; index++)
                Check(Find("EmptyMark_" + index).activeInHierarchy == (index >= players),
                    $"question mark wrong on spot {index} with {players} players");
        }

        private void CheckButtons(string room, string play, bool canPlay)
        {
            Check(Find("Button_Room").activeInHierarchy && Text("Label_Room") == room,
                $"room button: '{Text("Label_Room")}', expected '{room}'");
            var start = Find("Button_Start");
            Check(start.activeInHierarchy && Text("Label_Start") == play &&
                start.GetComponent<Button>().interactable == canPlay,
                $"play button: '{Text("Label_Start")}' enabled={start.GetComponent<Button>().interactable}, " +
                $"expected '{play}' {canPlay}");
            Check(!Find("RoomSearchPopup").activeSelf, "the room search is open by itself");
        }

        // The bottom controls must not cover each other, whatever the window shape.
        private void CheckNoOverlap()
        {
            var names = new[]
            {
                "Button_Room", "ChatPreview", "Button_Message", "CharacterRow", "SkinRow", "Button_Start",
                "Button_OpenVictoryMotion"
            };
            var areas = names.Select(name =>
            {
                var corners = new Vector3[4];
                ((RectTransform)Find(name).transform).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }).ToArray();
            for (int first = 0; first < areas.Length; first++)
            {
                Check(areas[first].xMin >= 0f && areas[first].xMax <= Screen.width && areas[first].yMin >= 0f,
                    names[first] + " leaves the screen");
                for (int second = first + 1; second < areas.Length; second++)
                    Check(!areas[first].Overlaps(areas[second]), names[first] + " overlaps " + names[second]);
            }
        }

        private IEnumerator SearchRoomPopup()
        {
            yield return Click("Button_Room");
            Check(Find("RoomSearchPopup").activeInHierarchy, "the room search did not open");
            yield return Shot("room-search.png");
            yield return Click("Button_ConfirmRoomCode");
            Check(Find("RoomSearchPopup").activeInHierarchy && Text("Hint").Length > 0,
                "an empty room code must keep the popup open with a hint");
            yield return Click("Button_CloseRoomSearch");
            Check(!Find("RoomSearchPopup").activeSelf, "the close button did not close the room search");
        }

        private IEnumerator SearchUnknownRoom()
        {
            yield return SearchRoomPopup();
            string requested = null;
            FindFirstObjectByType<ClientMenuController>().RoomJoinRequested += code => requested = code;
            yield return Click("Button_Room");
            var input = Find("Input_RoomCode").GetComponent<InputField>();
            input.text = " zz-00 가00! ";
            Check(input.text == "ZZ0000", $"the input kept '{input.text}', expected 'ZZ0000'");
            yield return Shot("room-search-typed.png");
            yield return Click("Button_ConfirmRoomCode");
            Check(requested == "ZZ0000" && !Find("RoomSearchPopup").activeSelf,
                $"confirming sent '{requested}'");
            // The real service answers in its own time; the popup comes back once the own room is open again.
            yield return Wait("the room search to report its failure", 45f, () => Find("RoomSearchPopup").activeSelf);
            yield return new WaitForSeconds(2f);
            Debug.Log($"MUSHROOM_CLIENT_UI_UNKNOWN_ROOM status={session.State.Status}");
            Check(session.State.Status == SessionStatus.Lobby && session.State.LocalIsHost &&
                session.State.JoinCode != requested,
                "a failed search must end in the own room: " + session.State.Status);
            Check(Find("RoomSearchPopup").activeInHierarchy && Text("Hint").Contains("들어가지 못했습니다"),
                "a failed search must say so");
            yield return Shot("room-search-unknown.png");
        }

        private IEnumerator WalkThroughMenu()
        {
            var menu = FindFirstObjectByType<ClientMenuController>();
            Check(PlayerWallet.Balance == PlayerWallet.StartingBalance, "use a fresh --wallet-profile");

            // The equipped skin outlives a test run, so start from the default one.
            yield return Click("SkinCard_0");
            yield return Click("SkinCard_1");
            Check(!PlayerWallet.Owns("skin_forest") && CardPrice("SkinCard_1").StartsWith("잠김"),
                "a locked skin must stay locked: " + CardPrice("SkinCard_1"));
            CheckIcon("SkinCard_0", false, true);
            CheckIcon("SkinCard_1", true, false);
            Check(!Find("SkinCard_2").activeSelf && !Find("SkinCard_3").activeSelf,
                "the skin row holds only the default skin and skin 1");
            yield return Shot("skin-row-locked.png");

            // Items that left the catalog may still be in the save; every character is back on the defaults.
            CheckDefaults();

            yield return Click("Button_Shop");
            Check(!Find("Page_0_Lobby").activeInHierarchy, "the lobby shows behind the shop");
            Check(!Find("Button_Purchase").GetComponent<Button>().interactable, "nothing selected, but buy is enabled");
            yield return Click("Icon_Shop_12");
            var presenter = FindFirstObjectByType<ClientCharacterPresenter>();
            Check(presenter.ShownModel != null, "no shop preview model");
            CheckBuy(true, "250");
            CheckIcon("Icon_Shop_11", false, false);
            CheckIcon("Icon_Shop_12", true, false);
            yield return Shot("shop-preview.png");
            yield return Click("Button_Purchase");
            Check(PlayerWallet.Balance == 750 && PlayerWallet.Owns("skin_forest"), "buying the forest skin");
            CheckBuy(false, "보유중");
            CheckIcon("Icon_Shop_12", false, false);
            Check(Text("Text_ShopCurrency").Contains("750"), "shop balance: " + Text("Text_ShopCurrency"));
            yield return Shot("shop-bought.png");
            yield return Click("Button_Equip");
            Check(FindObjectsByType<Text>(FindObjectsSortMode.None).Any(label => label.text == "XXX 스킨 장착 완료"), "equip notice missing");
            yield return Shot("equip-notice.png");
            Check(!Find("Icon_Shop_13").activeSelf, "the shop lists more than the two skins");
            CheckNotice("ShopEmptyNotice", "음성 상품 준비 중");
            yield return Shot("shop-voice-empty.png");

            yield return Click("Button_VictoryMotion");
            Check(Find("Icon_Shop_11").activeSelf && !Find("Icon_Shop_12").activeSelf,
                "the motion tab lists only the default pose");
            CheckNotice("ShopEmptyNotice", "새 승리 모션 준비 중");
            yield return Click("Icon_Shop_11");
            CheckBuy(false, "보유중");
            yield return Shot("shop-motion-empty.png");
            Check(PlayerWallet.Balance == 750, "coins changed without a purchase");

            yield return Click("Button_×");
            Check(presenter.ShownModel == null, "the preview stays on after the shop closed");
            CheckIcon("SkinCard_0", false, false);
            CheckIcon("SkinCard_1", false, true);
            Check(!Part("SkinCard_1", "Price").activeSelf, "an owned skin still shows its price");
            Check(Text("Text_Currency").Contains("750"), "lobby balance: " + Text("Text_Currency"));
            yield return Shot("skin-row.png");

            yield return Click("Button_OpenVictoryMotion");
            Check(presenter.ShownModel != null, "no victory preview model");
            Check(Find("PoseCard_0").activeSelf && !Find("PoseCard_1").activeSelf,
                "the victory window lists only the default pose");
            CheckNotice("VictoryEmptyNotice", "새 승리 모션 준비 중");
            yield return Click("PoseCard_0");
            yield return new WaitForSeconds(0.5f);
            Check(presenter.IsPosing, "the default pose plays the character's own Victory clip (Dancing)");
            yield return Shot("victory-motion.png");
            yield return Click("Button_Close");
            Check(presenter.ShownModel == null && menu.isActiveAndEnabled, "closing the victory window");

            yield return Click("Button_Settings");
            Check(Find("SettingsModal").activeInHierarchy, "the settings window did not open");
            CheckSettingsWindow();
            yield return Shot("settings.png");
            // Mute the music and lower the effects; both must reach GameAudioSettings and the speaker icons.
            VolumeSlider(0).value = 0f;
            VolumeSlider(1).value = ExpectedEffects;
            yield return null;
            Check(GameAudioSettings.MusicVolume == 0f && Mathf.Approximately(GameAudioSettings.EffectsVolume, ExpectedEffects),
                $"volumes not applied: music={GameAudioSettings.MusicVolume} effects={GameAudioSettings.EffectsVolume}");
            Check(Find("VolumeIcon_0").GetComponent<Image>().sprite.name == "icon_speaker_off" &&
                Find("VolumeIcon_1").GetComponent<Image>().sprite.name == "icon_speaker_on", "speaker icons after muting");
            yield return Shot("settings-muted.png");
            yield return Click("Button_CloseSettings");
            Check(!Find("SettingsModal").activeInHierarchy, "the settings window did not close");
        }

        private const float ExpectedEffects = 0.35f;

        // The window layout from the mock-up: SETTING title, music row, effects row, X button.
        private void CheckSettingsWindow()
        {
            Check(Find("Title_Setting").GetComponent<Image>().sprite.name == "title_02", "SETTING title image");
            Check(Text("Label_Music") == "배경음악" && Text("Label_Effects") == "효과음", "setting row labels");
            Check(Find("Button_CloseSettings").GetComponent<Image>().sprite.name == "button_close_red", "close button art");
        }

        // After a restart the saved values must come back on the sliders and the icons.
        private void CheckSettingsRestored()
        {
            Check(GameAudioSettings.MusicVolume == 0f && Mathf.Approximately(GameAudioSettings.EffectsVolume, ExpectedEffects),
                $"saved volumes lost: music={GameAudioSettings.MusicVolume} effects={GameAudioSettings.EffectsVolume}");
            Check(VolumeSlider(0).value == 0f &&
                Mathf.Approximately(VolumeSlider(1).value, ExpectedEffects),
                "sliders do not show the saved volumes");
            Check(Find("VolumeIcon_0").GetComponent<Image>().sprite.name == "icon_speaker_off", "muted icon after restart");
            Debug.Log($"MUSHROOM_SETTINGS_RESTORED music={GameAudioSettings.MusicVolume} effects={GameAudioSettings.EffectsVolume}");
        }

        private void CheckDefaults()
        {
            var rows = File.ReadAllLines(ClientProfileStore.SaveFilePath)
                .Where(line => line.StartsWith("loadout,")).ToArray();
            Check(rows.Length == 4 && rows.All(line => line.EndsWith(
                    $",{ClientMenuCatalog.DefaultVoiceId},{ClientMenuCatalog.DefaultVictoryPoseId}")),
                "the saved voices and poses are not the defaults: " + string.Join(" | ", rows));
        }

        private void CheckNotice(string name, string expected)
        {
            var notice = Find(name);
            Check(notice.activeInHierarchy && Text(name) == expected,
                $"{name}: shown={notice.activeInHierarchy} '{Text(name)}', expected '{expected}'");
        }

        private void CheckBuy(bool enabled, string label)
        {
            var button = Find("Button_Purchase").GetComponent<Button>();
            var text = button.GetComponentInChildren<Text>().text;
            Check(button.interactable == enabled && text.Contains(label),
                $"buy button: enabled={button.interactable} '{text}', expected {enabled} '{label}'");
        }

        // The dimmed art means taken or not owned; the ring marks the chosen icon.
        private void CheckIcon(string slot, bool dimmed, bool ringed)
        {
            var badge = Part(slot, "Badge");
            var sprite = badge.GetComponent<Image>().sprite;
            var ring = Find(slot).transform.Find("SelectionRing");
            bool ringShown = ring != null && ring.gameObject.activeSelf;
            Check(badge.activeSelf && sprite != null && sprite.name.EndsWith("_locked") == dimmed && ringShown == ringed,
                $"{slot} icon: {(sprite != null ? sprite.name : "none")} shown={badge.activeSelf} ring={ringShown}, " +
                $"expected dimmed={dimmed} ring={ringed}");
        }

        private static GameObject Part(string slot, string name) => Find(slot).transform.Find(name).gameObject;

        private static string CardPrice(string card) => Part(card, "Price").GetComponent<Text>().text;

        private static string Text(string name) => Find(name).GetComponent<Text>().text;

        // The two rows share one name; row 0 is the music slider and row 1 the effects slider.
        private static Slider VolumeSlider(int row) => Find("Page_3_Settings").transform.Cast<Transform>()
            .Where(child => child.name == "VolumeSlider").ElementAt(row).GetComponent<Slider>();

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
