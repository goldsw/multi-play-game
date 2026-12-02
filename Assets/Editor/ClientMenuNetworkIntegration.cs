using System.Collections.Generic;
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI.Editor
{
    /// <summary>
    /// One-time editor operation that copies the authored client menu and its referenced
    /// scene objects into the shipping lobby scene, then connects it to SessionManager.
    /// </summary>
    public static class ClientMenuNetworkIntegration
    {
        private const string TestScenePath = "Assets/Scenes/TestScene.unity";
        private const string LobbyScenePath = "Assets/Scenes/MultiplayerLobby.unity";

        [MenuItem("Tools/Client UI/Integrate Menu UI into Multiplayer Lobby")]
        private static void Integrate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Client UI Integration", "Stop Play Mode before integrating the UI.", "OK");
                return;
            }

            var source = SceneManager.GetSceneByPath(TestScenePath);
            var openedSource = !source.IsValid() || !source.isLoaded;
            if (openedSource) source = EditorSceneManager.OpenScene(TestScenePath, OpenSceneMode.Additive);
            if (source.isDirty)
            {
                if (openedSource) EditorSceneManager.CloseScene(source, true);
                EditorUtility.DisplayDialog("Client UI Integration", "TestScene has unsaved changes. Save it first, then run integration again.", "OK");
                return;
            }

            var lobby = SceneManager.GetSceneByPath(LobbyScenePath);
            var openedLobby = !lobby.IsValid() || !lobby.isLoaded;
            if (openedLobby) lobby = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Additive);
            if (lobby.isDirty)
            {
                if (openedLobby) EditorSceneManager.CloseScene(lobby, true);
                if (openedSource) EditorSceneManager.CloseScene(source, true);
                EditorUtility.DisplayDialog("Client UI Integration", "MultiplayerLobby has unsaved changes. Save it first, then run integration again.", "OK");
                return;
            }

            try
            {
                var existingMenu = FindInScene<ClientMenuController>(lobby);
                if (existingMenu != null)
                {
                    ConfigureBridge(existingMenu, lobby);
                }
                else
                {
                    var sourceMenu = FindInScene<ClientMenuController>(source);
                    var canvas = FindNamedObject(source, "LocalMenuCanvas");
                    var manager = FindInScene<MushroomSurvival.SessionManager>(lobby);
                    if (sourceMenu == null || canvas == null || manager == null)
                        throw new System.InvalidOperationException("The source menu, LocalMenuCanvas, or MultiplayerLobby SessionManager was not found.");

                    var rootsToCopy = new HashSet<GameObject>();
                    CollectReferencedSceneRoots(sourceMenu.gameObject.transform.root.gameObject, source, rootsToCopy);
                    if (canvas.scene == source) rootsToCopy.Add(canvas.transform.root.gameObject);

                    var sourceEventSystem = FindInScene<EventSystem>(source);
                    if (sourceEventSystem != null && FindInScene<EventSystem>(lobby) == null)
                        rootsToCopy.Add(sourceEventSystem.transform.root.gameObject);

                    var remap = new Dictionary<Object, Object>();
                    var copies = new List<GameObject>();
                    Undo.IncrementCurrentGroup();
                    var undoGroup = Undo.GetCurrentGroup();
                    Undo.SetCurrentGroupName("Integrate Client Menu UI");

                    foreach (var originalRoot in rootsToCopy)
                    {
                        if (originalRoot == null || originalRoot.scene != source) continue;
                        var copy = Object.Instantiate(originalRoot);
                        copy.name = originalRoot.name;
                        Undo.RegisterCreatedObjectUndo(copy, "Integrate Client Menu UI");
                        EditorSceneManager.MoveGameObjectToScene(copy, lobby);
                        MapHierarchy(originalRoot.transform, copy.transform, remap);
                        copies.Add(copy);
                    }

                    RemapSerializedReferences(copies, remap);
                    var menuCopy = remap.TryGetValue(sourceMenu, out var menuObject)
                        ? menuObject as ClientMenuController
                        : null;
                    if (menuCopy == null)
                        throw new System.InvalidOperationException("Could not map the copied ClientMenuController.");

                    var roomCodeText = menuCopy.GetComponentsInChildren<Text>(true)
                        .FirstOrDefault(text => text.gameObject.name == "Text_RoomNumber");
                    var serializedMenu = new SerializedObject(menuCopy);
                    var roomCodeProperty = serializedMenu.FindProperty("roomCodeLabel");
                    if (roomCodeProperty != null) roomCodeProperty.objectReferenceValue = roomCodeText;
                    serializedMenu.ApplyModifiedPropertiesWithoutUndo();
                    ConfigureBridge(menuCopy, lobby);
                    Undo.CollapseUndoOperations(undoGroup);
                }

                EnsureSettingsQuitButton(lobby);

                var legacyView = FindInScene<MushroomSurvival.LobbyView>(lobby);
                if (legacyView != null && legacyView.enabled)
                {
                    Undo.RecordObject(legacyView, "Hide Legacy Lobby GUI");
                    legacyView.enabled = false;
                    EditorUtility.SetDirty(legacyView);
                }

                EditorSceneManager.SetActiveScene(lobby);
                EditorSceneManager.MarkSceneDirty(lobby);
                if (!EditorSceneManager.SaveScene(lobby))
                    throw new System.InvalidOperationException("Unity could not save MultiplayerLobby.");

                if (source.isLoaded) EditorSceneManager.CloseScene(source, true);
                EditorUtility.DisplayDialog(
                    "Client UI Integration",
                    "The TestScene menu UI is now in MultiplayerLobby and connected to SessionManager. The legacy LobbyView component is disabled; the LobbyComposition, NetworkManager, and SessionNetworkState scripts were not changed.",
                    "OK");
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Client UI Integration Failed", exception.Message, "OK");
            }
        }

        [MenuItem("Tools/Client UI/Connect Lobby Room Controls")]
        private static void ConnectLobbyRoomControls()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Client UI Connection", "Stop Play Mode before connecting the lobby controls.", "OK");
                return;
            }

            var lobby = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!lobby.IsValid() || !lobby.isLoaded)
            {
                EditorUtility.DisplayDialog("Client UI Connection", "Open MultiplayerLobby first, then run this command again.", "OK");
                return;
            }

            try
            {
                var menu = FindInScene<ClientMenuController>(lobby);
                if (menu == null) throw new System.InvalidOperationException("ClientMenuController was not found in MultiplayerLobby.");

                ConfigureBridge(menu, lobby);
                ConfigureRoomFlow(menu, lobby);
                ConfigureSessionComposition(lobby);

                var legacyView = FindInScene<MushroomSurvival.LobbyView>(lobby);
                if (legacyView != null && legacyView.enabled)
                {
                    Undo.RecordObject(legacyView, "Disable Legacy Lobby View");
                    legacyView.enabled = false;
                    EditorUtility.SetDirty(legacyView);
                }

                EditorSceneManager.SetActiveScene(lobby);
                EditorSceneManager.MarkSceneDirty(lobby);
                if (!EditorSceneManager.SaveScene(lobby))
                    throw new System.InvalidOperationException("Unity could not save MultiplayerLobby.");

                EditorUtility.DisplayDialog(
                    "Client UI Connection",
                    "The lobby menu now creates or joins rooms, shows chat/leave controls after connection, shows the host marker, and starts matches with one or more players. The existing lobby/network scripts were left unchanged.",
                    "OK");
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Client UI Connection Failed", exception.Message, "OK");
            }
        }

        private static void ConfigureRoomFlow(ClientMenuController menu, Scene lobby)
        {
            var inputRoot = FindNamedObject(lobby, "Icon_Lobby_07");
            var joinRoot = FindNamedObject(lobby, "Icon_Lobby_09");
            var createStartRoot = FindNamedObject(lobby, "Button_Start");
            var leaveRoot = FindNamedObject(lobby, "Button_Leave");
            var messageRoot = FindNamedObject(lobby, "Button_Message");
            var createStartLabel = FindNamedObject(lobby, "Label_Start")?.GetComponent<Text>();
            var hostIndicator = EnsureHostIndicator(lobby);

            if (inputRoot == null || joinRoot == null || createStartRoot == null || leaveRoot == null || messageRoot == null || createStartLabel == null)
                throw new System.InvalidOperationException("A required room control was not found in the scene-authored menu.");

            var serialized = new SerializedObject(menu);
            serialized.FindProperty("menuCanvasRoot").objectReferenceValue = FindNamedObject(lobby, "LocalMenuCanvas");
            serialized.FindProperty("roomCodeEntryRoot").objectReferenceValue = inputRoot;
            serialized.FindProperty("roomJoinButtonRoot").objectReferenceValue = joinRoot;
            serialized.FindProperty("roomCreateStartButtonRoot").objectReferenceValue = createStartRoot;
            serialized.FindProperty("roomCreateStartButtonLabel").objectReferenceValue = createStartLabel;
            serialized.FindProperty("roomLeaveButtonRoot").objectReferenceValue = leaveRoot;
            serialized.FindProperty("roomMessageButtonRoot").objectReferenceValue = messageRoot;
            serialized.FindProperty("roomHostIndicatorLabel").objectReferenceValue = hostIndicator;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            SetAction(createStartRoot, ClientMenuActionType.CreateRoomPreview);
            createStartLabel.text = "방 만들기";
            SetObjectActive(inputRoot, true);
            SetObjectActive(joinRoot, true);
            SetObjectActive(createStartRoot, true);
            var createStartButton = createStartRoot.GetComponent<Button>();
            if (createStartButton != null)
            {
                Undo.RecordObject(createStartButton, "Enable Room Action Button");
                createStartButton.interactable = true;
                EditorUtility.SetDirty(createStartButton);
            }
            SetObjectActive(leaveRoot, false);
            SetObjectActive(messageRoot, false);
            SetObjectActive(hostIndicator.gameObject, false);

            var roomCodeText = FindNamedObject(lobby, "Text_RoomNumber");
            SetObjectActive(roomCodeText, false);
            EnsureSettingsQuitButton(lobby);
            EditorUtility.SetDirty(menu);
            EditorUtility.SetDirty(createStartLabel);
        }

        private static void EnsureSettingsQuitButton(Scene lobby)
        {
            var button = FindNamedObject(lobby, "Button_QuitGame");
            if (button == null)
            {
                var settingsPage = FindNamedObject(lobby, "Page_3_Settings");
                var template = FindNamedObject(lobby, "Button_Leave_2");
                if (settingsPage == null || template == null)
                    throw new System.InvalidOperationException("The Settings page or its scene button template was not found.");

                button = Object.Instantiate(template, settingsPage.transform, false);
                Undo.RegisterCreatedObjectUndo(button, "Add Game Quit Button");
                button.name = "Button_QuitGame";
                var rect = button.GetComponent<RectTransform>();
                if (rect != null)
                {
                    Undo.RecordObject(rect, "Position Game Quit Button");
                    rect.anchoredPosition = new Vector2(270f, -300f);
                }
                var label = button.GetComponentInChildren<Text>(true);
                if (label != null) label.gameObject.name = "Label_QuitGame";
            }

            var action = button.GetComponent<ClientMenuAction>();
            if (action == null) action = Undo.AddComponent<ClientMenuAction>(button);
            Undo.RecordObject(action, "Configure Game Quit Button");
            action.action = ClientMenuActionType.QuitGame;
            action.index = 0;

            var buttonLabel = button.GetComponentInChildren<Text>(true);
            if (buttonLabel != null)
            {
                Undo.RecordObject(buttonLabel, "Label Game Quit Button");
                buttonLabel.text = "게임 종료";
                EditorUtility.SetDirty(buttonLabel);
            }
            EditorUtility.SetDirty(action);
            EditorUtility.SetDirty(button);
        }

        private static Text EnsureHostIndicator(Scene lobby)
        {
            var avatar = FindNamedObject(lobby, "Avatar_LocalPlayer");
            if (avatar == null) throw new System.InvalidOperationException("Avatar_LocalPlayer was not found.");

            var marker = avatar.transform.Find("RoomHostIndicator");
            var markerObject = marker != null ? marker.gameObject : null;
            if (markerObject == null)
            {
                markerObject = new GameObject("RoomHostIndicator", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                Undo.RegisterCreatedObjectUndo(markerObject, "Create Room Host Indicator");
                markerObject.transform.SetParent(avatar.transform, false);
                var rect = markerObject.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 0f);
                rect.anchoredPosition = new Vector2(0f, 8f);
                rect.sizeDelta = new Vector2(128f, 32f);
            }

            var label = markerObject.GetComponent<Text>();
            if (label == null) label = Undo.AddComponent<Text>(markerObject);
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = 22;
            label.fontStyle = FontStyle.Bold;
            label.alignment = TextAnchor.MiddleCenter;
            label.color = new Color(0.34f, 0.20f, 0.04f, 1f);
            label.raycastTarget = false;
            label.text = "방장";
            EditorUtility.SetDirty(label);
            return label;
        }

        private static void ConfigureSessionComposition(Scene lobby)
        {
            var networkManager = FindInScene<Unity.Netcode.NetworkManager>(lobby);
            var networkState = FindInScene<MushroomSurvival.SessionNetworkState>(lobby);
            var sessionManager = FindInScene<MushroomSurvival.SessionManager>(lobby);
            var presenter = FindInScene<MushroomSurvival.LobbyPresenter>(lobby);
            var view = FindInScene<MushroomSurvival.LobbyView>(lobby);
            var preview = FindInScene<MushroomSurvival.LobbyPreviewView>(lobby);
            if (networkManager == null || networkState == null || sessionManager == null || presenter == null || view == null || preview == null)
                throw new System.InvalidOperationException("An existing lobby service reference is missing from MultiplayerLobby.");

            var bootstrap = FindInScene<MushroomSurvival.LobbyBootstrap>(lobby);
            if (bootstrap == null)
                throw new System.InvalidOperationException("LobbyBootstrap was not found in MultiplayerLobby.");

            Undo.RecordObject(bootstrap, "Configure Lobby Bootstrap");
            bootstrap.Configure(networkManager, networkState, sessionManager, presenter, view);
            bootstrap.ConfigurePreview(preview);
            bootstrap.enabled = true;

            var serializedBootstrap = new SerializedObject(bootstrap);
            var openRoomOnStart = serializedBootstrap.FindProperty("openRoomOnStart");
            if (openRoomOnStart == null)
                throw new System.InvalidOperationException("LobbyBootstrap is missing its openRoomOnStart setting.");
            openRoomOnStart.boolValue = false;
            serializedBootstrap.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrap);

            var composition = FindInScene<ClientMenuSessionComposition>(lobby);
            if (composition != null)
                Undo.DestroyObjectImmediate(composition.gameObject);
        }

        private static void SetAction(GameObject target, ClientMenuActionType action)
        {
            var menuAction = target != null ? target.GetComponent<ClientMenuAction>() : null;
            if (menuAction == null) throw new System.InvalidOperationException($"ClientMenuAction was not found on {target?.name}.");
            Undo.RecordObject(menuAction, "Configure Room Button Action");
            menuAction.action = action;
            menuAction.index = 0;
            EditorUtility.SetDirty(menuAction);
        }

        private static void SetObjectActive(GameObject target, bool active)
        {
            if (target == null || target.activeSelf == active) return;
            Undo.RecordObject(target, "Set Room Menu Visibility");
            target.SetActive(active);
            EditorUtility.SetDirty(target);
        }

        private static void ConfigureBridge(ClientMenuController menu, Scene lobby)
        {
            var manager = FindInScene<MushroomSurvival.SessionManager>(lobby);
            if (manager == null) throw new System.InvalidOperationException("SessionManager was not found in MultiplayerLobby.");

            var bridge = menu.GetComponent<ClientMenuSessionBridge>();
            if (bridge == null) bridge = Undo.AddComponent<ClientMenuSessionBridge>(menu.gameObject);
            var serializedBridge = new SerializedObject(bridge);
            serializedBridge.FindProperty("menu").objectReferenceValue = menu;
            serializedBridge.FindProperty("sessionManager").objectReferenceValue = manager;
            serializedBridge.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bridge);
        }

        private static void CollectReferencedSceneRoots(GameObject seed, Scene source, HashSet<GameObject> roots)
        {
            var pending = new Queue<GameObject>();
            var seedRoot = seed.transform.root.gameObject;
            roots.Add(seedRoot);
            pending.Enqueue(seedRoot);

            while (pending.Count > 0)
            {
                var root = pending.Dequeue();
                foreach (var component in root.GetComponentsInChildren<Component>(true))
                {
                    if (component == null) continue;
                    var serialized = new SerializedObject(component);
                    var property = serialized.GetIterator();
                    while (property.Next(true))
                    {
                        if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                        var referenced = property.objectReferenceValue;
                        var referencedObject = referenced switch
                        {
                            GameObject gameObject => gameObject,
                            Component referencedComponent => referencedComponent.gameObject,
                            _ => null
                        };
                        if (referencedObject == null || referencedObject.scene != source) continue;

                        var referencedRoot = referencedObject.transform.root.gameObject;
                        if (roots.Add(referencedRoot)) pending.Enqueue(referencedRoot);
                    }
                }
            }
        }

        private static void RemapSerializedReferences(IEnumerable<GameObject> copiedRoots, Dictionary<Object, Object> remap)
        {
            foreach (var root in copiedRoots)
            foreach (var component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null) continue;
                var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                var changed = false;
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null) continue;
                    if (!remap.TryGetValue(property.objectReferenceValue, out var replacement)) continue;
                    property.objectReferenceValue = replacement;
                    changed = true;
                }
                if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void MapHierarchy(Transform source, Transform copy, Dictionary<Object, Object> remap)
        {
            remap[source.gameObject] = copy.gameObject;
            remap[source] = copy;

            var sourceComponents = source.GetComponents<Component>();
            var copyComponents = copy.GetComponents<Component>();
            for (var i = 0; i < sourceComponents.Length && i < copyComponents.Length; i++)
                if (sourceComponents[i] != null && copyComponents[i] != null && sourceComponents[i].GetType() == copyComponents[i].GetType())
                    remap[sourceComponents[i]] = copyComponents[i];

            for (var i = 0; i < source.childCount && i < copy.childCount; i++)
                MapHierarchy(source.GetChild(i), copy.GetChild(i), remap);
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null) return component;
            }
            return null;
        }

        private static GameObject FindNamedObject(Scene scene, string objectName)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var transforms = root.GetComponentsInChildren<Transform>(true);
                foreach (var transform in transforms)
                    if (transform.gameObject.name == objectName) return transform.gameObject;
            }
            return null;
        }
    }
}
