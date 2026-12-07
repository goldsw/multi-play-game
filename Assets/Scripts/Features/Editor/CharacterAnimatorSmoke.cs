using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival
{
    // Batch checks for the character animation setup: Humanoid import of every FBX, the 8 character x skin override
    // controllers and rigged prefabs, and the state machine transitions through the real CharacterAnimator.
    // -executeMethod MushroomSurvival.CharacterAnimatorSmoke.Run   (prints PASS/FAIL lines, exits non-zero on failure)
    // -executeMethod MushroomSurvival.CharacterAnimatorSmoke.Report   (clip lengths, loop seams, mesh sizes)
    // -executeMethod MushroomSurvival.CharacterAnimatorSmoke.Preview -previewDir <dir>   (needs graphics)
    public static class CharacterAnimatorSmoke
    {
        private static int failures;

        private static IEnumerable<string> AllFbx() => CharacterAnimatorSetup.Variants
            .SelectMany(variant => new[] { variant.Mesh, variant.Idle, variant.Move, variant.Victory }).Concat(CharacterAnimatorSetup.SharedFbx).Distinct();

        public static void Run()
        {
            failures = 0;
            try
            {
                foreach (var path in AllFbx())
                    CheckImport(path);
                foreach (var variant in CharacterAnimatorSetup.Variants)
                {
                    CheckVariant(variant);
                    CheckStateMachine(variant);
                    CheckStopTiming(variant);
                }
            }
            catch (System.Exception exception)
            {
                Debug.LogError(exception);
                failures++;
            }
            Debug.Log(failures == 0 ? "ANIMATOR_SMOKE PASS" : $"ANIMATOR_SMOKE FAIL ({failures})");
            if (Application.isBatchMode)
                EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        private static void Check(bool condition, string label)
        {
            Debug.Log($"{(condition ? "PASS" : "FAIL")}: {label}");
            if (!condition)
                failures++;
        }

        private static void CheckImport(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            Check(importer != null && importer.animationType == ModelImporterAnimationType.Human, $"{path} imports as Humanoid");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            Check(avatar != null && avatar.isValid && avatar.isHuman, $"{path}: Humanoid avatar is valid");
            var clip = CharacterAnimatorSetup.LoadClip(path);
            Check(clip != null && clip.humanMotion && clip.isLooping == !(path == CharacterAnimatorSetup.DeathFbxPath || path == CharacterAnimatorSetup.ThrowFbxPath) && clip.length > 0.01f &&
                  clip.name == CharacterAnimatorSetup.ClipNameFor(path),
                $"{path}: clip '{clip?.name}' human motion, loop={clip?.isLooping}, {clip?.length:F2}s");
        }

        private static void CheckVariant(CharacterAnimatorSetup.Variant variant)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(variant.OverridePath);
            Check(controller != null, $"{variant.Id}: override controller exists");
            if (controller == null)
                return;
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            controller.GetOverrides(pairs);
            AnimationClip Slot(string slot) => pairs.First(pair => pair.Key.name == slot).Value;
            foreach (var pair in pairs.Where(pair => pair.Value == null))
                Debug.Log($"EMPTY_SLOT {variant.Id}: {pair.Key.name}");
            Check(Slot(CharacterAnimator.IdleSlot) == CharacterAnimatorSetup.LoadClip(variant.Idle), $"{variant.Id}: Idle slot = {variant.Idle}");
            Check(Slot(CharacterAnimator.MoveSlot) == CharacterAnimatorSetup.LoadClip(variant.Move), $"{variant.Id}: Move slot = {variant.Move}");
            Check(Slot(CharacterAnimator.VictorySlot) == CharacterAnimatorSetup.LoadClip(variant.Victory), $"{variant.Id}: Victory slot = {variant.Victory}");
            Check(CharacterAnimator.TryGetVictoryClip(controller, out var dance) && dance == CharacterAnimatorSetup.LoadClip(variant.Victory), $"{variant.Id}: TryGetVictoryClip returns Dancing");

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
            Check(prefab != null, $"{variant.Id}: rigged prefab {variant.PrefabPath}");
            if (prefab == null)
                return;
            var animator = prefab.GetComponent<Animator>();
            Check(animator != null && animator.runtimeAnimatorController == controller && animator.avatar != null &&
                  animator.avatar.isHuman && !animator.applyRootMotion, $"{variant.Id}: prefab Animator has the Idle controller and a Humanoid avatar");
            var skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skinned.Length > 0 && skinned.All(renderer => renderer.sharedMaterials.Length > 0 && renderer.sharedMaterials.All(
                      material => material != null && material.name.EndsWith("PreviewMaterial"))),
                $"{variant.Id}: prefab uses the toon preview material ({string.Join(",", skinned.SelectMany(r => r.sharedMaterials).Select(m => m ? m.name : "null"))})");
        }

        private static string StateName(Animator animator) =>
            animator.GetCurrentAnimatorClipInfo(0).Length > 0 ? animator.GetCurrentAnimatorClipInfo(0)[0].clip.name : "<none>";

        private static bool In(Animator animator, string state) => animator.GetCurrentAnimatorStateInfo(0).IsName(state);

        private static void Step(Animator animator, float seconds)
        {
            for (float time = 0f; time < seconds; time += 1f / 30f)
                animator.Update(1f / 30f);
        }

        private static void CheckStateMachine(CharacterAnimatorSetup.Variant variant)
        {
            string label = variant.Id;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(variant.OverridePath);
            if (prefab == null || controller == null)
                return;

            var host = new GameObject("smoke-" + label);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host.transform);
            var animator = root.GetComponent<Animator>();
            var driver = host.AddComponent<CharacterAnimator>();
            driver.Bind(animator, controller);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            Step(animator, 0.3f);
            string idleName = CharacterAnimatorSetup.ClipNameFor(variant.Idle);
            string moveName = CharacterAnimatorSetup.ClipNameFor(variant.Move);
            string victoryName = CharacterAnimatorSetup.ClipNameFor(variant.Victory);
            Check(In(animator, "Idle") && StateName(animator) == idleName, $"{label}: starts in Idle playing {idleName} ({StateName(animator)})");

            driver.SetSpeed(3f);
            Step(animator, 0.5f);
            Check(In(animator, "Move") && StateName(animator) == moveName, $"{label}: Speed>0.5 -> Move plays {moveName} ({StateName(animator)})");
            driver.SetSpeed(0f);
            Step(animator, 0.5f);
            Check(In(animator, "Idle"), $"{label}: Speed 0 -> Idle");

            Check(!driver.PlaySkill(null), $"{label}: skill with no clip is skipped");
            Step(animator, 0.3f);
            Check(In(animator, "Idle"), $"{label}: still Idle after empty skill");
            var skillClip = CharacterAnimatorSetup.LoadClip(variant.Victory);
            Check(driver.PlaySkill(skillClip), $"{label}: skill with a clip fires");
            Step(animator, 0.3f);
            Check(In(animator, "Skill") && StateName(animator) == victoryName, $"{label}: Skill state plays the skill's clip");
            Step(animator, skillClip.length + 0.5f);
            Check(In(animator, "Idle"), $"{label}: Skill returns to Idle");

            Check(driver.PlayThrow(), $"{label}: item throw fires");
            Step(animator, 0.3f);
            Check(In(animator, "Throw") && StateName(animator) == CharacterAnimator.ThrowSlot, $"{label}: Throw state plays the shared throw clip ({StateName(animator)})");
            Step(animator, CharacterAnimatorSetup.LoadClip(CharacterAnimatorSetup.ThrowFbxPath).length + 0.5f);
            Check(In(animator, "Idle"), $"{label}: Throw returns to Idle");

            driver.SetStunned(true);
            Step(animator, 0.3f);
            Check(In(animator, "StatusEffect") && StateName(animator) == CharacterAnimator.StatusEffectSlot, $"{label}: Stunned -> StatusEffect plays the shared stun clip ({StateName(animator)})");
            driver.SetStunned(false);
            Step(animator, 0.4f);
            Check(In(animator, "Idle"), $"{label}: Stunned cleared -> Idle");

            driver.SetStunned(true);
            Step(animator, 0.3f);
            driver.SetVictory(true);
            Step(animator, 0.3f);
            Check(In(animator, "Victory") && StateName(animator) == victoryName, $"{label}: Victory beats StatusEffect and plays {victoryName} ({StateName(animator)})");
            driver.SetEliminated(true);
            Step(animator, 0.3f);
            Check(In(animator, "Eliminated") && StateName(animator) == CharacterAnimator.EliminatedSlot, $"{label}: Eliminated beats Victory and plays the shared death clip ({StateName(animator)})");
            Step(animator, 3f);
            var held = animator.GetCurrentAnimatorStateInfo(0);
            Check(In(animator, "Eliminated") && held.normalizedTime > 1f && !animator.GetCurrentAnimatorClipInfo(0)[0].clip.isLooping, $"{label}: death clip does not loop and the pose is held ({held.normalizedTime:F1})");
            driver.SetStunned(false);
            driver.SetVictory(false);
            Step(animator, 0.3f);
            Check(In(animator, "Eliminated"), $"{label}: Eliminated stays while flagged");
            driver.SetEliminated(false);
            Step(animator, 0.4f);
            Check(In(animator, "Idle"), $"{label}: rematch reset -> Idle");

            Object.DestroyImmediate(host);
        }

        // Walking speed 4 m/s at 60 fps: how soon Move starts leaving for Idle, and that small pushes never start Move.
        private static void CheckStopTiming(CharacterAnimatorSetup.Variant variant)
        {
            const float frame = 1f / 60f, walk = 4f, limit = 0.15f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(variant.OverridePath);
            if (prefab == null || controller == null)
                return;

            var host = new GameObject("timing-" + variant.Id);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host.transform);
            var animator = root.GetComponent<Animator>();
            var driver = host.AddComponent<CharacterAnimator>();
            driver.Bind(animator, controller);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();

            void Frame(float speed)
            {
                driver.SetSpeed(speed, frame);
                animator.Update(frame);
            }
            bool Leaving() => In(animator, "Move") && animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName("Idle");
            void Walk()
            {
                for (int index = 0; index < 60; index++)
                    Frame(walk);
            }
            int FramesUntilLeaving(System.Func<float, float> speedAt)
            {
                Walk();
                for (int index = 1; index <= 120; index++)
                {
                    Frame(speedAt(index * frame));
                    if (Leaving())
                        return index;
                }
                return int.MaxValue;
            }

            int step = FramesUntilLeaving(_ => 0f);
            Check(step * frame <= limit, $"{variant.Id}: Speed {walk} -> 0 starts Move->Idle after {step} frames ({step * frame:F3}s, limit {limit}s)");
            // Releasing the input: the body brakes at the movement acceleration (24 m/s^2) instead of stopping at once.
            int braking = FramesUntilLeaving(time => Mathf.Max(0f, walk - 24f * time));
            Debug.Log($"STOP_TIMING {variant.Id}: with braking, Move->Idle starts after {braking} frames ({braking * frame:F3}s)");

            Walk();
            Frame(0f);
            bool left = Leaving();
            for (int index = 0; index < 30; index++)
            {
                Frame(walk);
                left |= !In(animator, "Move") || animator.IsInTransition(0);
            }
            Check(!left, $"{variant.Id}: one stalled frame while walking stays in Move");

            animator.Rebind();
            bool moved = false;
            for (int index = 0; index < 60; index++)
            {
                Frame(0.2f);
                moved |= !In(animator, "Idle") || animator.IsInTransition(0);
            }
            Check(!moved, $"{variant.Id}: Speed 0.2 stays in Idle");

            Object.DestroyImmediate(host);
        }

        // Clip lengths, how far the last pose is from the first one (loop seam) and the model's height.
        public static void Report()
        {
            var text = new StringBuilder();
            foreach (var path in AllFbx())
            {
                var clip = CharacterAnimatorSetup.LoadClip(path);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var instance = Object.Instantiate(model);
                var animator = instance.GetComponent<Animator>();
                var handler = new HumanPoseHandler(animator.avatar, instance.transform);
                var first = new HumanPose();
                var last = new HumanPose();
                var holder = new GameObject("sampler");
                var sampler = Object.Instantiate(model, holder.transform);
                AnimationMode.StartAnimationMode();
                AnimationMode.SampleAnimationClip(sampler, clip, 0f);
                var firstHandler = new HumanPoseHandler(animator.avatar, sampler.transform);
                firstHandler.GetHumanPose(ref first);
                AnimationMode.SampleAnimationClip(sampler, clip, clip.length);
                firstHandler.GetHumanPose(ref last);
                AnimationMode.StopAnimationMode();
                float seam = 0f;
                for (int index = 0; index < first.muscles.Length; index++)
                    seam = Mathf.Max(seam, Mathf.Abs(first.muscles[index] - last.muscles[index]));
                var renderers = instance.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers)
                    bounds.Encapsulate(renderer.bounds);
                text.AppendLine($"CLIP {path} name={clip.name} len={clip.length:F2}s fps={clip.frameRate} loop={clip.isLooping} " +
                                $"seamMaxMuscleDelta={seam:F2} meshHeight={bounds.size.y:F2} size={bounds.size}");
                handler.Dispose();
                firstHandler.Dispose();
                Object.DestroyImmediate(instance);
                Object.DestroyImmediate(holder);
            }
            Debug.Log(text.ToString());
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        // Renders each of the 8 rigged models in Idle, Run and Dancing through the real state machine.
        public static void Preview()
        {
            string dir = "preview";
            var args = System.Environment.GetCommandLineArgs();
            for (int index = 0; index < args.Length - 1; index++)
                if (args[index] == "-previewDir")
                    dir = args[index + 1];
            Directory.CreateDirectory(dir);

            var light = new GameObject("light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var camera = new GameObject("cam").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.78f, 0.55f);
            camera.fieldOfView = 30f;

            foreach (var variant in CharacterAnimatorSetup.Variants)
            {
                foreach (var mode in new[] { "Idle", "Run", "Dance" })
                    Render(variant, mode, camera, Path.Combine(dir, $"{variant.Id}-{mode}.png"));
            }
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        private static void Render(CharacterAnimatorSetup.Variant variant, string mode, Camera camera, string path)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(variant.OverridePath);
            var host = new GameObject("host");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, host.transform);
            var animator = model.GetComponent<Animator>();
            var driver = host.AddComponent<CharacterAnimator>();
            driver.Bind(animator, controller);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            driver.SetSpeed(mode == "Run" ? 4f : 0f);
            driver.SetVictory(mode == "Dance");
            Step(animator, 0.5f);
            Debug.Log($"ANIMATOR_PREVIEW {variant.Id} {mode}: state={StateName(animator)}");

            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            float height = Mathf.Max(bounds.size.y, 0.1f);
            camera.transform.position = bounds.center + new Vector3(0f, 0.1f, 2.6f).normalized * height * 3f;
            camera.transform.LookAt(bounds.center);

            const int frames = 6;
            const int width = 360, tall = 480;
            var texture = new Texture2D(width * frames, tall, TextureFormat.RGB24, false);
            for (int frame = 0; frame < frames; frame++)
            {
                Step(animator, mode == "Dance" ? 0.35f : 0.12f);
                var target = RenderTexture.GetTemporary(width, tall, 24);
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, width, tall), width * frame, 0);
                RenderTexture.active = null;
                camera.targetTexture = null;
                RenderTexture.ReleaseTemporary(target);
            }
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(host);
        }
    }
}
