#if UNITY_EDITOR
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Adds editable status text objects to the scene-authored shop cards.</summary>
public static class ClientShopStatusLabelSetup
{
    [MenuItem("Tools/Client UI/Setup Shop Item Status Labels")]
    public static void Setup()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "TestScene")
        {
            Debug.LogError("Open TestScene before setting up shop item labels.");
            return;
        }

        var controller = Resources.FindObjectsOfTypeAll<ClientMenuController>()
            .FirstOrDefault(item => item != null && item.gameObject.scene == scene);
        if (controller == null)
        {
            Debug.LogError("TestScene does not contain ClientMenuController.");
            return;
        }

        var serializedController = new SerializedObject(controller);
        var slots = serializedController.FindProperty("cosmeticSlots");
        if (slots == null)
        {
            Debug.LogError("ClientMenuController does not contain cosmeticSlots.");
            return;
        }

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        for (var index = 0; index < slots.arraySize; index++)
        {
            var slot = slots.GetArrayElementAtIndex(index);
            var rootProperty = slot.FindPropertyRelative("root");
            if (rootProperty == null || !(rootProperty.objectReferenceValue is GameObject root)) continue;

            var labelObject = root.transform.Find("ShopItemStatusLabel")?.gameObject;
            if (labelObject == null)
            {
                labelObject = new GameObject("ShopItemStatusLabel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
                Undo.RegisterCreatedObjectUndo(labelObject, "Add shop item status label");
                labelObject.transform.SetParent(root.transform, false);
            }

            var rect = labelObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 6f);
            rect.sizeDelta = new Vector2(-12f, 32f);

            var label = labelObject.GetComponent<Text>();
            if (label == null) label = Undo.AddComponent<Text>(labelObject);
            label.font = font;
            label.fontSize = 18;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 22;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            label.text = "구매";
            label.color = new Color(.82f, .12f, .16f, 1f);
            labelObject.transform.SetAsLastSibling();

            var statusProperty = slot.FindPropertyRelative("statusLabel");
            if (statusProperty != null) statusProperty.objectReferenceValue = label;
            EditorUtility.SetDirty(root);
            EditorUtility.SetDirty(label);
        }

        serializedController.ApplyModifiedProperties();
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Shop item cards now show red '구매' or gray '보유중' inside each scene-authored item.");
    }
}
#endif
