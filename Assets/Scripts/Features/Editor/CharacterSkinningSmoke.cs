using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival
{
    // Screen-less skinning checks for the 8 rigged character prefabs.
    // -executeMethod MushroomSurvival.CharacterSkinningSmoke.Table   (mesh/avatar source, avatar validity, bone counts)
    // -executeMethod MushroomSurvival.CharacterSkinningSmoke.Run     (samples Idle/Move/Victory/StatusEffect, PASS/FAIL table)
    // A collapsed skin shows up as a baked mesh far taller than the rest pose, or as bones far from their bind pose.
    public static class CharacterSkinningSmoke
    {
        // Baked mesh height may not grow past this many times the rest-pose height in any sampled state.
        private const float MaxHeightRatio = 2.0f;
        // While animating, bones may travel (dance, run) but not further than this many character heights.
        private const float MaxAnimatedBoneOffset = 1.5f;
        private const float MinHeight = 0.3f, MaxHeight = 3f;

        private static readonly string[] States = { "Idle", "Move", "Victory", "StatusEffect", "Eliminated", "Throw" };

        private static string PathOf(Object asset) => asset == null ? "<null>" : AssetDatabase.GetAssetPath(asset);

        private static IEnumerable<string> AllFbx() => CharacterAnimatorSetup.Variants
            .SelectMany(variant => new[] { variant.Mesh, variant.Idle, variant.Move, variant.Victory })
            .Concat(CharacterAnimatorSetup.SharedFbx).Distinct();

        public static void Table()
        {
            var text = new StringBuilder();
            foreach (var variant in CharacterAnimatorSetup.Variants)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
                if (prefab == null)
                {
                    text.AppendLine($"PREFAB {variant.Id}: missing");
                    continue;
                }
                var animator = prefab.GetComponent<Animator>();
                var skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                foreach (var renderer in skinned)
                {
                    string meshPath = PathOf(renderer.sharedMesh);
                    var bones = renderer.bones;
                    text.AppendLine($"PREFAB {variant.Id}: smr={renderer.name} mesh={meshPath} avatar={PathOf(animator?.avatar)} " +
                                    $"avatarValid={animator?.avatar?.isValid} human={animator?.avatar?.isHuman} bones={bones.Length} " +
                                    $"nullBones={bones.Count(bone => bone == null)} root={renderer.rootBone?.name} " +
                                    $"sameSource={meshPath == PathOf(animator?.avatar)} scale={prefab.transform.localScale}");
                }
                var missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab);
                text.AppendLine($"PREFAB {variant.Id}: missingScripts={missing}");
            }
            foreach (var path in AllFbx())
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
                var animator = instance.GetComponent<Animator>();
                var smr = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
                string hips = "?", legs = "?", torso = "?";
                if (animator != null && animator.isHuman)
                {
                    var hip = animator.GetBoneTransform(HumanBodyBones.Hips);
                    var foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                    var head = animator.GetBoneTransform(HumanBodyBones.Head);
                    var arm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                    var hand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    hips = hip.position.ToString("F3");
                    legs = (hip.position - foot.position).magnitude.ToString("F3");
                    torso = (head.position - hip.position).magnitude.ToString("F3");
                    text.AppendLine($"FBXRIG {path}: armSpan={(arm.position - hand.position).magnitude:F3} armDir={(hand.position - arm.position).normalized.ToString("F2")}");
                }
                text.AppendLine($"FBX {path}: type={importer.animationType} avatarSetup={importer.avatarSetup} avatarValid={avatar?.isValid} " +
                                $"human={avatar?.isHuman} optimize={importer.optimizeGameObjects} scale={importer.globalScale} useFileScale={importer.useFileScale} " +
                                $"smr={smr.Length} bones={smr.Sum(item => item.bones.Length)} hips={hips} hipToFoot={legs} hipToHead={torso} " +
                                $"meshHeight={smr.Sum(item => item.bounds.size.y):F3} rootRot={instance.transform.GetChild(0).localEulerAngles}");
                Object.DestroyImmediate(instance);
            }
            Debug.Log(text.ToString());
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        private static Bounds Baked(SkinnedMeshRenderer renderer, Mesh scratch)
        {
            renderer.BakeMesh(scratch);
            var bounds = new Bounds();
            bool first = true;
            var matrix = renderer.transform.localToWorldMatrix;
            foreach (var vertex in scratch.vertices)
            {
                var point = matrix.MultiplyPoint3x4(vertex);
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                else bounds.Encapsulate(point);
            }
            return bounds;
        }

        // Largest distance between each bone's current position and where the bind pose says it should be,
        // measured in the renderer's space (the bind pose maps bone space to mesh space).
        private static float BoneOffset(SkinnedMeshRenderer renderer, Matrix4x4[] restBones)
        {
            var bones = renderer.bones;
            var poses = renderer.sharedMesh.bindposes;
            float max = 0f;
            var toMesh = renderer.transform.worldToLocalMatrix;
            for (int index = 0; index < bones.Length; index++)
            {
                if (bones[index] == null) continue;
                var current = toMesh.MultiplyPoint3x4(bones[index].position);
                var rest = restBones[index].MultiplyPoint3x4(Vector3.zero);
                max = Mathf.Max(max, (current - rest).magnitude);
            }
            return max;
        }

        public static void Run()
        {
            int failures = 0;
            var text = new StringBuilder();
            var scratch = new Mesh();
            text.AppendLine("SKINNING_SMOKE variant | state | restH | bakedH | ratio | boneOffset/H | result");
            foreach (var variant in CharacterAnimatorSetup.Variants)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
                if (prefab == null)
                {
                    text.AppendLine($"FAIL {variant.Id}: missing prefab");
                    failures++;
                    continue;
                }
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(prefab);
                text.AppendLine($"{(missing == 0 ? "PASS" : "FAIL")} {variant.Id}: missing scripts = {missing}");
                if (missing != 0) failures++;

                var host = new GameObject("skinning-" + variant.Id);
                var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host.transform);
                var animator = root.GetComponent<Animator>();
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>();
                foreach (var renderer in renderers) renderer.updateWhenOffscreen = true;

                // Rest pose (before the Animator has written anything).
                var restBounds = Baked(renderers[0], scratch);
                foreach (var renderer in renderers.Skip(1)) restBounds.Encapsulate(Baked(renderer, scratch));
                float restHeight = restBounds.size.y;
                // Bone positions the bind pose expects, in the renderer's space.
                var restMatrices = renderers.Select(renderer => renderer.sharedMesh.bindposes.Select(pose => pose.inverse).ToArray()).ToArray();
                float restOffset = 0f;
                for (int index = 0; index < renderers.Length; index++)
                    restOffset = Mathf.Max(restOffset, BoneOffset(renderers[index], restMatrices[index]));
                // The FBX node pose is the first frame of its animation, so bones legitimately sit off the bind pose at rest:
                // the offset is reported, only the height is judged.
                float humanScale = animator.humanScale;
                bool restOk = restHeight > MinHeight && restHeight < MaxHeight && humanScale > 0.1f && humanScale < 2f;
                text.AppendLine($"{(restOk ? "PASS" : "FAIL")} {variant.Id} | rest | {restHeight:F2} | {restHeight:F2} | 1.00 | {restOffset / restHeight:F3} | " +
                                $"height {MinHeight}-{MaxHeight}, humanScale {humanScale:F2} in 0.1-2");
                if (!restOk) failures++;

                foreach (var state in States)
                {
                    animator.Rebind();
                    animator.Play(state, 0, 0f);
                    float worstRatio = 0f, worstOffset = 0f;
                    for (int frame = 0; frame < 24; frame++)
                    {
                        animator.Update(1f / 12f);
                        var bounds = Baked(renderers[0], scratch);
                        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(Baked(renderer, scratch));
                        worstRatio = Mathf.Max(worstRatio, bounds.size.y / restHeight, Mathf.Max(bounds.size.x, bounds.size.z) / restHeight / 1.5f);
                        for (int index = 0; index < renderers.Length; index++)
                            worstOffset = Mathf.Max(worstOffset, BoneOffset(renderers[index], restMatrices[index]));
                    }
                    bool ok = worstRatio <= MaxHeightRatio && worstOffset / restHeight <= MaxAnimatedBoneOffset;
                    text.AppendLine($"{(ok ? "PASS" : "FAIL")} {variant.Id} | {state} | {restHeight:F2} | {worstRatio * restHeight:F2} | {worstRatio:F2} | {worstOffset / restHeight:F2} | " +
                                    $"ratio <= {MaxHeightRatio}, bone offset <= {MaxAnimatedBoneOffset}");
                    if (!ok) failures++;
                }
                Object.DestroyImmediate(host);
            }
            Object.DestroyImmediate(scratch);
            text.AppendLine(failures == 0 ? "SKINNING_SMOKE PASS" : $"SKINNING_SMOKE FAIL ({failures})");
            Debug.Log(text.ToString());
            if (Application.isBatchMode)
                EditorApplication.Exit(failures == 0 ? 0 : 1);
        }
    }
}
