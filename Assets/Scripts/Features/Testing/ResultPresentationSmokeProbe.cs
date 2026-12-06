#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// Every peer: the result camera starts looking down and ends facing the podium, the four rank labels appear
    /// only after it arrived with the right rewards, and the local wallet is paid exactly once.
    /// Optional --smoke-result-shot &lt;dir&gt; saves game-window screenshots during and after the move.
    /// </summary>
    public sealed class ResultPresentationSmokeProbe : MonoBehaviour
    {
        private static readonly int[] ExpectedCoins = { 300, 200, 100, 50 };

        private readonly TaskCompletionSource<bool> completion = new();
        private NetworkManager network;

        // Completes once every check passed; a failed check quits the player.
        public Task Completion => completion.Task;

        public void Initialize(NetworkManager manager)
        {
            network = manager;
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            ResultSceneController controller = null;
            float until = Time.realtimeSinceStartup + 25f;
            while (controller == null || !controller.CameraIntro.IsPlaying)
            {
                controller = FindFirstObjectByType<ResultSceneController>();
                if (Time.realtimeSinceStartup > until || (controller != null && controller.CameraIntro.IsComplete))
                {
                    Fail("The result camera intro was never seen playing.");
                    yield break;
                }
                yield return null;
            }

            var intro = controller.CameraIntro;
            var labels = controller.RankLabels;
            var view = intro.GetComponent<Camera>();
            float startedAt = Time.realtimeSinceStartup;
            float startDown = view.transform.forward.y;
            if (startDown > -0.7f)
            {
                Fail($"The camera did not start looking down (forward.y={startDown:F2}, progress={intro.Progress:F2}).");
                yield break;
            }

            while (intro.Progress < 0.55f)
                yield return null;
            if (labels.Callouts.Any(callout => callout.gameObject.activeInHierarchy))
            {
                Fail("A rank label appeared before the camera arrived.");
                yield break;
            }
            yield return Capture("result_moving");

            until = Time.realtimeSinceStartup + 15f;
            while (!labels.IsRevealed)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail("The rank labels did not finish appearing.");
                    yield break;
                }
                yield return null;
            }
            float revealedAfter = Time.realtimeSinceStartup - startedAt;
            yield return null;
            if (!intro.IsComplete || view.transform.forward.y < -0.5f)
            {
                Fail($"The camera did not end facing the podium (forward.y={view.transform.forward.y:F2}).");
                yield break;
            }

            var store = FindFirstObjectByType<MatchResultStore>();
            var shown = labels.Callouts.Where(callout => callout.IsShown).ToArray();
            if (shown.Length != ExpectedCoins.Length)
            {
                Fail($"Expected {ExpectedCoins.Length} labels, saw {shown.Length}.");
                yield break;
            }
            foreach (var entry in store.Entries)
            {
                var callout = labels.Callouts[entry.Rank - 1];
                string reward = $"+{ExpectedCoins[entry.Rank - 1]:N0} 코인";
                if (!callout.Title.EndsWith($" #{entry.Rank}", StringComparison.Ordinal) || callout.Reward != reward)
                {
                    Fail($"Label {entry.Rank} reads '{callout.Title}' / '{callout.Reward}'.");
                    yield break;
                }
            }

            var texts = shown.SelectMany(callout => new[]
            {
                TextArea(callout.TitleRect), TextArea(callout.RewardRect)
            }).ToArray();
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            for (int index = 0; index < texts.Length; index++)
            {
                if (!screen.Contains(texts[index].min) || !screen.Contains(texts[index].max))
                {
                    Fail($"A label text leaves the screen: {texts[index]} in {screen}.");
                    yield break;
                }
                // Even and odd indices belong to the same label in pairs.
                for (int other = (index / 2 + 1) * 2; other < texts.Length; other++)
                {
                    if (texts[index].Overlaps(texts[other]))
                    {
                        Fail($"Two labels overlap: {texts[index]} and {texts[other]}.");
                        yield break;
                    }
                }
            }

            var champion = controller.Director.Placements.First(placement => placement.Entry.Rank == 1).Model;
            var crowns = FindObjectsByType<WinnerCrown>(FindObjectsSortMode.None)
                .Where(crown => crown.gameObject.scene == controller.gameObject.scene).ToArray();
            if (crowns.Length != 1 || !crowns[0].IsAbove(champion))
            {
                Fail($"Expected one crown above the first place, saw {crowns.Length}.");
                yield break;
            }

            foreach (var placement in controller.Director.Placements)
            {
                var entry = placement.Entry;
                var animator = placement.Model.GetComponentInChildren<Animator>(true);
                string skin = entry.SkinId.ToString();
                string expectedController = ((RunnerCharacter)entry.CharacterId).ToString() +
                    (skin == "skin_forest" ? "_Skin" : string.Empty);
                string error =
                    placement.Model.GetComponentInChildren<SkinnedMeshRenderer>(true) == null ? "the podium shows the placeholder" :
                    animator == null || animator.runtimeAnimatorController == null ||
                        animator.runtimeAnimatorController.name != expectedController ? $"controller is {animator?.runtimeAnimatorController?.name}, expected {expectedController}" :
                    entry.Rank == 1 && placement.Model.GetComponent<ResultMotionPlayer>() == null ? "the winner does not play the victory motion" :
                    Array.IndexOf(Environment.GetCommandLineArgs(), "--smoke-model-sync") >= 0 &&
                        skin != ModelSyncSmokeProbe.ExpectedSkin(entry.ClientId) ? $"entry skin '{skin}' is not the one the player wore" : null;
                if (error != null)
                {
                    Fail($"Podium rank {entry.Rank} (client {entry.ClientId}): {error}.");
                    yield break;
                }
            }
            var payout = controller.Payout;
            var mine = store.Entries.First(entry => entry.ClientId == network.LocalClientId);
            int coins = ExpectedCoins[mine.Rank - 1];
            int balance = PlayerWallet.Balance;
            payout.Pay(); // showing the same result again must not pay twice
            if (payout.PayCount != 1 || payout.PaidCoins != coins || balance - payout.BalanceBeforePay != coins ||
                PlayerWallet.Balance != balance)
            {
                Fail($"Wallet wrong: rank={mine.Rank} payCount={payout.PayCount} paid={payout.PaidCoins} " +
                     $"before={payout.BalanceBeforePay} after={balance} afterRetry={PlayerWallet.Balance}.");
                yield break;
            }

            yield return Capture("result_final");
            Debug.Log($"MUSHROOM_RESULT_PRESENTATION_PASSED peer={network.LocalClientId}; startForwardY={startDown:F2}; " +
                      $"duration={intro.Duration:F2}s; revealed={revealedAfter:F2}s; labels={shown.Length}; " +
                      "texts=" + string.Join(" | ", shown.Select(callout => $"{callout.Title} {callout.Reward}")) +
                      $"; podium=" + string.Join(",", controller.Director.Placements.Select(placement => $"{placement.Entry.Rank}:{placement.Entry.CharacterId}/{placement.Entry.SkinId}")) +
                      $"; rank={mine.Rank}; wallet={payout.BalanceBeforePay}->{balance}; payCount={payout.PayCount}");
            completion.TrySetResult(true);
        }

        // Screen rectangle the glyphs cover, which is narrower than the text's box.
        private static Rect TextArea(RectTransform rect)
        {
            var text = rect.GetComponent<Text>();
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            float width = Mathf.Min(text.preferredWidth * rect.lossyScale.x, corners[2].x - corners[0].x);
            float left = rect.pivot.x > 0.5f ? corners[2].x - width : corners[0].x;
            return new Rect(left, corners[0].y + 1f, width, corners[2].y - corners[0].y - 2f);
        }

        private IEnumerator Capture(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--smoke-result-shot");
            if (at < 0 || at + 1 >= arguments.Length)
                yield break;
            Directory.CreateDirectory(arguments[at + 1]);
            string path = Path.Combine(arguments[at + 1], $"{name}_peer{network.LocalClientId}.png");
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            yield return null;
            yield return null;
            Debug.Log("MUSHROOM_RESULT_SHOT " + path);
        }

        private static void Fail(string message)
        {
            Debug.LogError("MUSHROOM_SMOKE_FAILED " + message);
            Application.Quit(1);
        }
    }
}
#endif
