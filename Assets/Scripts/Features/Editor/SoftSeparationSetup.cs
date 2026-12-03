using System.IO;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival.Editor
{
    /// <summary>Adds the soft separation circles to the player and item box prefabs (idempotent).</summary>
    public static class SoftSeparationSetup
    {
        private const string SettingsPath = "Assets/Data/SoftSeparationSettings.asset";
        private const float PlayerRadius = 0.4f; // the cube OBB has half extent 0.5
        private const float BoxRadius = 0.45f;   // the box body has half extent 0.4

        public static SoftSeparationSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<SoftSeparationSettings>(SettingsPath);
            if (settings != null)
                return settings;

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<SoftSeparationSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        public static void ConfigurePlayer(GameObject player)
        {
            bool added = !player.TryGetComponent<SeparationCircle>(out var circle);
            if (added)
                circle = player.AddComponent<SeparationCircle>();
            var separation = GetOrAdd<SoftSeparation>(player);
            GetOrAdd<ContactImpulseReceiver>(player);
            if (added)
                circle.Configure(PlayerRadius, Vector2.zero);
            separation.Configure(LoadOrCreateSettings());
            EditorUtility.SetDirty(separation);
            player.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeRotation;
        }

        public static void ConfigureBoxPrefab(string prefabPath)
        {
            var contents = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                if (contents.TryGetComponent<SeparationCircle>(out _))
                    return;
                contents.AddComponent<SeparationCircle>().Configure(BoxRadius, Vector2.zero);
                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }


        private static T GetOrAdd<T>(GameObject root) where T : Component =>
            root.TryGetComponent<T>(out var component) ? component : root.AddComponent<T>();
    }
}
