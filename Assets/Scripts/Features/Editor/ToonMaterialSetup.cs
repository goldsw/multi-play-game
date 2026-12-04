using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.Editor
{
    // The project's toon materials and how each one is outlined. Existing materials only change their shader, so
    // scenes and prefabs keep their references; new ones live in Assets/Art/Toon.
    internal static class ToonMaterialSetup
    {
        public const string Folder = "Assets/Art/Toon";
        public const string ShaderPath = Folder + "/Shaders/ToonLit.shader";
        public const string ResultStepPath = Folder + "/ResultStep.mat";
        public const string ArenaWallPath = Folder + "/ArenaWall.mat";
        public const string FoliagePath = Folder + "/MapFoliage.mat";
        public const string WoodPath = Folder + "/MapWood.mat";
        public const string StonePath = Folder + "/MapStone.mat";
        public const string FlowerPath = Folder + "/MapFlower.mat";
        public const string CubePlayerPath = "Assets/Resources/Models/Characters/CubePlayer.mat";
        public const string ArenaPath = "Assets/Resources/Models/Maps/Arena.mat";
        public static readonly Color ArenaColor = new(0.66f, 0.8f, 0.54f);
        public static readonly Color ResultStepColor = new(0.96f, 0.86f, 0.66f);
        public static readonly Color ArenaWallColor = new(0.9f, 0.76f, 0.54f);
        public static readonly Color BackgroundColor = new(0.76f, 0.89f, 0.96f);

        // New materials of this folder and their flat colour.
        private static readonly (string Path, Color Color)[] OwnMaterials =
        {
            (ResultStepPath, ResultStepColor),
            (ArenaWallPath, ArenaWallColor),
            (FoliagePath, new Color(0.38f, 0.66f, 0.33f)),
            (WoodPath, new Color(0.67f, 0.47f, 0.3f)),
            (StonePath, new Color(0.68f, 0.7f, 0.74f)),
            (FlowerPath, new Color(0.96f, 0.6f, 0.66f)),
        };

        private const string LitName = "Universal Render Pipeline/Lit";
        private const string OutlinePass = "SRPDefaultUnlit";
        private const float ShadowStrength = 0.75f;

        // Folders whose URP Lit materials are map art. Anything added there later is converted by the menu command.
        private static readonly string[] MapFolders =
        {
            "Assets/Resources/Models/Maps", "Assets/Resources/Models/Meterial"
        };

        private readonly struct Style
        {
            public readonly float OutlineWidth;
            public readonly bool Box;
            public readonly float Rim;
            public readonly int Bands;

            public Style(float outlineWidth = 0f, bool box = false, float rim = 0f, int bands = 2)
            {
                OutlineWidth = outlineWidth;
                Box = box;
                Rim = rim;
                Bands = bands;
            }
        }

        private static readonly Style Map = new();
        private static readonly Style CubeCharacter = new(2.5f, box: true, bands: 3);
        private static readonly Style ModelCharacter = new(2.5f, rim: 0.25f);
        private static readonly Style Prop = new(2f, box: true, bands: 3);
        private static readonly Style Block = new(1.5f, box: true, bands: 3);

        private static readonly Dictionary<string, Style> Materials = new()
        {
            { CubePlayerPath, CubeCharacter },
            { "Assets/ClientUI/Models/Dog/DogPreviewMaterial.mat", ModelCharacter },
            { "Assets/Resources/test_Items/ItemBox.mat", Prop },
            { "Assets/Resources/test_Items/ItemBoxLid.mat", Prop },
            { ArenaPath, Map },
            { "Assets/Data/Result/ResultFloor.mat", Map },
            { ResultStepPath, Block },
            { ArenaWallPath, Block },
            { FoliagePath, Map },
            { WoodPath, Map },
            { StonePath, Map },
            { FlowerPath, Map },
        };

        public static Shader ToonShader
        {
            get
            {
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                if (shader == null)
                    throw new System.InvalidOperationException("The toon shader is missing: " + ShaderPath);
                return shader;
            }
        }

        // Loads the material, or creates it with the style registered for its path. Tuned values are kept.
        public static Material LoadOrCreate(string path, Color color)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null)
                return material;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            material = new Material(ToonShader);
            material.SetColor("_BaseColor", color);
            ApplyStyle(material, Materials.TryGetValue(path, out var style) ? style : Map);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // Soft main light shadows and the bright flat backdrop shared by the lobby, match and result scenes. Only
        // untouched defaults (no shadows, skybox backdrop) are replaced.
        public static void ApplySceneLook(Scene scene)
        {
            var roots = scene.GetRootGameObjects();
            foreach (var light in roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)))
            {
                if (light.type != LightType.Directional || light.shadows != LightShadows.None)
                    continue;
                light.shadows = LightShadows.Soft;
                light.shadowStrength = ShadowStrength;
                EditorUtility.SetDirty(light);
            }

            foreach (var camera in roots.SelectMany(root => root.GetComponentsInChildren<Camera>(true)))
            {
                if (!camera.CompareTag("MainCamera") || camera.clearFlags != CameraClearFlags.Skybox)
                    continue;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = BackgroundColor;
                EditorUtility.SetDirty(camera);
            }
        }

        [MenuItem("Tools/Mushroom Survival/Toon/Apply Toon Materials")]
        public static void ApplyAll()
        {
            foreach (var (path, color) in OwnMaterials)
                LoadOrCreate(path, color);
            foreach (var entry in Materials)
                Convert(AssetDatabase.LoadAssetAtPath<Material>(entry.Key), entry.Value);
            foreach (var material in MapMaterials().Where(item => item.shader.name == LitName))
            {
                // Transparent surfaces such as water keep their own look.
                if (!material.HasProperty("_Surface") || material.GetFloat("_Surface") < 0.5f)
                    Convert(material, Map);
            }
            AssetDatabase.SaveAssets();
            ToonMapModelPostprocessor.Reimport();
            Debug.Log("MUSHROOM_TOON_APPLIED");
        }

        [MenuItem("Tools/Mushroom Survival/Toon/Revert To URP Lit")]
        public static void RevertAll()
        {
            var lit = Shader.Find(LitName);
            var toon = ToonShader;
            var targets = Materials.Keys.Select(AssetDatabase.LoadAssetAtPath<Material>).Concat(MapMaterials());
            foreach (var material in targets.Where(item => item != null && item.shader == toon).Distinct().ToArray())
            {
                // Colour and texture use the same property names in both shaders.
                material.shader = lit;
                material.SetShaderPassEnabled(OutlinePass, true);
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("MUSHROOM_TOON_REVERTED");
        }

        private static IEnumerable<Material> MapMaterials()
        {
            var folders = MapFolders.Where(AssetDatabase.IsValidFolder).ToArray();
            return AssetDatabase.FindAssets("t:Material", folders)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.EndsWith(".mat"))
                .Select(AssetDatabase.LoadAssetAtPath<Material>)
                .ToArray();
        }

        // A material that already uses the toon shader keeps whatever the artist tuned.
        private static void Convert(Material material, Style style)
        {
            var toon = ToonShader;
            if (material == null || material.shader == toon)
                return;

            material.shader = toon;
            material.renderQueue = -1;
            ApplyStyle(material, style);
            EditorUtility.SetDirty(material);
        }

        private static void ApplyStyle(Material material, Style style)
        {
            material.SetFloat("_OutlineWidth", style.OutlineWidth);
            material.SetFloat("_OutlineBox", style.Box ? 1f : 0f);
            material.SetFloat("_RimStrength", style.Rim);
            material.SetFloat("_Bands", style.Bands);
            // With three bands the thresholds separate the top, the front and the far side of a box.
            material.SetFloat("_ShadeThreshold", style.Bands > 2 ? 0.05f : 0.1f);
            material.SetFloat("_MidThreshold", 0.65f);
            material.SetShaderPassEnabled(OutlinePass, style.OutlineWidth > 0f);
        }
    }
}
