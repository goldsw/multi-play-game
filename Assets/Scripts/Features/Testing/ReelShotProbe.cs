#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

namespace MushroomSurvival
{
    /// <summary>
    /// Rendering-mode probe (--smoke-reel-shot [dir]): walks the local player next to the first box, then captures
    /// the game view (ScreenCapture only) once mid-spin and once after the reel stopped on the result.
    /// </summary>
    public sealed class ReelShotProbe : MonoBehaviour
    {
        private NetworkManager network;
        private string directory;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            var args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "--smoke-reel-shot");
            directory = at >= 0 && at + 1 < args.Length && !args[at + 1].StartsWith("-")
                ? args[at + 1] : Path.Combine(Application.persistentDataPath, "reel-shots");
            Directory.CreateDirectory(directory);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            ItemBox box = null;
            while (box == null)
            {
                box = FindObjectsByType<ItemBox>(FindObjectsSortMode.None)
                    .Where(candidate => candidate.IsSpawned).OrderBy(candidate => candidate.name, StringComparer.Ordinal)
                    .FirstOrDefault();
                yield return null;
            }

            var player = network.LocalClient.PlayerObject;
            var target = box.transform.position + new Vector3(0f, 0.6f, -3f);
            player.GetComponent<Rigidbody>().position = target;
            player.GetComponent<OwnerNetworkTransform>().Teleport(target, player.transform.rotation, player.transform.localScale);

            ItemGachaReelPanel panel = null;
            while (panel == null || !panel.IsSpinning)
            {
                panel = box.GetComponentInChildren<ItemGachaReelPanel>(true);
                yield return null;
            }
            yield return new WaitForSeconds(1f);
            yield return Capture("reel-spinning.png");
            while (!panel.ShowsResult)
                yield return null;
            yield return new WaitForSeconds(0.6f);
            yield return Capture("reel-stopped.png");
            Debug.Log($"MUSHROOM_REEL_SHOTS dir={directory} result={box.Result} stoppedOnResult={panel.IsStoppedOn(box.Result)}");
            yield return new WaitForSeconds(1f);
            Application.Quit(0);
        }

        private IEnumerator Capture(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, name));
            yield return new WaitForSeconds(0.5f);
        }
    }
}
#endif
