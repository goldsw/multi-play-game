using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace MushroomSurvival
{
    // Builds the shared character Animator Controller, one AnimatorOverrideController per runner character and
    // imports the Mixamo Run clip as Humanoid. Idempotent: re-running keeps authored overrides.
    // Menu: Mushroom Survival/Setup/Character Animators. Batch: -executeMethod MushroomSurvival.CharacterAnimatorSetup.Run
    public static class CharacterAnimatorSetup
    {
        public const string Folder = "Assets/Art/Animations";
        public const string RunFbxPath = Folder + "/Run Forward.fbx";
        public const string BaseControllerPath = Folder + "/CharacterBase.controller";
        private const string SlotFolder = Folder + "/Slots";
        private const string OverrideFolder = Folder + "/Overrides";
        private const string CharacterFolder = "Assets/Data/Result";

        private static readonly string[] Slots =
        {
            CharacterAnimator.IdleSlot, CharacterAnimator.MoveSlot, CharacterAnimator.SkillSlot,
            CharacterAnimator.StatusEffectSlot, CharacterAnimator.EliminatedSlot, CharacterAnimator.VictorySlot
        };

        // RunnerCharacter names; Character_<name>.asset holds the CharacterDefinition.
        private static readonly string[] Characters = { "Dog", "Cat", "Rabbit", "Duck" };

        [MenuItem("Mushroom Survival/Setup/Character Animators")]
        public static void Run()
        {
            ImportRun();
            var baseController = BuildBaseController();
            var run = LoadRunClip();
            foreach (var character in Characters)
                BuildOverride(character, baseController, run);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("CharacterAnimatorSetup: done");
        }

        public static AnimationClip LoadRunClip() =>
            AssetDatabase.LoadAllAssetsAtPath(RunFbxPath).OfType<AnimationClip>()
                .FirstOrDefault(clip => !clip.name.StartsWith("__preview__"));

        private static void ImportRun()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(RunFbxPath);
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;

            var clips = importer.defaultClipAnimations;
            if (clips.Length > 0)
            {
                var clip = clips[0];
                clip.name = "Run";
                clip.loopTime = true;
                clip.loopPose = true;
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                importer.clipAnimations = new[] { clip };
            }
            importer.SaveAndReimport();
        }

        private static AnimatorController BuildBaseController()
        {
            EnsureFolder(Folder);
            EnsureFolder(SlotFolder);
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(BaseControllerPath);
            if (controller != null)
                return controller;
            controller = AnimatorController.CreateAnimatorControllerAtPath(BaseControllerPath);

            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Skill", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Stunned", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Eliminated", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Victory", AnimatorControllerParameterType.Bool);
            // Legacy ints still written by CharacterAnimator when present.
            controller.AddParameter("CharacterAction", AnimatorControllerParameterType.Int);
            controller.AddParameter("CharacterEffects", AnimatorControllerParameterType.Int);

            var machine = controller.layers[0].stateMachine;
            var states = new Dictionary<string, AnimatorState>();
            for (int index = 0; index < Slots.Length; index++)
            {
                string slot = Slots[index];
                var state = machine.AddState(slot.Substring("Anim_".Length), new Vector3(300f, index * 60f - 100f));
                state.motion = LoadOrCreateSlotClip(slot);
                state.writeDefaultValues = true;
                states[state.name] = state;
            }
            machine.defaultState = states["Idle"];

            var idle = states["Idle"];
            var move = states["Move"];
            var skill = states["Skill"];
            var status = states["StatusEffect"];
            var eliminated = states["Eliminated"];
            var victory = states["Victory"];

            Link(idle, move, 0.1f, (AnimatorConditionMode.Greater, "Speed", 0.1f));
            Link(move, idle, 0.1f, (AnimatorConditionMode.Less, "Speed", 0.1f));

            // Any State, in priority order (first match wins): elimination, victory, status effect, skill.
            AnyTo(machine, eliminated, 0.05f, false,
                (AnimatorConditionMode.If, "Eliminated", 0f));
            AnyTo(machine, victory, 0.1f, false,
                (AnimatorConditionMode.If, "Victory", 0f), (AnimatorConditionMode.IfNot, "Eliminated", 0f));
            AnyTo(machine, status, 0.1f, false,
                (AnimatorConditionMode.If, "Stunned", 0f), (AnimatorConditionMode.IfNot, "Eliminated", 0f),
                (AnimatorConditionMode.IfNot, "Victory", 0f));
            AnyTo(machine, skill, 0.05f, true,
                (AnimatorConditionMode.If, "Skill", 0f), (AnimatorConditionMode.IfNot, "Stunned", 0f),
                (AnimatorConditionMode.IfNot, "Eliminated", 0f), (AnimatorConditionMode.IfNot, "Victory", 0f));

            // Exits back to Idle (Idle then flows into Move while the player is still running).
            Link(eliminated, idle, 0.1f, (AnimatorConditionMode.IfNot, "Eliminated", 0f));
            Link(victory, idle, 0.1f, (AnimatorConditionMode.IfNot, "Victory", 0f));
            Link(status, idle, 0.1f, (AnimatorConditionMode.IfNot, "Stunned", 0f));
            var skillExit = skill.AddTransition(idle);
            skillExit.hasExitTime = true;
            skillExit.exitTime = 1f;
            skillExit.duration = 0.1f;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimationClip LoadOrCreateSlotClip(string slot)
        {
            string path = $"{SlotFolder}/{slot}.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null)
                return clip;
            clip = new AnimationClip { name = slot };
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static void Link(AnimatorState from, AnimatorState to, float duration,
            params (AnimatorConditionMode Mode, string Parameter, float Threshold)[] conditions)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            foreach (var condition in conditions)
                transition.AddCondition(condition.Mode, condition.Threshold, condition.Parameter);
        }

        private static void AnyTo(AnimatorStateMachine machine, AnimatorState to, float duration, bool self,
            params (AnimatorConditionMode Mode, string Parameter, float Threshold)[] conditions)
        {
            var transition = machine.AddAnyStateTransition(to);
            transition.hasExitTime = false;
            transition.duration = duration;
            transition.canTransitionToSelf = self;
            foreach (var condition in conditions)
                transition.AddCondition(condition.Mode, condition.Threshold, condition.Parameter);
        }

        private static void BuildOverride(string character, AnimatorController baseController, AnimationClip run)
        {
            EnsureFolder(OverrideFolder);
            string path = $"{OverrideFolder}/{character}.overrideController";
            var overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
            if (overrideController == null)
            {
                overrideController = new AnimatorOverrideController(baseController);
                AssetDatabase.CreateAsset(overrideController, path);
            }
            else
            {
                overrideController.runtimeAnimatorController = baseController;
            }

            // Only the Run slot has art today; every other slot stays empty for the artists to fill per character.
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(pairs);
            for (int index = 0; index < pairs.Count; index++)
            {
                if (pairs[index].Key.name == CharacterAnimator.MoveSlot && run != null)
                    pairs[index] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[index].Key, run);
            }
            overrideController.ApplyOverrides(pairs);
            EditorUtility.SetDirty(overrideController);

            var definition = AssetDatabase.LoadAssetAtPath<CharacterDefinition>($"{CharacterFolder}/Character_{character}.asset");
            if (definition != null)
            {
                var serialized = new SerializedObject(definition);
                serialized.FindProperty("animatorController").objectReferenceValue = overrideController;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
