#if UNITY_EDITOR
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class BuildDogCharacterPreview
{
    private const string ModelPath = "Assets/ClientUI/Models/Dog/dog_low.obj";
    private const string TexturePath = "Assets/ClientUI/Models/Dog/dog_uv.png";
    private const string MaterialPath = "Assets/ClientUI/Models/Dog/DogPreviewMaterial.mat";
    private const string PrefabPath = "Assets/ClientUI/Models/Dog/DogCharacterPreview.prefab";
    private const int PreviewLayer = 8;
    private const float ModelScale = 0.0055f;

    [MenuItem("Tools/Client UI/Build Dog Lobby Character")]
    private static void Build()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "TestScene")
        {
            Debug.LogError("Open TestScene before building the dog lobby character.");
            return;
        }

        var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        if (modelAsset == null || texture == null)
        {
            Debug.LogError("Dog OBJ or UV texture has not finished importing. Wait for Unity import and run this command again.");
            return;
        }

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("Could not find a compatible Lit shader for the dog preview material.");
            return;
        }

        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader) { name = "DogPreviewMaterial" };
            AssetDatabase.CreateAsset(material, MaterialPath);
        }
        material.shader = shader;
        material.mainTexture = texture;
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        EditorUtility.SetDirty(material);

        var previewPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (previewPrefab == null)
        {
            var prefabRoot = new GameObject("DogCharacterPreview");
            var dogMesh = PrefabUtility.InstantiatePrefab(modelAsset) as GameObject;
            if (dogMesh == null)
            {
                Object.DestroyImmediate(prefabRoot);
                Debug.LogError("Unity could not instantiate the imported dog OBJ.");
                return;
            }

            dogMesh.name = "DogLowMesh";
            dogMesh.transform.SetParent(prefabRoot.transform, false);
            dogMesh.transform.localScale = Vector3.one * ModelScale;
            foreach (var renderer in dogMesh.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = material;

            previewPrefab = PrefabUtility.SaveAsPrefabAsset(prefabRoot, PrefabPath);
            Object.DestroyImmediate(prefabRoot);
            if (previewPrefab == null)
            {
                Debug.LogError("Could not save the dog preview prefab.");
                return;
            }
        }

        var modelRoot = Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(item => item != null && item.scene == scene && item.name == "ModelRoot_Dog");
        if (modelRoot == null)
        {
            Debug.LogError("TestScene does not contain ModelRoot_Dog.");
            return;
        }

        var currentModel = modelRoot.transform.Find("DogCharacterPreview");
        if (currentModel == null)
        {
            var instance = PrefabUtility.InstantiatePrefab(previewPrefab, scene) as GameObject;
            if (instance == null)
            {
                Debug.LogError("Could not add the dog preview prefab to TestScene.");
                return;
            }
            Undo.RegisterCreatedObjectUndo(instance, "Add dog character preview");
            instance.transform.SetParent(modelRoot.transform, false);
        }

        SetLayerRecursively(modelRoot.transform, PreviewLayer);
        EditorUtility.SetDirty(modelRoot);
        ClientCharacterPreviewSetup.Setup();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = modelRoot;
        Debug.Log("DogCharacterPreview was added to ModelRoot_Dog and connected to the local player's lobby character position.");
    }

    private static void SetLayerRecursively(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        for (var i = 0; i < root.childCount; i++)
            SetLayerRecursively(root.GetChild(i), layer);
    }
}
#endif
