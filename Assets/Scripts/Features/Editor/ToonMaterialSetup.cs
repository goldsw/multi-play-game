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
        public const string MapGroundPath = Folder + "/MapGround.mat";
        public const string MapPropsPath = Folder + "/MapProps.mat";
        public const string OuterGroundPath = Folder + "/MapOuterGround.mat";
        public const string ItemCratePath = Folder + "/ItemCrate.mat";
        public const string ItemCrateOutlinePath = Folder + "/ItemCrateOutline.mat";
        private const string GroundTexturePath = "Assets/Resources/Models/Maps/Map_BaseColor.png";
        // The shared atlas the prop models and the crate are unwrapped on.
        private const string PropTexturePath = "Assets/Resources/Models/Maps/Ob_low_DefaultMaterial_BaseColor.png";
        public const string CubePlayerPath = "Assets/Resources/Models/Characters/CubePlayer.mat";
        public const string ArenaPath = "Assets/Resources/Models/Maps_LEGACY/Arena.mat";
        public static readonly Color OuterGroundColor = new(0.62f, 0.82f, 0.28f);
        public static readonly Color ArenaColor = new(0.66f, 0.8f, 0.54f);
        public static readonly Color ResultStepColor = new(0.96f, 0.86f, 0.66f);
        public static readonly Color ArenaWallColor = new(0.9f, 0.76f, 0.54f);
        public static readonly Color BackgroundColor = new(0.76f, 0.89f, 0.96f);

        // New materials of this folder: their colour and, for the map art, the texture it tints.
        private static readonly (string Path, Color Color, string Texture)[] OwnMaterials =
        {
            (ResultStepPath, ResultStepColor, null),
            (ArenaWallPath, ArenaWallColor, null),
            (MapGroundPath, Color.white, GroundTexturePath),
            (MapPropsPath, Color.white, PropTexturePath),
            (OuterGroundPath, OuterGroundColor, null),
            (ItemCratePath, Color.white, PropTexturePath),
            (ItemCrateOutlinePath, Color.white, null),
        };

        private const string LitName = "Universal Render Pipeline/Lit";
        private const string OutlinePass = "SRPDefaultUnlit";
        private const float ShadowStrength = 0.75f;
        private static readonly string[] SurfacePasses = { "UniversalForward", "ShadowCaster", "DepthOnly", "DepthNormals" };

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
            public readonly bool OutlineOnly;

            public Style(float outlineWidth = 0f, bool box = false, float rim = 0f, int bands = 2,
                bool outlineOnly = false)
            {
                OutlineOnly = outlineOnly;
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
        private static readonly Style Crate = new(bands: 3);
        // The crate is a frame with recessed planks, which an inverted hull of its own mesh draws stray lines across.
        // A plain box of the same size draws only this outline around it.
        private static readonly Style CrateOutline = new(2f, box: true, outlineOnly: true);

        private static readonly Dictionary<string, Style> Materials = new()
        {
            { CubePlayerPath, CubeCharacter },
            { "Assets/ClientUI/Models/Dog/DogPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Dog/DogSkinPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Cat/CatPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Cat/CatSkinPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Bunny/BunnyPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Bunny/BunnySkinPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Duck/DuckPreviewMaterial.mat", ModelCharacter },
            { "Assets/ClientUI/Models/Duck/DuckSkinPreviewMaterial.mat", ModelCharacter },
            { "Assets/Resources/test_Items/ItemBox.mat", Prop },
            { "Assets/Resources/test_Items/ItemBoxLid.mat", Prop },
            { ArenaPath, Map },
            { "Assets/Data/Result/ResultFloor.mat", Map },
            { ResultStepPath, Block },
            { ArenaWallPath, Block },
            { MapGroundPath, Map },
            { MapPropsPath, Map },
            { OuterGroundPath, Map },
            { ItemCratePath, Crate },
            { ItemCrateOutlinePath, CrateOutline },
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
            var own = OwnMaterials.FirstOrDefault(item => item.Path == path);
            if (own.Texture != null)
                material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(own.Texture)
                    ?? throw new System.InvalidOperationException("A map texture is missing: " + own.Texture));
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
            foreach (var (path, color, _) in OwnMaterials)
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
                foreach (var pass in SurfacePasses)
                    material.SetShaderPassEnabled(pass, true);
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
            foreach (var pass in SurfacePasses)
                material.SetShaderPassEnabled(pass, !style.OutlineOnly);
            material.SetFloat("_RimStrength", style.Rim);
            material.SetFloat("_Bands", style.Bands);
            // With three bands the thresholds separate the top, the front and the far side of a box.
            material.SetFloat("_ShadeThreshold", style.Bands > 2 ? 0.05f : 0.1f);
            material.SetFloat("_MidThreshold", 0.65f);
            material.SetShaderPassEnabled(OutlinePass, style.OutlineWidth > 0f);
        }
    }
}
