using UnityEngine;

namespace MushroomSurvival
{
    // Stands a display model on a floor line, whatever its pivot is. Uses the mesh bounds, which are also valid
    // while the model is inactive.
    public static class ModelFootAlignment
    {
        public static void StandOn(Transform model, float floorHeight)
        {
            EvaluatePose(model);
            if (!TryGetLowestPoint(model, out var lowest))
                return;
            var position = model.position;
            position.y += floorHeight - lowest;
            model.position = position;
        }

        // Rigged models rest in a different pose than the first frame of their Idle: the skinned bounds follow the bones,
        // so measure after the Animator has put the model in its starting pose.
        public static void EvaluatePose(Transform model)
        {
            var animator = model.GetComponentInChildren<Animator>(true);
            if (animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null)
                animator.Update(0f);
        }

        // Scales the model uniformly so that its meshes are the given height tall.
        public static void FitHeight(Transform model, float height)
        {
            EvaluatePose(model);
            if (TryGetVerticalRange(model, out float lowest, out float highest) && highest > lowest)
                model.localScale *= height / (highest - lowest);
        }

        public static bool TryGetLowestPoint(Transform model, out float lowest) =>
            TryGetVerticalRange(model, out lowest, out _);

        // The world heights of the lowest and highest mesh corner of the model.
        public static bool TryGetVerticalRange(Transform model, out float lowest, out float highest)
        {
            lowest = float.PositiveInfinity;
            highest = float.NegativeInfinity;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null)
                    Encapsulate(filter.transform, filter.sharedMesh.bounds, ref lowest, ref highest);
            foreach (var skinned in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                Encapsulate(skinned.rootBone != null ? skinned.rootBone : skinned.transform, skinned.localBounds,
                    ref lowest, ref highest);
            return !float.IsPositiveInfinity(lowest);
        }

        private static void Encapsulate(Transform space, Bounds bounds, ref float lowest, ref float highest)
        {
            for (int corner = 0; corner < 8; corner++)
            {
                var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f,
                    (corner & 4) == 0 ? -1f : 1f);
                float height = space.TransformPoint(bounds.center + Vector3.Scale(bounds.extents, sign)).y;
                lowest = Mathf.Min(lowest, height);
                highest = Mathf.Max(highest, height);
            }
        }
    }
}
