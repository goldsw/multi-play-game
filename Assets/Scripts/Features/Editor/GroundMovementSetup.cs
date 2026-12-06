using System.IO;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival.Editor
{
    /// <summary>
    /// Gives the player the movement body of the ground layer (idempotent): a frictionless capsule that does all the
    /// walking collisions, and the <see cref="GroundMovement"/> component with its settings asset. The box collider
    /// stays as the player's oriented box for tag passing, contact impulses and item boxes, but as a trigger: it
    /// takes part in those checks through its bounds and no longer collides with the world.
    /// </summary>
    public static class GroundMovementSetup
    {
        private const string SettingsPath = "Assets/Data/GroundMovementSettings.asset";
        private const string MaterialPath = "Assets/Data/PlayerMovementPhysics.asset";
        // As wide as the player's separation circle (0.4) plus the cast margin, and as tall as the box.
        private const float CapsuleRadius = 0.45f;
        private const float CapsuleHeight = 1f;

        public static GroundMovementSettings LoadOrCreateSettings()
        {
            var settings = AssetDatabase.LoadAssetAtPath<GroundMovementSettings>(SettingsPath);
            if (settings != null)
                return settings;

            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath));
            settings = ScriptableObject.CreateInstance<GroundMovementSettings>();
            AssetDatabase.CreateAsset(settings, SettingsPath);
            return settings;
        }

        public static PhysicsMaterial LoadOrCreateMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(MaterialPath);
            if (material != null)
                return material;

            Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
            material = new PhysicsMaterial("PlayerMovement")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(material, MaterialPath);
            return material;
        }

        public static void ConfigurePlayer(GameObject player)
        {
            if (player.TryGetComponent<BoxCollider>(out var box))
            {
                box.isTrigger = true;
                EditorUtility.SetDirty(box);
            }

            if (!player.TryGetComponent<CapsuleCollider>(out var capsule))
                capsule = player.AddComponent<CapsuleCollider>();
            capsule.isTrigger = false;
            capsule.direction = 1;
            capsule.center = Vector3.zero;
            capsule.radius = CapsuleRadius;
            capsule.height = CapsuleHeight;
            capsule.sharedMaterial = LoadOrCreateMaterial();
            EditorUtility.SetDirty(capsule);

            if (!player.TryGetComponent<GroundMovement>(out var ground))
                ground = player.AddComponent<GroundMovement>();
            ground.Configure(LoadOrCreateSettings());
            EditorUtility.SetDirty(ground);
        }
    }
}
