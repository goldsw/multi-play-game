using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI.Editor
{
    /// <summary>
    /// Puts the designer's art from Assets/Art/UI on the client menu in MultiplayerLobby. It runs after the layout
    /// setup and is safe to run again.
    /// </summary>
    public static class ClientUiArtSkin
    {
        private const string LobbyScenePath = "Assets/Scenes/MultiplayerLobby.unity";
        private const string Folder = "Assets/Art/UI/";
        private static readonly Color Ink = new(0.13f, 0.13f, 0.11f);
        internal static readonly Color Brown = new(0.36f, 0.2f, 0.07f);
        private static readonly Color Cream = new(1f, 0.96f, 0.86f);

        [MenuItem("Tools/Client UI/Apply UI Art")]
        public static void Run()
        {
            var lobby = SceneManager.GetSceneByPath(LobbyScenePath);
            if (!lobby.IsValid() || !lobby.isLoaded)
                lobby = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            Apply(lobby);
            EditorSceneManager.MarkSceneDirty(lobby);
            if (!EditorSceneManager.SaveScene(lobby))
                throw new System.InvalidOperationException("Unity could not save MultiplayerLobby.");
            AssetDatabase.SaveAssets();
            Debug.Log("CLIENT_UI_ART_READY");
        }

        internal static void Apply(Scene lobby)
        {
            var menu = lobby.GetRootGameObjects()
                .Select(root => root.GetComponentInChildren<ClientMenuController>(true))
                .First(component => component != null);
            var serialized = new SerializedObject(menu);
            SkinLobby(Under(lobby, "Page_0_Lobby"));
            SkinShop(Under(lobby, "Page_2_Shop"), serialized);
            SkinSettings(Under(lobby, "Page_3_Settings"), serialized);
            SkinVictoryWindow(Under(lobby, "Page_1_CharacterSelection"));
            ApplySelectionIcons(lobby, serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(menu);
        }

        internal static void ApplySelectionIcons(Scene lobby, SerializedObject menu)
        {
            SkinBadges((ClientMenuCatalog)menu.FindProperty("catalog").objectReferenceValue);
            var characters = menu.FindProperty("characterSlots");
            for (int index = 0; index < characters.arraySize; index++)
            {
                var slot = characters.GetArrayElementAtIndex(index);
                // The icon is what the pointer sees, and a taken or chosen one is not darkened a second time.
                var button = (Button)slot.FindPropertyRelative("button").objectReferenceValue;
                button.targetGraphic = (Image)slot.FindPropertyRelative("badge").objectReferenceValue;
                Tint(button, 0.9f);
                var colors = button.colors;
                colors.disabledColor = Color.white;
                button.colors = colors;
            }
            var page = Under(lobby, "Page_0_Lobby");
            for (int index = 0; index < 4; index++)
                Sliced(Under(page, "SkinCard_" + index).GetComponent<Image>(), "Common/panel_cell", 2f);
        }

        // The default skin's icons stand for the characters themselves. The designer drew one more skin per character,
        // which is the first paid skin of the catalog; skins without art keep their colour swatch and name.
        private static void SkinBadges(ClientMenuCatalog catalog)
        {
            var serialized = new SerializedObject(catalog);
            Badges(serialized, ClientMenuCatalog.DefaultSkinId, "dog", "cat_cream", "rabbit_pink", "duck_white");
            Badges(serialized, "skin_forest", "dog_hood", "cat_dark", "rabbit_purple", "duck_yellow");
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
        }

        private static void Badges(SerializedObject catalog, string skinId, params string[] art)
        {
            var characters = new[]
                { ClientCharacterId.Dog, ClientCharacterId.Cat, ClientCharacterId.Rabbit, ClientCharacterId.Duck };
            var cosmetics = catalog.FindProperty("cosmetics");
            var skin = Enumerable.Range(0, cosmetics.arraySize).Select(cosmetics.GetArrayElementAtIndex)
                .First(entry => entry.FindPropertyRelative("id").stringValue == skinId);
            var badges = skin.FindPropertyRelative("badges");
            badges.arraySize = characters.Length;
            for (int index = 0; index < characters.Length; index++)
            {
                var badge = badges.GetArrayElementAtIndex(index);
                badge.FindPropertyRelative("character").enumValueIndex = (int)characters[index];
                badge.FindPropertyRelative("active").objectReferenceValue = Load("Icons/Badges/badge_" + art[index]);
                badge.FindPropertyRelative("inactive").objectReferenceValue =
                    Load("Icons/Badges/badge_" + art[index] + "_locked");
            }
        }

        private static void SkinLobby(Transform page)
        {
            Panel(Under(page, "CurrencyPanel"), "Common/panel_cell", 80f);
            var coin = Under(page, "CoinIcon");
            Plain(coin.GetComponent<Image>(), "Icons/Menu/coins");
            ((RectTransform)coin).sizeDelta = new Vector2(66f, 66f);

            Badge(Under(page, "Button_Shop"), "Icons/Menu/menu_shop");
            Badge(Under(page, "Icon_Lobby_05"), "Icons/Menu/menu_notice");
            Badge(Under(page, "Button_Settings"), "Icons/Menu/menu_settings");

            Panel(Under(page, "RoomInfoPanel"), "Common/panel_cell", 68f);
            Panel(Under(page, "ChatPreview"), "Common/panel_cell", 76f);
            var message = Under(page, "Button_Message");
            Cell(message, 76f);
            Under(message, "Icon").GetComponent<Image>().color = Brown;

            Pill(Under(page, "Button_Room"), "green");
            Pill(Under(page, "Button_Start"), "red");
            Pill(Under(page, "Button_OpenVictoryMotion"), "yellow");

            var window = Under(page, "RoomSearchWindow");
            Panel(window, "Settings/settings_window", 0f);
            Panel(Under(window, "Input_RoomCode"), "Common/panel_cell", 92f);
            Pill(Under(window, "Button_ConfirmRoomCode"), "green");
            CloseButton(Under(window, "Button_CloseRoomSearch"), 72f);

            for (int index = 0; index < LobbySettings.PlayerCount; index++)
                LocalMark(Under(Under(page, "SlotTag_" + index), "LocalMark"));
        }

        private static void SkinShop(Transform page, SerializedObject menu)
        {
            var panel = Under(page, "ShopPanel");
            Panel(panel, "Shop/shop_window", 0f);
            // The SHOP title art sits at the top centre like the SETTING title; PreserveAspect keeps its proportions.
            var title = Under(panel, "Title_Shop").GetComponent<Image>();
            Plain(title, "Title/title_03");
            title.preserveAspect = true;
            title.raycastTarget = false;
            Under(panel, "Text_ShopCurrency").GetComponent<Text>().color = Brown;
            CloseButton(Under(panel, "Button_×"), 72f);

            // The tabs hang on the window's left edge; their flat side meets it and the icon is part of the art.
            Tab(Under(page, "Button_SkinAndSound"), "Shop/shop_tab_skin_selected", 330f);
            Tab(Under(page, "Button_VictoryMotion"), "Shop/shop_tab_motion_unselected", 218f);
            foreach (var name in new[] { "ShopPreview", "ShopPreviewFrame", "ShopPreviewTitle" })
            {
                var rect = (RectTransform)Under(page, name);
                rect.anchoredPosition = new Vector2(-265f, rect.anchoredPosition.y);
                EditorUtility.SetDirty(rect);
            }

            for (int number = 11; number <= 16; number++)
            {
                var card = Under(panel, "Icon_Shop_" + number);
                Sliced(card.GetComponent<Image>(), "Common/panel_cell", 1.4f);
                card.GetComponent<Image>().color = Color.white;
                Tint(card.GetComponent<Button>(), 0.93f);
                foreach (var text in card.GetComponentsInChildren<Text>(true))
                {
                    text.color = Brown;
                    text.fontStyle = FontStyle.Bold;
                }
            }

            Pill(Under(panel, "Button_Purchase"), "yellow");
            Pill(Under(panel, "Button_Equip"), "green");
            Pill(Under(page, "Button_ShopMessage"), "yellow");
            Pill(Under(page, "Button_ShopLeave"), "red");
            SkinScrollbar(Under(panel, "ShopItemsScrollbar"));

            Sprites(menu, "skin.shopTabSelected",
                Load("Shop/shop_tab_skin_selected"), null, Load("Shop/shop_tab_motion_selected"));
            Sprites(menu, "skin.shopTabNormal",
                Load("Shop/shop_tab_skin_unselected"), null, Load("Shop/shop_tab_motion_unselected"));
            menu.FindProperty("skin.shopCard").colorValue = Color.white;
            menu.FindProperty("skin.shopCardSelected").colorValue = new Color(1f, 0.78f, 0.36f);
            menu.FindProperty("skin.ownedText").colorValue = new Color(0.16f, 0.43f, 0.08f);
            menu.FindProperty("skin.affordableText").colorValue = new Color(0.55f, 0.29f, 0f);
            menu.FindProperty("skin.expensiveText").colorValue = new Color(0.75f, 0.08f, 0.08f);
            menu.FindProperty("skin.purchaseReadyText").colorValue = Color.white;
            menu.FindProperty("skin.purchaseBlockedText").colorValue = Cream;
        }

        private static void SkinScrollbar(Transform bar)
        {
            const float width = 24f;
            var rect = (RectTransform)bar;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            Sliced(bar.GetComponent<Image>(), "Sliders/scroll_track", 64f / width);
            bar.GetComponent<Image>().color = Color.white;
            Overlay(bar, "Outline", "Sliders/scroll_outline", 64f / width).SetAsFirstSibling();
            var handle = bar.GetComponent<Scrollbar>().handleRect;
            Sliced(handle.GetComponent<Image>(), "Sliders/scroll_handle", 62f / (width - 4f));
            handle.GetComponent<Image>().color = Color.white;
            EditorUtility.SetDirty(rect);
        }

        private static void SkinSettings(Transform page, SerializedObject menu)
        {
            Panel(Under(page, "SettingsModal"), "Settings/settings_window", 0f);
            foreach (var text in page.GetComponentsInChildren<Text>(true))
                if (text.GetComponentInParent<Button>(true) == null)
                    text.color = Brown;
            Pill(Under(page, "Button_QuitGame"), "red");
            Pill(Under(page, "Button_Leave_2"), "yellow");

            var sliders = menu.FindProperty("volumeSliders");
            var icons = menu.FindProperty("skin.volumeIcons");
            icons.arraySize = sliders.arraySize;
            for (int index = 0; index < sliders.arraySize; index++)
            {
                var slider = (Slider)sliders.GetArrayElementAtIndex(index).objectReferenceValue;
                if (slider == null)
                    continue;
                SkinSlider(slider);
                var y = ((RectTransform)slider.transform).anchoredPosition.y;
                var icon = Child(page, "VolumeIcon_" + index);
                Place(icon, -285f, y, 56f, 56f);
                var image = icon.GetComponent<Image>();
                Plain(image, "Icons/icon_speaker_on");
                image.raycastTarget = false;
                icons.GetArrayElementAtIndex(index).objectReferenceValue = image;
            }
            menu.FindProperty("skin.speakerOn").objectReferenceValue = Load("Icons/icon_speaker_on");
            menu.FindProperty("skin.speakerOff").objectReferenceValue = Load("Icons/icon_speaker_off");
        }

        private static void SkinSlider(Slider slider)
        {
            const float height = 32f;
            var track = slider.transform.Find("Track").GetComponent<Image>();
            Bar(track, "Sliders/sound_track", height);
            var fill = slider.fillRect.GetComponent<Image>();
            // The slider drives the fill's vertical anchors to its whole height, so the size is a difference to it.
            var sliderHeight = ((RectTransform)slider.transform).sizeDelta.y;
            Sliced(fill, "Sliders/sound_fill", 64f / height);
            fill.color = Color.white;
            fill.rectTransform.sizeDelta = new Vector2(fill.rectTransform.sizeDelta.x, height - sliderHeight);
            EditorUtility.SetDirty(fill.rectTransform);
            var outline = Overlay(slider.transform, "Outline", "Sliders/sound_outline", 64f / height);
            var outlineRect = (RectTransform)outline;
            outlineRect.anchorMin = track.rectTransform.anchorMin;
            outlineRect.anchorMax = track.rectTransform.anchorMax;
            outlineRect.pivot = track.rectTransform.pivot;
            outlineRect.anchoredPosition = track.rectTransform.anchoredPosition;
            outlineRect.sizeDelta = track.rectTransform.sizeDelta;
            var handle = slider.handleRect.GetComponent<Image>();
            Sliced(handle, "Sliders/scroll_handle", 62f / 40f);
            handle.color = Color.white;
            handle.rectTransform.sizeDelta = new Vector2(44f, 8f);
            track.transform.SetSiblingIndex(0);
            slider.fillRect.SetSiblingIndex(1);
            outline.SetSiblingIndex(2);
            slider.handleRect.SetAsLastSibling();
            EditorUtility.SetDirty(slider);
        }

        private static void Bar(Image image, string art, float height)
        {
            Sliced(image, art, 64f / height);
            image.color = Color.white;
            image.rectTransform.sizeDelta = new Vector2(image.rectTransform.sizeDelta.x, height);
            EditorUtility.SetDirty(image.rectTransform);
        }

        private static void SkinVictoryWindow(Transform page)
        {
            var window = Under(page, "VictoryWindow");
            Panel(window, "Settings/settings_window", 0f);
            var close = Under(window, "Button_Close");
            CloseButton(close, 72f);
            for (int index = 0; index < 4; index++)
                Sliced(Under(window, "PoseCard_" + index).GetComponent<Image>(), "Common/panel_cell", 1.6f);
        }

        // A 9-sliced background. A height of zero keeps the border at its drawn size.
        private static void Panel(Transform target, string art, float height)
        {
            var image = target.GetComponent<Image>();
            Sliced(image, art, height > 0f ? Mathf.Max(1f, 160f / height) : 1f);
            image.color = Color.white;
        }

        // The art keeps its own colours at rest and is darkened for hover, press and disabled.
        private static void Tint(Button button, float highlighted)
        {
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Color.white;
            colors.highlightedColor = new Color(highlighted, highlighted, highlighted);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.disabledColor = new Color(0.6f, 0.6f, 0.6f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            EditorUtility.SetDirty(button);
        }

        // A square cell used as a button: the art tinted for hover and press.
        private static void Cell(Transform target, float height)
        {
            Panel(target, "Common/panel_cell", height);
            Tint(target.GetComponent<Button>(), 1f);
        }

        // The art of a round icon button already holds its background and picture.
        private static void Badge(Transform target, string art)
        {
            var image = target.GetComponent<Image>();
            Plain(image, art);
            Tint(target.GetComponent<Button>(), 0.9f);
            var icon = target.Find("Icon");
            if (icon != null)
                icon.gameObject.SetActive(false);
        }

        // The pill buttons come in pairs: the bright one at rest, the dim one while pressed or disabled.
        private static void Pill(Transform target, string colour)
        {
            var rest = Load("Buttons/play_" + colour);
            var dim = Load("Buttons/play_" + colour + "_dim");
            var rect = (RectTransform)target;
            var image = target.GetComponent<Image>();
            Sliced(image, "Buttons/play_" + colour, rest.rect.height * 100f / rest.pixelsPerUnit / rect.sizeDelta.y);
            image.color = Color.white;
            image.raycastTarget = true;
            var button = target.GetComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.SpriteSwap;
            button.spriteState = new SpriteState { pressedSprite = dim, disabledSprite = dim };
            foreach (var label in target.GetComponentsInChildren<Text>(true))
            {
                label.color = Color.white;
                label.fontStyle = FontStyle.Bold;
                var edge = label.GetComponent<Outline>();
                if (edge == null)
                    edge = label.gameObject.AddComponent<Outline>();
                edge.effectColor = new Color(0.2f, 0.08f, 0f, 0.8f);
                edge.effectDistance = new Vector2(2f, -2f);
                // The lower lip of the art is part of its height, so the face sits a little above the middle.
                label.rectTransform.anchoredPosition = new Vector2(0f, rect.sizeDelta.y * 0.04f);
                EditorUtility.SetDirty(label);
            }
            EditorUtility.SetDirty(button);
        }

        private static void CloseButton(Transform target, float size)
        {
            ((RectTransform)target).sizeDelta = new Vector2(size, size);
            Badge(target, "Icons/Menu/button_close_red");
            foreach (var label in target.GetComponentsInChildren<Text>(true))
                label.gameObject.SetActive(false);
        }

        private static void Tab(Transform target, string art, float y)
        {
            var rect = (RectTransform)target;
            Place(rect, 113f, y, 148f, 102f);
            var image = target.GetComponent<Image>();
            Plain(image, art);
            var button = target.GetComponent<Button>();
            button.targetGraphic = image;
            Tint(button, 1f);
            foreach (var label in target.GetComponentsInChildren<Text>(true))
                label.gameObject.SetActive(false);
        }

        // The green triangle over the local player's own character points down.
        private static void LocalMark(Transform mark)
        {
            var text = mark.GetComponent<Text>();
            text.text = string.Empty;
            var triangle = Child(mark, "Triangle");
            Place(triangle, 0f, 0f, 48f, 48f);
            triangle.localRotation = Quaternion.Euler(0f, 0f, 180f);
            var image = triangle.GetComponent<Image>();
            Plain(image, "Icons/icon_triangle");
            image.color = ClientLobbyArt.Green;
            image.raycastTarget = false;
            EditorUtility.SetDirty(text);
        }

        private static Transform Overlay(Transform parent, string name, string art, float multiplier)
        {
            var rect = Child(parent, name);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = rect.GetComponent<Image>();
            Sliced(image, art, multiplier);
            image.raycastTarget = false;
            return rect;
        }

        private static void Plain(Image image, string art)
        {
            image.sprite = Load(art);
            image.type = Image.Type.Simple;
            image.color = Color.white;
            EditorUtility.SetDirty(image);
        }

        private static void Sliced(Image image, string art, float multiplier)
        {
            image.sprite = Load(art);
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = multiplier;
            EditorUtility.SetDirty(image);
        }

        private static Sprite Load(string art) =>
            AssetDatabase.LoadAssetAtPath<Sprite>(Folder + art + ".png")
            ?? throw new System.InvalidOperationException("Missing UI art " + art);

        private static RectTransform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null)
                return (RectTransform)existing;
            var created = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            created.layer = parent.gameObject.layer;
            created.transform.SetParent(parent, false);
            return (RectTransform)created.transform;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
            EditorUtility.SetDirty(rect);
        }

        private static void Sprites(SerializedObject target, string property, params Sprite[] sprites)
        {
            var array = target.FindProperty(property);
            array.arraySize = sprites.Length;
            for (int index = 0; index < sprites.Length; index++)
                array.GetArrayElementAtIndex(index).objectReferenceValue = sprites[index];
        }

        private static Transform Under(Scene scene, string name) =>
            ClientLobbyLayoutSetup.Find(scene, name).transform;

        // Several pages have objects of the same name, so the search stays inside one of them.
        private static Transform Under(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(item => item.name == name)
            ?? throw new System.InvalidOperationException(name + " was not found under " + root.name + ".");
    }
}
