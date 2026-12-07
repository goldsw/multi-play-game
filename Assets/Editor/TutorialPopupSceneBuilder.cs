using System.Collections.Generic;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI.Editor
{
    /// <summary>
    /// One-time editor authoring helper. The resulting Canvas, pages, images and controls are saved
    /// into MultiplayerLobby.unity and remain editable in the Hierarchy and Inspector.
    /// </summary>
    public static class TutorialPopupSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MultiplayerLobby.unity";
        private const string ImageFolder = "Assets/ClientUI/Tutorial/Images";
        private static readonly Color Ink = new Color32(72, 51, 35, 255);
        private static readonly Color Brown = new Color32(151, 86, 36, 255);
        private static readonly Color Orange = new Color32(247, 157, 50, 255);
        private static readonly Color Cream = new Color32(255, 248, 232, 255);
        private static readonly Color Card = new Color32(255, 230, 195, 255);
        private static readonly Color Muted = new Color32(113, 91, 72, 255);
        private static Font BodyFont;
        private static Font HeadingFont;

        [MenuItem("Tools/Client UI/Build Lobby Tutorial Popup")]
        public static void BuildMultiplayerLobby()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var menuCanvas = GameObject.Find("LocalMenuCanvas");
            if (menuCanvas == null || menuCanvas.transform.parent == null)
            {
                Debug.LogError("Could not find LocalMenuCanvas and its scene root in MultiplayerLobby.");
                return;
            }

            PrepareSprites();
            BodyFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Cafe24SsurroundAir-v1.1.otf");
            HeadingFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Cafe24Ssurround-v2.0.otf");

            var sceneRoot = menuCanvas.transform.parent;
            var previous = sceneRoot.Find("TutorialPopupCanvas");
            if (previous != null) Object.DestroyImmediate(previous.gameObject);

            var canvasObject = new GameObject("TutorialPopupCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.layer = 5;
            canvasObject.transform.SetParent(sceneRoot, false);

            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;

            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;

            var canvasRect = canvasObject.GetComponent<RectTransform>();
            Stretch(canvasRect);

            var controller = canvasObject.AddComponent<TutorialPopupController>();
            var popup = CreateRect("TutorialPopupRoot", canvasRect, Vector2.zero,
                Vector2.one, Vector2.zero, Vector2.zero);
            popup.SetActive(true);

            var backdrop = CreateImage("DimmedBackdrop", popup.transform, null,
                new Color(0, 0, 0, .68f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            backdrop.raycastTarget = true;

            var outer = CreateImage("TutorialWindowBorder", popup.transform, null, Brown,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(1560, 860));
            outer.raycastTarget = true;
            var window = CreateImage("TutorialWindow", outer.transform, null, Cream,
                Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8));
            window.raycastTarget = true;

            CreateText("TutorialHeader", window.transform, "튜토리얼", 52, Ink,
                TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1),
                new Vector2(0, -36), new Vector2(600, 72), FontStyle.Bold);

            var close = CreateButton("CloseTutorial", window.transform, "닫기", 24,
                new Color32(221, 105, 78, 255), Vector2.one, Vector2.one,
                new Vector2(-90, -40), new Vector2(112, 56));

            var pageRoots = new GameObject[7];
            var illustrationSprites = new Sprite[5];
            for (var i = 0; i < illustrationSprites.Length; i++)
                illustrationSprites[i] = AssetDatabase.LoadAssetAtPath<Sprite>(ImageFolder + "/t" + (i + 1) + ".png");

            pageRoots[0] = CreatePage(window.transform, "Page01_RoomJoin", "1. 방 입장",
                "방 번호를 입력하고 방 입장을 눌러 함께할 방에 들어가요. 로비에서 플레이어들과 만날 수 있어요.");
            AddCard(pageRoots[0].transform, "방 번호 입력", "입장할 방 번호를 적어요.", -455, -45, 360, 300);
            AddCard(pageRoots[0].transform, "방 입장", "번호를 확인한 뒤 입장 버튼을 눌러요.", 0, -45, 360, 300);
            AddCard(pageRoots[0].transform, "로비 대기", "방 안에서 캐릭터를 고르고 시작을 준비해요.", 455, -45, 360, 300);

            pageRoots[1] = CreatePage(window.transform, "Page02_Character", "2. 캐릭터와 스킨",
                "원하는 캐릭터를 고르고 보유한 스킨을 장착해요. 선택한 캐릭터 모델은 로비에 표시됩니다.");
            AddCard(pageRoots[1].transform, "캐릭터 선택", "캐릭터 목록에서 사용할 캐릭터를 선택해요.", -455, -45, 360, 300);
            AddCard(pageRoots[1].transform, "스킨 장착", "보유 중인 스킨을 선택하고 장착해요.", 0, -45, 360, 300);
            AddCard(pageRoots[1].transform, "로비에서 확인", "선택한 캐릭터와 스킨을 확인해요.", 455, -45, 360, 300);

            pageRoots[2] = CreatePage(window.transform, "Page03_Start", "3. 게임 시작",
                "로비에서 준비를 마친 뒤 PLAY 버튼을 누르면 게임이 시작돼요.");
            AddCard(pageRoots[2].transform, "PLAY", "눌러서 게임 시작", 0, -35, 760, 330, Orange);

            pageRoots[3] = CreatePage(window.transform, "Page04_MushroomRules", "4. 독버섯과 승리 조건",
                "독버섯을 든 술래는 폭발 전에 다른 플레이어에게 버섯을 옮겨야 해요. 폭발 순간 술래는 탈락하고, 마지막 생존자가 승리합니다.");
            AddIllustration(pageRoots[3].transform, illustrationSprites[0], new Vector2(1260, 565), new Vector2(0, -38));

            pageRoots[4] = CreatePage(window.transform, "Page05_SkillsAndItems", "5. 스킬과 아이템",
                "캐릭터마다 고유 스킬이 있고, 술래가 되면 술래 스킬로 바뀌어요. 상자에서 얻는 아이템은 한 번 사용할 수 있어요.");
            var galleryImage = AddIllustration(pageRoots[4].transform, illustrationSprites[1],
                new Vector2(1180, 485), new Vector2(0, -24));
            var galleryCaption = CreateText("GalleryCaption", pageRoots[4].transform, "캐릭터마다 고유 스킬이 있어요.",
                22, Muted, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f),
                new Vector2(0, -288), new Vector2(1050, 42));
            var galleryButtons = new Button[3];
            galleryButtons[0] = CreateButton("GalleryTab_CharacterSkills", pageRoots[4].transform,
                "캐릭터 스킬", 20, new Color32(255, 190, 82, 255),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-240, -350), new Vector2(210, 54));
            galleryButtons[1] = CreateButton("GalleryTab_TaggersSkill", pageRoots[4].transform,
                "술래 스킬", 20, new Color32(239, 208, 163, 255),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -350), new Vector2(210, 54));
            galleryButtons[2] = CreateButton("GalleryTab_Items", pageRoots[4].transform,
                "아이템", 20, new Color32(239, 208, 163, 255),
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(240, -350), new Vector2(210, 54));

            pageRoots[5] = CreatePage(window.transform, "Page06_Result", "6. 게임 결과",
                "게임이 끝나면 결과 화면에서 순위와 획득 재화를 확인할 수 있어요. 보상은 등수에 따라 달라집니다.");
            AddCard(pageRoots[5].transform, "결과 확인", "최종 순위와 게임 결과를 확인해요.", -360, -35, 420, 270);
            AddCard(pageRoots[5].transform, "재화 보상", "등수에 따른 보상 재화를 확인해요.", 360, -35, 420, 270);

            pageRoots[6] = CreatePage(window.transform, "Page07_MainMenu", "7. 메인 화면과 상점",
                "상점에서 게임으로 얻은 재화로 스킨과 승리 모션을 구매할 수 있어요. 설정에서 소리 크기 등을 조절할 수 있어요.");
            AddIllustration(pageRoots[6].transform, illustrationSprites[4], new Vector2(1260, 565), new Vector2(0, -38));

            for (var i = 0; i < pageRoots.Length; i++)
                pageRoots[i].SetActive(i == 0);

            var previousButton = CreateButton("PreviousPage", window.transform, "<", 30,
                new Color32(194, 126, 63, 255), new Vector2(0, .5f), new Vector2(0, .5f),
                new Vector2(54, -24), new Vector2(86, 68));
            var nextButton = CreateButton("NextPage", window.transform, ">", 30,
                new Color32(194, 126, 63, 255), new Vector2(1, .5f), new Vector2(1, .5f),
                new Vector2(-54, -24), new Vector2(86, 68));

            var pageCounter = CreateText("PageCounter", window.transform, "1 / 7", 20, Ink,
                TextAnchor.MiddleLeft, Vector2.zero, Vector2.zero, new Vector2(126, 37), new Vector2(120, 34), FontStyle.Bold);
            var indicators = new Image[7];
            var indicatorSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            for (var i = 0; i < indicators.Length; i++)
            {
                var x = (i - 3) * 40;
                indicators[i] = CreateImage("PageIndicator_" + (i + 1), window.transform, indicatorSprite,
                    i == 0 ? Ink : Color.white, new Vector2(.5f, 0), new Vector2(.5f, 0),
                    new Vector2(x, 28), new Vector2(24, 24));
                indicators[i].raycastTarget = false;
            }

            controller.ConfigureSceneReferences(popup, pageRoots, indicators, pageCounter, previousButton,
                nextButton, close, galleryButtons, galleryImage, galleryCaption,
                new[] { illustrationSprites[1], illustrationSprites[2], illustrationSprites[3] },
                new[] { "캐릭터마다 다른 고유 스킬을 사용해요.", "술래가 되면 술래 전용 스킬로 바뀌어요.", "아이템 상자에서 얻은 소모성 아이템을 사용해요." });

            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Tutorial popup was saved into MultiplayerLobby.unity.");
        }

        private static void PrepareSprites()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            for (var i = 1; i <= 5; i++)
            {
                var path = ImageFolder + "/t" + i + ".png";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) continue;
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = 4096;
                importer.SaveAndReimport();
            }
        }

        private static GameObject CreatePage(Transform parent, string objectName, string title, string body)
        {
            var page = CreateRect(objectName, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            CreateText("PageTitle", page.transform, title, 34, Brown, TextAnchor.MiddleCenter,
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -122), new Vector2(1260, 58), FontStyle.Bold);
            CreateText("PageDescription", page.transform, body, 23, Ink, TextAnchor.MiddleCenter,
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -190), new Vector2(1260, 88));
            return page;
        }

        private static void AddCard(Transform parent, string title, string body, float x, float y, float width,
            float height, Color? background = null)
        {
            var card = CreateImage("StepCard_" + title, parent, null, background ?? Card,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(x, y), new Vector2(width, height));
            card.raycastTarget = false;
            CreateText("StepTitle", card.transform, title, 30, Brown, TextAnchor.MiddleCenter,
                new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -52), new Vector2(width - 36, 90), FontStyle.Bold);
            CreateText("StepBody", card.transform, body, 23, Ink, TextAnchor.MiddleCenter,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -35), new Vector2(width - 48, height - 145));
        }

        private static Image AddIllustration(Transform parent, Sprite sprite, Vector2 size, Vector2 position)
        {
            var image = CreateImage("TutorialIllustration", parent, sprite, Color.white,
                new Vector2(.5f, .5f), new Vector2(.5f, .5f), position, size);
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateImage(string objectName, Transform parent, Sprite sprite, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var gameObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            gameObject.layer = 5;
            gameObject.transform.SetParent(parent, false);
            var rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = gameObject.GetComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = Image.Type.Simple;
            image.preserveAspect = sprite != null;
            return image;
        }

        private static Text CreateText(string objectName, Transform parent, string value, int fontSize, Color color,
            TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size,
            FontStyle style = FontStyle.Normal)
        {
            var gameObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
            gameObject.layer = 5;
            gameObject.transform.SetParent(parent, false);
            var rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            var text = gameObject.GetComponent<Text>();
            text.font = style == FontStyle.Bold ? HeadingFont : BodyFont;
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = color;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(16, fontSize - 6);
            text.resizeTextMaxSize = fontSize;
            text.text = value;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateButton(string objectName, Transform parent, string label, int fontSize,
            Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var image = CreateImage(objectName, parent, null, color, anchorMin, anchorMax, position, size);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color32(255, 243, 215, 255);
            colors.pressedColor = new Color32(221, 172, 105, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = new Color32(150, 141, 127, 140);
            colors.colorMultiplier = 1;
            colors.fadeDuration = .08f;
            button.colors = colors;

            var text = CreateText("Label", image.transform, label, fontSize, Color.white,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            text.rectTransform.offsetMin = Vector2.zero;
            text.rectTransform.offsetMax = Vector2.zero;
            return button;
        }

        private static GameObject CreateRect(string objectName, Transform parent, Vector2 anchorMin,
            Vector2 anchorMax, Vector2 position, Vector2 size)
        {
            var gameObject = new GameObject(objectName, typeof(RectTransform));
            gameObject.layer = 5;
            gameObject.transform.SetParent(parent, false);
            var rect = gameObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return gameObject;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

    }
}
