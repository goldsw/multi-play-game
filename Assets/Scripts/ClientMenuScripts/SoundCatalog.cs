using UnityEngine;

namespace MushroomSurvival.ClientUI
{
    public enum SoundCue
    {
        MainMenuBgm,
        UiConfirm,
        UiBack,
        Ready,
        GameStart,
        InGameBgm,
        FootstepGrass,
        FootstepWater,
        FootstepBridge,
        Tossed,
        SkillDog,
        SkillCat,
        SkillRabbit,
        SkillDuck,
        SkillChipmunk,
        ExplosionAlert,
        Explosion,
        ItemBoxAirForce,
        ItemBoxAirAlert,
        ItemBoxDrop,
        ItemBoxOpen,
        ItemThrow,
        ItemWaterBucket,
        ItemApple,
        ItemBanana,
        Stunning,
        WinAlert,
        GameSet
    }

    [CreateAssetMenu(fileName = "SoundCatalog", menuName = "Mushroom Survival/Sound Catalog")]
    public sealed class SoundCatalog : ScriptableObject
    {
        [Header("Music")]
        public AudioClip mainMenuBgm;
        public AudioClip inGameBgm;
        public AudioClip gameSetBgm;

        [Header("Menu and match start")]
        public AudioClip uiConfirm;
        public AudioClip uiBack;
        public AudioClip ready;
        public AudioClip gameStart;

        [Header("Movement and role")]
        public AudioClip footstepGrass;
        public AudioClip footstepWater;
        public AudioClip footstepBridge;
        public AudioClip tossed;

        [Header("Character skills")]
        public AudioClip skillDog;
        public AudioClip skillCat;
        public AudioClip skillRabbit;
        public AudioClip skillDuck;
        public AudioClip skillChipmunk;

        [Header("Match effects")]
        public AudioClip explosionAlert;
        public AudioClip explosion;
        public AudioClip stunning;
        public AudioClip winAlert;

        [Header("Item box and item effects")]
        public AudioClip itemBoxAirForce;
        public AudioClip itemBoxAirAlert;
        public AudioClip itemBoxDrop;
        public AudioClip itemBoxOpen;
        public AudioClip itemThrow;
        public AudioClip itemWaterBucket;
        public AudioClip itemApple;
        public AudioClip itemBanana;

        [Header("Volume scale")]
        [Min(0f)] public float footstepGrassVolumeScale = 1.5f;
        [Min(0f)] public float footstepBridgeVolumeScale = 1.5f;

        public AudioClip ClipFor(SoundCue cue) => cue switch
        {
            SoundCue.MainMenuBgm => mainMenuBgm,
            SoundCue.UiConfirm => uiConfirm,
            SoundCue.UiBack => uiBack,
            SoundCue.Ready => ready,
            SoundCue.GameStart => gameStart,
            SoundCue.InGameBgm => inGameBgm,
            SoundCue.FootstepGrass => footstepGrass,
            SoundCue.FootstepWater => footstepWater,
            SoundCue.FootstepBridge => footstepBridge,
            SoundCue.Tossed => tossed,
            SoundCue.SkillDog => skillDog,
            SoundCue.SkillCat => skillCat,
            SoundCue.SkillRabbit => skillRabbit,
            SoundCue.SkillDuck => skillDuck,
            SoundCue.SkillChipmunk => skillChipmunk,
            SoundCue.ExplosionAlert => explosionAlert,
            SoundCue.Explosion => explosion,
            SoundCue.ItemBoxAirForce => itemBoxAirForce,
            SoundCue.ItemBoxAirAlert => itemBoxAirAlert,
            SoundCue.ItemBoxDrop => itemBoxDrop,
            SoundCue.ItemBoxOpen => itemBoxOpen,
            SoundCue.ItemThrow => itemThrow,
            SoundCue.ItemWaterBucket => itemWaterBucket,
            SoundCue.ItemApple => itemApple,
            SoundCue.ItemBanana => itemBanana,
            SoundCue.Stunning => stunning,
            SoundCue.WinAlert => winAlert,
            SoundCue.GameSet => gameSetBgm,
            _ => null
        };

        public float VolumeScaleFor(SoundCue cue) => cue switch
        {
            SoundCue.FootstepGrass => footstepGrassVolumeScale,
            SoundCue.FootstepBridge => footstepBridgeVolumeScale,
            _ => 1f
        };

        public static bool IsMusic(SoundCue cue) =>
            cue == SoundCue.MainMenuBgm || cue == SoundCue.InGameBgm || cue == SoundCue.GameSet;
    }
}
