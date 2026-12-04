using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MushroomSurvival
{
    public enum GameStartStage
    {
        Waiting,
        Black,
        LogoFadeIn,
        LogoHold,
        LogoFadeOut,
        WhiteFadeIn,
        WhiteHold,
        Reveal,
        Done
    }

    // Plays the game start presentation on an overlay above the persistent lobby scene. The lobby keeps loading
    // and opening its room underneath; the overlay blocks the pointer until the lobby has been uncovered.
    // Follow-ups such as a tutorial hook in through HasCompleted and Completed, or through the inspector event.
    [DisallowMultipleComponent]
    public sealed class GameStartSequence : MonoBehaviour
    {
        // A long first frame must not swallow the beginning of the presentation.
        private const float LongestStep = 0.1f;

        [SerializeField] private GameStartSequenceConfig config;
        [SerializeField] private GameObject overlay;
        [SerializeField] private Image black;
        [SerializeField] private Image logoImage;
        [SerializeField] private Text logoText;
        [SerializeField] private Image white;
        [SerializeField] private UnityEvent completed = new();

        private Font koreanFont;
        private bool playing;
        private bool canSkip;
        private bool skipRequested;

        /// <summary>Raised once per run of the app, when the lobby is fully visible.</summary>
        public static event Action Completed;

        /// <summary>True once Completed has been raised. Late subscribers check this first.</summary>
        public static bool HasCompleted { get; private set; }

        public GameStartStage Stage { get; private set; }
        public int LogoIndex { get; private set; } = -1;
        public bool Skipped => skipRequested;
        public UnityEvent CompletedEvent => completed;

        public void Configure(GameStartSequenceConfig sequenceConfig, GameObject overlayRoot, Image blackScreen,
            Image logo, Text placeholder, Image whiteScreen)
        {
            config = sequenceConfig;
            overlay = overlayRoot;
            black = blackScreen;
            logoImage = logo;
            logoText = placeholder;
            white = whiteScreen;
        }

        // Entering play mode without a domain reload keeps statics.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Completed = null;
            HasCompleted = false;
        }

        private void Awake()
        {
            if (config == null || overlay == null || black == null || logoImage == null || logoText == null ||
                white == null)
                throw new InvalidOperationException(
                    "GameStartSequence is missing a reference. Run Tools/Mushroom Survival/Setup Game Start Sequence.");

            playing = !HasCompleted && !ShouldSkip(config);
            // The overlay is saved inactive so it does not cover the lobby while the scene is edited.
            overlay.SetActive(playing);
            if (!playing)
                return;

            koreanFont = Font.CreateDynamicFontFromOSFont(
                new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR" }, 96);
            if (koreanFont != null)
                logoText.font = koreanFont;
            black.enabled = true;
            SetAlpha(white, 0f);
            HideLogo();
        }

        // Completion waits for Start so that everything enabled with the scene has had a chance to subscribe.
        private IEnumerator Start()
        {
            if (!playing)
            {
                Complete("skipped for editor, smoke run or replay");
                yield break;
            }
            yield return Play();
            playing = false;
            overlay.SetActive(false);
            Complete(skipRequested ? "skipped by input" : "played");
        }

        private void Update()
        {
            if (playing && canSkip && SkipPressed())
                skipRequested = true;
        }

        private void OnDestroy()
        {
            if (koreanFont != null)
                Destroy(koreanFont);
        }

        private IEnumerator Play()
        {
            canSkip = config.Skippable;
            for (int index = 0; index < config.Logos.Count && !skipRequested; index++)
            {
                var logo = config.Logos[index];
                LogoIndex = index;
                HideLogo();
                yield return Run(GameStartStage.Black, logo.blackBefore, null);
                ShowLogo(logo);
                yield return Run(GameStartStage.LogoFadeIn, logo.fadeIn, SetLogoAlpha);
                yield return Run(GameStartStage.LogoHold, logo.hold, null);
                if (logo.fadeOut > 0f)
                    yield return Run(GameStartStage.LogoFadeOut, logo.fadeOut, t => SetLogoAlpha(1f - t));
            }

            // From here a skip would only cut the transition the skip itself leads to.
            canSkip = false;
            yield return Run(GameStartStage.WhiteFadeIn, config.WhiteFadeIn, t => SetAlpha(white, t));
            black.enabled = false;
            HideLogo();
            yield return Run(GameStartStage.WhiteHold, config.WhiteHold, null);
            yield return Run(GameStartStage.Reveal, config.Reveal, t => SetAlpha(white, 1f - t));
        }

        // Advances one stage, passing its progress from 0 to 1. A skip ends the logo stages where they are.
        private IEnumerator Run(GameStartStage stage, float seconds, Action<float> apply)
        {
            bool skippableStage = canSkip;
            if (skippableStage && skipRequested)
                yield break;
            Stage = stage;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Mathf.Min(Time.unscaledDeltaTime, LongestStep))
            {
                apply?.Invoke(elapsed / seconds);
                yield return null;
                if (skippableStage && skipRequested)
                    yield break;
            }
            apply?.Invoke(1f);
        }

        private void ShowLogo(GameStartSequenceConfig.Logo logo)
        {
            bool hasImage = logo.image != null;
            logoImage.sprite = logo.image;
            logoImage.rectTransform.sizeDelta = logo.size;
            logoText.rectTransform.sizeDelta = logo.size;
            logoText.text = logo.placeholderText;
            logoImage.enabled = hasImage;
            logoText.enabled = !hasImage;
            SetLogoAlpha(0f);
        }

        private void HideLogo()
        {
            logoImage.enabled = false;
            logoText.enabled = false;
        }

        private void SetLogoAlpha(float alpha)
        {
            SetAlpha(logoImage, alpha);
            SetAlpha(logoText, alpha);
        }

        private static void SetAlpha(Graphic graphic, float alpha)
        {
            var color = graphic.color;
            color.a = alpha;
            graphic.color = color;
        }

        private void Complete(string how)
        {
            Stage = GameStartStage.Done;
            if (HasCompleted)
                return;
            HasCompleted = true;
            Debug.Log($"MUSHROOM_START_SEQUENCE_COMPLETED {how} at {Time.realtimeSinceStartup:F1}s");
            Completed?.Invoke();
            completed.Invoke();
        }

        // The editor and smoke test players go straight to the lobby.
        private static bool ShouldSkip(GameStartSequenceConfig sequenceConfig)
        {
#if UNITY_EDITOR
            if (!sequenceConfig.PlayInEditor)
                return true;
#endif
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            foreach (var argument in Environment.GetCommandLineArgs())
                if (argument.StartsWith("--smoke-", StringComparison.Ordinal))
                    return true;
#endif
            return false;
        }

        private static bool SkipPressed()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.anyKey.wasPressedThisFrame)
                return true;
            var mouse = Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame))
                return true;
            var pad = Gamepad.current;
            if (pad != null && (pad.buttonSouth.wasPressedThisFrame || pad.startButton.wasPressedThisFrame))
                return true;
            var touch = Touchscreen.current;
            return touch != null && touch.primaryTouch.press.wasPressedThisFrame;
        }
    }
}
