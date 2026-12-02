using UnityEngine;

namespace MushroomSurvival
{
    // Stands a display model on a floor line, whatever its pivot is. Uses the mesh bounds, which are also valid
    // while the model is inactive.
    public static class ModelFootAlignment
    {
        public static void StandOn(Transform model, float floorHeight)
        {
            if (!TryGetLowestPoint(model, out var lowest))
                return;
            var position = model.position;
            position.y += floorHeight - lowest;
            model.position = position;
        }

        public static bool TryGetLowestPoint(Transform model, out float lowest)
        {
            lowest = float.PositiveInfinity;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null)
                    lowest = Mathf.Min(lowest, LowestCorner(filter.transform, filter.sharedMesh.bounds));
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                lowest = Mathf.Min(lowest,
                    LowestCorner(skinned.rootBone != null ? skinned.rootBone : skinned.transform, skinned.localBounds));
            return !float.IsPositiveInfinity(lowest);
        }

        private static float LowestCorner(Transform space, Bounds bounds)
        {
            var lowest = float.PositiveInfinity;
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f,
                    (corner & 4) == 0 ? -1f : 1f);
                lowest = Mathf.Min(lowest, space.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)).y);
            }
            return lowest;
        }
    }
}
