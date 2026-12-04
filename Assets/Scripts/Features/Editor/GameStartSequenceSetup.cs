using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival.Editor
{
    // Adds the game start presentation to the lobby scene. Safe to run again: the existing object, tuned times
    // and assigned images are kept, and only a missing game logo image is filled in.
    public static class GameStartSequenceSetup
    {
        private const string RootName = "GameStartSequence";
        private const string ConfigPath = "Assets/Data/Splash/GameStartSequenceConfig.asset";
        private const string GameLogoPath = "Assets/Art/UI/Title/title_01.png";
        private const string GameLogoName = "Game";
        // Above every in game overlay.
        private const int SortingOrder = 1000;

        [MenuItem("Tools/Mushroom Survival/Setup Game Start Sequence")]
        public static void Run()
        {
            var scene = SceneManager.GetSceneByPath(MultiplayerSceneSetup.ScenePath);
            bool alreadyOpen = scene.IsValid() && scene.isLoaded;
            if (!alreadyOpen)
                scene = EditorSceneManager.OpenScene(MultiplayerSceneSetup.ScenePath,
                    Application.isBatchMode ? OpenSceneMode.Single : OpenSceneMode.Additive);
            Configure(scene);
            EditorSceneManager.SaveScene(scene);
            if (!alreadyOpen && !Application.isBatchMode)
                EditorSceneManager.CloseScene(scene, true);
            AssetDatabase.SaveAssets();
            Debug.Log("MUSHROOM_START_SEQUENCE_READY " + MultiplayerSceneSetup.ScenePath);
        }

        internal static void Configure(Scene lobby)
        {
            var config = PrepareConfig();
            var existing = lobby.GetRootGameObjects()
                .Select(item => item.GetComponent<GameStartSequence>())
                .FirstOrDefault(item => item != null);
            if (existing != null)
                return;

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, lobby);
            var sequence = root.AddComponent<GameStartSequence>();

            var overlay = new GameObject("Start Overlay", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            overlay.transform.SetParent(root.transform, false);
            var canvas = overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = overlay.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            var black = CreateScreen(overlay.transform, "Black", Color.black);
            var logo = CreateCentred<Image>(overlay.transform, "Logo");
            logo.preserveAspect = true;
            logo.raycastTarget = false;
            var text = CreateCentred<Text>(overlay.transform, "Logo Text");
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 110;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            text.raycastTarget = false;
            var white = CreateScreen(overlay.transform, "White", new Color(1f, 1f, 1f, 0f));

            sequence.Configure(config, overlay, black, logo, text, white);
            overlay.SetActive(false);
            EditorUtility.SetDirty(sequence);
            EditorSceneManager.MarkSceneDirty(lobby);
        }

        private static GameStartSequenceConfig PrepareConfig()
        {
            var gameLogo = LoadSprite(GameLogoPath);
            var config = AssetDatabase.LoadAssetAtPath<GameStartSequenceConfig>(ConfigPath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                AssetDatabase.Refresh();
                config = ScriptableObject.CreateInstance<GameStartSequenceConfig>();
                config.SetLogos(new[]
                {
                    new GameStartSequenceConfig.Logo
                    {
                        name = "Team", stage = GameStartStage.TeamLogo, placeholderText = "팀 이름", size = new Vector2(1200f, 400f),
                        blackBefore = 0.6f, fadeIn = 0.6f, hold = 1.2f, fadeOut = 0.5f
                    },
                    new GameStartSequenceConfig.Logo
                    {
                        name = GameLogoName, stage = GameStartStage.GameLogo, image = gameLogo, size = new Vector2(1500f, 750f),
                        blackBefore = 0.3f, fadeIn = 0.7f, hold = 1.6f, fadeOut = 0f
                    }
                });
                AssetDatabase.CreateAsset(config, ConfigPath);
                return config;
            }

            // The image reference is lost when another copy of the file replaces its meta in a merge.
            var step = config.Logos.FirstOrDefault(item => item.name == GameLogoName);
            if (step != null && step.image == null)
            {
                step.image = gameLogo;
                EditorUtility.SetDirty(config);
            }
            return config;
        }

        private static Sprite LoadSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
                throw new System.InvalidOperationException("The game logo is missing: " + path);
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Image CreateScreen(Transform parent, string name, Color color)
        {
            var image = CreateCentred<Image>(parent, name);
            var rect = image.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            image.color = color;
            return image;
        }

        private static T CreateCentred<T>(Transform parent, string name) where T : Graphic
        {
            var item = new GameObject(name, typeof(RectTransform), typeof(T));
            item.transform.SetParent(parent, false);
            return item.GetComponent<T>();
        }
    }
}
