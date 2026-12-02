using System.IO;
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival.Editor
{
    // Adds the camera intro, the rank callouts and the coin payout to the result scene. Safe to run again:
    // existing objects, assets and tuned values are kept.
    internal static class ResultPresentationSetup
    {
        private const string RewardTablePath = "Assets/Data/Result/ResultRewardTable.asset";
        private const string FloorMaterialPath = "Assets/Data/Result/ResultFloor.mat";
        private const string FloorTexturePath = "Assets/Data/Result/ResultFloorChecker.asset";
        private const string MenuCatalogPath = "Assets/Scripts/ClientMenuScripts/ClientMenuCatalog.asset";
        private const string FloorName = "Result Floor";
        private const string LabelsName = "Rank Labels";

        private static readonly Color LineColor = new(1f, 1f, 1f, 0.95f);
        private static readonly Color RewardColor = new(1f, 0.84f, 0.3f);

        // Final composition: close enough for the characters to read, with room for the labels around them.
        private static readonly Vector3 CameraPosition = new(0f, 3.6f, -9f);
        private static readonly Vector3 CameraLookPoint = new(0f, 0.8f, -0.8f);
        private const float CameraFieldOfView = 45f;

        // Index 0 = 1st place: up right, up left, right, down left.
        private static readonly (Vector2 Anchor, Vector2 Elbow, float Run)[] Callouts =
        {
            (new Vector2(0.75f, 0.85f), new Vector2(65f, 80f), 40f),
            (new Vector2(0.25f, 0.85f), new Vector2(-60f, 75f), -40f),
            (new Vector2(0.9f, 0.55f), new Vector2(60f, 25f), 40f),
            (new Vector2(0.1f, 0.4f), new Vector2(-75f, -45f), -40f),
        };

        public static void Configure(Scene scene, GameObject root)
        {
            var controller = root.GetComponent<ResultSceneController>();
            var director = root.GetComponent<ResultSceneDirector>();
            var camera = scene.GetRootGameObjects().First(item => item.name == "Main Camera").GetComponent<Camera>();

            CreateFloor(root.transform);

            if (!camera.TryGetComponent<ResultCameraIntro>(out var intro))
            {
                camera.transform.position = CameraPosition;
                camera.transform.LookAt(CameraLookPoint);
                camera.fieldOfView = CameraFieldOfView;
                intro = camera.gameObject.AddComponent<ResultCameraIntro>();
                EditorUtility.SetDirty(camera);
            }

            var canvas = root.transform.Find("Result Canvas");
            var labels = canvas.GetComponent<ResultRankLabels>();
            if (labels == null)
                labels = canvas.gameObject.AddComponent<ResultRankLabels>();
            if (canvas.Find(LabelsName) == null)
                labels.Configure(CreateCallouts(canvas));

            if (!root.TryGetComponent<ResultCoinPayout>(out var payout))
                payout = root.AddComponent<ResultCoinPayout>();
            var serialized = new SerializedObject(payout);
            serialized.FindProperty("rewards").objectReferenceValue = LoadOrCreateRewardTable();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var catalog = AssetDatabase.LoadAssetAtPath<ClientMenuCatalog>(MenuCatalogPath);
            if (catalog == null)
                throw new System.InvalidOperationException("The client menu catalog is missing.");
            controller.ConfigurePresentation(director, intro, labels, payout, catalog);
            EditorUtility.SetDirty(controller);
            EditorUtility.SetDirty(labels);
        }

        private static ResultRewardTable LoadOrCreateRewardTable()
        {
            var table = AssetDatabase.LoadAssetAtPath<ResultRewardTable>(RewardTablePath);
            if (table != null)
                return table;
            table = ScriptableObject.CreateInstance<ResultRewardTable>();
            AssetDatabase.CreateAsset(table, RewardTablePath);
            return table;
        }

        // Placeholder ground, so the camera has something to look down at. Art replaces it.
        private static void CreateFloor(Transform root)
        {
            if (root.Find(FloorName) != null)
                return;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = FloorName;
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(root, false);
            floor.transform.localScale = new Vector3(6f, 1f, 6f);

            var material = AssetDatabase.LoadAssetAtPath<Material>(FloorMaterialPath);
            if (material == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FloorMaterialPath));
                material = new Material(floor.GetComponent<Renderer>().sharedMaterial) { color = Color.white };
                // 1.5 unit squares on the 60 unit plane, so the downward view visibly moves.
                material.mainTexture = LoadOrCreateChecker();
                material.mainTextureScale = new Vector2(20f, 20f);
                AssetDatabase.CreateAsset(material, FloorMaterialPath);
            }
            floor.GetComponent<Renderer>().sharedMaterial = material;
        }

        private static Texture2D LoadOrCreateChecker()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(FloorTexturePath);
            if (texture != null)
                return texture;
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            var dark = new Color(0.24f, 0.33f, 0.24f);
            var light = new Color(0.3f, 0.4f, 0.29f);
            texture.SetPixels(new[] { dark, light, light, dark });
            texture.Apply();
            AssetDatabase.CreateAsset(texture, FloorTexturePath);
            return texture;
        }

        private static ResultCalloutView[] CreateCallouts(Transform canvas)
        {
            var holder = CreateRect(canvas, LabelsName, Vector2.zero);
            // Keeps the leave button on top of the labels.
            holder.SetAsFirstSibling();
            holder.anchorMin = Vector2.zero;
            holder.anchorMax = Vector2.one;
            holder.sizeDelta = Vector2.zero;

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return Callouts.Select((layout, index) =>
            {
                var root = CreateRect(holder, $"Rank{index + 1} Callout", Vector2.zero);
                var slant = CreateLine(root, "Slant");
                var run = CreateLine(root, "Run");
                var dot = CreateLine(root, "Dot");
                dot.sizeDelta = new Vector2(9f, 9f);
                var text = CreateRect(root, "Text", Vector2.zero);
                var group = text.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false;
                var title = CreateText(text, "Name", new Vector2(220f, 36f), font, 28, Color.white, FontStyle.Bold);
                var reward = CreateText(text, "Reward", new Vector2(220f, 28f), font, 21, RewardColor, FontStyle.Bold);
                var view = root.gameObject.AddComponent<ResultCalloutView>();
                view.Configure(layout.Anchor, layout.Elbow, layout.Run, dot, slant, run, group, title, reward);
                root.gameObject.SetActive(false);
                return view;
            }).ToArray();
        }

        // Centre anchored, so anchored positions are offsets from the parent's pivot.
        private static RectTransform CreateRect(Transform parent, string name, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform CreateLine(Transform parent, string name)
        {
            var rect = CreateRect(parent, name, Vector2.zero);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = LineColor;
            image.raycastTarget = false;
            AddShadow(rect.gameObject);
            return rect;
        }

        private static Text CreateText(Transform parent, string name, Vector2 size, Font font, int fontSize,
            Color color, FontStyle style)
        {
            var rect = CreateRect(parent, name, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            AddShadow(rect.gameObject);
            return label;
        }

        private static void AddShadow(GameObject target)
        {
            var shadow = target.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }
    }
}
