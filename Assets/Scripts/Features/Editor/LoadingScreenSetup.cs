using System.IO;
using MushroomSurvival.Loading;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival.Editor
{
    // Builds Assets/Resources/LoadingScreen.prefab: black background, the four panel comic in the middle,
    // "TIP: <random phrase>" at the bottom left and "Loading..." at the bottom right. Run it again to rebuild the
    // prefab from scratch (tips and timings edited in the inspector are overwritten).
    public static class LoadingScreenSetup
    {
        private const string PrefabPath = "Assets/Resources/" + LoadingScreen.ResourceName + ".prefab";
        private const string ComicPath = "Assets/Art/UI/Loading/loading_comic.png";
        // Above every other overlay (game start 1000, winner banner 110).
        private const int SortingOrder = 5000;

        [MenuItem("Tools/Mushroom Survival/Setup Loading Screen")]
        public static void Run()
        {
            ImportComic();
            var comic = AssetDatabase.LoadAssetAtPath<Sprite>(ComicPath);

            var root = new GameObject(LoadingScreen.ResourceName, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup), typeof(LoadingScreen));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var background = Child<Image>(root.transform, "Background");
            Stretch(background.rectTransform);
            background.color = Color.black;

            var art = Child<Image>(root.transform, "Comic");
            art.sprite = comic;
            art.preserveAspect = true;
            art.raycastTarget = false;
            art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            art.rectTransform.sizeDelta = new Vector2(1500f, 594f);
            art.rectTransform.anchoredPosition = new Vector2(0f, 60f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var label = Label(root.transform, "Tip Label", "TIP:", font, 44, FontStyle.Bold,
                new Color(1f, 0.86f, 0.2f), TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(110f, 70f),
                new Vector2(140f, 60f));
            var tipText = Label(root.transform, "Tip", "", font, 40, FontStyle.Normal, Color.white,
                TextAnchor.LowerLeft, new Vector2(0f, 0f), new Vector2(250f, 70f), new Vector2(1250f, 120f));
            tipText.verticalOverflow = VerticalWrapMode.Overflow;
            var tip = tipText.gameObject.AddComponent<LoadingTip>();
            // The dots grow to the right; the label is left aligned so "Loading" does not move.
            var loading = Label(root.transform, "Loading Label", "Loading...", font, 44, FontStyle.Bold,
                Color.white, TextAnchor.LowerLeft, new Vector2(1f, 0f), new Vector2(-360f, 70f),
                new Vector2(300f, 60f));
            label.horizontalOverflow = HorizontalWrapMode.Overflow;

            var screen = root.GetComponent<LoadingScreen>();
            var serialized = new SerializedObject(screen);
            serialized.FindProperty("canvas").objectReferenceValue = canvas;
            serialized.FindProperty("group").objectReferenceValue = root.GetComponent<CanvasGroup>();
            serialized.FindProperty("loadingLabel").objectReferenceValue = loading;
            serialized.FindProperty("tip").objectReferenceValue = tip;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log("MUSHROOM_LOADING_SCREEN_READY " + PrefabPath);
        }

        private static void ImportComic()
        {
            AssetDatabase.ImportAsset(ComicPath, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(ComicPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.SaveAndReimport();
        }

        private static T Child<T>(Transform parent, string name) where T : Component
        {
            var child = new GameObject(name, typeof(RectTransform), typeof(T));
            child.transform.SetParent(parent, false);
            return child.GetComponent<T>();
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Text Label(Transform parent, string name, string text, Font font, int size, FontStyle style,
            Color color, TextAnchor alignment, Vector2 anchor, Vector2 position, Vector2 extent)
        {
            var label = Child<Text>(parent, name);
            label.text = text;
            label.font = font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            var rect = label.rectTransform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = extent;
            return label;
        }
    }
}
