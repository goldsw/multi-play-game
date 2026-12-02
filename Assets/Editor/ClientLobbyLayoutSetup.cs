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
            coinPanel.transform.SetSiblingIndex(coins.transform.GetSiblingIndex());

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
