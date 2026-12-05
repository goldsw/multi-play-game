using System.IO;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival.Editor
{
    // The map models carry no materials of their own and import with the default URP Lit material. This swaps that
    // fallback for the toon material holding their texture at import without touching the models' .meta files, so a material remapped there
    // by an artist still wins.
    internal sealed class ToonMapModelPostprocessor : AssetPostprocessor
    {
        private const string ModelFolder = "Assets/Resources/Models/Maps";
        private const string FallbackPrefix = "Packages/com.unity.render-pipelines.universal/";

        public override uint GetVersion() => 2;

        public static void Reimport()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelFolder }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelFolder + "/"))
                return;
            var materialPath = MaterialFor(Path.GetFileNameWithoutExtension(assetPath));

            context.DependsOnArtifact(materialPath);
            var toon = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (toon == null)
                return;

            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                {
                    if (materials[index] == null ||
                        AssetDatabase.GetAssetPath(materials[index]).StartsWith(FallbackPrefix))
                        materials[index] = toon;
                }
                renderer.sharedMaterials = materials;
            }
        }

        // The ground has its own painting; every other model is unwrapped on the shared prop atlas.
        private static string MaterialFor(string model) =>
            model == "Map" ? ToonMaterialSetup.MapGroundPath : ToonMaterialSetup.MapPropsPath;
    }
}
