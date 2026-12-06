#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Threading.Tasks;
using MushroomSurvival.Loading;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Loading screen checks for the 4 peer runs (--smoke-end-match, --smoke-rematch). Every peer, host and guests,
    /// must have raised the screen for each scene transition, at full opacity, and have lifted it again.
    /// Optional --smoke-loading-shot &lt;dir&gt; (rendering mode) saves a game window screenshot each time the screen
    /// is fully shown.
    /// </summary>
    public sealed class LoadingScreenSmokeProbe : MonoBehaviour
    {
        private int captured;

        public static bool ShotRequested => ShotDirectory() != null;

        /// <summary>Waits until the screen is gone, then requires at least this many complete show/hide cycles. Null when it passed.</summary>
        public static async Task<string> CheckAsync(string step, int peer, int minimumCycles)
        {
            float until = Time.realtimeSinceStartup + 15f;
            while (LoadingScreen.IsCovering && Time.realtimeSinceStartup < until)
                await Task.Yield();
            int shown = LoadingScreen.ShownCount, hidden = LoadingScreen.HiddenCount, full = LoadingScreen.FullyShownCount;
            if (LoadingScreen.IsCovering || shown < minimumCycles || hidden != shown || full != shown)
                return $"loading screen at '{step}': shown={shown} fullyShown={full} hidden={hidden} " +
                       $"covering={LoadingScreen.IsCovering}, wanted at least {minimumCycles} complete cycles.";
            Debug.Log($"MUSHROOM_LOADING_CHECK_PASSED peer={peer} step={step} cycles={shown}");
            return null;
        }

        private void Update()
        {
            if (LoadingScreen.FullyShownCount > captured)
            {
                captured = LoadingScreen.FullyShownCount;
                StartCoroutine(Capture(captured));
            }
        }

        private IEnumerator Capture(int number)
        {
            string directory = ShotDirectory();
            Directory.CreateDirectory(directory);
            string tip = LoadingScreen.CurrentTip;
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(directory, $"loading{number}_peer{Unity.Netcode.NetworkManager.Singleton.LocalClientId}.png");
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSeconds(0.3f);
            Debug.Log($"MUSHROOM_LOADING_SHOT {path} tip=\"{tip}\"");
        }

        private static string ShotDirectory()
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--smoke-loading-shot");
            return at >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;
        }
    }
}
#endif
