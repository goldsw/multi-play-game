using UnityEngine;
using UnityEngine.Rendering;

namespace MushroomSurvival
{
    /// <summary>
    /// Dark rim around small world objects so they stand out from the arena: a slightly larger copy of every mesh
    /// that draws only its back faces. Presentation only; no colliders are added.
    /// </summary>
    internal static class ReadabilityOutline
    {
        private const string MaterialPath = "test_Items/ItemOutline";
        private const string ObjectName = "Readability Outline";
        private static Material material;

        public static void Apply(Transform root, float width = 0.06f)
        {
            if (material == null)
                material = Resources.Load<Material>(MaterialPath);
            if (material == null)
            {
                Debug.LogWarning("ReadabilityOutline: the outline material is missing.");
                return;
            }

            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = filter.sharedMesh;
                if (mesh == null || filter.name == ObjectName || filter.transform.Find(ObjectName) != null ||
                    !filter.TryGetComponent<MeshRenderer>(out _))
                    continue;

                var lossy = filter.transform.lossyScale;
                var size = mesh.bounds.size;
                var scale = new Vector3(Grow(size.x * Mathf.Abs(lossy.x), width),
                    Grow(size.y * Mathf.Abs(lossy.y), width), Grow(size.z * Mathf.Abs(lossy.z), width));
                var shell = new GameObject(ObjectName, typeof(MeshFilter), typeof(MeshRenderer));
                shell.layer = filter.gameObject.layer;
                shell.transform.SetParent(filter.transform, false);
                shell.transform.localScale = scale;
                // Grows around the middle of the mesh, not around its pivot.
                shell.transform.localPosition = Vector3.Scale(mesh.bounds.center, Vector3.one - scale);
                shell.GetComponent<MeshFilter>().sharedMesh = mesh;

                var renderer = shell.GetComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (int index = 0; index < materials.Length; index++)
                    materials[index] = material;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        // Scale that adds the width on both sides. Thin sides (a flat puddle) grow only in proportion.
        private static float Grow(float worldSize, float width) =>
            worldSize <= 0.0001f ? 1f : 1f + 2f * Mathf.Min(width, worldSize * 0.25f) / worldSize;
    }
}
