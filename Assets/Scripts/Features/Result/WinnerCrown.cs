using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival
{
    // Keeps a crown over a winner's head. It is not made a child of the character, so code that walks the
    // character's renderers (rank labels, fading, outlines) never picks the crown up.
    //
    // Where it sits: a child named "CrownAnchor" in the character model wins; its local x scale also scales the
    // crown. Otherwise it is the top of the model's meshes, carried by the head bone of a humanoid.
    [DisallowMultipleComponent]
    public sealed class WinnerCrown : MonoBehaviour
    {
        public const string AnchorName = "CrownAnchor";
        private const string SettingsResource = "CrownSettings";
        private const string OutlineName = "Readability Outline";
        private const float MaxHeadDistance = 2f;

        private CrownSettings settings;
        private Transform character;
        private Transform carrier;
        // The part of the character that turns: the walking model of an in-game player, else the character itself.
        private Transform facingSource;
        private Vector3 pointOnCarrier;
        private Vector3 pointOnCharacter;

        // Null when the crown art is missing; the presentation then goes on without it.
        public static WinnerCrown PlaceOn(Transform character)
        {
            var settings = Resources.Load<CrownSettings>(SettingsResource);
            if (character == null || settings == null || settings.Prefab == null)
            {
                Debug.LogWarning("WinnerCrown: no character or crown settings; no crown is shown.");
                return null;
            }

            var instance = Instantiate(settings.Prefab);
            instance.name = "Winner Crown";
            SceneManager.MoveGameObjectToScene(instance, character.gameObject.scene);
            foreach (var part in instance.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = character.gameObject.layer;
            var crown = instance.AddComponent<WinnerCrown>();
            crown.Bind(character, settings);
            return crown;
        }

        // True while the crown's base is over the given character, not below the top half of it.
        public bool IsAbove(Transform target)
        {
            if (target != character || !TryMeshBounds(target, out var bounds))
                return false;
            var position = transform.position;
            return position.y >= bounds.center.y &&
                Mathf.Abs(position.x - bounds.center.x) <= bounds.extents.x + 0.1f &&
                Mathf.Abs(position.z - bounds.center.z) <= bounds.extents.z + 0.1f;
        }

        private void Bind(Transform target, CrownSettings crownSettings)
        {
            character = target;
            facingSource = target.TryGetComponent<CharacterModelView>(out var modelView) ? modelView.Visual : target;
            settings = crownSettings;
            float scale = settings.Width;
            var anchor = FindAnchor(target);
            if (anchor != null)
            {
                carrier = anchor;
                scale *= anchor.localScale.x;
            }
            else
            {
                var top = target.position + Vector3.up;
                if (TryMeshBounds(target, out var bounds))
                    top = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
                var animator = target.GetComponentInChildren<Animator>();
                var head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
                carrier = head != null ? head : target;
                pointOnCarrier = carrier.InverseTransformPoint(top);
                pointOnCharacter = character.InverseTransformPoint(top);
            }
            transform.localScale = Vector3.one * scale;
            LateUpdate();
        }

        // After the animations have moved the character for this frame.
        private void LateUpdate()
        {
            if (carrier == null)
            {
                Destroy(gameObject);
                return;
            }

            var facing = Quaternion.Euler(0f, facingSource.eulerAngles.y, 0f);
            var point = carrier.TransformPoint(pointOnCarrier);
            // A head bone that the avatar maps wrongly can fly far from the body; the crown then stays on the character.
            if (carrier != character && (point - character.position).sqrMagnitude > MaxHeadDistance * MaxHeadDistance)
                point = character.TransformPoint(pointOnCharacter);
            transform.SetPositionAndRotation(point + facing * settings.Offset,
                facing * Quaternion.Euler(settings.Rotation));
        }

        private static Transform FindAnchor(Transform root)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == AnchorName)
                    return child;
            return null;
        }

        private static bool TryMeshBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                if (renderer is not (MeshRenderer or SkinnedMeshRenderer) || !renderer.enabled ||
                    renderer.name == OutlineName || renderer.TryGetComponent<TextMesh>(out _))
                    continue;
                if (found)
                    bounds.Encapsulate(renderer.bounds);
                else
                    bounds = renderer.bounds;
                found = true;
            }
            return found;
        }
    }
}
