#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace MushroomSurvival
{
    /// <summary>
    /// --splash-shots &lt;dir&gt; (rendering mode only, without smoke arguments, which skip the presentation): saves a
    /// game view screenshot of each stage of the game start presentation and of the uncovered lobby, then quits.
    /// With --splash-skip a key is pressed during the first logo, which must jump straight to the white; with
    /// --splash-skip-black it is pressed before any logo has appeared. Both check the order of the stage events.
    /// </summary>
    public sealed class SplashShotProbe : MonoBehaviour
    {
        private const string Argument = "--splash-shots";
        private string directory;
        private GameStartSequence sequence;
        private readonly List<GameStartStage> stages = new();
        private readonly List<GameStartStage> inspectorStages = new();
        private int raised;
        private bool failed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0)
                DontDestroyOnLoad(new GameObject(nameof(SplashShotProbe)).AddComponent<SplashShotProbe>());
        }

        private void Awake()
        {
            GameStartSequence.StageStarted += OnStage;
            GameStartSequence.Completed += OnCompleted;
        }

        private void OnDestroy()
        {
            GameStartSequence.StageStarted -= OnStage;
            GameStartSequence.Completed -= OnCompleted;
        }

        private void OnStage(GameStartStage stage)
        {
            Check(raised == 0, stage + " started after completion");
            stages.Add(stage);
        }

        private void OnCompleted() => raised++;

        private IEnumerator Start()
        {
            Application.runInBackground = true;
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, Argument);
            directory = at + 1 < arguments.Length ? arguments[at + 1] : Application.persistentDataPath;
            Directory.CreateDirectory(directory);
            sequence = FindFirstObjectByType<GameStartSequence>();
            if (sequence == null || GameStartSequence.HasCompleted)
            {
                Check(false, "the presentation is not playing");
                Finish(string.Empty);
                yield break;
            }

            sequence.OnTeamLogoShown.AddListener(() => inspectorStages.Add(GameStartStage.TeamLogo));
            sequence.OnGameLogoShown.AddListener(() => inspectorStages.Add(GameStartStage.GameLogo));
            sequence.OnWhiteFadeStarted.AddListener(() => inspectorStages.Add(GameStartStage.WhiteFade));

            var expected = new[] { GameStartStage.TeamLogo, GameStartStage.GameLogo, GameStartStage.WhiteFade };
            if (Array.IndexOf(arguments, "--splash-skip") >= 0)
            {
                expected = new[] { GameStartStage.TeamLogo, GameStartStage.WhiteFade };
                yield return VerifySkip(GameStartPhase.LogoHold);
            }
            else if (Array.IndexOf(arguments, "--splash-skip-black") >= 0)
            {
                expected = new[] { GameStartStage.WhiteFade };
                yield return VerifySkip(GameStartPhase.Black);
            }
            else
                yield return ShootStages();

            yield return Until(() => GameStartSequence.HasCompleted, "completion");
            // Long enough for the own room to open behind the presentation.
            yield return new WaitForSecondsRealtime(6f);
            yield return Shot("6-lobby.png");
            Check(raised == 1, "Completed was raised " + raised + " times");
            CheckOrder("StageStarted", stages, expected);
            CheckOrder("the inspector events", inspectorStages, expected);
            var session = FindFirstObjectByType<SessionManager>();
            Finish($"completed at {Time.realtimeSinceStartup:F1}s; lobby status={session.State.Status}");
        }

        private IEnumerator ShootStages()
        {
            yield return Reach(0, GameStartPhase.Black, 0.2f);
            yield return Shot("1-black.png");
            yield return Reach(0, GameStartPhase.LogoHold, 0.3f);
            yield return Shot("2-team-logo.png");
            yield return Reach(1, GameStartPhase.LogoHold, 0.5f);
            yield return Shot("3-game-logo.png");
            yield return Reach(1, GameStartPhase.WhiteHold, 0f);
            yield return Shot("4-white.png");
            yield return Reach(1, GameStartPhase.Reveal, 0.35f);
            yield return Shot("5-lobby-appearing.png");
            Check(!GameStartSequence.HasCompleted, "completed before the lobby was uncovered");
        }

        private IEnumerator VerifySkip(GameStartPhase during)
        {
            yield return Reach(0, during, 0.1f);
            var keyboard = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            float pressed = Time.realtimeSinceStartup;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return Until(() => sequence.Phase >= GameStartPhase.WhiteFadeIn, "the white after a key press");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            Check(sequence.Skipped && sequence.LogoIndex == 0 && Time.realtimeSinceStartup - pressed < 0.5f,
                $"the key did not skip: logo={sequence.LogoIndex} after {Time.realtimeSinceStartup - pressed:F2}s");
            yield return Until(() => GameStartSequence.HasCompleted, "completion");
            Debug.Log($"MUSHROOM_SPLASH_SKIPPED completed {Time.realtimeSinceStartup - pressed:F1}s after the key");
        }

        private IEnumerator Reach(int logo, GameStartPhase phase, float delay)
        {
            yield return Until(() => sequence.LogoIndex > logo ||
                sequence.LogoIndex == logo && sequence.Phase >= phase, $"logo {logo} {phase}");
            yield return new WaitForSecondsRealtime(delay);
            Check(sequence.LogoIndex == logo && sequence.Phase == phase,
                $"expected logo {logo} {phase}, at logo {sequence.LogoIndex} {sequence.Phase}");
        }

        private IEnumerator Until(Func<bool> done, string what)
        {
            float until = Time.realtimeSinceStartup + 30f;
            while (!done())
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Check(false, "timed out waiting for " + what);
                    Application.Quit(1);
                    yield break;
                }
                yield return null;
            }
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(directory, name), shot.EncodeToPNG());
            Debug.Log($"MUSHROOM_SPLASH_SHOT {name} logo={sequence.LogoIndex} stage={sequence.Phase}");
            Destroy(shot);
        }

        private void CheckOrder(string source, List<GameStartStage> actual, GameStartStage[] expected)
        {
            string order = string.Join(" > ", actual);
            Debug.Log($"MUSHROOM_SPLASH_ORDER {source}: {order}");
            Check(string.Join(" > ", expected) == order, source + " came as " + order);
        }

        private void Check(bool passed, string message)
        {
            if (passed)
                return;
            failed = true;
            Debug.LogError("MUSHROOM_SPLASH_FAILED " + message);
        }

        private void Finish(string what)
        {
            if (!failed)
                Debug.Log("MUSHROOM_SPLASH_PASSED " + what);
            Application.Quit(failed ? 1 : 0);
        }
    }
}
#endif
