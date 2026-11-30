#if UNITY_EDITOR
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Connects the selected scene model to the local player's lobby avatar slot.</summary>
public static class ClientCharacterPreviewSetup
{
    private const int LobbyModelLayer = 8;
    private const string TexturePath = "Assets/ClientUI/RenderTextures/CharacterPreviewTexture.renderTexture";
    private static readonly ClientCharacterId[] CharacterIds =
    {
        ClientCharacterId.Dog,
        ClientCharacterId.Cat,
        ClientCharacterId.Rabbit,
        ClientCharacterId.Duck,
        ClientCharacterId.Squirrel
    };

    [MenuItem("Tools/Client UI/Setup Lobby Character Models")]
    public static void Setup()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "TestScene")
        {
            Debug.LogError("Open TestScene before setting up lobby character models.");
            return;
        }

        var presenter = Resources.FindObjectsOfTypeAll<ClientCharacterPresenter>()
            .FirstOrDefault(item => item != null && item.gameObject.scene == scene);
        var controller = Resources.FindObjectsOfTypeAll<ClientMenuController>()
            .FirstOrDefault(item => item != null && item.gameObject.scene == scene);
        var lobbyPage = FindSceneObject(scene, "Page_0_Lobby");
        var localAvatar = lobbyPage != null
            ? lobbyPage.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(item => item != null && item.name == "Avatar_LocalPlayer")?.gameObject
            : null;
        var selectionPortrait = FindSceneObject(scene, "SelectedCharacterPortrait");
        if (presenter == null || controller == null || localAvatar == null || selectionPortrait == null)
        {
            Debug.LogError("TestScene needs ClientCharacterPresenter, ClientMenuController, Page_0_Lobby/Avatar_LocalPlayer, and SelectedCharacterPortrait.");
            return;
        }

        EnsureFolder("Assets/ClientUI");
        EnsureFolder("Assets/ClientUI/RenderTextures");

        var texture = AssetDatabase.LoadAssetAtPath<RenderTexture>(TexturePath);
        if (texture == null)
        {
            texture = new RenderTexture(512, 768, 24, RenderTextureFormat.ARGB32)
            {
                name = "LobbyCharacterTexture",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            AssetDatabase.CreateAsset(texture, TexturePath);
        }
        else if (texture.width != 512 || texture.height != 768)
        {
            texture.Release();
            texture.width = 512;
            texture.height = 768;
            texture.Create();
            EditorUtility.SetDirty(texture);
        }

        var cameraObject = FindSceneObject(scene, "LobbyCharacterCamera") ?? FindSceneObject(scene, "CharacterPreviewCamera");
        if (cameraObject == null)
        {
            cameraObject = new GameObject("LobbyCharacterCamera");
            Undo.RegisterCreatedObjectUndo(cameraObject, "Create lobby character camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
        }
        cameraObject.name = "LobbyCharacterCamera";
        var camera = cameraObject.GetComponent<Camera>();
        if (camera == null) camera = Undo.AddComponent<Camera>(cameraObject);
        camera.enabled = true;
        camera.cameraType = CameraType.Game;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.clear;
        camera.orthographic = true;
        camera.orthographicSize = 0.95f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 100f;
        camera.cullingMask = 1 << LobbyModelLayer;
        camera.useOcclusionCulling = false;
        camera.targetTexture = texture;
        cameraObject.transform.SetPositionAndRotation(new Vector3(0f, 0.8f, 4f), Quaternion.Euler(0f, 180f, 0f));
        EditorUtility.SetDirty(camera);

        var mainCameraObject = FindSceneObject(scene, "Main Camera");
        var mainCamera = mainCameraObject != null ? mainCameraObject.GetComponent<Camera>() : null;
        if (mainCamera != null)
        {
            mainCamera.cullingMask &= ~(1 << LobbyModelLayer);
            EditorUtility.SetDirty(mainCamera);
        }

        // Keep the lobby card's existing Image as its background and place the live 3D view above it.
        var modelViewObject = localAvatar.transform.Find("LobbyCharacterModelView")?.gameObject;
        if (modelViewObject == null)
        {
            modelViewObject = new GameObject("LobbyCharacterModelView", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            Undo.RegisterCreatedObjectUndo(modelViewObject, "Create lobby character model view");
            modelViewObject.transform.SetParent(localAvatar.transform, false);
        }
        var viewRect = modelViewObject.GetComponent<RectTransform>();
        viewRect.anchorMin = Vector2.zero;
        viewRect.anchorMax = Vector2.one;
        viewRect.offsetMin = Vector2.zero;
        viewRect.offsetMax = Vector2.zero;
        viewRect.localScale = Vector3.one;
        var modelView = modelViewObject.GetComponent<RawImage>();
        if (modelView == null) modelView = Undo.AddComponent<RawImage>(modelViewObject);
        modelView.texture = texture;
        modelView.color = Color.white;
        modelView.raycastTarget = false;
        modelViewObject.transform.SetAsLastSibling();
        modelViewObject.SetActive(true);
        EditorUtility.SetDirty(modelView);

        // Character selection keeps its normal 2D portrait. The model itself lives in the lobby slot.
        var oldRawPortrait = selectionPortrait.GetComponent<RawImage>();
        if (oldRawPortrait != null) Undo.DestroyObjectImmediate(oldRawPortrait);
        var portraitImage = selectionPortrait.GetComponent<Image>();
        if (portraitImage == null) portraitImage = Undo.AddComponent<Image>(selectionPortrait);
        portraitImage.color = new Color(0.4433962f, 0.4433962f, 0.4433962f, 1f);
        portraitImage.raycastTarget = false;
        selectionPortrait.SetActive(true);
        EditorUtility.SetDirty(portraitImage);

        var presenterObject = new SerializedObject(presenter);
        var sceneCharacters = presenterObject.FindProperty("sceneCharacters");
        var previewCamera = presenterObject.FindProperty("previewCamera");
        var previewImage = presenterObject.FindProperty("previewImage");
        var previewTexture = presenterObject.FindProperty("previewTexture");
        var previewLayer = presenterObject.FindProperty("previewLayer");
        var hideUnselected = presenterObject.FindProperty("hideUnselectedSceneCharacters");
        if (sceneCharacters == null || previewCamera == null || previewImage == null || previewTexture == null || previewLayer == null)
        {
            Debug.LogError("ClientCharacterPresenter is missing the serialized lobby model fields.");
            return;
        }

        if (sceneCharacters.arraySize < CharacterIds.Length) sceneCharacters.arraySize = CharacterIds.Length;
        for (var index = 0; index < CharacterIds.Length; index++)
        {
            var rootName = "ModelRoot_" + CharacterIds[index];
            var root = presenter.transform.Find(rootName)?.gameObject ?? FindSceneObject(scene, rootName);
            if (root == null)
            {
                root = new GameObject(rootName);
                Undo.RegisterCreatedObjectUndo(root, "Create lobby model root for " + CharacterIds[index]);
                SceneManager.MoveGameObjectToScene(root, scene);
                root.transform.SetParent(presenter.transform, false);
            }
            else if (root.transform.parent != presenter.transform)
            {
                Undo.SetTransformParent(root.transform, presenter.transform, "Attach lobby model root");
            }

            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            SetLayerRecursively(root.transform, LobbyModelLayer);
            root.SetActive(false);
            EditorUtility.SetDirty(root);

            var binding = sceneCharacters.GetArrayElementAtIndex(index);
            binding.FindPropertyRelative("character").enumValueIndex = index;
            binding.FindPropertyRelative("sceneRoot").objectReferenceValue = root;
        }

        previewCamera.objectReferenceValue = camera;
        previewImage.objectReferenceValue = modelView;
        previewTexture.objectReferenceValue = texture;
        previewLayer.intValue = LobbyModelLayer;
        if (hideUnselected != null) hideUnselected.boolValue = true;
        presenterObject.ApplyModifiedProperties();
        EditorUtility.SetDirty(presenter);

        var controllerObject = new SerializedObject(controller);
        var portraitProperty = controllerObject.FindProperty("characterPortrait");
        if (portraitProperty != null)
        {
            portraitProperty.objectReferenceValue = portraitImage;
            controllerObject.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = localAvatar;
        Debug.Log("Selected character models now render in the local player position on Page_0_Lobby. Unselected model roots are hidden; changing selection updates that same slot.");
    }

    private static GameObject FindSceneObject(Scene scene, string name)
    {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(item => item != null && item.scene == scene && item.name == name);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/');
        var folder = System.IO.Path.GetFileName(path);
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folder);
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (var i = 0; i < root.childCount; i++) SetLayerRecursively(root.GetChild(i), layer);
    }
}
#endif
