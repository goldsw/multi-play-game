using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MushroomSurvival.ClientUI
{
    /// <summary>Owns local presentation instances; never spawns network gameplay objects.</summary>
    public sealed class VfxManager : MonoBehaviour
    {
        public static VfxManager Instance { get; private set; }
        private readonly List<ClientSkillVfxInstance> instances = new List<ClientSkillVfxInstance>();
        public int ActiveCount { get { Prune(); return instances.Count; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        public static VfxManager GetOrCreate()
        {
            if (Instance == null && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                new GameObject(nameof(VfxManager)).AddComponent<VfxManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public ClientSkillVfxInstance Play(SkillVfxPrefabReference settings, Transform target,
            bool followTarget = false, float duration = 0f, float fadeSeconds = 0.35f,
            bool releaseWhenParticlesStop = true)
        {
            if (settings == null || settings.prefab == null || !isActiveAndEnabled)
                return null;
            var localRotation = Quaternion.Euler(settings.localEulerAngles);
            var position = target != null ? target.TransformPoint(settings.localOffset) : settings.localOffset;
            var rotation = target != null ? target.rotation * localRotation : localRotation;
            var instance = Play(settings.prefab, position, rotation, duration, fadeSeconds,
                releaseWhenParticlesStop, settings.scale);
            if (instance != null && followTarget && target != null)
                instance.Initialize(target, settings.localOffset, localRotation, duration, fadeSeconds,
                    releaseWhenParticlesStop);
            return instance;
        }

        public ClientSkillVfxInstance Play(GameObject prefab, Vector3 position, Quaternion rotation,
            float duration = 0f, float fadeSeconds = 0.35f, bool releaseWhenParticlesStop = true,
            float scale = 1f)
        {
            if (prefab == null || !isActiveAndEnabled)
                return null;
            Prune();
            var visual = Instantiate(prefab, position, rotation);
            visual.transform.localScale = prefab.transform.localScale * Mathf.Max(0.01f, scale);
            visual.SetActive(true);
            // Some imported prefabs deliberately disable playOnAwake. The playback API starts
            // each authored active system, leaving intentionally disabled children untouched.
            var particles = visual.GetComponentsInChildren<ParticleSystem>();
            for (int index = 0; index < particles.Length; index++)
                particles[index].Play(false);
            var instance = visual.GetComponent<ClientSkillVfxInstance>();
            if (instance == null)
                instance = visual.AddComponent<ClientSkillVfxInstance>();
            instance.Initialize(null, Vector3.zero, Quaternion.identity, duration, fadeSeconds,
                releaseWhenParticlesStop);
            instances.Add(instance);
            return instance;
        }

        public void Stop(ClientSkillVfxInstance instance)
        {
            if (instance != null && instances.Contains(instance))
                instance.FadeNow();
        }

        public void StopAll(bool immediate = false)
        {
            for (int index = instances.Count - 1; index >= 0; index--)
            {
                var instance = instances[index];
                if (instance == null)
                    continue;
                if (immediate)
                    Destroy(instance.gameObject);
                else
                    instance.FadeNow();
            }
            if (immediate)
                instances.Clear();
        }

        private void Update() => Prune();
        private void Prune() => instances.RemoveAll(instance => instance == null);
        private void OnDisable() => StopAll(true);
        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }
}
