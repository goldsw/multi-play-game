using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace MushroomSurvival
{
    /// <summary>
    /// Marks the player whose synchronized role is tagger, on every peer including the tagger's own: a bobbing
    /// mushroom above the head, sized from the model bounds, and a pulsing ring on the floor.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SkillCaster))]
    public sealed class MushroomTaggerVisual : NetworkBehaviour
    {
        private const float RingWidth = 0.18f;
        private const float OutlineWidth = 0.07f;
        private static readonly Color RingColor = new(1f, 0.12f, 0.1f, 1f);

        [SerializeField] private GameObject mushroomPrefab;
        [SerializeField, Min(0.1f), Tooltip("Largest side of the mushroom in world units, whatever the model imports as.")]
        private float markerSize = 1.2f;
        [SerializeField, Min(0f), Tooltip("Space between the top of the body and the bottom of the mushroom.")]
        private float headGap = 0.3f;
        [SerializeField, Min(0f)] private float bobHeight = 0.12f;
        [SerializeField, Min(0f), Tooltip("Up and down cycles per second.")]
        private float bobFrequency = 1.2f;
        [SerializeField, Min(0f)] private float swayDegrees = 8f;
        [SerializeField, Min(0.1f)] private float ringRadius = 0.95f;
        [SerializeField, Tooltip("Used only while the model has no texture of its own.")]
        private Color markerColor = new(0.9f, 0.1f, 0.08f, 1f);

        private SkillCaster caster;
        private CharacterStateMachine character;
        private Collider body;
        private Transform marker;
        private Material ringMaterial;
        private Material markerMaterial;
        private SkillRangeView ring;
        private float headHeight;

        private void Awake()
        {
            caster = GetComponent<SkillCaster>();
            character = GetComponent<CharacterStateMachine>();
            body = GetComponent<Collider>();
            if (mushroomPrefab == null)
                mushroomPrefab = Resources.Load<GameObject>("Models/Maps/Mushroom");
        }

        private void LateUpdate()
        {
            if (caster == null || !caster.IsSpawned || !ShouldShow())
            {
                Hide();
                return;
            }

            if (marker == null && !Create())
                return;

            marker.gameObject.SetActive(true);
            float time = Time.time;
            float lift = Mathf.Sin(time * bobFrequency * 2f * Mathf.PI) * bobHeight;
            marker.position = transform.position + Vector3.up * (headHeight + headGap + bobHeight + lift);
            // Upright on screen: the camera looks down steeply, and from above only the cap would show.
            var view = Camera.main != null ? Camera.main.transform.rotation : Quaternion.identity;
            marker.rotation = view * Quaternion.Euler(0f, 0f, Mathf.Sin(time * bobFrequency * Mathf.PI) * swayDegrees);

            var feet = transform.position;
            if (body != null)
                feet.y = body.bounds.min.y;
            float pulse = 1f + 0.08f * Mathf.Sin(time * bobFrequency * 2f * Mathf.PI);
            ring?.ShowCircle(feet + Vector3.up * 0.12f, ringRadius * pulse);
        }

        private bool ShouldShow()
        {
            if (!caster.IsTagger)
                return false;
            if (character == null)
                return true;
            // The marker must not give away a body that is hidden from this peer.
            return !character.IsEliminated &&
                (caster.IsOwner || (character.Effects & CharacterEffects.Invisible) == 0);
        }

        private bool Create()
        {
            if (mushroomPrefab == null)
                return false;

            headHeight = body != null ? body.bounds.max.y - transform.position.y : 0.5f;
            var pivot = new GameObject("Tagger Marker").transform;
            pivot.SetParent(transform, false);
            // The imported root keeps its own rotation and unit scale; only the pivot above it is resized.
            var model = Instantiate(mushroomPrefab, pivot, false).transform;
            if (!TryGetBounds(pivot, out var bounds))
            {
                Destroy(pivot.gameObject);
                mushroomPrefab = null;
                Debug.LogWarning("MushroomTaggerVisual: the mushroom model has no mesh.", this);
                return false;
            }

            float scale = markerSize / Mathf.Max(0.0001f, Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z));
            // The pivot origin is the bottom center of the model, so it stands on the head and sways from there.
            model.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            pivot.localScale = Vector3.one * scale;
            foreach (var renderer in pivot.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (markerMaterial == null && renderer.sharedMaterial != null)
                {
                    markerMaterial = new Material(renderer.sharedMaterial);
                    // A painted model keeps its own colours; the red floor ring still marks the role.
                    if (markerMaterial.GetTexture("_BaseMap") == null)
                        markerMaterial.SetColor("_BaseColor", markerColor);
                }
                if (markerMaterial != null)
                    renderer.sharedMaterial = markerMaterial;
            }
            ReadabilityOutline.Apply(pivot, OutlineWidth);
            marker = pivot;

            var source = Resources.Load<Material>("test_Skills/SkillRange");
            if (source != null)
            {
                ringMaterial = new Material(source);
                ringMaterial.SetColor("_BaseColor", RingColor);
                ring = new SkillRangeView(transform, ringMaterial, "Tagger Ring", RingWidth);
            }
            return true;
        }

        // Mesh bounds of every part, expressed in the space of the given transform.
        private static bool TryGetBounds(Transform space, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (var filter in space.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                    continue;

                var mesh = filter.sharedMesh.bounds;
                var toSpace = space.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var sign = new Vector3((corner & 1) == 0 ? -1f : 1f, (corner & 2) == 0 ? -1f : 1f,
                        (corner & 4) == 0 ? -1f : 1f);
                    var point = toSpace.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, sign));
                    if (found)
                        bounds.Encapsulate(point);
                    else
                        bounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
            }
            return found;
        }

        private void Hide()
        {
            if (marker != null)
                marker.gameObject.SetActive(false);
            ring?.Hide();
        }

        public override void OnDestroy()
        {
            if (markerMaterial != null)
                Destroy(markerMaterial);
            if (ringMaterial != null)
                Destroy(ringMaterial);
            base.OnDestroy();
        }
    }
}
