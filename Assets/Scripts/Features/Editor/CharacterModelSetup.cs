using System.Linq;
using MushroomSurvival.ClientUI;
using MushroomSurvival.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MushroomSurvival
{
    // Wires the rigged character models into the in-game player and the result podium: the player prefab gets a
    // CharacterModelView, and both it and the result director get the menu catalog that picks the model prefab.
    // Idempotent: it only fills blanks, so values an artist linked by hand are kept.
    // Menu: Mushroom Survival/Setup/Character Models.  Batch: -executeMethod MushroomSurvival.CharacterModelSetup.Run
    public static class CharacterModelSetup
    {
        private const string PlayerPrefabPath = "Assets/Prefabs/CubePlayer.prefab";

        [MenuItem("Mushroom Survival/Setup/Character Models")]
        public static void Run()
        {
            var contents = PrefabUtility.LoadPrefabContents(PlayerPrefabPath);
            try
            {
                ConfigurePlayer(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, PlayerPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }

            var scene = EditorSceneManager.OpenScene(ResultSceneSetup.ScenePath, OpenSceneMode.Single);
            foreach (var director in Object.FindObjectsByType<ResultSceneDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                ConfigureDirector(director);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("CharacterModelSetup: done");
        }

        // Adds the model view to a player and fills the catalog and the cube renderer it hides.
        public static void ConfigurePlayer(GameObject player)
        {
            if (!player.TryGetComponent<CharacterModelView>(out var view))
                view = player.AddComponent<CharacterModelView>();
            var serialized = new SerializedObject(view);
            FillBlank(serialized, "catalog", FindCatalog());
            FillBlank(serialized, "placeholder", player.GetComponent<Renderer>());
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void ConfigureDirector(ResultSceneDirector director)
        {
            var serialized = new SerializedObject(director);
            FillBlank(serialized, "menuCatalog", FindCatalog());
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static ClientMenuCatalog FindCatalog() => AssetDatabase.FindAssets("t:ClientMenuCatalog")
            .Select(guid => AssetDatabase.LoadAssetAtPath<ClientMenuCatalog>(AssetDatabase.GUIDToAssetPath(guid)))
            .FirstOrDefault();

        private static void FillBlank(SerializedObject serialized, string name, Object value)
        {
            var property = serialized.FindProperty(name);
            if (property != null && property.objectReferenceValue == null && value != null)
                property.objectReferenceValue = value;
        }
    }
}
