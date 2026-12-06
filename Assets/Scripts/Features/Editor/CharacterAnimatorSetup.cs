using System.Collections.Generic;
using System.Linq;
using MushroomSurvival.ClientUI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MushroomSurvival
{
    // Sets up the character animation pipeline from the Mixamo FBX files under Assets/Art/Animations:
    //  - imports every FBX as Humanoid (clip names and loop settings)
    //  - builds the shared base controller and one AnimatorOverrideController per character x skin (8)
    //  - builds a rigged preview prefab per character x skin (toon material, Idle controller on its Animator)
    //  - plugs the rigged prefabs into the client menu catalog and the lobby scene, replacing the static OBJ models
    // Idempotent: values that are already linked are kept; only empty ones are filled (legacy static OBJ models are
    // the one thing that gets replaced). Menu: Mushroom Survival/Setup/Character Animators.
    // Batch: -executeMethod MushroomSurvival.CharacterAnimatorSetup.Run
    public static class CharacterAnimatorSetup
    {
        public const string Folder = "Assets/Art/Animations";
        public const string BaseControllerPath = Folder + "/CharacterBase.controller";
        public const string LobbyScenePath = "Assets/Scenes/MultiplayerLobby.unity";
        private const string SlotFolder = Folder + "/Slots";
        private const string OverrideFolder = Folder + "/Overrides";
        private const string ModelFolder = "Assets/ClientUI/Models";
        private const float RigScale = 0.49f;
        private const string StatFolder = Folder + "/Stats";
        private const string SkillFolder = "Assets/Resources/test_Skills";
        // Skills that throw or shoot a projectile play the shared throw clip (dog_Shoot): SK001 dog projectile, SK002 fish projectile.
        private static readonly string[] ThrowSkills = { "SK001", "SK002" };
        public const string StunFbxPath = StatFolder + "/stun.fbx";
        public const string DeathFbxPath = StatFolder + "/dog_Death.fbx";
        public const string ThrowFbxPath = StatFolder + "/dog_Shoot.fbx";
        public const string CrouchFbxPath = StatFolder + "/dog_Crouch.fbx";

        // Clips shared by every character through the Humanoid avatar (made from the dog rig).
        public static readonly string[] SharedFbx = { StunFbxPath, DeathFbxPath, ThrowFbxPath, CrouchFbxPath };

        private static readonly string[] Slots =
        {
            CharacterAnimator.IdleSlot, CharacterAnimator.MoveSlot, CharacterAnimator.SkillSlot,
            CharacterAnimator.StatusEffectSlot, CharacterAnimator.EliminatedSlot, CharacterAnimator.VictorySlot
        };

        // One character wearing one skin. Idle/Move/Victory name the FBX that holds each clip (a clip of the same
        // character's other variant is borrowed through the Humanoid avatar where a variant has no file of its own).
        public sealed class Variant
        {
            public string Character;      // RunnerCharacter name
            public ClientCharacterId MenuId;
            public bool Skin;
            public string ModelDirectory; // Assets/ClientUI/Models/<dir>, also the prefab name prefix
            public string Mesh;           // FBX whose rigged mesh the preview prefab uses
            public string Idle, Move, Victory;

            public string Id => Character + (Skin ? "_Skin" : "");
            public string OverridePath => $"{OverrideFolder}/{Id}.overrideController";
            public string PrefabPath => $"{ModelFolder}/{ModelDirectory}/{ModelDirectory}{(Skin ? "Skin" : "")}Rigged.prefab";
            public string MaterialPath =>
                $"{ModelFolder}/{ModelDirectory}/{ModelDirectory}{(Skin ? "Skin" : "")}PreviewMaterial.mat";
        }

        private static string Fbx(string group, string folder, string file) => $"{Folder}/{group}/{folder}/{file}.fbx";

        public static readonly Variant[] Variants =
        {
            new Variant
            {
                Character = "Rabbit", MenuId = ClientCharacterId.Rabbit, ModelDirectory = "Bunny",
                Mesh = Fbx("Bunnys", "Bunny", "bunny_Standing_Pose"),
                Idle = Fbx("Bunnys", "Bunny", "bunny_Standing_Pose"),
                Move = Fbx("Bunnys", "Bunny", "bunny_Fast_Run"),
                Victory = Fbx("Bunnys", "Bunny", "bunny_Dancing")
            },
            new Variant
            {
                Character = "Rabbit", MenuId = ClientCharacterId.Rabbit, Skin = true, ModelDirectory = "Bunny",
                Mesh = Fbx("Bunnys", "Bunny_Skin", "bunny_skin_Standing_Pose"),
                Idle = Fbx("Bunnys", "Bunny_Skin", "bunny_skin_Standing_Pose"),
                Move = Fbx("Bunnys", "Bunny_Skin", "bunny_skin_Fast_Run"),
                Victory = Fbx("Bunnys", "Bunny_Skin", "bunny_skin_Dancing")
            },
            new Variant
            {
                Character = "Cat", MenuId = ClientCharacterId.Cat, ModelDirectory = "Cat",
                Mesh = Fbx("Cats", "Cat", "cat_Standing_Pose"),
                Idle = Fbx("Cats", "Cat", "cat_Standing_Pose"),
                Move = Fbx("Cats", "Cat", "cat_Fast_Run"),
                Victory = Fbx("Cats", "Cat", "cat_Dancing")
            },
            new Variant
            {
                // All three clips exist for the skin.
                Character = "Cat", MenuId = ClientCharacterId.Cat, Skin = true, ModelDirectory = "Cat",
                Mesh = Fbx("Cats", "Cat_Skin", "cat_skin_Fast_Run"),
                Idle = Fbx("Cats", "Cat_Skin", "cat_skin_Standing_Pose"),
                Move = Fbx("Cats", "Cat_Skin", "cat_skin_Fast_Run"),
                Victory = Fbx("Cats", "Cat_Skin", "cat_skin_Dancing")
            },
            new Variant
            {
                Character = "Dog", MenuId = ClientCharacterId.Dog, ModelDirectory = "Dog",
                Mesh = Fbx("Dogs", "Dog", "dog_Standing_Pose"),
                Idle = Fbx("Dogs", "Dog", "dog_Standing_Pose"),
                Move = Fbx("Dogs", "Dog", "dog_Fast_Run"),
                Victory = Fbx("Dogs", "Dog", "dog_Dancing")
            },
            new Variant
            {
                Character = "Dog", MenuId = ClientCharacterId.Dog, Skin = true, ModelDirectory = "Dog",
                Mesh = Fbx("Dogs", "Dog_Skin", "dog_skin_Standing_Pose"),
                Idle = Fbx("Dogs", "Dog_Skin", "dog_skin_Standing_Pose"),
                Move = Fbx("Dogs", "Dog_Skin", "dog_skin_Fast_Run"),
                Victory = Fbx("Dogs", "Dog_Skin", "dog_skin_Dancing")
            },
            new Variant
            {
                Character = "Duck", MenuId = ClientCharacterId.Duck, ModelDirectory = "Duck",
                Mesh = Fbx("Ducks", "Duck", "duck_Fast_Run"),
                Idle = Fbx("Ducks", "Duck", "duck_Standing_Pose"),
                Move = Fbx("Ducks", "Duck", "duck_Fast_Run"),
                Victory = Fbx("Ducks", "Duck", "duck_Dancing")
            },
            new Variant
            {
                Character = "Duck", MenuId = ClientCharacterId.Duck, Skin = true, ModelDirectory = "Duck",
                Mesh = Fbx("Ducks", "Duck_Skin", "duck_skin_Fast_Run"),
                Idle = Fbx("Ducks", "Duck_Skin", "duck_skin_Standing_Pose"),
                Move = Fbx("Ducks", "Duck_Skin", "duck_skin_Fast_Run"),
                Victory = Fbx("Ducks", "Duck_Skin", "duck_skin_Dancing")
            }
        };

        // Only the FBX import step (avatar scale resync). Batch: -executeMethod MushroomSurvival.CharacterAnimatorSetup.ImportAll
        public static void ImportAll()
        {
            foreach (var path in Variants.SelectMany(variant => new[] { variant.Mesh, variant.Idle, variant.Move, variant.Victory })
                         .Concat(SharedFbx).Distinct())
                ImportFbx(path);
            AssetDatabase.SaveAssets();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        [MenuItem("Mushroom Survival/Setup/Character Animators")]
        public static void Run()
        {
            foreach (var path in Variants.SelectMany(variant => new[] { variant.Mesh, variant.Idle, variant.Move, variant.Victory })
                         .Distinct())
                ImportFbx(path);
            foreach (var path in SharedFbx)
                ImportFbx(path);
            var baseController = BuildBaseController();
            EnsureThrowState(baseController);
            ApplySharedClip(baseController, "StatusEffect", StunFbxPath, CharacterAnimator.StatusEffectSlot);
            ApplySharedClip(baseController, "Eliminated", DeathFbxPath, CharacterAnimator.EliminatedSlot);
            ApplySharedClip(baseController, "Throw", ThrowFbxPath, CharacterAnimator.ThrowSlot);
            foreach (var variant in Variants)
            {
                var controller = BuildOverride(variant, baseController);
                BuildPrefab(variant, controller);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            LinkSkillClips();
            LinkCatalog();
            LinkLobbyScene();
            AssetDatabase.SaveAssets();
            Debug.Log("CharacterAnimatorSetup: done");
        }

        // The clip stored in an FBX (the Mixamo files hold exactly one).
        public static AnimationClip LoadClip(string fbxPath) =>
            AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .FirstOrDefault(clip => !clip.name.StartsWith("__preview__"));

        public static string ClipNameFor(string fbxPath)
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(fbxPath);
            if (file.EndsWith("Standing_Pose")) return "StandingPose";
            if (file.EndsWith("Fast_Run")) return "FastRun";
            if (file.EndsWith("Dancing")) return "Dancing";
            // The shared stun clip is named after the StatusEffect slot, so it is the slot's default clip (see ApplySharedStun).
            if (file == "stun") return CharacterAnimator.StatusEffectSlot;
            // Death and throw are the default clips of the Eliminated and Throw states, named after their slots.
            if (fbxPath == DeathFbxPath) return CharacterAnimator.EliminatedSlot;
            if (fbxPath == ThrowFbxPath) return CharacterAnimator.ThrowSlot;
            return file;
        }

        // Humanoid with an avatar made from the file itself. A file that is already Humanoid with named clips keeps
        // its (possibly hand-tuned) settings.
        private static void ImportFbx(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null)
            {
                Debug.LogError("CharacterAnimatorSetup: missing " + path);
                return;
            }
            // The Mixamo rigs are ~2x taller than the static OBJ models they replace; scale them to the same size.
            if (Mathf.Approximately(importer.globalScale, 1f))
            {
                importer.globalScale = RigScale;
                importer.SaveAndReimport();
            }
            if (importer.animationType == ModelImporterAnimationType.Human && importer.clipAnimations.Length > 0)
            {
                RebuildStaleAvatar(importer);
                return;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;
            importer.importCameras = false;
            importer.importLights = false;
            // The preview prefab brings the toon material; the FBX keeps no materials of its own.
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();

            var clips = importer.defaultClipAnimations;
            if (clips.Length > 0)
            {
                var clip = clips[0];
                clip.name = ClipNameFor(path);
                // Idle, Run and the victory dance are played as loops (the Victory state holds until reset).
                // Death plays once and holds its last frame; the throw plays once inside the Throw state.
                bool once = path == DeathFbxPath || path == ThrowFbxPath;
                clip.loopTime = !once;
                clip.loopPose = !once;
                // The character is moved by its transform, so the pose is baked into place.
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

        // The Humanoid avatar bakes in the import scale it was created at. A file whose avatar was made before RigScale
        // was applied keeps a stale one: its human scale is ~100x too large (44 instead of 0.44), the retargeted bone
        // positions are 100x off and the skinned mesh explodes into spikes. Rebuild such an avatar from the file.
        public const float MaxHumanScale = 2f;

        public static float HumanScaleOf(string fbxPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var instance = Object.Instantiate(model);
            var animator = instance.GetComponent<Animator>();
            float scale = animator != null && animator.avatar != null && animator.avatar.isHuman ? animator.humanScale : -1f;
            Object.DestroyImmediate(instance);
            return scale;
        }

        private static void RebuildStaleAvatar(ModelImporter importer)
        {
            float scale = HumanScaleOf(importer.assetPath);
            if (scale >= 0f && scale <= MaxHumanScale)
                return;
            Debug.Log($"CharacterAnimatorSetup: rebuilding the avatar of {importer.assetPath} (human scale {scale:F2})");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.SaveAndReimport();
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();
        }

        // A state plays a shared clip (stun, death, throw) as its default. The clip carries the slot's name, so each
        // override controller sees it as an (empty) slot: a character-specific clip overrides it later.
        private static void ApplySharedClip(AnimatorController controller, string stateName, string fbxPath, string slot)
        {
            var shared = LoadClip(fbxPath);
            if (shared == null)
            {
                Debug.LogError("CharacterAnimatorSetup: missing " + fbxPath);
                return;
            }
            var target = controller.layers[0].stateMachine.states
                .Select(entry => entry.state).FirstOrDefault(state => state.name == stateName);
            if (target == null || target.motion == shared)
                return;
            var placeholder = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{SlotFolder}/{slot}.anim");
            // Only the empty placeholder is replaced: an authored clip in the base state stays.
            if (target.motion == null || target.motion == placeholder)
            {
                target.motion = shared;
                EditorUtility.SetDirty(controller);
                AssetDatabase.SaveAssets();
            }
        }

        // The Throw state (thrown items) exists next to Skill: its own trigger, same priority and exit behaviour.
        private static void EnsureThrowState(AnimatorController controller)
        {
            var machine = controller.layers[0].stateMachine;
            if (machine.states.Any(entry => entry.state.name == "Throw"))
                return;
            if (controller.parameters.All(parameter => parameter.name != "Throw"))
                controller.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            var throwState = machine.AddState("Throw", new Vector3(300f, Slots.Length * 60f - 100f));
            throwState.writeDefaultValues = true;
            var idle = machine.states.Select(entry => entry.state).First(state => state.name == "Idle");
            AnyTo(machine, throwState, 0.05f, true,
                (AnimatorConditionMode.If, "Throw", 0f), (AnimatorConditionMode.IfNot, "Stunned", 0f),
                (AnimatorConditionMode.IfNot, "Eliminated", 0f), (AnimatorConditionMode.IfNot, "Victory", 0f));
            var exit = throwState.AddTransition(idle);
            exit.hasExitTime = true;
            exit.exitTime = 1f;
            exit.duration = 0.1f;
            EditorUtility.SetDirty(controller);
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

        private static AnimatorOverrideController BuildOverride(Variant variant, AnimatorController baseController)
        {
            EnsureFolder(OverrideFolder);
            var overrideController = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(variant.OverridePath);
            if (overrideController == null)
            {
                overrideController = new AnimatorOverrideController(baseController);
                AssetDatabase.CreateAsset(overrideController, variant.OverridePath);
            }
            else
            {
                overrideController.runtimeAnimatorController = baseController;
            }

            // Fill empty slots only. Skill has no clip (the skill object's clip is swapped in at cast time);
            // StatusEffect and Eliminated fall back to Idle in CharacterAnimator until clips are authored.
            var wanted = new Dictionary<string, AnimationClip>
            {
                { CharacterAnimator.IdleSlot, LoadClip(variant.Idle) },
                { CharacterAnimator.MoveSlot, LoadClip(variant.Move) },
                { CharacterAnimator.VictorySlot, LoadClip(variant.Victory) }
            };
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrideController.GetOverrides(pairs);
            for (int index = 0; index < pairs.Count; index++)
            {
                if (pairs[index].Value == null && wanted.TryGetValue(pairs[index].Key.name, out var clip) && clip != null)
                    pairs[index] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[index].Key, clip);
            }
            overrideController.ApplyOverrides(pairs);
            EditorUtility.SetDirty(overrideController);
            return overrideController;
        }

        // Rigged preview model: the FBX with the toon material and the character's Idle controller on its Animator.
        private static void BuildPrefab(Variant variant, RuntimeAnimatorController controller)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
            if (existing != null)
            {
                var contents = PrefabUtility.LoadPrefabContents(variant.PrefabPath);
                var animator = contents.GetComponent<Animator>();
                if (animator != null && animator.runtimeAnimatorController == null)
                {
                    animator.runtimeAnimatorController = controller;
                    PrefabUtility.SaveAsPrefabAsset(contents, variant.PrefabPath);
                }
                PrefabUtility.UnloadPrefabContents(contents);
                return;
            }

            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(variant.Mesh);
            var material = AssetDatabase.LoadAssetAtPath<Material>(variant.MaterialPath);
            if (fbx == null || material == null)
            {
                Debug.LogError($"CharacterAnimatorSetup: {variant.Id} prefab needs {variant.Mesh} and {variant.MaterialPath}");
                return;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            instance.name = System.IO.Path.GetFileNameWithoutExtension(variant.PrefabPath);
            foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                renderer.sharedMaterials = Enumerable.Repeat(material, renderer.sharedMaterials.Length).ToArray();
            var modelAnimator = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
            modelAnimator.runtimeAnimatorController = controller;
            modelAnimator.applyRootMotion = false;
            modelAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.SaveAsPrefabAsset(instance, variant.PrefabPath);
            Object.DestroyImmediate(instance);
        }

        private static bool IsLegacy(Object model) =>
            model == null || !AssetDatabase.GetAssetPath(model).EndsWith("Rigged.prefab");

        private static Variant VariantFor(ClientCharacterId id, bool skin) =>
            Variants.FirstOrDefault(variant => variant.MenuId == id && variant.Skin == skin);


        // Throwing skills play the shared throw clip in the Skill state; only an empty clip is filled.
        private static void LinkSkillClips()
        {
            var clip = LoadClip(ThrowFbxPath);
            if (clip == null)
                return;
            foreach (var id in ThrowSkills)
            {
                var skill = AssetDatabase.LoadAssetAtPath<SkillDefinition>($"{SkillFolder}/{id}.asset");
                if (skill == null)
                    continue;
                var serialized = new SerializedObject(skill);
                var property = serialized.FindProperty("animationClip");
                if (property.objectReferenceValue != null)
                    continue;
                property.objectReferenceValue = clip;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(skill);
            }
        }

        // Catalog skin models: static OBJ models are swapped for the rigged prefabs, linked values are kept.
        private static void LinkCatalog()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:ClientMenuCatalog"))
            {
                var catalog = AssetDatabase.LoadAssetAtPath<ClientMenuCatalog>(AssetDatabase.GUIDToAssetPath(guid));
                var serialized = new SerializedObject(catalog);
                var cosmetics = serialized.FindProperty("cosmetics");
                for (int index = 0; index < cosmetics.arraySize; index++)
                {
                    var cosmetic = cosmetics.GetArrayElementAtIndex(index);
                    if (cosmetic.FindPropertyRelative("kind").intValue != (int)ClientCosmeticKind.Skin)
                        continue;
                    bool skin = cosmetic.FindPropertyRelative("id").stringValue != ClientMenuCatalog.DefaultSkinId;
                    var bindings = cosmetic.FindPropertyRelative("characterModels");
                    for (int entry = 0; entry < bindings.arraySize; entry++)
                    {
                        var binding = bindings.GetArrayElementAtIndex(entry);
                        var variant = VariantFor((ClientCharacterId)binding.FindPropertyRelative("character").intValue, skin);
                        var model = binding.FindPropertyRelative("modelPrefab");
                        if (variant != null && IsLegacy(model.objectReferenceValue))
                            model.objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
                    }
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(catalog);
            }
        }

        // The lobby slots show each player's character from LobbyPreviewView.characterModelPrefabs (static OBJ models).
        private static void LinkLobbyScene()
        {
            var scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
            bool changed = false;
            foreach (var view in Object.FindObjectsByType<LobbyPreviewView>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var serialized = new SerializedObject(view);
                var models = serialized.FindProperty("characterModelPrefabs");
                for (int index = 0; index < models.arraySize; index++)
                {
                    var current = models.GetArrayElementAtIndex(index).objectReferenceValue;
                    if (current == null || !IsLegacy(current))
                        continue;
                    string path = AssetDatabase.GetAssetPath(current);
                    var variant = Variants.FirstOrDefault(entry => !entry.Skin &&
                        path.StartsWith($"{ModelFolder}/{entry.ModelDirectory}/"));
                    if (variant == null)
                        continue;
                    models.GetArrayElementAtIndex(index).objectReferenceValue =
                        AssetDatabase.LoadAssetAtPath<GameObject>(variant.PrefabPath);
                    changed = true;
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            if (changed)
                EditorSceneManager.SaveScene(scene);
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
