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

        internal static void Apply(Scene lobby)
        {
            var menu = lobby.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ClientMenuController>(true))
                .FirstOrDefault(component => component != null);
            if (menu == null)
                throw new System.InvalidOperationException("ClientMenuController was not found in MultiplayerLobby.");
            var serialized = new SerializedObject(menu);
            SetupHeader(lobby, serialized);
            SetupRoomFlow(lobby, serialized);
            SetupLineup(lobby);
            SetupSelectionRows(lobby, serialized);
            RemoveMatchPages(lobby, serialized);
            SetupShop(lobby, serialized);
            SetupPreview(lobby, serialized);
            SetupVictoryWindow(lobby, serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menu);
        }

        // Coins top left; room number, player count and session messages under the top right icons.
        private static void SetupHeader(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_0_Lobby").transform;

            var coinPanel = Panel(page, "CurrencyPanel", -790f, 481f, 260f, 62f, Paper);
            var coins = Find(lobby, "Text_Currency").GetComponent<Text>();
            Place(coins.rectTransform, -790f, 481f, 240f, 54f);
            Style(coins, 30, TextAnchor.MiddleCenter, Ink);
            // The label is drawn over its panel, however often this runs.
            coinPanel.transform.SetAsLastSibling();
            coins.transform.SetAsLastSibling();

            var info = Panel(page, "RoomInfoPanel", 700f, 382f, 360f, 106f, Paper);
            var code = Find(lobby, "Text_RoomNumber").GetComponent<Text>();
            code.transform.SetParent(info.transform, false);
            code.gameObject.SetActive(true);
            Place(code.rectTransform, 0f, 21f, 340f, 46f);
            Style(code, 32, TextAnchor.MiddleCenter, Ink);
            var count = Label(info.transform, "Text_PlayerCount", 0f, -24f, 340f, 36f, 24, TextAnchor.MiddleCenter, Ink);
            info.SetActive(false);

            var status = Label(page, "Text_SessionMessage", 580f, 270f, 600f, 100f, 22, TextAnchor.UpperRight, Color.white);
            var outline = status.GetComponent<Outline>();
            if (outline == null) outline = status.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.7f);

            Set(menu, "currencyLabel", coins);
            Set(menu, "roomInfoRoot", info);
            Set(menu, "roomCodeLabel", code);
            Set(menu, "playerCountLabel", count);
            Set(menu, "lobbyStatus", status);
        }

        // The app opens its own room on start, so there is no "create room" button: the same button only starts the
        // match, or retries after a failed start.
        private static void SetupRoomFlow(Scene lobby, SerializedObject menu)
        {
            var start = Find(lobby, "Button_Start");
            var label = Find(lobby, "Label_Start").GetComponent<Text>();
            label.text = "시작";
            var action = start.GetComponent<ClientMenuAction>();
            action.action = ClientMenuActionType.StartMatch;
            start.SetActive(false);
            Set(menu, "startButtonRoot", start);
            Set(menu, "startButtonLabel", label);
            EditorUtility.SetDirty(action);
            EditorUtility.SetDirty(label);

            var bootstrap = lobby.GetRootGameObjects()
                .Select(root => root.GetComponent<MushroomSurvival.LobbyBootstrap>())
                .First(component => component != null);
            var serializedBootstrap = new SerializedObject(bootstrap);
            serializedBootstrap.FindProperty("openRoomOnStart").boolValue = true;
            serializedBootstrap.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrap);
        }

        // The four characters stand in the middle of the screen. Each has a tag with its name, the host mark every
        // player sees, and the green triangle over the local player's own character.
        private static void SetupLineup(Scene lobby)
        {
            var presentation = Find(lobby, "LobbyPresentation");
            var camera = presentation.GetComponentInChildren<Camera>(true);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 0.9f, -5.2f), Quaternion.identity);
            EditorUtility.SetDirty(camera.transform);

            var preview = lobby.GetRootGameObjects()
                .Select(root => root.GetComponent<MushroomSurvival.LobbyPreviewView>())
                .First(component => component != null);
            for (int index = 0; index < MushroomSurvival.LobbySettings.PlayerCount; index++)
            {
                var slot = preview.transform.Find("Lobby Slot " + index);
                // One row at one depth, on the floor: perspective cannot shift one character's feet against another's.
                slot.localPosition = new Vector3(-2.7f + index * 1.8f, 0.5f, 0f);
                EditorUtility.SetDirty(slot);
            }

            var oldHostLabel = TryFind(lobby, "RoomHostIndicator");
            if (oldHostLabel != null)
                Object.DestroyImmediate(oldHostLabel);

            var page = Find(lobby, "Page_0_Lobby").transform;
            var tags = new MushroomSurvival.LobbySlotTag[MushroomSurvival.LobbySettings.PlayerCount];
            for (int index = 0; index < tags.Length; index++)
            {
                var root = (RectTransform)Child(page, "SlotTag_" + index, typeof(RectTransform)).transform;
                Place(root, 0f, 0f, 0f, 0f);
                root.SetSiblingIndex(index);
                var name = Label(root, "CharacterName", 0f, 24f, 200f, 36f, 24, TextAnchor.MiddleCenter, Ink);
                var local = Label(root, "LocalMark", 0f, 70f, 80f, 52f, 44, TextAnchor.MiddleCenter,
                    new Color(0.16f, 0.75f, 0.25f));
                local.text = "▼";
                var host = Panel(root, "HostMark", 0f, 122f, 96f, 38f, new Color(1f, 0.78f, 0.18f, 0.96f));
                var hostText = Label(host.transform, "Label", 0f, 0f, 96f, 38f, 24, TextAnchor.MiddleCenter, Ink);
                hostText.text = "방장";
                root.gameObject.SetActive(false);
                tags[index] = new MushroomSurvival.LobbySlotTag
                {
                    root = root, characterName = name, hostMark = host, localMark = local.gameObject
                };
            }
            preview.ConfigureTags(camera, tags);
            EditorUtility.SetDirty(preview);
        }

        // The character row sits at the bottom of the main screen with that character's skin row under it.
        private static void SetupSelectionRows(Scene lobby, SerializedObject menu)
        {
            var page = Find(lobby, "Page_0_Lobby").transform;
            var characterRow = (RectTransform)Child(page, "CharacterRow", typeof(RectTransform)).transform;
            Place(characterRow, 0f, -315f, 660f, 76f);
            var ids = new[] { "Dog", "Cat", "Rabbit", "Duck" };
            var slots = menu.FindProperty("characterSlots");
            for (int index = 0; index < ids.Length; index++)
            {
                var button = (RectTransform)Find(lobby, "Button_" + ids[index]).transform;
                button.SetParent(characterRow, false);
                Place(button, -247.5f + index * 165f, 0f, 150f, 74f);
                var label = Find(lobby, "Label_" + ids[index]).GetComponent<Text>();
                Place(label.rectTransform, 0f, 0f, 146f, 64f);
                Style(label, 28, TextAnchor.MiddleCenter, Color.white);
                var icon = button.Find("CharacterIcon");
                if (icon != null) icon.gameObject.SetActive(false);
                slots.GetArrayElementAtIndex(index).FindPropertyRelative("label").objectReferenceValue = label;
            }
            Remove(lobby, "CharacterButtonsGroup");
            Remove(lobby, "Button_CharacterSelect");
            Remove(lobby, "Button_Skin");

            var title = Label(page, "SkinRowTitle", 0f, -383f, 600f, 36f, 24, TextAnchor.MiddleCenter, Ink);
            var skinRow = (RectTransform)Child(page, "SkinRow", typeof(RectTransform)).transform;
            Place(skinRow, 0f, -462f, 800f, 108f);
            var skinSlots = menu.FindProperty("skinSlots");
            skinSlots.arraySize = 4;
            for (int index = 0; index < skinSlots.arraySize; index++)
                SetSlot(skinSlots.GetArrayElementAtIndex(index),
                    Card(skinRow, "SkinCard_" + index, -297f + index * 198f, 0f, 186f, 108f,
                        ClientMenuActionType.SelectSkin, index));

            Set(menu, "skinRowTitle", title);
            Set(menu, "lobbyPreview", lobby.GetRootGameObjects()
                .Select(root => root.GetComponent<MushroomSurvival.LobbyPreviewView>())
                .First(component => component != null));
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
            TextButton(lobbyPage, "Button_OpenVictoryMotion", "승리 모션", 780f, -470f, 270f, 76f,
                ClientMenuActionType.OpenPage, 1);
            Place((RectTransform)Find(lobby, "Button_Start").transform, 780f, -380f, 270f, 76f);

            var presenter = new SerializedObject((ClientCharacterPresenter)menu.FindProperty("characterPresenter")
                .objectReferenceValue);
            presenter.FindProperty("victoryPreviewImage").objectReferenceValue =
                Preview(window, "VictoryPreview", -300f, -40f, 500f, 750f);
            presenter.ApplyModifiedPropertiesWithoutUndo();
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
