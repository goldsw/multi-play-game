using System.IO;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival.Editor
{
    // The map models carry no materials of their own and import with the default URP Lit material. This swaps that
    // fallback for a toon material at import without touching the models' .meta files, so a material remapped there
    // by an artist still wins.
    internal sealed class ToonMapModelPostprocessor : AssetPostprocessor
    {
        private const string ModelFolder = "Assets/Resources/Models/Maps";
        private const string FallbackPrefix = "Packages/com.unity.render-pipelines.universal/";

        public override uint GetVersion() => 1;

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
            if (materialPath == null)
                return;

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

        private static string MaterialFor(string model) => model switch
        {
            // The mushroom is the tagger marker; its look is tuned with the match visuals.
            "Mushroom" => null,
            "Tree001" or "Tree002" or "Grass001" or "Grass002" => ToonMaterialSetup.FoliagePath,
            "Tree003" or "Tree004" or "Tree005" or "Item_Box" => ToonMaterialSetup.WoodPath,
            "Stone001" or "Stone002" or "Stone003" => ToonMaterialSetup.StonePath,
            "Flower" => ToonMaterialSetup.FlowerPath,
            _ => ToonMaterialSetup.ArenaPath
        };
    }
}
