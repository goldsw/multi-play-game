using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MushroomSurvival
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterStateMachine))]
    public sealed class CharacterVisibility : MonoBehaviour
    {
        private const float DefaultFadeSeconds = 0.5f;
        [SerializeField] private VisibilityEffectDefinition definition;
        [SerializeField, Range(0.05f, 1f), Tooltip("Opacity of an eliminated body, on every peer.")]
        private float eliminatedOpacity = 0.35f;
        [SerializeField, Tooltip("Colour an eliminated body is washed towards.")]
        private Color eliminatedTint = new(0.75f, 0.75f, 0.78f, 1f);
        private readonly List<(Renderer Renderer, Material[] Originals, Material[] Transparent)> materials = new();
        private CharacterStateMachine state;
        private float opacity = 1f;
        private bool ghost;
        private float fadeFrom = 1f;
        private float fadeTo = 1f;
        private double fadeStartedAt;

        public float Opacity => opacity;

        public void Configure(VisibilityEffectDefinition effect) => definition = effect;

        private void Awake()
        {
            state = GetComponent<CharacterStateMachine>();
            Refresh();
        }

        // Picks up renderers added below this object since Awake (the character model joins after the player spawns)
        // and gives them the current fade.
        public void Refresh()
        {
            bool added = false;
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is not (MeshRenderer or SkinnedMeshRenderer) || materials.Exists(entry => entry.Renderer == renderer))
                    continue;
                materials.Add((renderer, renderer.sharedMaterials, null));
                added = true;
            }
            if (added && opacity < 1f)
                ApplyOpacity();
        }

        private void Update()
        {
            bool eliminated = state.IsSpawned && state.IsEliminated;
            bool invisible = definition != null && state.IsSpawned && (state.Effects & CharacterEffects.Invisible) != 0;
            float target = eliminated ? eliminatedOpacity
                : invisible ? (state.IsOwner ? definition.OwnerOpacity : 0f) : 1f;
            double now = Time.unscaledTimeAsDouble;
            if (target != fadeTo || eliminated != ghost)
            {
                ghost = eliminated;
                fadeFrom = opacity;
                fadeTo = target;
                fadeStartedAt = now;
            }
            float fadeSeconds = definition != null ? definition.FadeSeconds : DefaultFadeSeconds;
            float progress = Mathf.Clamp01((float)((now - fadeStartedAt) / Mathf.Max(0.01f, fadeSeconds)));
            float next = Mathf.Lerp(fadeFrom, fadeTo, progress);
            if (next == opacity)
                return;

            opacity = next;
            ApplyOpacity();
        }

        private void ApplyOpacity()
        {
            for (int index = 0; index < materials.Count; index++)
            {
                var (renderer, originals, transparent) = materials[index];
                renderer.forceRenderingOff = opacity <= 0f;
                if (opacity >= 1f)
                {
                    renderer.sharedMaterials = originals;
                    continue;
                }

                if (transparent == null)
                {
                    transparent = new Material[originals.Length];
                    for (int slot = 0; slot < originals.Length; slot++)
                        transparent[slot] = CreateTransparent(originals[slot]);
                    materials[index] = (renderer, originals, transparent);
                }

                for (int slot = 0; slot < transparent.Length; slot++)
                {
                    if (transparent[slot] == null || !transparent[slot].HasProperty("_BaseColor"))
                        continue;

                    var color = originals[slot].GetColor("_BaseColor");
                    if (ghost)
                        color = Color.Lerp(color, eliminatedTint * new Color(1f, 1f, 1f, color.a), 0.65f);
                    color.a *= opacity;
                    transparent[slot].SetColor("_BaseColor", color);
                }
                renderer.sharedMaterials = transparent;
            }
        }

        private static Material CreateTransparent(Material original)
        {
            if (original == null || !original.HasProperty("_BaseColor"))
                return original;

            var material = new Material(original);
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetShaderPassEnabled("ShadowCaster", false);
            return material;
        }

        private void OnDisable()
        {
            ghost = false;
            opacity = fadeFrom = fadeTo = 1f;
            ApplyOpacity();
        }

        private void OnDestroy()
        {
            foreach (var entry in materials)
            {
                if (entry.Transparent == null)
                    continue;
                for (int index = 0; index < entry.Transparent.Length; index++)
                {
                    if (entry.Transparent[index] != entry.Originals[index])
                        Destroy(entry.Transparent[index]);
                }
            }
        }
    }
}
