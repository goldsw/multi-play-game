using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI.Editor
{
    /// <summary>
    /// Authors the lobby layout of the client menu in MultiplayerLobby. Every step finds its objects by name and
    /// only adds what is missing, so it is safe to run again.
    /// </summary>
    public static class ClientLobbyLayoutSetup
    {
        private const string LobbyScenePath = "Assets/Scenes/MultiplayerLobby.unity";
        private static readonly Color Ink = new(0.13f, 0.13f, 0.11f);
        private static readonly Color Paper = new(0.97f, 0.97f, 0.95f, 0.88f);
        private static readonly Color SpotShadow = new(0.46f, 0.575f, 0.45f);
        private const string SpotMaterialPath = "Assets/ClientUI/Materials/LobbySpotShadow.mat";
        private const float CharacterIconSize = 104f;
        private const float SkinIconSize = 90f;
        private const float SkinIconLift = 16f;
        private const float SkinIconCardWidth = 120f;
        private const float SkinCardWidth = 186f;
        private const float SkinCardHeight = 108f;
        private static readonly Vector2 TopLeft = new(0f, 1f);
        private static readonly Vector2 TopRight = new(1f, 1f);
        private static readonly Vector2 BottomLeft = new(0f, 0f);
        private static readonly Vector2 BottomRight = new(1f, 0f);
        // Screen order left to right: front, back, front, back. Back spots stand farther from the camera.
        private static readonly Vector3[] Spots =
        {
            new(-2.25f, 0f, 0f), new(-1.05f, 0f, 2f), new(0.8f, 0f, 0f), new(3.15f, 0f, 2f)
        };

        [MenuItem("Tools/Client UI/Setup Lobby Layout")]
        public static void Run()
        {
            var lobby = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!lobby.IsValid() || !lobby.isLoaded)
                lobby = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            MushroomSurvival.Editor.SceneControllerSetup.ConfigureLobby(lobby);
            Apply(lobby);
            EditorSceneManager.MarkSceneDirty(lobby);
            if (!EditorSceneManager.SaveScene(lobby))
                throw new System.InvalidOperationException("Unity could not save MultiplayerLobby.");
            AssetDatabase.SaveAssets();
            Debug.Log("CLIENT_UI_LAYOUT_READY");
        }

        // Rebuilds only the character icons, the skin icons and the shop card icons, and leaves the rest of the
        // scene as it is.
        [MenuItem("Tools/Client UI/Setup Selection Icons")]
        public static void RunSelectionIcons()
        {
            var lobby = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!lobby.IsValid() || !lobby.isLoaded)
                lobby = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            var menu = lobby.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ClientMenuController>(true))
                .First(component => component != null);
            var serialized = new SerializedObject(menu);
            SetupSelectionRows(lobby, serialized);
            SetupShopBadges(lobby, serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            ClientUiArtSkin.ApplySelectionIcons(lobby, serialized);
            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(lobby);
            if (!EditorSceneManager.SaveScene(lobby))
                throw new System.InvalidOperationException("Unity could not save MultiplayerLobby.");
            AssetDatabase.SaveAssets();
            Debug.Log("CLIENT_UI_SELECTION_ICONS_READY");
        }

        // Adds only the "coming soon" lines of the shop and the victory motion window.
        [MenuItem("Tools/Client UI/Setup Empty Shelf Notices")]
        public static void RunEmptyNotices()
        {
            var lobby = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!lobby.IsValid() || !lobby.isLoaded)
                lobby = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            var menu = lobby.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ClientMenuController>(true))
                .First(component => component != null);
            var serialized = new SerializedObject(menu);
            SetupEmptyNotices(lobby, serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menu);
            EditorSceneManager.MarkSceneDirty(lobby);
            if (!EditorSceneManager.SaveScene(lobby))
                throw new System.InvalidOperationException("Unity could not save MultiplayerLobby.");
            AssetDatabase.SaveAssets();
            Debug.Log("CLIENT_UI_EMPTY_NOTICES_READY");
        }

        internal static void Apply(Scene lobby)
        {
            var menu = lobby.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ClientMenuController>(true))
                .FirstOrDefault(component => component != null);
            if (menu == null)
                throw new System.InvalidOperationException("ClientMenuController was not found in MultiplayerLobby.");
            var serialized = new SerializedObject(menu);
            SetupCanvas(lobby);
            SetupHeader(lobby, serialized);
            SetupRoomFlow(lobby, serialized);
            SetupLineup(lobby);
            SetupSelectionRows(lobby, serialized);
            RemoveMatchPages(lobby, serialized);
            SetupShop(lobby, serialized);
            SetupShopBadges(lobby, serialized);
            SetupPreview(lobby, serialized);
            SetupVictoryWindow(lobby, serialized);
            SetupEmptyNotices(lobby, serialized);
            SetupRoomSearchPopup(lobby, serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menu);
            ClientUiArtSkin.Apply(lobby);
        }

        // The canvas never gets smaller than 1920x1080, so the bottom controls do not run into each other on 4:3.
        private static void SetupCanvas(Scene lobby)
        {
            var scaler = Find(lobby, "LocalMenuCanvas").GetComponent<CanvasScaler>();
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            EditorUtility.SetDirty(scaler);
        }

        // Coin icon and balance top left; shop, notice and settings icons top right with the room code under them.
        private static void SetupHeader(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_0_Lobby").transform;

            var coinPanel = Panel(page, "CurrencyPanel", 0f, 0f, 0f, 0f, Paper);
            Dock((RectTransform)coinPanel.transform, TopLeft, 40f, -36f, 280f, 80f);
            ClientLobbyArt.Round(coinPanel.GetComponent<Image>(), Paper, 40f);
            var coinIcon = Picture(coinPanel.transform, "CoinIcon", -98f, 0f, 62f, ClientLobbyArt.Coin, Color.white);
            coinIcon.transform.SetAsLastSibling();
            var coins = Find(lobby, "Text_Currency").GetComponent<Text>();
            Dock(coins.rectTransform, TopLeft, 128f, -36f, 176f, 80f);
            Style(coins, 40, TextAnchor.MiddleLeft, Ink);
            coins.fontStyle = FontStyle.Bold;
            // The label is drawn over its panel, however often this runs.
            coinPanel.transform.SetAsLastSibling();
            coins.transform.SetAsLastSibling();

            IconButton(lobby, "Button_Shop", -240f, ClientLobbyArt.Shop);
            IconButton(lobby, "Icon_Lobby_05", -140f, ClientLobbyArt.Bell);
            IconButton(lobby, "Button_Settings", -40f, ClientLobbyArt.Gear);

            var info = Panel(page, "RoomInfoPanel", 0f, 0f, 0f, 0f, Paper);
            Dock((RectTransform)info.transform, TopRight, -40f, -138f, 400f, 68f);
            ClientLobbyArt.Round(info.GetComponent<Image>(), Paper, 34f);
            var code = Find(lobby, "Text_RoomNumber").GetComponent<Text>();
            code.transform.SetParent(info.transform, false);
            code.gameObject.SetActive(true);
            Place(code.rectTransform, 0f, 0f, 380f, 56f);
            Style(code, 32, TextAnchor.MiddleCenter, Ink);
            code.text = "방 코드 : —";
            Remove(lobby, "Text_PlayerCount");
            info.SetActive(false);

            var status = Label(page, "Text_SessionMessage", 0f, 0f, 0f, 0f, 22, TextAnchor.UpperRight, Color.white);
            Dock(status.rectTransform, TopRight, -44f, -220f, 600f, 100f);
            var outline = status.GetComponent<Outline>();
            if (outline == null) outline = status.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.7f);

            Set(menu, "currencyLabel", coins);
            Set(menu, "roomInfoRoot", info);
            Set(menu, "roomCodeLabel", code);
            Set(menu, "lobbyStatus", status);
        }

        private static void IconButton(Scene lobby, string name, float x, Sprite sprite)
        {
            var root = Find(lobby, name);
            Dock((RectTransform)root.transform, TopRight, x, -36f, 84f, 84f);
            ClientLobbyArt.Paint(root.GetComponent<Button>(), Paper, Paper, 28f);
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.gameObject.SetActive(false);
            Picture(root.transform, "Icon", 0f, 0f, 54f, sprite, Ink);
        }

        // Bottom left: the last chat line with the speech bubble button, and under it the room button. Bottom right:
        // the play button. The app opens its own room on start, so there is no "create room" button.
        private static void SetupRoomFlow(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_0_Lobby").transform;

            var chat = Panel(page, "ChatPreview", 0f, 0f, 0f, 0f, Paper);
            Dock((RectTransform)chat.transform, BottomLeft, 40f, 168f, 376f, 76f);
            ClientLobbyArt.Round(chat.GetComponent<Image>(), Paper, 24f);
            var line = Label(chat.transform, "Text_ChatPreview", 0f, 0f, 340f, 56f, 26, TextAnchor.MiddleLeft, Ink);
            chat.SetActive(false);

            var message = Find(lobby, "Button_Message");
            Dock((RectTransform)message.transform, BottomLeft, 428f, 168f, 76f, 76f);
            ClientLobbyArt.Paint(message.GetComponent<Button>(), Paper, Paper, 24f);
            foreach (var label in message.GetComponentsInChildren<Text>(true))
                label.gameObject.SetActive(false);
            Picture(message.transform, "Icon", 0f, 0f, 52f, ClientLobbyArt.Chat, Ink);
            message.SetActive(false);

            Rename(lobby, "Button_Leave", "Button_Room");
            Rename(lobby, "Label_Leave", "Label_Room");
            var room = Find(lobby, "Button_Room");
            Dock((RectTransform)room.transform, BottomLeft, 40f, 40f, 376f, 108f);
            ClientLobbyArt.Paint(room.GetComponent<Button>(), ClientLobbyArt.Green, ClientLobbyArt.Green, 52f);
            var roomLabel = Find(lobby, "Label_Room").GetComponent<Text>();
            BigLabel(roomLabel, "방 찾기", 360f, 90f, 44);
            Configure(room, ClientMenuActionType.OpenRoomSearch);
            room.SetActive(false);

            var start = Find(lobby, "Button_Start");
            Dock((RectTransform)start.transform, BottomRight, -40f, 40f, 400f, 124f);
            ClientLobbyArt.Paint(start.GetComponent<Button>(), ClientLobbyArt.Red, ClientLobbyArt.Pink, 60f);
            var startLabel = Find(lobby, "Label_Start").GetComponent<Text>();
            BigLabel(startLabel, "play (1/4)", 380f, 100f, 48);
            Configure(start, ClientMenuActionType.StartMatch);
            start.SetActive(false);

            Set(menu, "chatPreviewRoot", chat);
            Set(menu, "chatPreviewLabel", line);
            Set(menu, "roomMessageButtonRoot", message);
            Set(menu, "roomButtonRoot", room);
            Set(menu, "roomButtonLabel", roomLabel);
            Set(menu, "startButtonRoot", start);
            Set(menu, "startButtonLabel", startLabel);

            var bootstrap = lobby.GetRootGameObjects()
                .Select(root => root.GetComponent<MushroomSurvival.LobbyBootstrap>())
                .First(component => component != null);
            var serializedBootstrap = new SerializedObject(bootstrap);
            serializedBootstrap.FindProperty("openRoomOnStart").boolValue = true;
            serializedBootstrap.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrap);
        }

        private static void BigLabel(Text label, string text, float width, float height, int size)
        {
            label.text = text;
            Place(label.rectTransform, 0f, 0f, width, height);
            Style(label, size, TextAnchor.MiddleCenter, Color.white);
            label.fontStyle = FontStyle.Bold;
        }

        private static void Configure(GameObject button, ClientMenuActionType type)
        {
            var action = button.GetComponent<ClientMenuAction>();
            if (action == null) action = button.AddComponent<ClientMenuAction>();
            action.action = type;
            action.index = 0;
            EditorUtility.SetDirty(action);
        }

        // The "find a room" popup: a title, the room code input, a confirm button and a close button.
        private static void SetupRoomSearchPopup(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_0_Lobby").transform;
            var popup = Panel(page, "RoomSearchPopup", 0f, 0f, 0f, 0f, new Color(0f, 0f, 0f, 0.55f));
            Stretch((RectTransform)popup.transform);
            popup.GetComponent<Image>().raycastTarget = true;
            popup.transform.SetAsLastSibling();

            var window = Panel(popup.transform, "RoomSearchWindow", 0f, 0f, 800f, 480f, Color.white);
            ClientLobbyArt.Round(window.GetComponent<Image>(), Color.white, 40f);
            window.GetComponent<Image>().raycastTarget = true;
            var title = Label(window.transform, "Title", 0f, 130f, 700f, 60f, 38, TextAnchor.MiddleCenter, Ink);
            title.text = MushroomSurvival.RoomCodeInputRule.Title;
            title.fontStyle = FontStyle.Bold;

            Rename(lobby, "Icon_Lobby_07", "Input_RoomCode");
            var input = Find(lobby, "Input_RoomCode");
            input.transform.SetParent(window.transform, false);
            input.SetActive(true);
            Place((RectTransform)input.transform, 0f, 25f, 620f, 92f);
            ClientLobbyArt.Round(input.GetComponent<Image>(), new Color(0.92f, 0.92f, 0.9f), 24f);
            var field = input.GetComponent<InputField>();
            foreach (var text in input.GetComponentsInChildren<Text>(true))
            {
                Place(text.rectTransform, 0f, 0f, 580f, 70f);
                Style(text, 32, TextAnchor.MiddleCenter, text == field.placeholder ? new Color(0.45f, 0.45f, 0.43f) : Ink);
                text.supportRichText = false;
            }
            ((Text)field.placeholder).text = MushroomSurvival.RoomCodeInputRule.Placeholder;

            var hint = Label(window.transform, "Hint", 0f, -50f, 700f, 40f, 24, TextAnchor.MiddleCenter,
                ClientLobbyArt.Red);

            Rename(lobby, "Icon_Lobby_09", "Button_ConfirmRoomCode");
            var confirm = Find(lobby, "Button_ConfirmRoomCode");
            confirm.transform.SetParent(window.transform, false);
            confirm.SetActive(true);
            Place((RectTransform)confirm.transform, 0f, -140f, 320f, 96f);
            ClientLobbyArt.Paint(confirm.GetComponent<Button>(), ClientLobbyArt.Green, ClientLobbyArt.Green, 46f);
            BigLabel(confirm.GetComponentInChildren<Text>(true), "확인", 300f, 80f, 40);
            Configure(confirm, ClientMenuActionType.JoinRoomPreview);

            var close = TextButton(window.transform, "Button_CloseRoomSearch", "X", 335f, 175f, 72f, 72f,
                ClientMenuActionType.CloseRoomSearch, 0);
            ClientLobbyArt.Paint(close.GetComponent<Button>(), new Color(0.9f, 0.9f, 0.88f),
                new Color(0.9f, 0.9f, 0.88f), 36f);
            var cross = close.GetComponentInChildren<Text>(true);
            Style(cross, 34, TextAnchor.MiddleCenter, Ink);
            cross.fontStyle = FontStyle.Bold;
            popup.SetActive(false);

            Set(menu, "roomCodeInput", field);
            Set(menu, "roomSearchPopup", popup);
            Set(menu, "roomSearchHint", hint);
        }

        // Four spots in the middle of the screen, two in front and two behind, each with a shadow on the floor. A
        // free spot shows a question mark. A player's tag has the character name, the host mark every player sees,
        // and the green triangle over the local player's own character.
        private static void SetupLineup(Scene lobby)
        {
            var presentation = Find(lobby, "LobbyPresentation");
            var camera = presentation.GetComponentInChildren<Camera>(true);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.9f, -4.6f), Quaternion.Euler(12f, 0f, 0f));
            EditorUtility.SetDirty(camera.transform);

            var preview = lobby.GetRootGameObjects()
                .Select(root => root.GetComponent<MushroomSurvival.LobbyPreviewView>())
                .First(component => component != null);
            var shadow = SpotMaterial();
            var spots = new Transform[MushroomSurvival.LobbySettings.PlayerCount];
            for (int index = 0; index < spots.Length; index++)
            {
                var slot = preview.transform.Find("Lobby Slot " + index);
                slot.localPosition = Spots[index] + Vector3.up * 0.5f;
                EditorUtility.SetDirty(slot);
                spots[index] = Spot(presentation.transform, "LobbySpot_" + index, Spots[index], shadow);
            }

            var oldHostLabel = TryFind(lobby, "RoomHostIndicator");
            if (oldHostLabel != null)
                Object.DestroyImmediate(oldHostLabel);

            var page = Find(lobby, "Page_0_Lobby").transform;
            var tags = new MushroomSurvival.LobbySlotTag[spots.Length];
            for (int index = 0; index < tags.Length; index++)
            {
                bool back = Spots[index].z > 0f;
                var empty = Label(page, "EmptyMark_" + index, 0f, 0f, 140f, 180f, back ? 110 : 140,
                    TextAnchor.MiddleCenter, Color.white);
                empty.text = "?";
                empty.fontStyle = FontStyle.Bold;
                var edge = empty.GetComponent<Outline>();
                if (edge == null) edge = empty.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0f, 0f, 0f, 0.55f);
                edge.effectDistance = new Vector2(3f, -3f);
                empty.transform.SetSiblingIndex(index);

                var root = (RectTransform)Child(page, "SlotTag_" + index, typeof(RectTransform)).transform;
                Place(root, 0f, 0f, 0f, 0f);
                root.SetSiblingIndex(index * 2 + 1);
                var name = Label(root, "CharacterName", 0f, 24f, 200f, 36f, 26, TextAnchor.MiddleCenter, Color.white);
                name.fontStyle = FontStyle.Bold;
                Shade(name);
                var local = Label(root, "LocalMark", 0f, 70f, 80f, 52f, 44, TextAnchor.MiddleCenter,
                    ClientLobbyArt.Green);
                local.text = "▼";
                var host = Panel(root, "HostMark", 0f, 122f, 96f, 38f, Color.white);
                ClientLobbyArt.Round(host.GetComponent<Image>(), new Color(1f, 0.78f, 0.18f, 0.96f), 19f);
                var hostText = Label(host.transform, "Label", 0f, 0f, 96f, 38f, 24, TextAnchor.MiddleCenter, Ink);
                hostText.text = "방장";
                root.gameObject.SetActive(false);
                tags[index] = new MushroomSurvival.LobbySlotTag
                {
                    root = root, characterName = name, hostMark = host, localMark = local.gameObject,
                    spot = spots[index], emptyMark = empty.rectTransform
                };
            }
            preview.ConfigureTags(camera, tags);
            EditorUtility.SetDirty(preview);
        }

        // A flattened cylinder reads as an ellipse from the lobby camera.
        private static Transform Spot(Transform parent, string name, Vector3 position, Material material)
        {
            var spot = parent.Find(name);
            if (spot == null)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = name;
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                spot = disc.transform;
                spot.SetParent(parent, false);
            }
            spot.position = position + Vector3.up * 0.004f;
            spot.localScale = new Vector3(1.55f, 0.003f, 1.25f);
            var renderer = spot.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            EditorUtility.SetDirty(spot);
            EditorUtility.SetDirty(renderer);
            return spot;
        }

        private static Material SpotMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SpotMaterialPath);
            if (material != null)
                return material;
            var shader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? throw new System.InvalidOperationException("The URP Unlit shader was not found.");
            material = new Material(shader);
            material.SetColor("_BaseColor", SpotShadow);
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SpotMaterialPath));
            AssetDatabase.CreateAsset(material, SpotMaterialPath);
            return material;
        }

        // The character icons sit at the bottom of the main screen with that character's skin icons under them. The
        // art and the data behind the icons are connected by ClientUiArtSkin.
        private static void SetupSelectionRows(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_0_Lobby").transform;
            var characterRow = (RectTransform)Child(page, "CharacterRow", typeof(RectTransform)).transform;
            Place(characterRow, 0f, -300f, 520f, CharacterIconSize);
            var ids = new[] { "Dog", "Cat", "Rabbit", "Duck" };
            var slots = menu.FindProperty("characterSlots");
            for (int index = 0; index < ids.Length; index++)
            {
                var button = (RectTransform)Find(lobby, "Button_" + ids[index]).transform;
                button.SetParent(characterRow, false);
                Place(button, -198f + index * 132f, 0f, CharacterIconSize, CharacterIconSize);
                // The name stays for a character without icon art.
                var label = Find(lobby, "Label_" + ids[index]).GetComponent<Text>();
                Place(label.rectTransform, 0f, 0f, CharacterIconSize, 64f);
                Style(label, 28, TextAnchor.MiddleCenter, Color.white);
                Shade(label);
                label.gameObject.SetActive(false);
                var background = button.GetComponent<Image>();
                background.color = Color.clear;
                EditorUtility.SetDirty(background);
                var icon = button.Find("CharacterIcon");
                if (icon != null) icon.gameObject.SetActive(false);
                var badge = Picture(button, "Badge", 0f, 0f, CharacterIconSize, null, Color.white)
                    .GetComponent<Image>();
                var slot = slots.GetArrayElementAtIndex(index);
                slot.FindPropertyRelative("label").objectReferenceValue = label;
                slot.FindPropertyRelative("badge").objectReferenceValue = badge;
                slot.FindPropertyRelative("selectionRing").objectReferenceValue =
                    SelectionRing(button, 0f, CharacterIconSize);
            }
            Remove(lobby, "CharacterButtonsGroup");
            Remove(lobby, "Button_CharacterSelect");
            Remove(lobby, "Button_Skin");

            var title = Label(page, "SkinRowTitle", 0f, -372f, 600f, 30f, 22, TextAnchor.MiddleCenter, Color.white);
            Shade(title);
            var skinRow = (RectTransform)Child(page, "SkinRow", typeof(RectTransform)).transform;
            Place(skinRow, 0f, -458f, 800f, SkinCardHeight);
            // Icon cards are narrower than text cards, so the row centres whatever the skins in it need.
            var layout = skinRow.GetComponent<HorizontalLayoutGroup>();
            if (layout == null) layout = skinRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            EditorUtility.SetDirty(layout);
            var skinSlots = menu.FindProperty("skinSlots");
            skinSlots.arraySize = 4;
            for (int index = 0; index < skinSlots.arraySize; index++)
            {
                var card = Card(skinRow, "SkinCard_" + index, -297f + index * 198f, 0f, SkinCardWidth,
                    SkinCardHeight, ClientMenuActionType.SelectSkin, index);
                ClientLobbyArt.Round(card.button.GetComponent<Image>(), card.button.GetComponent<Image>().color, 18f);
                var root = card.root.transform;
                card.badge = Picture(root, "Badge", 0f, SkinIconLift, SkinIconSize, null, Color.white)
                    .GetComponent<Image>();
                card.selectionRing = SelectionRing(root, SkinIconLift, SkinIconSize);
                card.badgeCaption = Label(root, "Price", 0f, -45f, SkinIconCardWidth + 10f, 28f, 19,
                    TextAnchor.MiddleCenter, Color.white);
                Shade(card.badgeCaption);
                card.badge.gameObject.SetActive(false);
                card.badgeCaption.gameObject.SetActive(false);
                var slot = skinSlots.GetArrayElementAtIndex(index);
                SetSlot(slot, card);
                slot.FindPropertyRelative("badgeWidth").floatValue = SkinIconCardWidth;
                slot.FindPropertyRelative("textWidth").floatValue = SkinCardWidth;
            }

            Set(menu, "skinRowTitle", title);
            Set(menu, "lobbyPreview", lobby.GetRootGameObjects()
                .Select(root => root.GetComponent<MushroomSurvival.LobbyPreviewView>())
                .First(component => component != null));
        }

        // The red edge around the chosen icon.
        private static GameObject SelectionRing(Transform parent, float y, float iconSize)
        {
            var ring = Picture(parent, "SelectionRing", 0f, y, iconSize + 4f, ClientLobbyArt.Ring, ClientLobbyArt.Red);
            ring.transform.SetAsLastSibling();
            ring.SetActive(false);
            return ring;
        }

        // A selectable item card: colour swatch, name and state.
        private static ClientMenuCosmeticSlot Card(Transform parent, string name, float x, float y, float width,
            float height, ClientMenuActionType type, int index)
        {
            var card = Child(parent, name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            Place((RectTransform)card.transform, x, y, width, height);
            var button = card.GetComponent<Button>();
            button.targetGraphic = card.GetComponent<Image>();
            var action = card.GetComponent<ClientMenuAction>();
            if (action == null) action = card.AddComponent<ClientMenuAction>();
            action.action = type;
            action.index = index;
            var swatch = Panel(card.transform, "Swatch", 0f, height * 0.5f - 17f, width - 24f, 20f, Color.white);
            var label = Label(card.transform, "Name", 0f, 2f, width - 10f, 34f, 23, TextAnchor.MiddleCenter, Ink);
            var state = Label(card.transform, "State", 0f, -height * 0.5f + 19f, width - 10f, 30f, 19,
                TextAnchor.MiddleCenter, Ink);
            return new ClientMenuCosmeticSlot
            {
                root = card, button = button, label = label, icon = swatch.GetComponent<Image>(), statusLabel = state
            };
        }

        private static void SetSlot(SerializedProperty slot, ClientMenuCosmeticSlot value)
        {
            slot.FindPropertyRelative("root").objectReferenceValue = value.root;
            slot.FindPropertyRelative("button").objectReferenceValue = value.button;
            slot.FindPropertyRelative("label").objectReferenceValue = value.label;
            slot.FindPropertyRelative("icon").objectReferenceValue = value.icon;
            slot.FindPropertyRelative("statusLabel").objectReferenceValue = value.statusLabel;
            slot.FindPropertyRelative("badge").objectReferenceValue = value.badge;
            slot.FindPropertyRelative("selectionRing").objectReferenceValue = value.selectionRing;
            slot.FindPropertyRelative("badgeCaption").objectReferenceValue = value.badgeCaption;
        }

        private static void Remove(Scene scene, string name)
        {
            var found = TryFind(scene, name);
            if (found != null)
                Object.DestroyImmediate(found);
        }

        // The result is shown by the Result scene and the match HUD by the InGame scene, not by lobby pages.
        private static void RemoveMatchPages(Scene lobby, SerializedObject menu)
        {
            var pages = menu.FindProperty("pages");
            pages.GetArrayElementAtIndex(5).objectReferenceValue = null;
            pages.GetArrayElementAtIndex(6).objectReferenceValue = null;
            Remove(lobby, "Page_5_Gameplay");
            Remove(lobby, "Page_6_Result");
            Remove(lobby, "Button_PreviewGameplay");
        }

        // The shop's right panel: coins, six item cards, the selected item's details and the buy and equip buttons.
        private static void SetupShop(Scene lobby, SerializedObject menu)
        {
            var panel = Find(lobby, "ShopPanel").transform;
            var coins = Label(panel, "Text_ShopCurrency", 225f, 460f, 270f, 50f, 28, TextAnchor.MiddleRight, Ink);
            Set(menu, "shopCurrencyLabel", coins);

            // Cards five and six had no references, so the catalog items behind them never appeared.
            var slots = menu.FindProperty("cosmeticSlots");
            for (int index = 0; index < slots.arraySize; index++)
            {
                var card = Find(lobby, "Icon_Shop_" + (11 + index)).transform;
                var icon = (RectTransform)card.Find("ItemIcon");
                Place(icon, 0f, 40f, 100f, 70f);
                var label = card.GetComponentsInChildren<Text>(true).First(text => text.name != "ShopItemStatusLabel");
                Place(label.rectTransform, 0f, -22f, 220f, 38f);
                Style(label, 23, TextAnchor.MiddleCenter, Color.white);
                var state = card.Find("ShopItemStatusLabel").GetComponent<Text>();
                Style(state, 22, TextAnchor.MiddleCenter, Color.white);
                SetSlot(slots.GetArrayElementAtIndex(index), new ClientMenuCosmeticSlot
                {
                    root = card.gameObject, button = card.GetComponent<Button>(), label = label,
                    icon = icon.GetComponent<Image>(), statusLabel = state
                });
            }

            var details = Find(lobby, "Label_SelectAProduct").GetComponent<Text>();
            details.gameObject.SetActive(true);
            Place(details.rectTransform, 0f, -300f, 700f, 110f);
            Style(details, 24, TextAnchor.MiddleCenter, Ink);
            var purchase = (RectTransform)Find(lobby, "Button_Purchase").transform;
            Place(purchase, -135f, -410f, 250f, 72f);
            Style(Find(lobby, "Label_Purchase").GetComponent<Text>(), 25, TextAnchor.MiddleCenter, Color.white);
            Place((RectTransform)Find(lobby, "Button_Equip").transform, 135f, -410f, 250f, 72f);
            Style(Find(lobby, "Label_Equip").GetComponent<Text>(), 25, TextAnchor.MiddleCenter, Color.white);
            var notice = (Text)menu.FindProperty("noticeLabel").objectReferenceValue;
            Place(notice.rectTransform, 0f, -490f, 700f, 40f);
            Style(notice, 22, TextAnchor.MiddleCenter, Ink);
            Set(menu, "equipButton", Find(lobby, "Button_Equip").GetComponent<Button>());
        }

        // A shop card shows a skin's icon where the colour swatch is.
        private static void SetupShopBadges(Scene lobby, SerializedObject menu)
        {
            var slots = menu.FindProperty("cosmeticSlots");
            for (int index = 0; index < slots.arraySize; index++)
            {
                var card = Find(lobby, "Icon_Shop_" + (11 + index)).transform;
                var badge = Picture(card, "Badge", 0f, 40f, 74f, null, Color.white).GetComponent<Image>();
                badge.gameObject.SetActive(false);
                slots.GetArrayElementAtIndex(index).FindPropertyRelative("badge").objectReferenceValue = badge;
            }
        }

        private const int PreviewLayer = 8;
        private const string PreviewTexturePath = "Assets/ClientUI/RenderTextures/CharacterPreviewTexture.renderTexture";
        private const string PoseCatalogPath = "Assets/Data/Result/VictoryPoseCatalog.asset";
        private const string PlaceholderMaterialPath = "Assets/Resources/Models/Characters/CubePlayer.mat";
        private static readonly Vector3 PreviewStage = new(0f, -50f, 0f);

        // One preview stage far below the lobby: a camera that only sees the preview layer, the model templates and
        // the presenter that shows one of them. Characters without art yet use a cube.
        private static void SetupPreview(Scene lobby, SerializedObject menu)
        {
            var stage = Find(lobby, "LocalCharacterPreviewRoots");
            stage.SetActive(true);
            stage.transform.position = PreviewStage;
            var presenter = stage.GetComponent<ClientCharacterPresenter>();
            if (presenter == null) presenter = stage.AddComponent<ClientCharacterPresenter>();

            var cameraObject = Find(lobby, "LobbyCharacterCamera");
            cameraObject.SetActive(true);
            cameraObject.transform.SetPositionAndRotation(PreviewStage + new Vector3(0f, 0.95f, 4f),
                Quaternion.Euler(0f, 180f, 0f));
            var camera = cameraObject.GetComponent<Camera>();
            // Wide enough for a model with its arms stretched out.
            camera.orthographicSize = 1.15f;
            camera.cullingMask = 1 << PreviewLayer;
            camera.enabled = false;
            var mainCamera = Find(lobby, "LobbyPresentation").GetComponentInChildren<Camera>(true);
            mainCamera.cullingMask &= ~(1 << PreviewLayer);
            EditorUtility.SetDirty(camera);
            EditorUtility.SetDirty(mainCamera);
            Remove(lobby, "LobbyCharacterModelView");

            var serialized = new SerializedObject(presenter);
            var bindings = serialized.FindProperty("sceneCharacters");
            var characters = new[]
                { ClientCharacterId.Dog, ClientCharacterId.Cat, ClientCharacterId.Rabbit, ClientCharacterId.Duck };
            bindings.arraySize = characters.Length;
            for (int index = 0; index < characters.Length; index++)
            {
                var root = Find(lobby, "ModelRoot_" + characters[index]);
                root.SetActive(true);
                root.transform.localPosition = Vector3.zero;
                var model = root.transform.childCount > 0
                    ? root.transform.GetChild(0).gameObject
                    : Placeholder(root.transform);
                model.SetActive(false);
                var binding = bindings.GetArrayElementAtIndex(index);
                binding.FindPropertyRelative("character").enumValueIndex = (int)characters[index];
                binding.FindPropertyRelative("sceneRoot").objectReferenceValue = model;
            }

            var shop = Find(lobby, "Page_2_Shop").transform;
            var backdrop = Panel(shop, "ShopBackdrop", 0f, 0f, 0f, 0f, new Color(0.62f, 0.7f, 0.72f, 1f));
            Stretch((RectTransform)backdrop.transform);
            backdrop.transform.SetAsFirstSibling();
            var shopView = Preview(shop, "ShopPreview", -225f, -40f, 540f, 810f);
            var shopTitle = Label(shop, "ShopPreviewTitle", -225f, 445f, 760f, 110f, 28, TextAnchor.MiddleCenter, Ink);

            var tabs = menu.FindProperty("shopTabButtons");
            tabs.arraySize = 3;
            tabs.GetArrayElementAtIndex(0).objectReferenceValue = Tab(lobby, shop, "Button_SkinAndSound",
                "캐릭터 스킨", 330f);
            tabs.GetArrayElementAtIndex(1).objectReferenceValue = null;
            tabs.GetArrayElementAtIndex(2).objectReferenceValue = Tab(lobby, shop, "Button_VictoryMotion",
                "승리 모션", 244f);
            var chat = TextButton(shop, "Button_ShopMessage", "채팅", -770f, -385f, 270f, 70f,
                ClientMenuActionType.OpenPage, 7);
            var leave = TextButton(shop, "Button_ShopLeave", "방 나가기", -770f, -475f, 270f, 70f,
                ClientMenuActionType.LeaveRoomPreview, 0);
            chat.SetActive(false);
            leave.SetActive(false);

            serialized.FindProperty("victoryPoses").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<MushroomSurvival.VictoryPoseCatalog>(PoseCatalogPath);
            serialized.FindProperty("previewCamera").objectReferenceValue = camera;
            serialized.FindProperty("previewImage").objectReferenceValue = shopView;
            serialized.FindProperty("previewTexture").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<RenderTexture>(PreviewTexturePath);
            serialized.FindProperty("previewLayer").intValue = PreviewLayer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(presenter);

            Set(menu, "characterPresenter", presenter);
            Set(menu, "shopPreviewTitle", shopTitle);
            Set(menu, "shopChatButtonRoot", chat);
            Set(menu, "shopLeaveButtonRoot", leave);
        }

        // The former character selection page: my character posing on the left, the victory motions on the right.
        private static void SetupVictoryWindow(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_1_CharacterSelection").transform;
            var dim = page.GetComponent<Image>();
            dim.enabled = true;
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            dim.raycastTarget = true;
            var oldGround = page.Find("BackdropGround");
            if (oldGround != null) Object.DestroyImmediate(oldGround.gameObject);
            Remove(lobby, "Button_PreviewEquippedPose");
            Remove(lobby, "SelectedCharacterPortrait");
            Remove(lobby, "Label_CharacterInfo");
            menu.FindProperty("characterPortrait").objectReferenceValue = null;

            var window = (RectTransform)Panel(page, "VictoryWindow", 0f, 0f, 1200f, 960f,
                new Color(0.93f, 0.93f, 0.9f, 1f)).transform;
            var title = Find(lobby, "Label_CharacterSelect_2").GetComponent<Text>();
            title.transform.SetParent(window, false);
            title.text = "승리 모션";
            Place(title.rectTransform, 0f, 420f, 600f, 65f);
            Style(title, 44, TextAnchor.MiddleCenter, Ink);
            var close = (RectTransform)Find(lobby, "Button_Close").transform;
            close.SetParent(window, false);
            Place(close, 510f, 420f, 130f, 60f);

            var slots = menu.FindProperty("victoryPoseSlots");
            slots.arraySize = 4;
            for (int index = 0; index < slots.arraySize; index++)
                SetSlot(slots.GetArrayElementAtIndex(index),
                    Card(window, "PoseCard_" + index, 280f, 255f - index * 130f, 500f, 112f,
                        ClientMenuActionType.SelectVictoryPose, index));
            var status = Label(window, "VictoryStatus", 280f, -325f, 540f, 150f, 24, TextAnchor.MiddleCenter, Ink);
            Set(menu, "victoryPoseStatus", status);

            var lobbyPage = Find(lobby, "Page_0_Lobby").transform;
            var open = TextButton(lobbyPage, "Button_OpenVictoryMotion", "승리 모션", 0f, 0f, 270f, 76f,
                ClientMenuActionType.OpenPage, 1);
            Dock((RectTransform)open.transform, BottomRight, -105f, 188f, 270f, 76f);
            ClientLobbyArt.Paint(open.GetComponent<Button>(), Ink, Ink, 38f);

            var presenter = new SerializedObject((ClientCharacterPresenter)menu.FindProperty("characterPresenter")
                .objectReferenceValue);
            presenter.FindProperty("victoryPreviewImage").objectReferenceValue =
                Preview(window, "VictoryPreview", -300f, -40f, 500f, 750f);
            presenter.ApplyModifiedPropertiesWithoutUndo();
        }

        // Shown by the menu while a category has nothing to buy: below the shop's first card row, and under the
        // default motion in the victory window.
        private static void SetupEmptyNotices(Scene lobby, SerializedObject menu)
        {
            Notice(Find(lobby, "ShopPanel").transform, "ShopEmptyNotice", 0f, -150f, 700f, "shopEmptyNotice", menu);
            Notice(Find(lobby, "VictoryWindow").transform, "VictoryEmptyNotice", 280f, 125f, 500f,
                "victoryEmptyNotice", menu);
        }

        private static void Notice(Transform parent, string name, float x, float y, float width, string property,
            SerializedObject menu)
        {
            var label = Label(parent, name, x, y, width, 70f, 30, TextAnchor.MiddleCenter, ClientUiArtSkin.Brown);
            label.fontStyle = FontStyle.Bold;
            label.text = "준비 중";
            label.gameObject.SetActive(false);
            Set(menu, property, label);
        }

        private static GameObject Placeholder(Transform root)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "Placeholder";
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.layer = PreviewLayer;
            cube.transform.SetParent(root, false);
            cube.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
            cube.transform.localScale = Vector3.one * 0.8f;
            cube.GetComponent<Renderer>().sharedMaterial =
                AssetDatabase.LoadAssetAtPath<Material>(PlaceholderMaterialPath);
            return cube;
        }

        private static RawImage Preview(Transform parent, string name, float x, float y, float width, float height)
        {
            Panel(parent, name + "Frame", x, y, width + 20f, height + 20f, new Color(0.2f, 0.24f, 0.27f, 1f));
            var view = Child(parent, name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage))
                .GetComponent<RawImage>();
            Place(view.rectTransform, x, y, width, height);
            view.texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(PreviewTexturePath);
            view.raycastTarget = false;
            return view;
        }

        private static Button Tab(Scene lobby, Transform page, string name, string text, float y)
        {
            var tab = (RectTransform)Find(lobby, name).transform;
            tab.SetParent(page, false);
            Place(tab, -770f, y, 270f, 72f);
            var label = tab.GetComponentInChildren<Text>(true);
            label.text = text;
            Place(label.rectTransform, 0f, 0f, 260f, 60f);
            Style(label, 28, TextAnchor.MiddleCenter, Color.white);
            return tab.GetComponent<Button>();
        }

        private static GameObject TextButton(Transform parent, string name, string text, float x, float y,
            float width, float height, ClientMenuActionType type, int index)
        {
            var root = Child(parent, name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            Place((RectTransform)root.transform, x, y, width, height);
            root.GetComponent<Image>().color = new Color(0.13f, 0.13f, 0.11f, 1f);
            root.GetComponent<Button>().targetGraphic = root.GetComponent<Image>();
            var action = root.GetComponent<ClientMenuAction>();
            if (action == null) action = root.AddComponent<ClientMenuAction>();
            action.action = type;
            action.index = index;
            Label(root.transform, "Label", 0f, 0f, width - 10f, height - 8f, 28, TextAnchor.MiddleCenter, Color.white)
                .text = text;
            return root;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        internal static GameObject Find(Scene scene, string name)
        {
            var found = TryFind(scene, name);
            if (found == null)
                throw new System.InvalidOperationException(name + " was not found in " + scene.name + ".");
            return found;
        }

        internal static GameObject TryFind(Scene scene, string name) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                .FirstOrDefault(item => item.name == name)?.gameObject;

        private static void Set(SerializedObject target, string property, Object value)
        {
            var found = target.FindProperty(property);
            if (found == null)
                throw new System.InvalidOperationException("Missing serialized field " + property);
            found.objectReferenceValue = value;
        }

        // Position and size measured inwards from a corner of the parent, so screen corners hold at any aspect ratio.
        private static void Dock(RectTransform rect, Vector2 corner, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
        }

        private static GameObject Picture(Transform parent, string name, float x, float y, float size, Sprite sprite,
            Color color)
        {
            var picture = Panel(parent, name, x, y, size, size, color);
            picture.GetComponent<Image>().sprite = sprite;
            return picture;
        }

        // A dark edge keeps white text readable over the floor and the sky.
        private static void Shade(Text label)
        {
            var edge = label.GetComponent<Outline>();
            if (edge == null) edge = label.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(0f, 0f, 0f, 0.65f);
            edge.effectDistance = new Vector2(1.5f, -1.5f);
        }

        private static void Rename(Scene scene, string from, string to)
        {
            var found = TryFind(scene, from);
            if (found == null || TryFind(scene, to) != null)
                return;
            found.name = to;
            EditorUtility.SetDirty(found);
        }

        // Position and size around the parent's centre, in the 1920x1080 reference of the menu canvas.
        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            rect.localScale = Vector3.one;
        }

        private static GameObject Child(Transform parent, string name, params System.Type[] components)
        {
            var existing = parent.Find(name);
            if (existing != null)
                return existing.gameObject;
            var created = new GameObject(name, components);
            created.layer = parent.gameObject.layer;
            created.transform.SetParent(parent, false);
            return created;
        }

        private static GameObject Panel(Transform parent, string name, float x, float y, float width, float height,
            Color color)
        {
            var panel = Child(parent, name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Place((RectTransform)panel.transform, x, y, width, height);
            var image = panel.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return panel;
        }

        private static Text Label(Transform parent, string name, float x, float y, float width, float height,
            int size, TextAnchor alignment, Color color)
        {
            var label = Child(parent, name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text))
                .GetComponent<Text>();
            Place(label.rectTransform, x, y, width, height);
            Style(label, size, alignment, color);
            return label;
        }

        private static void Style(Text label, int size, TextAnchor alignment, Color color)
        {
            if (label.font == null)
                label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.resizeTextForBestFit = false;
            label.alignment = alignment;
            label.color = color;
            label.raycastTarget = false;
            EditorUtility.SetDirty(label);
        }
    }
}
