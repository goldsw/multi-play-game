#if UNITY_EDITOR
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Authors a scrollable grid in TestScene and grows its scene-authored card pool in Edit Mode.</summary>
public static class ClientShopGridLayoutSetup
{
    private const string ShopPanelName = "ShopPanel";
    private const string ViewportName = "ShopItemsViewport";
    private const string ContentName = "ShopItemsContent";
    private const string ScrollbarName = "ShopItemsScrollbar";
    private const int FirstCardNumber = 11;
    private const int MaximumGridColumns = 2;

    [MenuItem("Tools/Client UI/Setup Shop Grid and Scrollbar")]
    public static void SetupOpenScene()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "TestScene")
        {
            Debug.LogError("Open TestScene before setting up the shop grid.");
            return;
        }

        var controller = FindController(scene, null);
        if (controller == null)
        {
            Debug.LogError("TestScene does not contain ClientMenuController.");
            return;
        }

        var catalog = GetCatalog(controller);
        if (catalog == null)
        {
            Debug.LogError("Assign ClientMenuCatalog before setting up the shop grid.");
            return;
        }

        SyncForCatalog(catalog);
    }

    /// <summary>Called by the catalog custom Inspector after the cosmetic list grows.</summary>
    public static void SyncForCatalog(ClientMenuCatalog catalog)
    {
        if (catalog == null) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || scene.name != "TestScene")
        {
            Debug.LogWarning("Open TestScene to synchronize catalog cosmetics with scene-authored shop cards.");
            return;
        }

        var controller = FindController(scene, catalog);
        var shopPanel = FindSceneObject(scene, ShopPanelName);
        if (controller == null || shopPanel == null)
        {
            Debug.LogWarning("TestScene is missing ClientMenuController or ShopPanel; shop grid sync was skipped.");
            return;
        }

        var viewport = GetOrCreateChild(shopPanel.transform, ViewportName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        var viewportRect = viewport.GetComponent<RectTransform>();
        viewportRect.anchorMin = new Vector2(.5f, .5f);
        viewportRect.anchorMax = new Vector2(.5f, .5f);
        viewportRect.pivot = new Vector2(.5f, .5f);
        viewportRect.anchoredPosition = new Vector2(0f, 80f);
        viewportRect.sizeDelta = new Vector2(770f, 615f);
        // Keep category buttons and the purchase controls above the transparent scroll viewport for input.
        viewport.transform.SetAsFirstSibling();
        viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        viewport.GetComponent<Image>().raycastTarget = true;

        var content = GetOrCreateChild(viewport.transform, ContentName, typeof(RectTransform));
        var contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;

        var grid = content.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = Undo.AddComponent<GridLayoutGroup>(content);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.childAlignment = TextAnchor.UpperLeft;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = MaximumGridColumns;
        grid.cellSize = new Vector2(230f, 175f);
        grid.spacing = new Vector2(40f, 45f);
        grid.padding = new RectOffset(159, 111, 0, 0);

        var fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = Undo.AddComponent<ContentSizeFitter>(content);
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scrollRect = viewport.GetComponent<ScrollRect>();
        if (scrollRect == null) scrollRect = Undo.AddComponent<ScrollRect>(viewport);
        scrollRect.content = contentRect;
        scrollRect.viewport = viewportRect;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.inertia = true;
        scrollRect.scrollSensitivity = 35f;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        var scrollBarObject = GetOrCreateChild(shopPanel.transform, ScrollbarName,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Scrollbar));
        var scrollBarRect = scrollBarObject.GetComponent<RectTransform>();
        scrollBarRect.anchorMin = new Vector2(.5f, .5f);
        scrollBarRect.anchorMax = new Vector2(.5f, .5f);
        scrollBarRect.pivot = new Vector2(.5f, .5f);
        scrollBarRect.anchoredPosition = new Vector2(376f, 80f);
        scrollBarRect.sizeDelta = new Vector2(16f, 615f);
        var trackImage = scrollBarObject.GetComponent<Image>();
        trackImage.color = new Color(.12f, .12f, .12f, .75f);
        trackImage.raycastTarget = true;

        var handleObject = GetOrCreateChild(scrollBarObject.transform, "Handle",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = Vector2.one;
        handleRect.offsetMin = new Vector2(2f, 2f);
        handleRect.offsetMax = new Vector2(-2f, -2f);
        var handleImage = handleObject.GetComponent<Image>();
        handleImage.color = new Color(.58f, .58f, .58f, 1f);
        handleImage.raycastTarget = true;

        var scrollBar = scrollBarObject.GetComponent<Scrollbar>();
        scrollBar.direction = Scrollbar.Direction.BottomToTop;
        scrollBar.handleRect = handleRect;
        scrollBar.targetGraphic = handleImage;
        scrollBar.numberOfSteps = 0;
        scrollRect.verticalScrollbar = scrollBar;

        var serializedController = new SerializedObject(controller);
        var slots = serializedController.FindProperty("cosmeticSlots");
        var purchaseButtonProperty = serializedController.FindProperty("purchaseButton");
        if (slots == null)
        {
            Debug.LogError("ClientMenuController does not contain cosmeticSlots.");
            return;
        }

        var catalogCount = catalog.cosmetics != null ? catalog.cosmetics.Count : 0;
        var template = slots.arraySize > 0
            ? slots.GetArrayElementAtIndex(0).FindPropertyRelative("root").objectReferenceValue as GameObject
            : null;
        if (template == null)
        {
            Debug.LogError("cosmeticSlots needs at least one scene-authored item card to use as its template.");
            return;
        }

        // Existing card positions are recreated exactly by the grid's cell size, spacing, and padding.
        for (var index = 0; index < slots.arraySize; index++)
        {
            var slot = slots.GetArrayElementAtIndex(index);
            var root = slot.FindPropertyRelative("root").objectReferenceValue as GameObject;
            if (root == null) continue;
            if (root.transform.parent != content.transform)
                Undo.SetTransformParent(root.transform, content.transform, "Move shop card into grid content");
            root.transform.SetAsLastSibling();
        }

        var originalSlotCount = slots.arraySize;
        if (catalogCount > slots.arraySize) slots.arraySize = catalogCount;
        for (var index = originalSlotCount; index < slots.arraySize; index++)
        {
            var card = Object.Instantiate(template, content.transform, false);
            Undo.RegisterCreatedObjectUndo(card, "Add scene-authored shop card");
            card.name = "Icon_Shop_" + (FirstCardNumber + index);
            card.SetActive(true);
            card.transform.SetAsLastSibling();
            AssignSlotReferences(slots.GetArrayElementAtIndex(index), card, index,
                catalog.cosmetics != null && index < catalog.cosmetics.Count ? catalog.cosmetics[index] : null);
        }

        // The selected-item purchase action is kept outside the scrolling grid at its existing position.
        var purchaseButton = purchaseButtonProperty != null
            ? purchaseButtonProperty.objectReferenceValue as Button
            : null;
        if (purchaseButton != null && !purchaseButton.gameObject.activeSelf)
            purchaseButton.gameObject.SetActive(true);

        serializedController.ApplyModifiedProperties();
        EditorUtility.SetDirty(controller);
        EditorUtility.SetDirty(viewport);
        EditorUtility.SetDirty(content);
        EditorUtility.SetDirty(scrollBarObject);
        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log($"Shop grid synchronized: {catalogCount} catalog entries, two columns, scroll bar auto-sizes with content. Existing 2 x 3 card layout and purchase button position were preserved.");
    }

    private static void AssignSlotReferences(SerializedProperty slot, GameObject card, int index, ClientCosmeticDefinition definition)
    {
        var button = card.GetComponent<Button>() ?? card.GetComponentInChildren<Button>(true);
        var texts = card.GetComponentsInChildren<Text>(true);
        var label = texts.FirstOrDefault(item => item != null && item.gameObject.name == "Label_Product")
                    ?? texts.FirstOrDefault(item => item != null && item.gameObject.name != "ShopItemStatusLabel");
        var statusLabel = texts.FirstOrDefault(item => item != null && item.gameObject.name == "ShopItemStatusLabel");
        var iconTransform = card.transform.Find("ItemIcon");
        var icon = iconTransform != null ? iconTransform.GetComponent<Image>() : null;

        slot.FindPropertyRelative("root").objectReferenceValue = card;
        slot.FindPropertyRelative("button").objectReferenceValue = button;
        slot.FindPropertyRelative("label").objectReferenceValue = label;
        slot.FindPropertyRelative("icon").objectReferenceValue = icon;
        var statusProperty = slot.FindPropertyRelative("statusLabel");
        if (statusProperty != null) statusProperty.objectReferenceValue = statusLabel;

        if (button != null)
        {
            var action = button.GetComponent<ClientMenuAction>();
            if (action != null)
            {
                action.action = ClientMenuActionType.SelectCosmeticSlot;
                action.index = index;
                EditorUtility.SetDirty(action);
            }
        }
        if (definition != null)
        {
            if (label != null) label.text = definition.displayName;
            if (icon != null && definition.icon != null) icon.sprite = definition.icon;
        }
        if (statusLabel != null)
        {
            statusLabel.text = "구매";
            statusLabel.color = new Color(.82f, .12f, .16f, 1f);
        }
        EditorUtility.SetDirty(card);
    }

    private static GameObject GetOrCreateChild(Transform parent, string name, params System.Type[] components)
    {
        var existing = parent.Find(name);
        if (existing != null) return existing.gameObject;
        var created = new GameObject(name, components);
        Undo.RegisterCreatedObjectUndo(created, "Create shop grid layout");
        created.transform.SetParent(parent, false);
        return created;
    }

    private static ClientMenuController FindController(Scene scene, ClientMenuCatalog catalog)
    {
        return Resources.FindObjectsOfTypeAll<ClientMenuController>()
            .FirstOrDefault(item => item != null && item.gameObject.scene == scene &&
                                    (catalog == null || GetCatalog(item) == catalog));
    }

    private static ClientMenuCatalog GetCatalog(ClientMenuController controller)
    {
        var serialized = new SerializedObject(controller);
        var property = serialized.FindProperty("catalog");
        return property != null ? property.objectReferenceValue as ClientMenuCatalog : null;
    }

    private static GameObject FindSceneObject(Scene scene, string name)
    {
        return Resources.FindObjectsOfTypeAll<GameObject>()
            .FirstOrDefault(item => item != null && item.scene == scene && item.name == name);
    }
}

/// <summary>Synchronizes scene-authored shop card objects when cosmetics are added in the catalog Inspector.</summary>
[CustomEditor(typeof(ClientMenuCatalog))]
public sealed class ClientMenuCatalogShopGridEditor : Editor
{
    private static bool syncQueued;
    private int previousCosmeticCount;

    private void OnEnable()
    {
        previousCosmeticCount = GetCosmeticCount();
        QueueSync();
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUI.BeginChangeCheck();
        DrawDefaultInspector();
        var changed = EditorGUI.EndChangeCheck();
        serializedObject.ApplyModifiedProperties();

        var currentCount = GetCosmeticCount();
        if (changed && currentCount > previousCosmeticCount) QueueSync();
        previousCosmeticCount = currentCount;

        EditorGUILayout.Space(6f);
        if (GUILayout.Button("TestScene 그리드/스크롤 동기화")) ClientShopGridLayoutSetup.SyncForCatalog((ClientMenuCatalog)target);
    }

    private int GetCosmeticCount()
    {
        var catalog = target as ClientMenuCatalog;
        return catalog != null && catalog.cosmetics != null ? catalog.cosmetics.Count : 0;
    }

    private void QueueSync()
    {
        if (syncQueued) return;
        syncQueued = true;
        var catalog = target as ClientMenuCatalog;
        EditorApplication.delayCall += () =>
        {
            syncQueued = false;
            if (catalog != null) ClientShopGridLayoutSetup.SyncForCatalog(catalog);
        };
    }
}
#endif
