using System;
using System.Collections.Generic;
using UnityEngine;

namespace MushroomSurvival
{
    // Order and timing of the game start presentation: black screen, each logo in list order, then white,
    // out of which the lobby appears. All times are seconds.
    [CreateAssetMenu(menuName = "Mushroom Survival/Game Start Sequence Config", fileName = "GameStartSequenceConfig")]
    public sealed class GameStartSequenceConfig : ScriptableObject
    {
        [Serializable]
        public sealed class Logo
        {
            public string name;
            [Tooltip("The event raised as this logo starts to appear. OtherLogo raises only the static event.")]
            public GameStartStage stage;
            [Tooltip("Left empty, the placeholder text is shown instead.")]
            public Sprite image;
            public string placeholderText;
            [Tooltip("Largest size on a 1920x1080 screen. The image keeps its aspect ratio.")]
            public Vector2 size = new(1200f, 600f);
            [Min(0f)] public float blackBefore = 0.3f;
            [Min(0f)] public float fadeIn = 0.5f;
            [Min(0f)] public float hold = 1.2f;
            [Tooltip("0 keeps the logo until the next step starts; the last one then dissolves into the white.")]
            [Min(0f)] public float fadeOut = 0.4f;
            [Tooltip("Optional. Played once as this logo starts to appear.")]
            public AudioClip sound;
        }

        [Tooltip("Shown from top to bottom.")]
        [SerializeField] private List<Logo> logos = new();
        [SerializeField, Min(0f)] private float whiteFadeIn = 0.6f;
        [Tooltip("Optional. Played once as the screen starts to turn white.")]
        [SerializeField] private AudioClip whiteFadeSound;
        [SerializeField, Min(0f)] private float whiteHold = 0.4f;
        [Tooltip("The white fades away and uncovers the lobby.")]
        [SerializeField, Min(0f)] private float reveal = 0.9f;
        [Tooltip("A click, key, pad button or touch jumps to the white transition.")]
        [SerializeField] private bool skippable = true;
        [Tooltip("The editor skips the presentation unless this is on. Builds always play it.")]
        [SerializeField] private bool playInEditor;

        public IReadOnlyList<Logo> Logos => logos;
        public float WhiteFadeIn => whiteFadeIn;
        public AudioClip WhiteFadeSound => whiteFadeSound;
        public float WhiteHold => whiteHold;
        public float Reveal => reveal;
        public bool Skippable => skippable;
        public bool PlayInEditor => playInEditor;

        // The white fade is not a logo: a logo claiming it would swallow the real one.
        private void OnValidate()
        {
            foreach (var logo in logos)
                if (logo.stage == GameStartStage.WhiteFade)
                    logo.stage = GameStartStage.OtherLogo;
        }

        public void SetLogos(IEnumerable<Logo> steps) => logos = new List<Logo>(steps);
    }
}
