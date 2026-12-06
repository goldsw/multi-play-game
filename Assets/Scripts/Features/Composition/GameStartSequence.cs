using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>A moment of the presentation that sounds and other follow-ups can hook into.</summary>
    public enum GameStartStage
    {
        OtherLogo,
        TeamLogo,
        GameLogo,
        WhiteFade
    }

    /// <summary>The step of the timeline the presentation is in.</summary>
    public enum GameStartPhase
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
        [SerializeField] private UnityEvent onTeamLogoShown = new();
        [SerializeField] private UnityEvent onGameLogoShown = new();
        [SerializeField] private UnityEvent onWhiteFadeStarted = new();
        [SerializeField] private UnityEvent completed = new();

        private AudioSource audioSource;
        private Font koreanFont;
        private int startedStages;
        private bool playing;
        private bool canSkip;
        private bool skipRequested;

        /// <summary>
        /// Raised as a logo starts to appear and as the screen starts to turn white, at most once per stage.
        /// A logo that a skip passes over never appears and raises nothing; WhiteFade is raised by every
        /// presentation that plays. Runs that do not play the presentation raise only Completed.
        /// </summary>
        public static event Action<GameStartStage> StageStarted;

        /// <summary>Raised once per run of the app, when the lobby is fully visible.</summary>
        public static event Action Completed;

        /// <summary>True once Completed has been raised. Late subscribers check this first.</summary>
        public static bool HasCompleted { get; private set; }

        public GameStartPhase Phase { get; private set; }
        public int LogoIndex { get; private set; } = -1;
        public bool Skipped => skipRequested;
        public UnityEvent OnTeamLogoShown => onTeamLogoShown;
        public UnityEvent OnGameLogoShown => onGameLogoShown;
        public UnityEvent OnWhiteFadeStarted => onWhiteFadeStarted;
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
            StageStarted = null;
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
                yield return Run(GameStartPhase.Black, logo.blackBefore, null);
                if (skipRequested)
                    break;
                ShowLogo(logo);
                BeginStage(logo.stage, logo.sound);
                yield return Run(GameStartPhase.LogoFadeIn, logo.fadeIn, SetLogoAlpha);
                yield return Run(GameStartPhase.LogoHold, logo.hold, null);
                if (logo.fadeOut > 0f)
                    yield return Run(GameStartPhase.LogoFadeOut, logo.fadeOut, t => SetLogoAlpha(1f - t));
            }

            // From here a skip would only cut the transition the skip itself leads to.
            canSkip = false;
            BeginStage(GameStartStage.WhiteFade, config.WhiteFadeSound);
            yield return Run(GameStartPhase.WhiteFadeIn, config.WhiteFadeIn, t => SetAlpha(white, t));
            black.enabled = false;
            HideLogo();
            yield return Run(GameStartPhase.WhiteHold, config.WhiteHold, null);
            yield return Run(GameStartPhase.Reveal, config.Reveal, t => SetAlpha(white, 1f - t));
        }

        // Advances one phase, passing its progress from 0 to 1. A skip ends the logo phases where they are.
        private IEnumerator Run(GameStartPhase phase, float seconds, Action<float> apply)
        {
            bool skippablePhase = canSkip;
            if (skippablePhase && skipRequested)
                yield break;
            Phase = phase;
            for (float elapsed = 0f; elapsed < seconds; elapsed += Mathf.Min(Time.unscaledDeltaTime, LongestStep))
            {
                apply?.Invoke(elapsed / seconds);
                yield return null;
                if (skippablePhase && skipRequested)
                    yield break;
            }
            apply?.Invoke(1f);
        }

        // Handler failures are logged here: thrown out of the coroutine they would leave the overlay up for good.
        private void BeginStage(GameStartStage stage, AudioClip sound)
        {
            int bit = 1 << (int)stage;
            bool repeated = (startedStages & bit) != 0;
            startedStages |= bit;
            PlaySound(sound);
            // Several unnamed logos may play, but they share no event that could be raised twice.
            if (repeated)
                return;
            Debug.Log($"MUSHROOM_START_SEQUENCE_STAGE {stage} at {Time.realtimeSinceStartup:F1}s");
            try
            {
                StageStarted?.Invoke(stage);
                StageEvent(stage)?.Invoke();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private UnityEvent StageEvent(GameStartStage stage) => stage switch
        {
            GameStartStage.TeamLogo => onTeamLogoShown,
            GameStartStage.GameLogo => onGameLogoShown,
            GameStartStage.WhiteFade => onWhiteFadeStarted,
            _ => null
        };

        // One source for every stage; a sound still ringing is not cut off by the next one.
        private void PlaySound(AudioClip sound)
        {
            if (sound == null)
                return;
            if (MushroomSurvival.ClientUI.SoundManager.Instance != null)
            {
                MushroomSurvival.ClientUI.SoundManager.Instance.PlayClip(sound);
                return;
            }
            if (audioSource == null && !TryGetComponent(out audioSource))
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
            }
            audioSource.PlayOneShot(sound, GameAudioSettings.EffectsVolume);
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
            Phase = GameStartPhase.Done;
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
