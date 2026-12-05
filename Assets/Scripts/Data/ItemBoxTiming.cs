namespace MushroomSurvival
{
    /// <summary>
    /// Single source for the item box open timeline so the host's Ready switch and the local reel panel agree.
    /// Timeline from the open request: the open clip event fires at <see cref="OpenEventSeconds"/> (panel starts),
    /// the host enters Rolling at <see cref="OpenAnimationSeconds"/> and Ready <see cref="RollSeconds"/> later.
    /// </summary>
    public static class ItemBoxTiming
    {
        public const float OpenEventSeconds = 0.5f;
        public const float OpenAnimationSeconds = 0.8f;
        public const float RollSeconds = 3f;

        /// <summary>Reel duration that ends exactly when the host flips the box to Ready.</summary>
        public const float ReelSeconds = OpenAnimationSeconds + RollSeconds - OpenEventSeconds;
    }
}
