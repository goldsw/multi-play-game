using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.Editor
{
    internal static class ItemSceneSetup
    {
        private const string PrefabFolder = "Assets/Prefabs/Items/";
        private const string AssetFolder = "Assets/Resources/test_Items/";
        private const string IconFolder = AssetFolder + "Icons/";
        private const string AnimationFolder = PrefabFolder + "ItemBoxAnimation/";
        private const string CatalogPath = AssetFolder + "ItemCatalog.asset";
        private const string BoxPrefabPath = PrefabFolder + "ItemBox.prefab";
        private const string BoxRootName = "ItemBoxes";
        private const string CrateModelPath = "Assets/Resources/Models/Maps/Item_Box.fbx";

        // Placed boxes in the InGame map (51 x 35, land at y = 0): one on each bank of the river and one on each of its
        // two bridges. Only x and z count; the height follows the map. Designers may move them afterwards.
        private static readonly Vector3[] BoxPositions =
        {
            new(-13f, 0f, 0f), new(13f, 0f, 0f), new(0f, 0f, -5f), new(0f, 0f, 5.5f)
        };

        public static GameObject[] PreparePrefabs()
        {
            Directory.CreateDirectory(PrefabFolder);
            Directory.CreateDirectory(AssetFolder);
            AssetDatabase.Refresh();

            var catalog = PrepareCatalog();
            PrepareBox(catalog);
            UpgradeBody();
            SoftSeparationSetup.ConfigureBoxPrefab(BoxPrefabPath);

            var bucket = PrepareVisual<ItemWorldObject>("WaterBucket", PrimitiveType.Cylinder,
                new Vector3(0.6f, 0.35f, 0.6f), 0f, new Color(0.15f, 0.7f, 0.93f), moving: true);
            var puddle = PrepareVisual<ItemWorldObject>("WaterPuddle", PrimitiveType.Cylinder,
                new Vector3(0.96f, 0.012f, 0.96f), 0.015f, new Color(0.45f, 0.93f, 1f));
            var apple = PrepareVisual<ItemWorldObject>("AppleProjectile", PrimitiveType.Sphere,
                Vector3.one * 0.65f, 0f, new Color(0.92f, 0.14f, 0.2f), moving: true);
            var banana = PrepareVisual<ItemWorldObject>("BananaPeel", PrimitiveType.Sphere,
                new Vector3(0.8f, 0.25f, 0.58f), 0.12f, new Color(0.98f, 0.84f, 0.12f));
            // Item boxes are placed in the InGame scene, so they are not network prefabs.
            return new[] { bucket, puddle, apple, banana };
        }

        public static void ConfigurePlayer(GameObject player, InputActionAsset actions)
        {
            GetOrAdd<PlayerItemInventory>(player);
            GetOrAdd<ItemInput>(player).Configure(actions);
        }

        public static void ConfigureScene(Scene scene, GameObject composition)
        {
            var arena = MapSceneSetup.FindIn(scene)
                ?? throw new System.InvalidOperationException("The scene has no " + MapSceneSetup.RootName + " object.");
            MapSceneSetup.MarkSurfaces(arena);

            var map = GetOrAdd<ItemMap>(composition);
            map.Configure(MapSceneSetup.GroundOf(arena), 1f, MapSceneSetup.ItemEdgeMargin);
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(composition); // the removed MatchItems
            GetOrAdd<ItemWorld>(composition).Configure(map,
                LoadPrefab<ItemWorldObject>("WaterBucket"), LoadPrefab<ItemWorldObject>("WaterPuddle"),
                LoadPrefab<ItemWorldObject>("AppleProjectile"), LoadPrefab<ItemWorldObject>("BananaPeel"),
                PrepareEffect("AppleStun", 10, MovementEffectKind.Stun, 3f, 1f, EffectReapplication.Refresh),
                PrepareEffect("PuddleSlow", 11, MovementEffectKind.SpeedMultiplier, 5f, 0.5f, EffectReapplication.Independent),
                PrepareEffect("BananaSlip", 12, MovementEffectKind.Slip, ItemWorld.DefaultSlipSeconds,
                    ItemWorld.SlipSpeed, EffectReapplication.Refresh));
            PlaceBoxes(scene);
        }

        // In-scene placed NetworkObjects: NGO spawns them on the host when the InGame scene finishes loading.
        private static void PlaceBoxes(Scene scene)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabPath);
            var root = scene.GetRootGameObjects().FirstOrDefault(item => item.name == BoxRootName);
            if (root == null)
            {
                root = new GameObject(BoxRootName);
                SceneManager.MoveGameObjectToScene(root, scene);
            }

            for (int index = 0; index < BoxPositions.Length; index++)
            {
                var name = "ItemBox " + (index + 1);
                var existing = root.transform.Find(name);
                if (existing != null)
                {
                    existing.position = OnMap(scene, BoxPositions[index]);
                    continue;
                }

                var box = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                box.name = name;
                box.transform.SetParent(root.transform, false);
                box.transform.position = OnMap(scene, BoxPositions[index]);
            }
        }

        private static Vector3 OnMap(Scene scene, Vector3 position)
        {
            var map = MapSceneSetup.FindIn(scene);
            float y = map != null ? MapSceneSetup.SurfaceY(map, position.x, position.z) : position.y;
            return new Vector3(position.x, float.IsNaN(y) ? position.y : y, position.z);
        }

        private static ItemCatalog PrepareCatalog()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(CatalogPath);
            if (catalog != null)
                return catalog;

            Directory.CreateDirectory(IconFolder);
            var kinds = new[] { ItemKind.Water, ItemKind.Apple, ItemKind.Banana };
            var entries = new ItemCatalog.Entry[kinds.Length];
            for (int index = 0; index < kinds.Length; index++)
            {
                var path = IconFolder + kinds[index] + ".png";
                var icon = ItemIcon.Create(kinds[index], readable: true);
                File.WriteAllBytes(path, icon.texture.EncodeToPNG());
                Object.DestroyImmediate(icon.texture);
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.SaveAndReimport();
                entries[index] = new ItemCatalog.Entry
                {
                    kind = kinds[index],
                    sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path),
                    weight = 1f // same odds as the old uniform RollItem
                };
            }

            catalog = ScriptableObject.CreateInstance<ItemCatalog>();
            catalog.Configure(entries);
            AssetDatabase.CreateAsset(catalog, CatalogPath);
            return catalog;
        }

        // Rebuilds the box prefab only when it is missing or still the old pooled box. Art replaces the clips, not this.
        private static void PrepareBox(ItemCatalog catalog)
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(BoxPrefabPath);
            if (existing != null && existing.TryGetComponent<ItemBox>(out _) &&
                existing.TryGetComponent<Animator>(out var boxAnimator) && boxAnimator.runtimeAnimatorController != null)
            {
                UpgradeGachaPanel(catalog);
                return;
            }

            var controller = PrepareBoxAnimation();
            var root = new GameObject("ItemBox", typeof(NetworkObject));
            var contact = root.AddComponent<BoxCollider>();
            contact.isTrigger = true;
            contact.center = new Vector3(0f, 0.5f, 0f);
            contact.size = new Vector3(1.3f, 1f, 1.3f);
            var animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // events must fire even when not rendered
            var box = root.AddComponent<ItemBox>();

            var material = GetMaterial("ItemBox", new Color(0.96f, 0.62f, 0.18f));
            CreateCube("Body", root.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.8f, 0.5f, 0.8f), material);
            var lid = new GameObject("Lid").transform; // pivot on the back edge: the open clip rotates this
            lid.SetParent(root.transform, false);
            lid.localPosition = new Vector3(0f, 0.5f, -0.4f);
            CreateCube("Mesh", lid, new Vector3(0f, 0.06f, 0.4f), new Vector3(0.84f, 0.12f, 0.84f),
                GetMaterial("ItemBoxLid", new Color(0.8f, 0.45f, 0.1f)));

            var anchor = new GameObject("GachaPanelAnchor").transform;
            anchor.SetParent(root.transform, false);
            anchor.localPosition = new Vector3(0f, 1.8f, 0f);
            anchor.gameObject.SetActive(false);
            BuildReelPanel(anchor, catalog);

            var properties = new SerializedObject(box);
            properties.FindProperty("catalog").objectReferenceValue = catalog;
            properties.FindProperty("animator").objectReferenceValue = animator;
            properties.FindProperty("panelAnchor").objectReferenceValue = anchor;
            properties.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, BoxPrefabPath);
            Object.DestroyImmediate(root);
        }

        // The crate art stands in for the placeholder body at the same size. It is a single mesh without a lid of its
        // own, so the flipping Lid stays as it was.
        private static void UpgradeBody()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(CrateModelPath);
            if (model == null)
                throw new System.InvalidOperationException("The item box model is missing: " + CrateModelPath);
            var crate = model.GetComponentInChildren<MeshFilter>();
            var contents = PrefabUtility.LoadPrefabContents(BoxPrefabPath);
            try
            {
                var body = contents.transform.Find("Body");
                if (body == null || body.GetComponent<MeshFilter>().sharedMesh == crate.sharedMesh)
                    return;

                // The model is z up with its pivot on the bottom face.
                var bounds = crate.sharedMesh.bounds;
                var scale = new Vector3(0.8f / bounds.size.x, 0.8f / bounds.size.y, 0.5f / bounds.size.z);
                body.localRotation = crate.transform.rotation;
                body.localScale = scale;
                body.localPosition = new Vector3(0f, -bounds.min.z * scale.z, 0f);
                body.GetComponent<MeshFilter>().sharedMesh = crate.sharedMesh;
                body.GetComponent<Renderer>().sharedMaterial =
                    ToonMaterialSetup.LoadOrCreate(ToonMaterialSetup.ItemCratePath, Color.white);
                var outline = CreateCube("Body Outline", contents.transform, new Vector3(0f, 0.25f, 0f),
                    new Vector3(0.8f, 0.5f, 0.8f), ToonMaterialSetup.LoadOrCreate(
                        ToonMaterialSetup.ItemCrateOutlinePath, Color.white));
                outline.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                PrefabUtility.SaveAsPrefabAsset(contents, BoxPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // Touches only the GachaPanelAnchor subtree so collider/physics edits on the prefab root are left alone.
        private static void UpgradeGachaPanel(ItemCatalog catalog)
        {
            var contents = PrefabUtility.LoadPrefabContents(BoxPrefabPath);
            try
            {
                var anchor = contents.transform.Find("GachaPanelAnchor");
                if (anchor == null || anchor.GetComponentInChildren<ItemGachaReelPanel>(true) != null)
                    return;

                for (int index = anchor.childCount - 1; index >= 0; index--)
                    Object.DestroyImmediate(anchor.GetChild(index).gameObject);
                BuildReelPanel(anchor, catalog);
                PrefabUtility.SaveAsPrefabAsset(contents, BoxPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        // World Space canvas: Backdrop > Viewport (RectMask2D) > Frame + Cell template (cells are pooled at runtime).
        private static void BuildReelPanel(Transform anchor, ItemCatalog catalog)
        {
            var panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Canvas));
            panelObject.transform.SetParent(anchor, false);
            panelObject.transform.localScale = Vector3.one * 0.006f; // 1 canvas pixel = 6 mm: 5 cells ~ 3.4 m
            var canvas = panelObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            ((RectTransform)panelObject.transform).sizeDelta = new Vector2(580f, 130f);

            var backdrop = CreateImage("Backdrop", panelObject.transform, new Color(0.08f, 0.1f, 0.14f, 0.85f));
            backdrop.rectTransform.sizeDelta = new Vector2(580f, 130f);
            var viewport = CreateImage("Viewport", backdrop.transform, new Color(1f, 1f, 1f, 0f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var frame = CreateImage("Frame", viewport.transform, Color.white);

            var cell = CreateImage("Cell", viewport.transform, new Color(0.96f, 0.96f, 0.92f, 1f));
            var icon = CreateImage("Icon", cell.transform, Color.white);
            icon.preserveAspect = true;
            var iconRect = icon.rectTransform;
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(8f, 8f);
            iconRect.offsetMax = new Vector2(-8f, -8f);
            cell.gameObject.SetActive(false);

            var reel = panelObject.AddComponent<ItemGachaReelPanel>();
            var properties = new SerializedObject(reel);
            properties.FindProperty("catalog").objectReferenceValue = catalog;
            properties.FindProperty("viewport").objectReferenceValue = viewport.rectTransform;
            properties.FindProperty("cellTemplate").objectReferenceValue = cell.rectTransform;
            properties.FindProperty("frame").objectReferenceValue = frame;
            properties.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var created = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            created.transform.SetParent(parent, false);
            var image = created.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        // Temporary lid-flip clips. The open clip carries the Animation Event that starts the gacha.
        private static AnimatorController PrepareBoxAnimation()
        {
            Directory.CreateDirectory(AnimationFolder);
            var controllerPath = AnimationFolder + "ItemBox.controller";
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (existing != null)
                return existing;

            var closed = CreateClip("ItemBox_Closed", 0.1f, 0f, 0f, 0f);
            var open = CreateClip("ItemBox_Open", ItemBoxTiming.OpenAnimationSeconds, 0f, -110f, ItemBoxTiming.OpenEventSeconds);
            AnimationUtility.SetAnimationEvents(open, new[]
            {
                new AnimationEvent { time = ItemBoxTiming.OpenEventSeconds, functionName = nameof(ItemBox.OnOpenAnimationEvent) }
            });

            var controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            controller.AddParameter("Open", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var closedState = machine.AddState("Closed");
            closedState.motion = closed;
            var openState = machine.AddState("Open");
            openState.motion = open;
            machine.defaultState = closedState;
            var opening = closedState.AddTransition(openState);
            opening.hasExitTime = false;
            opening.duration = 0f;
            opening.AddCondition(AnimatorConditionMode.If, 0f, "Open");
            var closing = openState.AddTransition(closedState);
            closing.hasExitTime = false;
            closing.duration = 0.25f;
            closing.AddCondition(AnimatorConditionMode.IfNot, 0f, "Open");
            return controller;
        }

        private static AnimationClip CreateClip(string name, float length, float from, float to, float rotateSeconds)
        {
            var clip = new AnimationClip { name = name };
            var curve = new AnimationCurve(new Keyframe(0f, from), new Keyframe(rotateSeconds, to), new Keyframe(length, to));
            AnimationUtility.SetEditorCurve(clip,
                EditorCurveBinding.FloatCurve("Lid", typeof(Transform), "localEulerAnglesRaw.x"), curve);
            AssetDatabase.CreateAsset(clip, AnimationFolder + name + ".anim");
            return clip;
        }

        private static Transform CreateCube(string name, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.name = name;
            cube.transform.SetParent(parent, false);
            cube.transform.localPosition = position;
            cube.transform.localScale = scale;
            cube.GetComponent<Renderer>().sharedMaterial = material;
            return cube.transform;
        }

        private static Material GetMaterial(string name, Color color) =>
            ToonMaterialSetup.LoadOrCreate(AssetFolder + name + ".mat", color);

        private static GameObject PrepareVisual<T>(string name, PrimitiveType shape, Vector3 scale, float height,
            Color color, bool moving = false) where T : Component
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + name + ".prefab");
            if (existing != null)
                return existing;

            var root = new GameObject(name, typeof(NetworkObject));
            if (moving)
            {
                var sync = root.AddComponent<NetworkTransform>();
                sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            }
            root.AddComponent<T>();

            var visual = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.up * height;
            visual.transform.localScale = scale;
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, AssetFolder + name + ".mat");
            visual.GetComponent<Renderer>().sharedMaterial = material;
            return SavePrefab(root);
        }

        private static MovementEffectDefinition PrepareEffect(string name, int id, MovementEffectKind kind,
            float duration, float amount, EffectReapplication reapplication)
        {
            var path = AssetFolder + name + ".asset";
            var effect = AssetDatabase.LoadAssetAtPath<MovementEffectDefinition>(path);
            if (effect != null)
                return effect;

            effect = ScriptableObject.CreateInstance<MovementEffectDefinition>();
            var properties = new SerializedObject(effect);
            properties.FindProperty("effectId").intValue = id;
            properties.FindProperty("kind").enumValueIndex = (int)kind;
            properties.FindProperty("durationSeconds").floatValue = duration;
            properties.FindProperty("amount").floatValue = amount;
            properties.FindProperty("reapplication").enumValueIndex = (int)reapplication;
            properties.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(effect, path);
            return effect;
        }

        private static GameObject SavePrefab(GameObject root)
        {
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + root.name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static T LoadPrefab<T>(string name) where T : Component =>
            AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + name + ".prefab").GetComponent<T>();

        private static T GetOrAdd<T>(GameObject root) where T : Component =>
            root.TryGetComponent<T>(out var component) ? component : root.AddComponent<T>();
    }
}
