using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    /// <summary>Client-only lifetime and fade control for a spawned skill VFX instance.</summary>
    public sealed class ClientSkillVfxInstance : MonoBehaviour
    {
        private const float LoopingOneShotLifetimeSeconds = 10f;

        private sealed class FadeTarget
        {
            public Renderer renderer;
            public int materialIndex;
            public int colorProperty;
            public Color baseColor;
            public MaterialPropertyBlock block;
        }

        private static readonly int[] ColorProperties =
        {
            Shader.PropertyToID("_BaseColor"),
            Shader.PropertyToID("_Color"),
            Shader.PropertyToID("_TintColor")
        };

        private readonly List<FadeTarget> fadeTargets = new List<FadeTarget>();
        private ParticleSystem[] particles;
        private Transform followTarget;
        private Vector3 followOffset;
        private Quaternion followRotation;
        private float createdAt;
        private float fadeAt;
        private float expiresAt;
        private float fadeSeconds = 0.8f;
        private bool followWasSet;
        private bool timed;
        private bool fading;
        private bool waitForParticles;

        private void Awake()
        {
            particles = GetComponentsInChildren<ParticleSystem>(true);
            CacheFadeTargets();
        }

        public void Initialize(
            Transform target,
            Vector3 localOffset,
            Quaternion localRotation,
            float durationSeconds,
            float fadeOutSeconds,
            bool releaseWhenParticlesStop)
        {
            createdAt = Time.unscaledTime;
            timed = false;
            fading = false;
            waitForParticles = false;
            followTarget = target;
            followWasSet = target != null;
            followOffset = localOffset;
            followRotation = localRotation;
            fadeSeconds = Mathf.Max(0.05f, fadeOutSeconds);

            if (followTarget != null)
                UpdateFollowPose();

            if (durationSeconds > 0f)
            {
                timed = true;
                float lifetime = Mathf.Max(0.01f, durationSeconds);
                fadeSeconds = Mathf.Min(fadeSeconds, lifetime * 0.4f);
                expiresAt = createdAt + lifetime;
                fadeAt = expiresAt - fadeSeconds;
            }
            else if (releaseWhenParticlesStop)
            {
                // Observe all systems instead of truncating curve-driven or delayed particles
                // with an estimated duration. Looping one-shots retain a bounded fallback.
                waitForParticles = particles != null && particles.Length > 0;
                bool hasLoop = false;
                if (particles != null)
                    for (int index = 0; index < particles.Length; index++)
                        if (particles[index] != null && particles[index].gameObject.activeInHierarchy &&
                            particles[index].main.loop)
                            hasLoop = true;
                if (hasLoop || !waitForParticles)
                {
                    timed = true;
                    expiresAt = createdAt + (hasLoop ? LoopingOneShotLifetimeSeconds : fadeSeconds + 0.05f);
                    fadeAt = expiresAt - fadeSeconds;
                }
            }

            ApplyFade(1f);
        }

        public void FadeNow()
        {
            followTarget = null;
            if (fading)
                return;

            followWasSet = false;
            timed = false;
            fadeAt = Time.unscaledTime;
            expiresAt = fadeAt + fadeSeconds;
            BeginFade();
            fading = true;
        }

        private void Update()
        {
            float now = Time.unscaledTime;

            if (followTarget != null)
                UpdateFollowPose();
            else if (followWasSet && !fading)
                FadeNow();

            if (timed && !fading && now >= fadeAt)
            {
                BeginFade();
                fading = true;
            }

            if (waitForParticles && !fading && now > createdAt)
            {
                bool alive = false;
                for (int index = 0; index < particles.Length; index++)
                    if (particles[index] != null && particles[index].IsAlive(true))
                    {
                        alive = true;
                        break;
                    }
                if (!alive)
                {
                    Destroy(gameObject);
                    return;
                }
            }

            float fadeOut = fading
                ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((now - fadeAt) / Mathf.Max(0.001f, expiresAt - fadeAt)))
                : 1f;
            ApplyFade(fadeOut);

            if ((timed || fading) && now >= expiresAt)
            {
                Destroy(gameObject);
                return;
            }
        }

        private void UpdateFollowPose()
        {
            transform.position = followTarget.TransformPoint(followOffset);
            transform.rotation = followTarget.rotation * followRotation;
        }

        private void BeginFade()
        {
            if (particles == null)
                return;

            for (int index = 0; index < particles.Length; index++)
                if (particles[index] != null)
                    particles[index].Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void CacheFadeTargets()
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                var renderer = renderers[rendererIndex];
                var materials = renderer.sharedMaterials;
                for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
                {
                    var material = materials[materialIndex];
                    if (material == null)
                        continue;

                    int colorProperty = 0;
                    for (int propertyIndex = 0; propertyIndex < ColorProperties.Length; propertyIndex++)
                    {
                        if (!material.HasProperty(ColorProperties[propertyIndex]))
                            continue;

                        colorProperty = ColorProperties[propertyIndex];
                        break;
                    }

                    if (colorProperty == 0)
                        continue;

                    fadeTargets.Add(new FadeTarget
                    {
                        renderer = renderer,
                        materialIndex = materialIndex,
                        colorProperty = colorProperty,
                        baseColor = material.GetColor(colorProperty),
                        block = new MaterialPropertyBlock()
                    });
                }
            }
        }

        private void ApplyFade(float alpha)
        {
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(alpha));

            for (int index = 0; index < fadeTargets.Count; index++)
            {
                var target = fadeTargets[index];
                if (target.renderer == null)
                    continue;

                target.renderer.GetPropertyBlock(target.block, target.materialIndex);
                var color = target.baseColor;
                color.a *= amount;
                target.block.SetColor(target.colorProperty, color);
                target.renderer.SetPropertyBlock(target.block, target.materialIndex);
            }
        }
    }
}
