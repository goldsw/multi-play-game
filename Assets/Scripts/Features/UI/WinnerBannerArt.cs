using UnityEngine;

namespace MushroomSurvival
{
    // Holds the WINNER title sprite so WinnerBanner can load it from Resources without a scene reference.
    // The asset is Assets/Resources/WinnerBannerArt.asset and points at Assets/Art/UI/Title/title_05.png.
    [CreateAssetMenu(menuName = "Mushroom Survival/Winner Banner Art")]
    public sealed class WinnerBannerArt : ScriptableObject
    {
        public const string ResourceName = "WinnerBannerArt";

        public Sprite image;
    }
}
