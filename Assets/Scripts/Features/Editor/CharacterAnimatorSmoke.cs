using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MushroomSurvival
{
    // Batch checks for the character Animator: Humanoid import of the Run clip and the state machine transitions.
    // -executeMethod MushroomSurvival.CharacterAnimatorSmoke.Run   (prints PASS/FAIL lines, exits non-zero on failure)
    // -executeMethod MushroomSurvival.CharacterAnimatorSmoke.Preview -previewDir <dir>   (needs graphics)
    public static class CharacterAnimatorSmoke
    {
        private static int failures;

        public static void Run()
        {
            failures = 0;
            try
            {
                CheckImport();
                CheckBunny();
                foreach (var character in new[] { "Dog", "Cat", "Rabbit", "Duck" })
                    CheckStateMachine(character);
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

        private static void CheckImport()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(CharacterAnimatorSetup.RunFbxPath);
            Check(importer.animationType == ModelImporterAnimationType.Human, "Run Forward.fbx imports as Humanoid");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(CharacterAnimatorSetup.RunFbxPath).OfType<Avatar>().FirstOrDefault();
            Check(avatar != null && avatar.isValid && avatar.isHuman, "Humanoid avatar is valid");
            var clip = CharacterAnimatorSetup.LoadRunClip();
            Check(clip != null && clip.name == "Run" && clip.humanMotion && clip.isLooping && clip.length > 0.1f,
                $"Run clip: human motion, looping, {clip?.length:F2}s");
        }

        private static void CheckBunny()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(BunnyAnimatorSetup.FbxPath);
            Check(importer.animationType == ModelImporterAnimationType.Human, "bunny imports as Humanoid");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(BunnyAnimatorSetup.FbxPath).OfType<Avatar>().FirstOrDefault();
            Check(avatar != null && avatar.isValid && avatar.isHuman, "bunny Humanoid avatar is valid");
            var clip = BunnyAnimatorSetup.LoadFastRun();
            Check(clip != null && clip.humanMotion && clip.isLooping, $"bunny Fast Run: human motion, looping, {clip?.length:F2}s");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(BunnyAnimatorSetup.FbxPath);
            var skinned = model.GetComponentsInChildren<SkinnedMeshRenderer>();
            Check(skinned.Length > 0 && skinned.All(renderer => renderer.sharedMaterials.All(
                material => material != null && material.name == "BunnyToon")), "bunny uses the BunnyToon material (" + string.Join(",", skinned.SelectMany(r => r.sharedMaterials).Select(m => m ? m.name : "null")) + ")");
            var rabbit = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
                CharacterAnimatorSetup.Folder + "/Overrides/Rabbit.overrideController");
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            rabbit.GetOverrides(pairs);
            Check(pairs.Any(pair => pair.Key.name == CharacterAnimator.MoveSlot && pair.Value == clip), "Rabbit Move slot = Fast Run");
        }

        private static string StateName(Animator animator) =>
            animator.GetCurrentAnimatorClipInfo(0).Length > 0 ? animator.GetCurrentAnimatorClipInfo(0)[0].clip.name : "<none>";

        private static bool In(Animator animator, string state) => animator.GetCurrentAnimatorStateInfo(0).IsName(state);

        private static void Step(Animator animator, float seconds)
        {
            for (float time = 0f; time < seconds; time += 1f / 30f)
                animator.Update(1f / 30f);
        }

        private static void CheckStateMachine(string character)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterAnimatorSetup.RunFbxPath);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
                $"{CharacterAnimatorSetup.Folder}/Overrides/{character}.overrideController");
            Check(controller != null, $"{character}: override controller exists");
            if (controller == null)
                return;

            var root = Object.Instantiate(model);
            var host = new GameObject("smoke-" + character);
            host.transform.SetParent(null);
            root.transform.SetParent(host.transform);
            var animator = root.GetComponent<Animator>() ?? root.AddComponent<Animator>();
            var driver = host.AddComponent<CharacterAnimator>();
            driver.Bind(animator, controller);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            Step(animator, 0.3f);
            Check(In(animator, "Idle"), $"{character}: starts in Idle");

            driver.SetSpeed(3f);
            Step(animator, 0.5f);
            Check(In(animator, "Move") && (StateName(animator) == "Run" || StateName(animator) == "FastRun"), $"{character}: Speed>0.1 -> Move plays Run ({StateName(animator)})");
            driver.SetSpeed(0f);
            Step(animator, 0.5f);
            Check(In(animator, "Idle"), $"{character}: Speed 0 -> Idle");

            Check(!driver.PlaySkill(null), $"{character}: skill with no clip is skipped");
            Step(animator, 0.3f);
            Check(In(animator, "Idle"), $"{character}: still Idle after empty skill");
            var stand = CharacterAnimatorSetup.LoadRunClip();
            Check(driver.PlaySkill(stand), $"{character}: skill with a clip fires");
            Step(animator, 0.3f);
            Check(In(animator, "Skill") && StateName(animator) == "Run", $"{character}: Skill state plays the skill's clip");
            Step(animator, stand.length + 0.5f);
            Check(In(animator, "Idle"), $"{character}: Skill returns to Idle");

            driver.SetStunned(true);
            Step(animator, 0.3f);
            Check(In(animator, "StatusEffect"), $"{character}: Stunned -> StatusEffect");
            driver.SetStunned(false);
            Step(animator, 0.4f);
            Check(In(animator, "Idle"), $"{character}: Stunned cleared -> Idle");

            driver.SetStunned(true);
            Step(animator, 0.3f);
            driver.SetVictory(true);
            Step(animator, 0.3f);
            Check(In(animator, "Victory"), $"{character}: Victory beats StatusEffect");
            driver.SetEliminated(true);
            Step(animator, 0.3f);
            Check(In(animator, "Eliminated"), $"{character}: Eliminated beats Victory");
            driver.SetStunned(false);
            driver.SetVictory(false);
            Step(animator, 0.3f);
            Check(In(animator, "Eliminated"), $"{character}: Eliminated stays while flagged");
            driver.SetEliminated(false);
            Step(animator, 0.4f);
            Check(In(animator, "Idle"), $"{character}: rematch reset -> Idle");

            Object.DestroyImmediate(host);
        }

        // Renders the rigged bunny running through the real state machine (Rabbit override: Fast Run, or Run Forward).
        public static void Preview()
        {
            string dir = "preview";
            var args = System.Environment.GetCommandLineArgs();
            for (int index = 0; index < args.Length - 1; index++)
                if (args[index] == "-previewDir")
                    dir = args[index + 1];
            Directory.CreateDirectory(dir);

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(BunnyAnimatorSetup.FbxPath);
            var rabbit = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(
                CharacterAnimatorSetup.Folder + "/Overrides/Rabbit.overrideController");
            var runForward = CharacterAnimatorSetup.LoadRunClip();

            var light = new GameObject("light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
            var cameraObject = new GameObject("cam");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.55f, 0.78f, 0.55f);
            camera.fieldOfView = 30f;

            var swap = new AnimatorOverrideController(rabbit.runtimeAnimatorController);
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            swap.GetOverrides(pairs);
            for (int index = 0; index < pairs.Count; index++)
                if (pairs[index].Key.name == CharacterAnimator.MoveSlot)
                    pairs[index] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[index].Key, runForward);
            swap.ApplyOverrides(pairs);

            Render(fbx, rabbit, camera, Path.Combine(dir, "bunny-fast-run.png"), "Fast Run");
            Render(fbx, swap, camera, Path.Combine(dir, "bunny-run-forward.png"), "Run Forward");
            Render(fbx, null, camera, Path.Combine(dir, "bunny-idle-empty.png"), "Idle (empty)");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        private static void Render(GameObject fbx, RuntimeAnimatorController controller, Camera camera, string path, string label)
        {
            var host = new GameObject("bunny-host");
            var model = Object.Instantiate(fbx, host.transform);
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            var driver = host.AddComponent<CharacterAnimator>();
            driver.Bind(animator, controller);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (controller != null)
                animator.Rebind();
            driver.SetSpeed(controller != null ? 4f : 0f);
            Step(animator, 0.5f);
            Debug.Log($"ANIMATOR_PREVIEW {label}: state={(animator.GetCurrentAnimatorClipInfo(0).Length > 0 ? animator.GetCurrentAnimatorClipInfo(0)[0].clip.name : "<none>")}");

            var renderers = model.GetComponentsInChildren<Renderer>();
            var bounds = renderers[0].bounds;
            foreach (var renderer in renderers)
                bounds.Encapsulate(renderer.bounds);
            float height = Mathf.Max(bounds.size.y, 0.1f);
            camera.transform.position = bounds.center + new Vector3(2.2f, 0.15f, 2.6f).normalized * height * 2.2f;
            camera.transform.LookAt(bounds.center);

            const int frames = 6;
            const int width = 400, tall = 500;
            var texture = new Texture2D(width * frames, tall, TextureFormat.RGB24, false);
            for (int frame = 0; frame < frames; frame++)
            {
                Step(animator, controller != null ? 0.12f : 0.05f);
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
            Debug.Log("ANIMATOR_PREVIEW " + Path.GetFullPath(path));
            Object.DestroyImmediate(host);
        }
    }
}
