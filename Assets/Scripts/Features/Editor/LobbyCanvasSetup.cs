using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival.Editor
{
    internal static class LobbyCanvasSetup
    {
        private static readonly Color Panel = new(0.12f, 0.13f, 0.13f, 0.95f);
        private static readonly Color Label = new(0.95f, 0.96f, 0.95f);
        private static readonly Color SecondaryLabel = new(0.82f, 0.86f, 0.86f);

        public static void Configure(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            if (!roots.Any(root => root.GetComponentInChildren<EventSystem>(true) != null))
            {
                var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(events, scene);
            }
        }

        // The match scene shows the same status panel and room button as the lobby, on its own canvas.
        public static void CreateInGameCanvas(Transform parent, string name, InGameSceneController controller)
        {
            var root = CreateOverlayCanvas(parent, name);
            var font = BuiltinFont();
            var resources = ControlResources();
            CreateRoomStatus(root.transform, font, resources.background, "경기 중", out var heading, out var playerCount);
            var leave = CreateRoomButton(root.transform, "방 나가기", font, resources);
            controller.Configure(root, heading, playerCount, leave);
        }

        public static void CreateResultCanvas(Transform parent, string name, ResultSceneController controller)
        {
            var root = CreateOverlayCanvas(parent, name);
            var leave = CreateRoomButton(root.transform, "방 나가기", BuiltinFont(), ControlResources());
            controller.Configure(root, leave, CreateLobbyReturnButton(root.transform));
        }

        // Next to the room button: back to the lobby of the same room.
        public static Button CreateLobbyReturnButton(Transform canvas) =>
            CreateButton(canvas, "Lobby Return", "로비로", new Vector2(0, 0), new Vector2(204, 20),
                new Vector2(172, 50), BuiltinFont(), ControlResources());

        private static GameObject CreateOverlayCanvas(Transform parent, string name)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            return root;
        }

        private static Font BuiltinFont() => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        private static DefaultControls.Resources ControlResources() => new()
        {
            standard = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd"),
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd")
        };

        private static void CreateRoomStatus(Transform canvas, Font font, Sprite background, string title,
            out Text heading, out Text playerCount)
        {
            var status = CreatePanel(canvas, "Room Status", new Vector2(0, 1), new Vector2(20, -20),
                new Vector2(420, 92), Panel, background);
            heading = CreateText(status, "Heading", title, new Vector2(16, -8),
                new Vector2(388, 42), font, 24, Label, FontStyle.Bold);
            playerCount = CreateText(status, "Player Count", "인원  0 / 4", new Vector2(16, -50),
                new Vector2(388, 30), font, 18, SecondaryLabel);
        }

        private static Button CreateRoomButton(Transform canvas, string value, Font font,
            DefaultControls.Resources resources) =>
            CreateButton(canvas, "Room Action", value, new Vector2(0, 0), new Vector2(20, 20),
                new Vector2(172, 50), font, resources);

        private static RectTransform CreateRect(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            Place(rect, parent, anchor, position, size);
            return rect;
        }

        private static RectTransform CreatePanel(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size, Color color, Sprite sprite)
        {
            var rect = CreateRect(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static Text CreateText(Transform parent, string name, string value, Vector2 position,
            Vector2 size, Font font, int fontSize, Color color, FontStyle style = FontStyle.Normal)
        {
            var rect = CreateRect(parent, name, new Vector2(0, 1), position, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.fontSize = fontSize;
            label.fontStyle = style;
            label.alignment = TextAnchor.MiddleLeft;
            label.text = value;
            label.color = color;
            label.raycastTarget = false;
            return label;
        }

        private static Button CreateButton(Transform parent, string name, string value,
            Vector2 anchor, Vector2 position, Vector2 size, Font font, DefaultControls.Resources resources)
        {
            var root = DefaultControls.CreateButton(resources);
            root.name = name;
            Place(root.GetComponent<RectTransform>(), parent, anchor, position, size);
            var button = root.GetComponent<Button>();
            var colors = button.colors;
            colors.normalColor = new Color(0.23f, 0.26f, 0.26f);
            colors.highlightedColor = new Color(0.35f, 0.41f, 0.40f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(0.16f, 0.19f, 0.19f);
            colors.disabledColor = new Color(0.29f, 0.32f, 0.32f, 0.65f);
            button.colors = colors;
            var label = root.GetComponentInChildren<Text>();
            label.font = font;
            label.fontSize = 20;
            label.color = Label;
            label.text = value;
            label.raycastTarget = false;
            return button;
        }

        private static void Place(RectTransform rect, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
    }
}
