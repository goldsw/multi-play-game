using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival.ClientUI.Editor
{
    /// <summary>
    /// The lobby's colours and its flat sprites. A sprite is drawn into a PNG only when the file is missing, so an
    /// artist can overwrite any of them without the layout setup putting it back.
    /// </summary>
    internal static class ClientLobbyArt
    {
        private const string Folder = "Assets/ClientUI/Sprites/Lobby";
        private const int Size = 128;
        private const float RoundRadius = 63f;

        public static readonly Color Green = Hex(0x7DC421);
        public static readonly Color Red = Hex(0xE8112D);
        public static readonly Color Pink = Hex(0xF4A9B4);
        public static readonly Color White = Color.white;

        public static Sprite Rounded => Sprite("Rounded", RoundRadius, p =>
            White * Fill(RoundBox(p, Vector2.zero, new Vector2(64f, 64f), RoundRadius)));

        // White on transparent, so the Image colour tints it.
        public static Sprite Ring => Sprite("Ring", 0f, p =>
            White * Fill(Mathf.Max(Circle(p, Vector2.zero, 63f), -Circle(p, Vector2.zero, 54f))));

        public static Sprite Coin => Sprite("Coin", 0f, p =>
        {
            var face = Color.Lerp(Hex(0xE89A0C), Hex(0xFFD02E), Fill(Circle(p, Vector2.zero, 48f)));
            face = Color.Lerp(face, Hex(0xE89A0C), Fill(RoundBox(p, Vector2.zero, new Vector2(9f, 28f), 9f)));
            face.a = Fill(Circle(p, Vector2.zero, 60f));
            return face;
        });

        // The icons are white on transparent, so the Image colour tints them.
        public static Sprite Shop => Icon("Shop", p => Mathf.Min(
            RoundBox(p, new Vector2(0f, -14f), new Vector2(44f, 40f), 10f),
            Mathf.Max(Mathf.Abs(Circle(p, new Vector2(0f, 24f), 24f)) - 6f, 24f - p.y)));

        public static Sprite Bell => Icon("Bell", p => Mathf.Min(
            Mathf.Min(
                Mathf.Max(Circle(p, new Vector2(0f, 12f), 34f), 12f - p.y),
                RoundBox(p, new Vector2(0f, -8f), new Vector2(34f, 22f), 2f)),
            Mathf.Min(
                Mathf.Min(RoundBox(p, new Vector2(0f, -31f), new Vector2(48f, 8f), 8f), Circle(p, new Vector2(0f, -48f), 11f)),
                Circle(p, new Vector2(0f, 49f), 9f))));

        public static Sprite Gear => Icon("Gear", p =>
        {
            float teeth = float.MaxValue;
            for (int index = 0; index < 4; index++)
            {
                var turned = (Vector2)(Quaternion.Euler(0f, 0f, index * 45f) * p);
                teeth = Mathf.Min(teeth, RoundBox(turned, Vector2.zero, new Vector2(11f, 56f), 4f));
            }
            return Mathf.Max(Mathf.Min(teeth, Circle(p, Vector2.zero, 42f)), -Circle(p, Vector2.zero, 18f));
        });

        public static Sprite Chat => Icon("Chat", p =>
        {
            float bubble = RoundBox(p, new Vector2(0f, 8f), new Vector2(56f, 42f), 26f);
            float tail = Mathf.Max(Mathf.Max(-36f - p.x, p.x + p.y + 36f), Mathf.Max(-54f - p.y, p.y + 20f));
            float dots = Mathf.Min(Circle(p, new Vector2(-26f, 8f), 8f),
                Mathf.Min(Circle(p, new Vector2(0f, 8f), 8f), Circle(p, new Vector2(26f, 8f), 8f)));
            return Mathf.Max(Mathf.Min(bubble, tail), -dots);
        });

        /// <summary>Gives an image rounded corners of the given radius, in canvas units.</summary>
        public static void Round(Image image, Color color, float radius)
        {
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = RoundRadius / radius;
            image.color = color;
            EditorUtility.SetDirty(image);
        }

        /// <summary>A rounded button whose own colours are exactly the given ones, enabled and disabled.</summary>
        public static void Paint(Button button, Color enabled, Color disabled, float radius)
        {
            var image = button.GetComponent<Image>();
            Round(image, White, radius);
            image.raycastTarget = true;
            button.targetGraphic = image;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = enabled;
            colors.highlightedColor = Color.Lerp(enabled, White, 0.12f);
            colors.pressedColor = Color.Lerp(enabled, Color.black, 0.18f);
            colors.disabledColor = disabled;
            colors.colorMultiplier = 1f;
            button.colors = colors;
            EditorUtility.SetDirty(button);
        }

        private static Sprite Icon(string name, Func<Vector2, float> distance) =>
            Sprite(name, 0f, p => new Color(1f, 1f, 1f, Fill(distance(p))));

        private static Sprite Sprite(string name, float border, Func<Vector2, Color> pixel)
        {
            var path = $"{Folder}/{name}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null)
                return existing;
            if (!File.Exists(path))
            {
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                for (int y = 0; y < Size; y++)
                    for (int x = 0; x < Size; x++)
                        texture.SetPixel(x, y, pixel(new Vector2(x + 0.5f - Size / 2, y + 0.5f - Size / 2)));
                Directory.CreateDirectory(Folder);
                File.WriteAllBytes(path, texture.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(texture);
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spriteBorder = Vector4.one * border;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path)
                ?? throw new InvalidOperationException("Could not import " + path);
        }

        // Signed distances in pixels around the sprite's centre; negative is inside.
        private static float Circle(Vector2 p, Vector2 centre, float radius) => (p - centre).magnitude - radius;

        private static float RoundBox(Vector2 p, Vector2 centre, Vector2 half, float radius)
        {
            var q = new Vector2(Mathf.Abs(p.x - centre.x), Mathf.Abs(p.y - centre.y)) - half + Vector2.one * radius;
            return Vector2.Max(q, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
        }

        private static float Fill(float distance) => Mathf.Clamp01(0.5f - distance);

        private static Color Hex(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
    }
}
