using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MushroomSurvival.ClientUI
{
    /// <summary>Persistent client audio service. The scene never creates UI; this service owns only audio sources.</summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class SoundManager : MonoBehaviour
    {
        private const string CatalogResourcePath = "Sounds/SoundCatalog";

        public static SoundManager Instance { get; private set; }

        private SoundCatalog catalog;
        private AudioSource musicSource;
        private AudioSource effectsSource;
        private readonly Dictionary<CharacterStateMachine, Action<CharacterAction, CharacterAction>> characterListeners =
            new Dictionary<CharacterStateMachine, Action<CharacterAction, CharacterAction>>();
        private ClientCharacterId localCharacter = ClientCharacterId.Any;
        private SkinSoundSet localSkillSoundSet;
        private float nextCharacterScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void EnsureInstance()
        {
            if (Instance != null)
                return;

            var managerObject = new GameObject(nameof(SoundManager));
            managerObject.AddComponent<SoundManager>();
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
            catalog = Resources.Load<SoundCatalog>(CatalogResourcePath);
            if (catalog == null)
                Debug.LogError($"Sound catalog was not found at Resources/{CatalogResourcePath}.", this);

            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.spatialBlend = 0f;

            effectsSource = gameObject.AddComponent<AudioSource>();
            effectsSource.playOnAwake = false;
            effectsSource.loop = false;
            effectsSource.spatialBlend = 0f;

            GameAudioSettings.Changed += RefreshMusicVolume;
            SceneManager.sceneLoaded += OnSceneLoaded;
            RefreshMusicVolume();
        }

        private void OnDestroy()
        {
            if (Instance != this)
                return;

            foreach (var entry in characterListeners)
                if (entry.Key != null)
                    entry.Key.ActionChanged -= entry.Value;
            characterListeners.Clear();
            GameAudioSettings.Changed -= RefreshMusicVolume;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCharacterScan)
                return;

            nextCharacterScan = Time.unscaledTime + 0.25f;
            RefreshLocalCharacter();
            ObserveCharacters();
        }

        public bool PlayCue(SoundCue cue, float volumeScale = 1f)
        {
            if (catalog == null)
                return false;

            if (SoundCatalog.IsMusic(cue))
                return PlayMusic(catalog.ClipFor(cue));

            return PlayClip(catalog.ClipFor(cue), volumeScale * catalog.VolumeScaleFor(cue));
        }

        /// <summary>Plays an AudioClip supplied by another client feature, such as a cosmetic preview.</summary>
        public bool PlayClip(AudioClip clip, float volumeScale = 1f)
        {
            if (clip == null || effectsSource == null)
                return false;

            effectsSource.PlayOneShot(clip, GameAudioSettings.EffectsVolume * Mathf.Max(0f, volumeScale));
            return true;
        }

        public bool PlayAtPoint(SoundCue cue, Vector3 position, float volumeScale = 1f)
        {
            if (catalog == null)
                return false;

            var clip = catalog.ClipFor(cue);
            if (clip == null || SoundCatalog.IsMusic(cue))
                return false;

            AudioSource.PlayClipAtPoint(clip, position,
                GameAudioSettings.EffectsVolume * catalog.VolumeScaleFor(cue) * Mathf.Max(0f, volumeScale));
            return true;
        }

        /// <summary>Plays the character or skin's skill sound, falling back to the guide's character clip.</summary>
        public bool PlayCharacterSkill(ClientCharacterId character, SkinSoundSet skinSoundSet = null)
        {
            if (SkinSoundSet.TryGetClip(skinSoundSet, SkinSoundEvent.SkillUse, out var skinClip))
                return PlayClip(skinClip);

            var fallback = character switch
            {
                ClientCharacterId.Dog => SoundCue.SkillDog,
                ClientCharacterId.Cat => SoundCue.SkillCat,
                ClientCharacterId.Rabbit => SoundCue.SkillRabbit,
                ClientCharacterId.Duck => SoundCue.SkillDuck,
                _ => (SoundCue?)null
            };
            return fallback.HasValue && PlayCue(fallback.Value);
        }

        private bool PlayMusic(SoundCue cue) => catalog != null && PlayMusic(catalog.ClipFor(cue));

        private bool PlayMusic(AudioClip clip)
        {
            if (clip == null || musicSource == null)
                return false;
            if (musicSource.clip == clip && musicSource.isPlaying)
                return true;

            musicSource.Stop();
            musicSource.clip = clip;
            RefreshMusicVolume();
            musicSource.Play();
            return true;
        }

        private void RefreshMusicVolume()
        {
            if (musicSource != null)
                musicSource.volume = GameAudioSettings.MusicVolume;
        }

        private void RefreshLocalCharacter()
        {
            var menu = FindObjectOfType<ClientMenuController>(true);
            if (menu == null)
                return;

            localCharacter = menu.SelectedCharacter;
            localSkillSoundSet = menu.EquippedSkillSoundSet;
        }

        private void ObserveCharacters()
        {
            var states = FindObjectsByType<CharacterStateMachine>(FindObjectsSortMode.None);
            var current = new HashSet<CharacterStateMachine>(states);
            foreach (var state in states)
            {
                if (state == null || characterListeners.ContainsKey(state))
                    continue;

                Action<CharacterAction, CharacterAction> handler = (previous, next) => OnCharacterActionChanged(state, next);
                characterListeners.Add(state, handler);
                state.ActionChanged += handler;
                if (state.Action == CharacterAction.Stunned)
                    PlayAtPoint(SoundCue.Stunning, state.transform.position);
            }

            var stale = new List<CharacterStateMachine>();
            foreach (var entry in characterListeners)
                if (entry.Key == null || !current.Contains(entry.Key))
                    stale.Add(entry.Key);
            foreach (var state in stale)
            {
                if (state != null && characterListeners.TryGetValue(state, out var handler))
                    state.ActionChanged -= handler;
                characterListeners.Remove(state);
            }
        }

        private void OnCharacterActionChanged(CharacterStateMachine state, CharacterAction action)
        {
            if (state == null)
                return;

            if (action == CharacterAction.Stunned)
                PlayAtPoint(SoundCue.Stunning, state.transform.position);
            else if (action == CharacterAction.Casting && state.IsOwner)
                PlayCharacterSkill(localCharacter, localSkillSoundSet);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            switch (scene.name)
            {
                case "MultiplayerLobby":
                    PlayMusic(SoundCue.MainMenuBgm);
                    break;
                case "InGame":
                    PlayMusic(SoundCue.InGameBgm);
                    break;
                case "Result":
                    PlayCue(SoundCue.WinAlert);
                    PlayMusic(SoundCue.GameSet);
                    break;
            }
        }
    }
}
