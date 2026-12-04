#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MushroomSurvival
{
    /// <summary>
    /// --smoke-reward-lobby &lt;dir&gt; with --smoke-end-match: after the result paid its coins, every peer leaves to
    /// the lobby and the lobby and shop balances must show the new wallet value. Use a fresh --wallet-profile.
    /// The guests leave first; with the direct test transport only one of them can reopen a room, which does not
    /// matter for the balance.
    /// </summary>
    public sealed class RewardLobbySmokeProbe : MonoBehaviour
    {
        private const string Argument = "--smoke-reward-lobby";
        private readonly TaskCompletionSource<bool> completion = new();

        public static bool IsRequested => Array.IndexOf(Environment.GetCommandLineArgs(), Argument) >= 0;

        public Task Run(SessionManager session)
        {
            StartCoroutine(Verify(session));
            return completion.Task;
        }

        private IEnumerator Verify(SessionManager session)
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, Argument);
            string directory = at + 1 < arguments.Length ? arguments[at + 1] : Application.persistentDataPath;
            Directory.CreateDirectory(directory);

            var network = NetworkManager.Singleton;
            ulong peer = network.LocalClientId;
            bool host = network.IsServer;
            var payout = FindFirstObjectByType<ResultSceneController>().Payout;
            int paid = payout.PaidCoins;
            int expected = PlayerWallet.StartingBalance + paid;
            if (paid <= 0 || payout.BalanceBeforePay != PlayerWallet.StartingBalance || PlayerWallet.Balance != expected)
            {
                Fail($"peer={peer} wallet before leaving: before={payout.BalanceBeforePay} paid={paid} " +
                     $"now={PlayerWallet.Balance}.");
                yield break;
            }

            if (host)
                yield return new WaitForSeconds(8f);
            var leaving = session.LeaveAsync();
            float until = Time.realtimeSinceStartup + 15f;
            while (!leaving.IsCompleted || SceneManager.GetSceneByName(ResultSceneLoader.SceneName).isLoaded)
            {
                if (Time.realtimeSinceStartup > until)
                {
                    Fail($"peer={peer} did not get back to the lobby.");
                    yield break;
                }
                yield return null;
            }
            yield return new WaitForSeconds(1.5f);

            string shown = expected.ToString("N0");
            string coinText = expected.ToString();
            var coins = Find("Text_Currency");
            if (!coins.activeInHierarchy || coins.GetComponent<Text>().text != coinText)
            {
                Fail($"peer={peer} lobby balance reads '{coins.GetComponent<Text>().text}', expected {coinText}.");
                yield break;
            }
            yield return Shot(Path.Combine(directory, $"reward-lobby-peer{peer}.png"));
            if (session.State.Status == SessionStatus.Lobby && session.State.LocalIsHost)
            {
                // The room this peer reopened must show the character its menu has selected.
                var menu = FindFirstObjectByType<ClientUI.ClientMenuController>(FindObjectsInactive.Include);
                var mine = session.State.Slots.First(slot => slot.Occupied && slot.ClientId == network.LocalClientId);
                var inLineup = ClientUI.ClientMenuController.ToMenuCharacterId(mine.CharacterId);
                if (inLineup != menu.SelectedCharacter)
                {
                    Fail($"peer={peer} lineup shows {inLineup}, the menu selected {menu.SelectedCharacter}.");
                    yield break;
                }
                Debug.Log($"MUSHROOM_REWARD_ROOM_PASSED peer={peer} reopened room shows {inLineup}");
            }
            Find("Button_Shop").GetComponent<Button>().onClick.Invoke();
            yield return new WaitForSeconds(0.5f);
            var shop = Find("Text_ShopCurrency");
            if (!shop.activeInHierarchy || !shop.GetComponent<Text>().text.Contains(shown) ||
                PlayerWallet.Balance != expected)
            {
                Fail($"peer={peer} shop balance reads '{shop.GetComponent<Text>().text}', " +
                     $"wallet={PlayerWallet.Balance}, expected {shown}.");
                yield break;
            }
            yield return Shot(Path.Combine(directory, $"reward-shop-peer{peer}.png"));
            Debug.Log($"MUSHROOM_REWARD_LOBBY_PASSED peer={peer} wallet={payout.BalanceBeforePay}->{expected}; " +
                      $"lobby and shop show {shown}");
            completion.TrySetResult(true);
        }

        private static GameObject Find(string name) =>
            FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(item => item.name == name)
                .OrderByDescending(item => item.gameObject.activeInHierarchy)
                .First().gameObject;

        private static IEnumerator Shot(string path)
        {
            if (Application.isBatchMode)
                yield break;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSeconds(0.5f);
        }

        private static void Fail(string message)
        {
            Debug.LogError("MUSHROOM_SMOKE_FAILED reward-lobby " + message);
            Application.Quit(1);
        }
    }
}
#endif
