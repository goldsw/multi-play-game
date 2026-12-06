using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival
{
    // Imports the Mixamo-rigged bunny as Humanoid, gives it a toon material on the existing bunny texture and plugs
    // its Fast Run clip into the Rabbit override controller. The in-game player stays a cube (model swap is separate).
    // Batch: -executeMethod MushroomSurvival.BunnyAnimatorSetup.Run
    public static class BunnyAnimatorSetup
    {
        public const string FbxPath = "Assets/Art/Characters/Bunny/bunny_low@Fast Run.fbx";
        public const string MaterialPath = "Assets/Art/Characters/Bunny/BunnyToon.mat";
        private const string TexturePath = "Assets/ClientUI/Models/Bunny/bunny.png";
        private const string RabbitOverridePath = CharacterAnimatorSetup.Folder + "/Overrides/Rabbit.overrideController";

        [MenuItem("Mushroom Survival/Setup/Bunny Animator")]
        public static void Run()
        {
            Import();
            BuildMaterial();
            AssignMaterial();
            LinkRabbit();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("BunnyAnimatorSetup: done");
        }

        public static AnimationClip LoadFastRun() =>
            AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>()
                .FirstOrDefault(clip => !clip.name.StartsWith("__preview__"));

        private static void Import()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            var clips = importer.defaultClipAnimations;
            if (clips.Length > 0)
            {
                var clip = clips[0];
                clip.name = "FastRun";
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                importer.clipAnimations = new[] { clip };
            }
            importer.SaveAndReimport();
        }

        private static void BuildMaterial()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Art/Toon/Shaders/ToonLit.shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            // Same look as the other model characters: two bands, a rim light and a 2.5 outline.
            material.shader = shader;
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath));
            material.SetFloat("_OutlineWidth", 2.5f);
            material.SetFloat("_OutlineBox", 0f);
            material.SetFloat("_RimStrength", 0.25f);
            material.SetFloat("_Bands", 2f);
            material.SetFloat("_ShadeThreshold", 0.1f);
            material.SetFloat("_MidThreshold", 0.65f);
            material.SetShaderPassEnabled("SRPDefaultUnlit", true);
            EditorUtility.SetDirty(material);
        }

        // The FBX carries no materials; remap whatever slot names it ends up with onto the toon material.
        private static void AssignMaterial()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            foreach (var entry in importer.GetExternalObjectMap().Keys.ToArray())
                importer.RemoveRemap(entry);
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.SaveAndReimport();

            var names = new HashSet<string> { "Lit", "No Name" };
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Material>())
                names.Add(asset.name);
            Debug.Log("BunnyAnimatorSetup: material slots: " + string.Join(",", names));
            foreach (var name in names)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), name), material);
            importer.SaveAndReimport();
        }

        private static void LinkRabbit()
        {
            var overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(RabbitOverridePath);
            var clip = LoadFastRun();
            if (overrideController == null || clip == null)
            {
                Debug.LogError("BunnyAnimatorSetup: Rabbit override controller or Fast Run clip missing");
                return;
            }
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(pairs);
            for (int index = 0; index < pairs.Count; index++)
                if (pairs[index].Key.name == CharacterAnimator.MoveSlot)
                    pairs[index] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[index].Key, clip);
            overrideController.ApplyOverrides(pairs);
            EditorUtility.SetDirty(overrideController);
        }
    }
}
