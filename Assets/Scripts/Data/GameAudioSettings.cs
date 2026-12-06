using System;
using UnityEngine;

namespace MushroomSurvival
{
    // Global music and effect volumes (0..1) set in the lobby settings window. Saved locally in PlayerPrefs, loaded on
    // first use. Sounds read EffectsVolume when they play; a music player reads MusicVolume and listens to Changed.
    // Not named AudioSettings: UnityEngine.AudioSettings already exists.
    public static class GameAudioSettings
    {
        private const string MusicKey = "audio.musicVolume";
        private const string EffectsKey = "audio.effectsVolume";
        public const float DefaultMusicVolume = 0.8f;
        public const float DefaultEffectsVolume = 1f;

        private static bool loaded;
        private static float musicVolume = DefaultMusicVolume;
        private static float effectsVolume = DefaultEffectsVolume;

        public static event Action Changed;

        public static float MusicVolume
        {
            get { Load(); return musicVolume; }
        }

        public static float EffectsVolume
        {
            get { Load(); return effectsVolume; }
        }

        // True once a value was saved on this machine; the menu seeds older profile values only when it is false.
        public static bool HasSavedValues
        {
            get { return PlayerPrefs.HasKey(LocalSaveKey.For(MusicKey)) || PlayerPrefs.HasKey(LocalSaveKey.For(EffectsKey)); }
        }

        public static void SetMusicVolume(float value) => Set(ref musicVolume, MusicKey, value);

        public static void SetEffectsVolume(float value) => Set(ref effectsVolume, EffectsKey, value);

        private static void Set(ref float field, string key, float value)
        {
            Load();
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(field, value))
                return;
            field = value;
            PlayerPrefs.SetFloat(LocalSaveKey.For(key), value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        private static void Load()
        {
            if (loaded)
                return;
            loaded = true;
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(LocalSaveKey.For(MusicKey), DefaultMusicVolume));
            effectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(LocalSaveKey.For(EffectsKey), DefaultEffectsVolume));
        }
    }
}
